using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using GravitasToolkit.Core;

namespace GravitasToolkit.Features
{
    /// <summary>
    /// Shows every rate both ways: "1.2 kg/s (720 kg/cycle)" for a per-second rate, "(1.2 kg/s) 720 kg/cycle" for a
    /// per-cycle one. Covers masses, units and rads. Calories are shown per cycle only ("-1,000 kcal/cycle"): nobody
    /// plans food in kcal per second.
    ///
    /// Every such text, from GameUtil.GetFormatted* or written straight into a KleiStringBuilder (geysers, Ice
    /// Liquefier, building effects, diagnostics), ends in the formatter struct's AppendValue overload that takes every
    /// argument; the other overloads forward to it. A transpiler puts in front of that method's body:
    ///   mode = Mode(args)            0: leave the text alone; 1: per second; 2: per cycle; 3: per cycle only
    ///                                (the guard is set unless 0)
    ///   if (mode != 0) try { this.AppendValue(ref builder, With(args, 0)); ' '; '('; this.AppendValue(ref builder,
    ///       With(args, 1)); ')'  (per cycle: '(' S ')' ' ' C; per cycle only: C) } finally { EndWrite(); } return;
    /// The calls back into the method run its original body, because the guard is set. KleiStringBuilder is a ref struct
    /// built against netstandard 2.1, which this mod (net48) cannot name, so it is only ever used by reflection here.
    /// Texts written without a formatter (the radiation overlay's "Rads per cycle") stay as they are. A rate with its unit
    /// suffix hidden is left alone: its time suffix is hidden too, so the pair would read as two bare numbers.
    /// </summary>
    [FeatureInfo(FeatureCategory.Information, "sprite:icon_category_food|sprite:overlay_materials", IdeaBy = "Sgt_Imalas", IdeaMod = "Unified Rate Formatting")]
    internal sealed class UnifiedRates : Feature
    {
        /// <summary>Units per second below 0.01 (a few per cycle): four decimals instead of the standard two.</summary>
        private const string SmallFormat = "#,##0.####";

        private const GameUtil.TimeSlice PerSecond = GameUtil.TimeSlice.PerSecond;
        private const GameUtil.TimeSlice PerCycle = GameUtil.TimeSlice.PerCycle;

        /// <summary>The mode that writes only the per-cycle half.</summary>
        private const int CycleOnly = 3;

        /// <summary>Calories from which the game writes kcal rather than cal.</summary>
        private const float KcalThreshold = 1000f;

        private static UnifiedRates instance;

        /// <summary>True while both halves of a rate are written, so the calls for each half run the original text.</summary>
        [ThreadStatic]
        private static bool writing;

        /// <summary>The helpers for each patched method: Mode(args) and With(args, half).</summary>
        private static readonly Dictionary<MethodBase, KeyValuePair<MethodInfo, MethodInfo>> helpers =
            new Dictionary<MethodBase, KeyValuePair<MethodInfo, MethodInfo>>();

        private static MethodInfo appendChar;

        public UnifiedRates()
        {
            instance = this;
        }

        public override string Id => "UnifiedRates";

        public override string[] ConflictingMods => new[] { "MultiTimeDisplays" };

        public override bool IsWanted(Options options) => options.UnifiedRates;

        /// <summary>A text whose rates are written one way only, for a place with no room for both.</summary>
        internal static string OneWay(Func<string> text)
        {
            bool before = writing;
            writing = true;
            try
            {
                return text();
            }
            finally
            {
                writing = before;
            }
        }

        protected override void InstallPatches()
        {
            Type builder = AccessTools.TypeByName("KleiStringBuilder");
            appendChar = builder == null ? null : AccessTools.Method(builder, "Append", new[] { typeof(char) });
            Patch(builder, "MassFormatter", typeof(ValueTuple<float, GameUtil.TimeSlice, GameUtil.MetricMassFormat, bool, string>), nameof(MassMode), nameof(MassWith));
            Patch(builder, "UnitsFormatter", typeof(ValueTuple<float, GameUtil.TimeSlice, bool, string>), nameof(UnitsMode), nameof(UnitsWith));
            Patch(builder, "CaloriesFormatter", typeof(ValueTuple<float, bool, GameUtil.TimeSlice, bool>), nameof(CaloriesMode), nameof(CaloriesWith));
            Patch(builder, "RadsFormatter", typeof(ValueTuple<float, GameUtil.TimeSlice>), nameof(RadsMode), nameof(RadsWith));
        }

        private void Patch(Type builder, string formatter, Type args, string mode, string with)
        {
            string name = formatter + ".AppendValue";
            Type type = AccessTools.TypeByName("KleiFormatters." + formatter);
            MethodInfo target = builder == null || type == null || appendChar == null ? null
                : AccessTools.Method(type, "AppendValue", new[] { builder.MakeByRefType(), args });
            if (target != null)
            {
                helpers[target] = new KeyValuePair<MethodInfo, MethodInfo>(
                    AccessTools.Method(typeof(UnifiedRates), mode), AccessTools.Method(typeof(UnifiedRates), with));
            }
            // A null target marks the feature broken, like any missing patch target.
            Transpiler(target, nameof(AppendValue_Transpiler), name);
        }

        private static IEnumerable<CodeInstruction> AppendValue_Transpiler(IEnumerable<CodeInstruction> instructions,
            ILGenerator il, MethodBase original)
        {
            KeyValuePair<MethodInfo, MethodInfo> help = helpers[original];
            MethodInfo self = (MethodInfo)original;
            LocalBuilder mode = il.DeclareLocal(typeof(int));
            Label body = il.DefineLabel();
            Label perCycle = il.DefineLabel();
            Label cycleOnly = il.DefineLabel();
            Label end = il.DefineLabel();

            var code = new List<CodeInstruction>
            {
                new CodeInstruction(OpCodes.Ldarg_2),
                new CodeInstruction(OpCodes.Call, help.Key),
                new CodeInstruction(OpCodes.Stloc, mode),
                new CodeInstruction(OpCodes.Ldloc, mode),
                new CodeInstruction(OpCodes.Brfalse, body),
            };
            var tryStart = new CodeInstruction(OpCodes.Ldloc, mode);
            tryStart.blocks.Add(new ExceptionBlock(ExceptionBlockType.BeginExceptionBlock));
            code.Add(tryStart);
            code.Add(new CodeInstruction(OpCodes.Ldc_I4_2));
            code.Add(new CodeInstruction(OpCodes.Beq, perCycle));
            code.Add(new CodeInstruction(OpCodes.Ldloc, mode));
            code.Add(new CodeInstruction(OpCodes.Ldc_I4, CycleOnly));
            code.Add(new CodeInstruction(OpCodes.Beq, cycleOnly));
            // Per second: "S (C)".
            Half(code, help.Value, self, 0);
            Char(code, ' ');
            Char(code, '(');
            Half(code, help.Value, self, 1);
            Char(code, ')');
            code.Add(new CodeInstruction(OpCodes.Leave, end));
            // Per cycle: "(S) C".
            int cycleStart = code.Count;
            Char(code, '(');
            code[cycleStart].labels.Add(perCycle);
            Half(code, help.Value, self, 0);
            Char(code, ')');
            Char(code, ' ');
            Half(code, help.Value, self, 1);
            code.Add(new CodeInstruction(OpCodes.Leave, end));
            // Per cycle only: "C".
            int onlyStart = code.Count;
            Half(code, help.Value, self, 1);
            code[onlyStart].labels.Add(cycleOnly);
            code.Add(new CodeInstruction(OpCodes.Leave, end));
            var finallyStart = new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(UnifiedRates), nameof(EndWrite)));
            finallyStart.blocks.Add(new ExceptionBlock(ExceptionBlockType.BeginFinallyBlock));
            code.Add(finallyStart);
            var finallyEnd = new CodeInstruction(OpCodes.Endfinally);
            finallyEnd.blocks.Add(new ExceptionBlock(ExceptionBlockType.EndExceptionBlock));
            code.Add(finallyEnd);
            var ret = new CodeInstruction(OpCodes.Ret);
            ret.labels.Add(end);
            code.Add(ret);

            bool first = true;
            foreach (CodeInstruction instruction in instructions)
            {
                if (first)
                {
                    instruction.labels.Add(body);
                    first = false;
                }
                code.Add(instruction);
            }
            return code;
        }

        /// <summary>this.AppendValue(ref builder, With(args, half)): one half of the pair, through the original body.</summary>
        private static void Half(List<CodeInstruction> code, MethodInfo with, MethodInfo self, int half)
        {
            code.Add(new CodeInstruction(OpCodes.Ldarg_0));
            code.Add(new CodeInstruction(OpCodes.Ldarg_1));
            code.Add(new CodeInstruction(OpCodes.Ldarg_2));
            code.Add(new CodeInstruction(OpCodes.Ldc_I4, half));
            code.Add(new CodeInstruction(OpCodes.Call, with));
            code.Add(new CodeInstruction(OpCodes.Call, self));
        }

        /// <summary>builder.Append(c).</summary>
        private static void Char(List<CodeInstruction> code, char c)
        {
            code.Add(new CodeInstruction(OpCodes.Ldarg_1));
            code.Add(new CodeInstruction(OpCodes.Ldc_I4, (int)c));
            code.Add(new CodeInstruction(OpCodes.Call, appendChar));
        }

        private static void EndWrite() => writing = false;

        /// <summary>1 for a per-second rate, 2 for a per-cycle one (and the guard set), 0 to leave the text alone.</summary>
        private static int Mode(GameUtil.TimeSlice timeSlice, bool suffix)
        {
            if (writing || !suffix || (timeSlice != PerSecond && timeSlice != PerCycle) || !instance.Active)
            {
                return 0;
            }
            writing = true;
            return timeSlice == PerSecond ? 1 : 2;
        }

        private static GameUtil.TimeSlice Half(int half) => half == 0 ? PerSecond : PerCycle;

        private static int MassMode((float mass, GameUtil.TimeSlice timeSlice, GameUtil.MetricMassFormat massFormat, bool includeSuffix, string floatFormat) a)
        {
            return float.IsInfinity(a.mass) || a.mass == float.MinValue ? 0 : Mode(a.timeSlice, a.includeSuffix);
        }

        private static (float, GameUtil.TimeSlice, GameUtil.MetricMassFormat, bool, string) MassWith(
            (float mass, GameUtil.TimeSlice timeSlice, GameUtil.MetricMassFormat massFormat, bool includeSuffix, string floatFormat) a, int half)
        {
            a.timeSlice = Half(half);
            return a;
        }

        private static int UnitsMode((float units, GameUtil.TimeSlice timeSlice, bool displaySuffix, string floatFormatOverride) a)
        {
            return Mode(a.timeSlice, true);
        }

        private static (float, GameUtil.TimeSlice, bool, string) UnitsWith(
            (float units, GameUtil.TimeSlice timeSlice, bool displaySuffix, string floatFormatOverride) a, int half)
        {
            a.timeSlice = Half(half);
            // The value is per second; a few units per cycle are thousandths per second, which the standard format
            // rounds to 0.
            if (half == 0 && string.IsNullOrEmpty(a.floatFormatOverride) && a.units != 0f && Math.Abs(a.units) < 0.01f)
            {
                a.floatFormatOverride = SmallFormat;
            }
            return a;
        }

        /// <summary>A per-cycle text is left as it is; a per-second one is rewritten per cycle only.</summary>
        private static int CaloriesMode((float calories, bool showSuffix, GameUtil.TimeSlice timeSlice, bool forceKcal) a)
        {
            return a.timeSlice == PerSecond && Mode(a.timeSlice, a.showSuffix) != 0 ? CycleOnly : 0;
        }

        private static (float, bool, GameUtil.TimeSlice, bool) CaloriesWith(
            (float calories, bool showSuffix, GameUtil.TimeSlice timeSlice, bool forceKcal) a, int half)
        {
            a.timeSlice = Half(half);
            // The game picks cal or kcal from the per-second value; a cycle's worth of a few cal/s is already kcal.
            if (half == 1 && Math.Abs(GameUtil.ApplyTimeSlice(a.calories, PerCycle)) >= KcalThreshold)
            {
                a.forceKcal = true;
            }
            return a;
        }

        private static int RadsMode((float rads, GameUtil.TimeSlice timeSlice) a)
        {
            return Mode(a.timeSlice, true);
        }

        private static (float, GameUtil.TimeSlice) RadsWith((float rads, GameUtil.TimeSlice timeSlice) a, int half)
        {
            a.timeSlice = Half(half);
            return a;
        }
    }
}
