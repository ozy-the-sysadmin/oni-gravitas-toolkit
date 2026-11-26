using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using System.Text;
using GravitasToolkit.Core;
using UnityEngine;

namespace GravitasToolkit.Features.PerfMonitor
{
    /// <summary>
    /// A timing wrapper around one update bucket of the game's scheduler. It replaces the bucket only inside its slot list
    /// (BucketGroup.bucketFrames, the list the scheduler loops over), in the same place, so the same buckets run in the same
    /// order; the objects that registered with the bucket keep the original, so adding and removing entries is untouched.
    /// <c>count</c> and <c>Remove</c> pass through. Times only while the measuring pass counts (<see cref="PerfFrame.Counting"/>);
    /// otherwise a plain call.
    /// </summary>
    internal sealed class PerfTimedBucket : StateMachineUpdater.BaseUpdateBucket
    {
        public readonly StateMachineUpdater.BaseUpdateBucket Inner;
        public PerfBucketInfo Info;
        public readonly int Slot;
        public bool Calibration;
        public double Ticks;
        public long Calls;

        public PerfTimedBucket(StateMachineUpdater.BaseUpdateBucket inner, PerfBucketInfo info, int slot)
            : base(inner.name)
        {
            Inner = inner;
            Info = info;
            Slot = slot;
            frame = inner.frame;
        }

        public override int count => Inner.count;

        public override void Remove(HandleVector<int>.Handle handle) => Inner.Remove(handle);

        public override void Update(float dt)
        {
            int state = PerfFrame.PushWrap();
            if (state == 0)
            {
                Inner.Update(dt);
                return;
            }
            try
            {
                Inner.Update(dt);
            }
            finally
            {
                PerfFrame.PopWrap(state, this);
            }
        }
    }

    /// <summary>An empty bucket, used only to calibrate the wrapper's cost.</summary>
    internal sealed class PerfNullBucket : StateMachineUpdater.BaseUpdateBucket
    {
        public int Sink;

        public PerfNullBucket() : base("calibration")
        {
        }

        public override int count => 1;

        public override void Remove(HandleVector<int>.Handle handle)
        {
        }

        public override void Update(float dt)
        {
            Sink++;
        }
    }

    /// <summary>What a bucket belongs to: a plain name, the mod that owns its type (null for the game), and how its time is
    /// split between the groups (by what owns a sample of its entries).</summary>
    internal sealed class PerfBucketInfo
    {
        public string Name;
        public string Mod;
        public readonly float[] Weights = new float[PerfGroups.Count];
    }

    /// <summary>
    /// Puts timing wrappers on the game's update buckets for the measuring pass, and takes them out again. Each bucket is
    /// classified once, when it is wrapped (reflection and GetComponent on a sample of its entries, under a time budget per
    /// frame), never per call. A bucket whose entries belong to several kinds of owner (a type used by Duplicants and
    /// critters) has its time split by the share of each in the sample: the one assumption is that its entries cost about
    /// the same each.
    /// </summary>
    internal static class PerfBuckets
    {
        private const int Sample = 32;

        public static readonly List<PerfTimedBucket> Wrapped = new List<PerfTimedBucket>();
        private static List<StateMachineUpdater.BucketGroup> wrappedGroups;
        private static int cursorGroup, cursorFrame, cursorBucket;
        private static readonly Dictionary<string, PerfBucketInfo> infos = new Dictionary<string, PerfBucketInfo>();
        private static readonly Dictionary<Type, Accessor> accessors = new Dictionary<Type, Accessor>();
        private static readonly List<object> sampled = new List<object>(Sample);
        private static Dictionary<Assembly, string> modTitles;

        /// <summary>A foreign wrapper sat on top of ours when we took ours out (it stays a pass-through).</summary>
        public static int LeftWrapped;

        private sealed class Accessor
        {
            public FieldInfo Entries;
            public MethodInfo GetDataList;
            public FieldInfo Data;
        }

        public static void Begin()
        {
            cursorGroup = cursorFrame = cursorBucket = 0;
            infos.Clear();
            modTitles = null;
        }

        /// <summary>Wraps buckets until <paramref name="deadline"/> (Stopwatch) passes; true when every bucket with entries
        /// is wrapped. Main thread, outside the scheduler's loop.</summary>
        public static bool WrapStep(long deadline)
        {
            StateMachineUpdater updater = Singleton<StateMachineUpdater>.Instance;
            if (updater == null || updater.bucketGroups == null)
            {
                return true;
            }
            if (!ReferenceEquals(updater.bucketGroups, wrappedGroups))
            {
                Wrapped.Clear();
                wrappedGroups = updater.bucketGroups;
                cursorGroup = cursorFrame = cursorBucket = 0;
            }
            List<StateMachineUpdater.BucketGroup> groups = updater.bucketGroups;
            int sinceClock = 0;
            for (; cursorGroup < groups.Count; cursorGroup++, cursorFrame = 0, cursorBucket = 0)
            {
                StateMachineUpdater.BucketGroup group = groups[cursorGroup];
                List<List<StateMachineUpdater.BaseUpdateBucket>> frames = group.bucketFrames;
                int slot = RateSlot(group.updateRate);
                for (; cursorFrame < frames.Count; cursorFrame++, cursorBucket = 0)
                {
                    List<StateMachineUpdater.BaseUpdateBucket> list = frames[cursorFrame];
                    for (; cursorBucket < list.Count; cursorBucket++)
                    {
                        StateMachineUpdater.BaseUpdateBucket bucket = list[cursorBucket];
                        if (bucket != null && !(bucket is PerfTimedBucket) && bucket.count != 0)
                        {
                            var w = new PerfTimedBucket(bucket, Classify(bucket), slot);
                            list[cursorBucket] = w;
                            Wrapped.Add(w);
                            sinceClock = 8;
                        }
                        if (++sinceClock >= 8)
                        {
                            sinceClock = 0;
                            if (Stopwatch.GetTimestamp() >= deadline)
                            {
                                cursorBucket++;
                                return false;
                            }
                        }
                    }
                }
            }
            return true;
        }

        /// <summary>Puts every original bucket back where our wrapper is still the one in the slot. Synchronous.</summary>
        public static void UnwrapAll()
        {
            LeftWrapped = 0;
            StateMachineUpdater updater = Singleton<StateMachineUpdater>.Instance;
            if (updater != null && updater.bucketGroups != null && ReferenceEquals(updater.bucketGroups, wrappedGroups))
            {
                int restored = 0;
                foreach (StateMachineUpdater.BucketGroup group in updater.bucketGroups)
                {
                    foreach (List<StateMachineUpdater.BaseUpdateBucket> list in group.bucketFrames)
                    {
                        for (int i = 0; i < list.Count; i++)
                        {
                            if (list[i] is PerfTimedBucket w)
                            {
                                list[i] = w.Inner;
                                restored++;
                            }
                        }
                    }
                }
                LeftWrapped = Math.Max(0, Wrapped.Count - restored);
                if (LeftWrapped > 0)
                {
                    Log.Warn("PerfMonitor: " + LeftWrapped + " bucket wrappers could not be taken out (another mod replaced them); they only pass calls on");
                }
            }
            wrappedGroups = null;
        }

        /// <summary>Forgets the wrappers (after the result is taken).</summary>
        public static void Clear()
        {
            Wrapped.Clear();
            infos.Clear();
        }

        public static void ClearTimes()
        {
            foreach (PerfTimedBucket w in Wrapped)
            {
                w.Ticks = 0;
                w.Calls = 0;
            }
        }

        private static int RateSlot(UpdateRate rate)
        {
            switch (rate)
            {
                case UpdateRate.SIM_EVERY_TICK: return PerfFrame.SSim0;
                case UpdateRate.SIM_33ms: return PerfFrame.SSim0 + 1;
                case UpdateRate.SIM_200ms: return PerfFrame.SSim0 + 2;
                case UpdateRate.SIM_1000ms: return PerfFrame.SSim0 + 3;
                case UpdateRate.SIM_4000ms: return PerfFrame.SSim0 + 4;
                case UpdateRate.RENDER_200ms: return PerfFrame.SRender0 + 1;
                case UpdateRate.RENDER_1000ms: return PerfFrame.SRender0 + 2;
                default: return PerfFrame.SRender0;
            }
        }

        // ---- Classification ----

        private static PerfBucketInfo Classify(StateMachineUpdater.BaseUpdateBucket bucket)
        {
            try
            {
                Type bt = bucket.GetType();
                sampled.Clear();
                SampleData(bucket, bt, sampled);
                Type owner = OwnerType(bt, sampled);
                string raw = owner != null ? StripArity(owner.Name) : FirstWord(bucket.name);
                bool chore = IsChore(bt);
                string mod = ModOf(owner);
                string key = raw + "|" + chore + "|" + mod;
                // One info per type is enough for the name, but the owners differ per bucket: keep the first bucket's split
                // and add the others' samples to it.
                if (!infos.TryGetValue(key, out PerfBucketInfo info))
                {
                    info = new PerfBucketInfo { Name = PerfNames.Plain(raw, chore, mod), Mod = mod };
                    infos[key] = info;
                }
                int rule = PerfNames.RuleGroup(raw);
                if (sampled.Count == 0)
                {
                    info.Weights[rule >= 0 ? rule : chore ? PerfGroups.Duplicants : PerfGroups.Other] += 1f;
                }
                foreach (object data in sampled)
                {
                    info.Weights[GroupOf(data, rule, chore)] += 1f;
                }
                sampled.Clear();
                return info;
            }
            catch (Exception e)
            {
                Log.WarnOnce("PerfMonitor.Classify", e);
                var info = new PerfBucketInfo { Name = PerfNames.Plain(FirstWord(bucket.name), false) };
                info.Weights[PerfGroups.Other] = 1f;
                return info;
            }
        }

        /// <summary>The group one entry's time goes to: who owns it first (a Duplicant, critter or plant, an item lying
        /// around or stored), then what the type is (a door, a pump...), then buildings, else other game work.</summary>
        private static int GroupOf(object data, int rule, bool chore)
        {
            GameObject go = OwnerObject(data, chore);
            if (go == null)
            {
                return rule >= 0 ? rule : chore ? PerfGroups.Duplicants : PerfGroups.Other;
            }
            KPrefabID id = go.GetComponent<KPrefabID>();
            if (id != null)
            {
                if (id.HasTag(GameTags.BaseMinion))
                {
                    return PerfGroups.Duplicants;
                }
                if (id.HasTag(GameTags.Creature) || id.HasTag(GameTags.Robot))
                {
                    return PerfGroups.Critters;
                }
                if (id.HasTag(GameTags.Plant))
                {
                    return PerfGroups.Plants;
                }
            }
            if (chore)
            {
                return PerfGroups.Duplicants;
            }
            if (go.GetComponent<Building>() != null)
            {
                if (rule >= 0)
                {
                    return rule;
                }
                if (go.GetComponent<RocketModuleCluster>() != null)
                {
                    return PerfGroups.Rockets;
                }
                return PerfGroups.Buildings;
            }
            if (id != null && id.HasTag(GameTags.Pickupable))
            {
                Pickupable p = go.GetComponent<Pickupable>();
                return p != null && p.storage != null ? PerfGroups.Storage : PerfGroups.Loose;
            }
            return rule >= 0 ? rule : PerfGroups.Other;
        }

        private static GameObject OwnerObject(object data, bool chore)
        {
            try
            {
                switch (data)
                {
                    case StateMachine.Instance smi:
                        if (chore && smi.GetMaster() is Chore c)
                        {
                            // An errand: whoever does it (its target can be a building, a plant or an item).
                            return c.driver != null ? c.driver.gameObject : null;
                        }
                        return smi.gameObject;
                    case Component component:
                        return component != null ? component.gameObject : null;
                    default:
                        return null;
                }
            }
            catch (Exception)
            {
                return null;
            }
        }

        /// <summary>The objects behind the first entries of a game bucket; nothing for other bucket types.</summary>
        private static void SampleData(StateMachineUpdater.BaseUpdateBucket bucket, Type type, List<object> into)
        {
            if (!type.IsGenericType || type.GetGenericTypeDefinition() != typeof(UpdateBucketWithUpdater<>))
            {
                return;
            }
            if (!accessors.TryGetValue(type, out Accessor a))
            {
                a = new Accessor();
                a.Entries = type.GetField("entries", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
                if (a.Entries != null)
                {
                    a.GetDataList = a.Entries.FieldType.GetMethod("GetDataList", BindingFlags.Instance | BindingFlags.Public);
                }
                Type entryType = type.GetNestedType("Entry", BindingFlags.Public | BindingFlags.NonPublic);
                if (entryType != null && entryType.ContainsGenericParameters)
                {
                    entryType = entryType.MakeGenericType(type.GetGenericArguments());
                }
                a.Data = entryType?.GetField("data", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                accessors[type] = a;
            }
            if (a.Entries == null || a.GetDataList == null || a.Data == null)
            {
                return;
            }
            object vector = a.Entries.GetValue(bucket);
            if (vector == null || !(a.GetDataList.Invoke(vector, null) is IList list))
            {
                return;
            }
            int n = list.Count;
            int step = Math.Max(1, n / Sample);
            for (int i = 0; i < n && into.Count < Sample; i += step)
            {
                object data = a.Data.GetValue(list[i]);
                if (data != null)
                {
                    into.Add(data);
                }
            }
        }

        /// <summary>The type a bucket belongs to: the state machine's outermost class, or the component's own class (for
        /// buckets of an interface such as ISim200ms, from the first sampled entry).</summary>
        private static Type OwnerType(Type bucketType, List<object> data)
        {
            if (!bucketType.IsGenericType)
            {
                return null;
            }
            Type t = bucketType.GetGenericArguments()[0];
            if (t.IsInterface)
            {
                return data.Count > 0 ? data[0].GetType() : null;
            }
            for (int guard = 0; guard < 6; guard++)
            {
                Type outer = t;
                while (outer.DeclaringType != null)
                {
                    outer = outer.DeclaringType;
                }
                if (outer.IsGenericType && outer.Name.Contains("StateMachine"))
                {
                    Type[] args = t.GetGenericArguments();
                    if (args.Length == 0)
                    {
                        return outer;
                    }
                    t = args[0];
                    continue;
                }
                return outer;
            }
            return t;
        }

        private static bool IsChore(Type bucketType)
        {
            if (!bucketType.IsGenericType)
            {
                return false;
            }
            Type t = bucketType.GetGenericArguments()[0];
            for (int guard = 0; t != null && guard < 8; guard++, t = t.DeclaringType)
            {
                if (t.IsSubclassOf(typeof(Chore)))
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>The title of the mod whose assembly holds the type, or null for the game's own code.</summary>
        private static string ModOf(Type t)
        {
            if (t == null)
            {
                return null;
            }
            Assembly a = t.Assembly;
            string n = a.GetName().Name;
            if (n == "Assembly-CSharp" || n == "Assembly-CSharp-firstpass" || n.StartsWith("Unity", StringComparison.Ordinal) || n == "mscorlib" || n.StartsWith("System", StringComparison.Ordinal))
            {
                return null;
            }
            if (modTitles == null)
            {
                modTitles = new Dictionary<Assembly, string>();
                try
                {
                    foreach (KMod.Mod mod in Global.Instance.modManager.mods)
                    {
                        if (mod?.loaded_mod_data?.dlls == null)
                        {
                            continue;
                        }
                        string title = string.IsNullOrEmpty(mod.title) ? mod.label.id : mod.title;
                        foreach (Assembly dll in mod.loaded_mod_data.dlls)
                        {
                            if (dll != null && !modTitles.ContainsKey(dll))
                            {
                                modTitles[dll] = title;
                            }
                        }
                    }
                }
                catch (Exception)
                {
                }
            }
            return modTitles.TryGetValue(a, out string found) ? found : n;
        }

        private static string StripArity(string name)
        {
            int tick = name.IndexOf('`');
            return tick > 0 ? name.Substring(0, tick) : name;
        }

        private static string FirstWord(string bucketName)
        {
            if (string.IsNullOrEmpty(bucketName))
            {
                return "Unnamed";
            }
            int space = bucketName.IndexOf(' ');
            return space > 0 ? bucketName.Substring(0, space) : bucketName;
        }
    }

    /// <summary>
    /// Plain names for the game's update types (player-facing, keyed under PERF_MONITOR.PARTS): each field is named after
    /// the type it names ("Navigator" names the game's Navigator updates), so a type's plain name is found by its name.
    /// Read when a bucket is classified (a measuring pass), never at load.
    /// </summary>
    internal static class PerfPartNames
    {
        public static LocString Navigator = "Moving along paths";
        public static LocString ChoreDriver = "Doing errands";
        public static LocString ChoreConsumer = "Errand choice";
        public static LocString AmountInstance = "Needs and growth (calories, stress, growth…)";
        public static LocString KComponentSpawn = "Component managers (building heat, germs, falling items)";
        public static LocString BrainScheduler = "Decision scheduler";
        public static LocString RoomProber = "Finding rooms";
        public static LocString Rottable = "Food spoiling";
        public static LocString Door = "Doors";
        public static LocString Storage = "Storage";
        public static LocString ReachabilityMonitor = "Checking what can be reached";
        public static LocString Effects = "Effects (buffs and debuffs)";
        public static LocString Sensors = "Senses (what is nearby)";
        public static LocString Growing = "Growth";
        public static LocString Pickupable = "Pick-up checks";
        public static LocString ElementConsumer = "Taking in gases and liquids";
        public static LocString ElementEmitter = "Giving off gases and liquids";
        public static LocString StructureTemperature = "Building heat";
        public static LocString OxygenBreather = "Breathing";
        public static LocString Clinic = "Clinics";

        // Seen in the 8 largest parts of a group on McBenchU60 or the small test colony (B5_E1_SO).
        public static LocString CreatureCalorieMonitor = "Critters keeping track of their hunger";
        public static LocString CritterTemperatureMonitor = "Critters checking the temperature";
        public static LocString OvercrowdingMonitor = "Critters checking for overcrowding";
        public static LocString SegmentedCreature = "Grubgrubs' body segments";
        public static LocString RanchStation = "Grooming stations";
        public static LocString GasLiquidExposureMonitor = "Duplicants noticing irritating gases";
        public static LocString StressMonitor = "Duplicants' stress checks";
        public static LocString Dreamer = "Dreams while sleeping";
        public static LocString WorkChore = "Working at buildings";
        public static LocString FetchAreaChore = "Fetching and delivering items";
        public static LocString SleepChore = "Sleeping";
        public static LocString KBoxCollider2D = "Keeping object outlines up to date";
        public static LocString KCircleCollider2D = "Keeping object outlines up to date";
        public static LocString KComponentsInitializer = "Setting up new objects";
        public static LocString Sublimates = "Items giving off gas (e.g. polluted dirt)";
        public static LocString ClusterTraveler = "Travelling on the starmap";
        public static LocString ClusterMapTravelAnimator = "Starmap travel animations";
        public static LocString SpacecraftManager = "Rocket and starmap bookkeeping";
        public static LocString LaunchPad = "Rocket platforms";
        public static LocString ArtifactModule = "Artifact transport modules";
        public static LocString RocketConduitSender = "Rocket ports sending gas or liquid";
        public static LocString RocketProcessConditionDisplayTarget = "Rocket launch checklists";
        public static LocString RailGun = "Interplanetary launchers";
        public static LocString RadiationVulnerable = "Plants checking radiation";
        public static LocString StandardCropPlant = "Crops ripening";
        public static LocString VineBranch = "Vine branches growing";
        public static LocString ColdBreather = "Wheezeworts cooling the air";
        public static LocString ManualDeliveryKG = "Buildings asking for deliveries";
        public static LocString FetchManager = "Finding items to fetch";
        public static LocString FetchListStatusItemUpdater = "Updating \"missing materials\" notes";
        public static LocString RationBox = "Ration boxes";
        public static LocString RefrigeratorController = "Refrigerators";
        public static LocString SmartReservoir = "Gas and liquid reservoirs";
        public static LocString RequireInputs = "Buildings checking pipe and wire connections";
        public static LocString Exhaust = "Vents letting out gas or liquid";
        public static LocString Vent = "Vents";
        public static LocString DirectVolumeHeater = "Buildings warming the air around them";
        public static LocString SolidConduitInbox = "Conveyor loaders";
        public static LocString SolidConduitOutbox = "Conveyor receptacles";
        public static LocString SolidLogicValve = "Conveyor shutoffs";
        public static LocString SolidTransferArm = "Auto-sweepers";
        public static LocString SteamTurbine = "Steam turbines";
        public static LocString LogicDuplicantSensor = "Duplicant motion sensors";
        public static LocString LogicPressureSensor = "Pressure sensors";
        public static LocString LogicSwitch = "Signal switches";
        public static LocString LogicTemperatureSensor = "Thermo sensors";
        public static LocString Telepad = "Printing Pod";
        public static LocString BatteryDiagnostic = "Colony diagnostics: power";
        public static LocString RocketsInOrbitDiagnostic = "Colony diagnostics: rockets in orbit";
        public static LocString DiagnosticRow = "Colony diagnostics list";
        public static LocString IncubationMonitor = "Eggs incubating";
        public static LocString RotPile = "Rotting food piles";
        public static LocString EquippableBalloon = "Balloons carried by Duplicants";
        public static LocString Electrobank = "Power banks";
        public static LocString Pump = "Pumps";
        public static LocString SolidConduitDropper = "Conveyor chutes";
        public static LocString LogicTimerSensor = "Timer sensors";
        public static LocString LogicCritterCountSensor = "Critter sensors";
        public static LocString LogicElementSensor = "Gas and liquid element sensors";
        public static LocString LaunchPadMaterialDistributor = "Rocket platforms loading fuel and cargo";
        public static LocString CraftModuleInterface = "Rocket module checks";
        public static LocString ClusterTelescope = "Telescopes";
        public static LocString FixedCapturePoint = "Critter drop-offs and pick-ups";
        public static LocString FabricatorIngredientStatusManager = "Machines checking their ingredients";
        public static LocString SpriteSheetAnimManager = "Small animated effects";
        public static LocString LoopingSoundManager = "Looping sounds";
        public static LocString PressureVulnerableUpdater = "Plants checking the air pressure";
        public static LocString FallMonitor = "Duplicants checking for falls";
        public static LocString ScaldingMonitor = "Duplicants checking for scalding heat";
        public static LocString SteppedInMonitor = "Duplicants noticing wet or dirty feet";
        public static LocString ExternalTemperatureMonitor = "Duplicants checking the temperature";
        public static LocString BladderMonitor = "Duplicants' bladders";
        public static LocString CritterEmoteMonitor = "Critters' expressions";
        public static LocString WellFedShearable = "Critters regrowing what can be sheared";
        public static LocString SolidConsumerMonitor = "Critters looking for food";
        public static LocString RadiationEmitter = "Things giving off radiation";
        public static LocString ColonyAchievementTracker = "Colony achievement checks";
        public static LocString OrbitalObject = "Objects in orbit";
        public static LocString ScenePartitioner = "Keeping track of where things are";
        public static LocString DrowningMonitorUpdater = "Checking for drowning";

        private static Dictionary<string, FieldInfo> byType;

        /// <summary>The plain name of a game type, or null when it has none yet.</summary>
        public static string Of(string typeName)
        {
            if (byType == null)
            {
                var map = new Dictionary<string, FieldInfo>(StringComparer.Ordinal);
                foreach (FieldInfo f in typeof(PerfPartNames).GetFields(BindingFlags.Static | BindingFlags.Public))
                {
                    if (f.FieldType == typeof(LocString))
                    {
                        map[f.Name] = f;
                    }
                }
                byType = map;
            }
            return byType.TryGetValue(typeName, out FieldInfo field) ? (string)(LocString)field.GetValue(null) : null;
        }
    }

    /// <summary>Plain names for the game's update types, and which types belong to a group whatever owns them.</summary>
    internal static class PerfNames
    {
        /// <summary>The plain name of an update type; one with no plain name yet shows as "Other work (game part: Its Name)",
        /// a mod's own type by its spaced name (the window adds "(mod: title)").</summary>
        public static string Plain(string raw, bool chore, string mod = null)
        {
            string p = PerfPartNames.Of(raw);
            if (p != null)
            {
                return chore ? string.Format(PerfText.PartErrand, p) : p;
            }
            string spaced = Spaced(raw);
            if (mod != null)
            {
                return chore ? string.Format(PerfText.PartErrand, spaced) : spaced;
            }
            return string.Format(chore ? PerfText.PartUnnamedErrand : PerfText.PartUnnamed, spaced);
        }

        /// <summary>"GasLiquidExposureMonitor" becomes "Gas Liquid Exposure Monitor".</summary>
        public static string Spaced(string typeName)
        {
            var sb = new StringBuilder(typeName.Length + 8);
            for (int i = 0; i < typeName.Length; i++)
            {
                char c = typeName[i];
                if (i > 0 && char.IsUpper(c) && char.IsLower(typeName[i - 1]))
                {
                    sb.Append(' ');
                }
                sb.Append(c);
            }
            return sb.ToString();
        }

        /// <summary>A group a type belongs to when it runs on a building or on nothing (a Duplicant's, critter's or plant's own
        /// entries stay with them), or -1.</summary>
        public static int RuleGroup(string raw)
        {
            if (raw == "Door")
            {
                return PerfGroups.Doors;
            }
            if (raw.StartsWith("SolidConduit", StringComparison.Ordinal) || raw.StartsWith("SolidTransferArm", StringComparison.Ordinal) || raw.StartsWith("SolidLogicValve", StringComparison.Ordinal) || raw == "SolidFilter")
            {
                return PerfGroups.Rails;
            }
            if (raw.StartsWith("Conduit", StringComparison.Ordinal) || raw == "Pump" || raw.EndsWith("Pump", StringComparison.Ordinal) || raw == "Vent" || raw.StartsWith("Valve", StringComparison.Ordinal)
                || raw == "OperationalValve" || raw == "ElementFilter")
            {
                return PerfGroups.Pipes;
            }
            if (raw.StartsWith("Logic", StringComparison.Ordinal))
            {
                return PerfGroups.Automation;
            }
            if (raw.StartsWith("Battery", StringComparison.Ordinal) || raw.EndsWith("Generator", StringComparison.Ordinal) || raw.StartsWith("Generator", StringComparison.Ordinal)
                || raw.StartsWith("Energy", StringComparison.Ordinal) || raw.StartsWith("Wire", StringComparison.Ordinal) || raw == "PowerTransformer" || raw == "CircuitSwitch"
                || raw.StartsWith("SolarPanel", StringComparison.Ordinal))
            {
                return PerfGroups.Power;
            }
            if (raw == "RoomProber" || raw == "Room" || raw == "RoomTracker" || raw == "DecorProvider")
            {
                return PerfGroups.Rooms;
            }
            if (raw.StartsWith("Clustercraft", StringComparison.Ordinal) || raw.StartsWith("Rocket", StringComparison.Ordinal) || raw.StartsWith("LaunchPad", StringComparison.Ordinal)
                || raw.StartsWith("Cluster", StringComparison.Ordinal) || raw.StartsWith("Spacecraft", StringComparison.Ordinal) || raw.StartsWith("CraftModule", StringComparison.Ordinal)
                || raw.StartsWith("PassengerRocket", StringComparison.Ordinal) || raw.StartsWith("RailGun", StringComparison.Ordinal))
            {
                return PerfGroups.Rockets;
            }
            if (raw.StartsWith("Storage", StringComparison.Ordinal) || raw.StartsWith("Refrigerator", StringComparison.Ordinal) || raw.StartsWith("Fetch", StringComparison.Ordinal)
                || raw == "TreeFilterable" || raw == "Filterable")
            {
                return PerfGroups.Storage;
            }
            return -1;
        }
    }
}
