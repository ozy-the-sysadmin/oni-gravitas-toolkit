using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using GravitasToolkit.Core;
using UnityEngine;

namespace GravitasToolkit.Features
{
    /// <summary>
    /// Spaced Out: the game's door permissions screen on a rocket's habitat module, to forbid Duplicants to board or to
    /// leave that rocket: the right arrow is "may board", the left arrow "may leave". The interior door inside the rocket
    /// shows the same screen, on the same rules.
    ///
    /// The hatch already has the game's AccessControl (exterior door, and the interior door inside the rocket), but
    /// PassengerRocketModule.RefreshAccessStatus rewrites both doors' rule for every Duplicant on each refresh, and
    /// the screen only opens for a Door (AccessControl.controlEnabled). So the player's rules are kept apart, in
    /// <see cref="RocketHatchPermissions"/> on the module: a transpiler points the screen's AccessControl calls at
    /// them when the target is a habitat module, and a postfix on RefreshAccessStatus tightens the game's result with
    /// them (exterior door Neither = may not board, interior door Neither = may not leave; a teleporter door is all or
    /// nothing). While the game restricts the doors for a launch or a crew call, its crew orders stand alone, so a
    /// launch never waits on a forbidden crew member. Robots cannot use rocket doors (teleports are on the Duplicant
    /// nav grid only): their section is hidden. The save body holds the game's own door rules (save bracket), so a
    /// save loads clean without the mod.
    /// </summary>
    [FeatureInfo(FeatureCategory.Buildings, "building:HabitatModuleMedium|building:HabitatModuleSmall", Dlc = FeatureDlc.SpacedOut,
        Tags = FeatureTags.SavedWithColony, Stage = FeatureStage.Beta)]
    internal sealed class RocketHatchAccess : Feature
    {
        internal static LocString Title = "Boarding Permissions";
        internal static LocString MayBoard = "May board this rocket. Click to forbid.";
        internal static LocString MayNotBoard = "May not board this rocket. Click to allow.";
        internal static LocString MayLeave = "May leave this rocket. Click to forbid.";
        internal static LocString MayNotLeave = "May not leave this rocket. Click to allow.";
        private static LocString HeaderTooltip = "The arrows set who may board (right) and leave (left) by default. Click the name to collapse.";
        private static LocString RowDefaultTooltip = "Click to switch between the default and this Duplicant's own rule.";

        private static RocketHatchAccess instance;

        /// <summary>True while the save body is written: the doors then carry the game's own rules.</summary>
        private static bool suspended;

        /// <summary>Tooltips of the screen's arrow toggles as the game made them, to put back for ordinary doors.</summary>
        private static readonly Dictionary<ToolTip, string> gameTooltips = new Dictionary<ToolTip, string>();

        public RocketHatchAccess()
        {
            instance = this;
        }

        public override string Id => "RocketHatchAccess";

        public override bool IsWanted(Options options) => options.RocketHatchAccess;

        protected override void InstallPatches()
        {
            Postfix(AccessTools.Method(typeof(BuildingConfigManager), nameof(BuildingConfigManager.RegisterBuilding)),
                nameof(RegisterBuilding_Postfix), "BuildingConfigManager.RegisterBuilding");
            Postfix(AccessTools.Method(typeof(PassengerRocketModule), nameof(PassengerRocketModule.RefreshAccessStatus)),
                nameof(RefreshAccessStatus_Postfix), "PassengerRocketModule.RefreshAccessStatus");
            Postfix(AccessTools.Method(typeof(AccessControl), nameof(AccessControl.OnCopySettings)),
                nameof(OnCopySettings_Postfix), "AccessControl.OnCopySettings");
            Postfix(AccessTools.Method(typeof(AccessControlSideScreen), nameof(AccessControlSideScreen.IsValidForTarget)),
                nameof(IsValidForTarget_Postfix), "AccessControlSideScreen.IsValidForTarget");
            Postfix(AccessTools.Method(typeof(AccessControlSideScreen), nameof(AccessControlSideScreen.RefreshContainerObjects)),
                nameof(RefreshContainerObjects_Postfix), "AccessControlSideScreen.RefreshContainerObjects");
            Postfix(AccessTools.Method(typeof(AccessControlSideScreen), nameof(AccessControlSideScreen.ConfigureRow)),
                nameof(ConfigureRow_Postfix), "AccessControlSideScreen.ConfigureRow");
            int patched = 0;
            foreach (MethodInfo method in ScreenMethodsCallingAccessControl())
            {
                Transpiler(method, nameof(Screen_Transpiler), "AccessControlSideScreen." + method.Name);
                patched++;
            }
            if (patched == 0)
            {
                MarkBroken("AccessControlSideScreen no longer calls AccessControl's permission methods");
            }
            BracketSave(BeforeSave, AfterSave);
            ForgetOnSceneLoad(() =>
            {
                RocketHatchPermissions.Live.Clear();
                gameTooltips.Clear();
            });
        }

        protected override void OnActiveChanged()
        {
            ReapplyAll();
        }

        private static void ReapplyAll()
        {
            for (int i = RocketHatchPermissions.Live.Count - 1; i >= 0; i--)
            {
                RocketHatchPermissions permissions = RocketHatchPermissions.Live[i];
                if (permissions != null)
                {
                    permissions.Reapply();
                }
            }
        }

        private static void BeforeSave()
        {
            if (RocketHatchPermissions.Live.Count == 0)
            {
                return;
            }
            suspended = true;
            ReapplyAll();
        }

        private static void AfterSave()
        {
            if (!suspended)
            {
                return;
            }
            suspended = false;
            ReapplyAll();
        }

        /// <summary>True when <paramref name="control"/> is a rocket hatch (habitat module or its interior door) and the feature is on.</summary>
        internal static bool IsHatch(AccessControl control) => instance.Active && Module(control) != null;

        /// <summary>The habitat module whose rules <paramref name="control"/> follows: its own, or its interior door's rocket.</summary>
        private static PassengerRocketModule Module(AccessControl control)
        {
            if (control == null)
            {
                return null;
            }
            PassengerRocketModule module = control.GetComponent<PassengerRocketModule>();
            ClustercraftInteriorDoor interior = module == null ? control.GetComponent<ClustercraftInteriorDoor>() : null;
            if (interior == null)
            {
                return module;
            }
            WorldContainer world = interior.GetMyWorld();
            Clustercraft craft = world != null ? world.GetComponent<Clustercraft>() : null;
            if (craft == null)
            {
                return null;
            }
            foreach (Ref<RocketModuleCluster> part in craft.ModuleInterface.ClusterModules)
            {
                RocketModuleCluster rocketModule = part.Get();
                PassengerRocketModule candidate = rocketModule != null ? rocketModule.GetComponent<PassengerRocketModule>() : null;
                if (candidate != null && candidate.GetComponent<ClustercraftExteriorDoor>().GetInteriorDoor() == interior)
                {
                    return candidate;
                }
            }
            return null;
        }

        private static RocketHatchPermissions Rules(AccessControl control) => Module(control).GetComponent<RocketHatchPermissions>();

        // ---- Patches ----------------------------------------------------------------------------

        // The component is added to a module only when the player first changes a rule; declared optional on the
        // prefabs so a save that has it gets it back, whether the option is on or off.
        private static void RegisterBuilding_Postfix(BuildingConfigManager __instance, IBuildingConfig config)
        {
            try
            {
                if (config == null || !__instance.configTable.TryGetValue(config, out BuildingDef def)
                    || def == null || def.BuildingComplete == null || def.BuildingComplete.GetComponent<PassengerRocketModule>() == null)
                {
                    return;
                }
                PrefabComponents.KeepIfSaved<RocketHatchPermissions>(def.BuildingComplete);
            }
            catch (Exception e)
            {
                Log.WarnOnce("RocketHatchAccess.RegisterBuilding", e);
            }
        }

        private static void RefreshAccessStatus_Postfix(PassengerRocketModule __instance, MinionIdentity minion, bool restrict)
        {
            try
            {
                if (restrict || suspended || !instance.Active || minion == null)
                {
                    return;
                }
                RocketHatchPermissions rules = __instance.GetComponent<RocketHatchPermissions>();
                MinionAssignablesProxy proxy = minion.assignableProxy.Get();
                if (rules == null || proxy == null)
                {
                    return;
                }
                AccessControl.Permission permission = rules.Get(proxy.GetComponent<KPrefabID>().InstanceID, proxy.GetMinionModel());
                if (!RocketHatchPermissions.MayBoard(permission))
                {
                    __instance.GetComponent<AccessControl>().SetPermission(proxy, AccessControl.Permission.Neither);
                }
                if (!RocketHatchPermissions.MayLeave(permission))
                {
                    __instance.GetComponent<ClustercraftExteriorDoor>().GetInteriorDoor().GetComponent<AccessControl>()
                        .SetPermission(proxy, AccessControl.Permission.Neither);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("RocketHatchAccess.RefreshAccessStatus", e);
            }
        }

        private static void OnCopySettings_Postfix(AccessControl __instance, object data)
        {
            try
            {
                if (!instance.Active || __instance.GetComponent<PassengerRocketModule>() == null || !(data is GameObject source))
                {
                    return;
                }
                RocketHatchPermissions from = source.GetComponent<RocketHatchPermissions>();
                RocketHatchPermissions to = Rules(__instance);
                if (from == null && to == null)
                {
                    return;
                }
                to = to ?? __instance.gameObject.AddComponent<RocketHatchPermissions>();
                to.CopyFrom(from);
                to.Reapply();
            }
            catch (Exception e)
            {
                Log.WarnOnce("RocketHatchAccess.CopySettings", e);
            }
        }

        private static void IsValidForTarget_Postfix(GameObject target, ref bool __result)
        {
            try
            {
                if (!__result && target != null && IsHatch(target.GetComponent<AccessControl>()))
                {
                    __result = true;
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("RocketHatchAccess.IsValidForTarget", e);
            }
        }

        private static void RefreshContainerObjects_Postfix(AccessControlSideScreen __instance)
        {
            try
            {
                bool hatch = IsHatch(__instance.target);
                SetTitle(__instance, hatch);
                if (hatch)
                {
                    __instance.robotSectionHeader.SetActive(false);
                }
                DressHeader(__instance.standardMinionSectionHeader, hatch);
                DressHeader(__instance.bionicMinionSectionHeader, hatch);
            }
            catch (Exception e)
            {
                Log.WarnOnce("RocketHatchAccess.RefreshContainerObjects", e);
            }
        }

        private static void DressHeader(GameObject header, bool hatch)
        {
            HierarchyReferences refs = header.GetComponent<HierarchyReferences>();
            if (hatch)
            {
                refs.GetReference<ToolTip>("HeaderTooltip").SetSimpleTooltip(HeaderTooltip);
            }
            DressArrows(refs, hatch);
        }

        /// <summary>The screen's heading, which the rocket's crew screen above it also calls "Access Permissions".</summary>
        private static void SetTitle(AccessControlSideScreen screen, bool hatch)
        {
            Transform title = screen.transform.Find("Contents/DupeAccessHeader/TitleText");
            LocText text = title != null ? title.GetComponent<LocText>() : null;
            if (text != null)
            {
                text.SetText(hatch ? (string)Title : Strings.Get(text.key).String);
            }
        }

        private static void ConfigureRow_Postfix(AccessControlSideScreen __instance, object entity)
        {
            try
            {
                if (!(entity is MinionAssignablesProxy minion) || !__instance.minionIdentityRows.TryGetValue(minion, out GameObject row))
                {
                    return;
                }
                bool hatch = IsHatch(__instance.target);
                HierarchyReferences refs = row.GetComponent<HierarchyReferences>();
                if (hatch)
                {
                    refs.GetReference<MultiToggle>("UseDefaultButton").GetComponent<ToolTip>().SetSimpleTooltip(RowDefaultTooltip);
                }
                DressArrows(refs, hatch);
            }
            catch (Exception e)
            {
                Log.WarnOnce("RocketHatchAccess.ConfigureRow", e);
            }
        }

        /// <summary>On a hatch the arrows get our tooltips (right: may board, left: may leave); on a door the game's come back.</summary>
        private static void DressArrows(HierarchyReferences refs, bool hatch)
        {
            MultiToggle board = refs.GetReference<MultiToggle>("ToggleRight");
            MultiToggle leave = refs.GetReference<MultiToggle>("ToggleLeft");
            if (hatch)
            {
                SetTip(board, board.CurrentState == 0 ? MayBoard : MayNotBoard);
                SetTip(leave, leave.CurrentState == 0 ? MayLeave : MayNotLeave);
            }
            else
            {
                RestoreTip(board);
                RestoreTip(leave);
            }
        }

        private static void SetTip(MultiToggle toggle, string text)
        {
            ToolTip tip = toggle.GetComponent<ToolTip>() ?? toggle.gameObject.AddComponent<ToolTip>();
            if (!gameTooltips.ContainsKey(tip))
            {
                gameTooltips[tip] = tip.multiStringCount > 0 ? tip.GetMultiString(0) : null;
            }
            tip.SetSimpleTooltip(text);
        }

        private static void RestoreTip(MultiToggle toggle)
        {
            ToolTip tip = toggle.GetComponent<ToolTip>();
            if (tip == null || !gameTooltips.TryGetValue(tip, out string text))
            {
                return;
            }
            if (text != null)
            {
                tip.SetSimpleTooltip(text);
            }
            else
            {
                tip.ClearMultiStringTooltip();
            }
        }

        // ---- The screen's AccessControl calls ---------------------------------------------------

        private static readonly string[] RedirectedNames =
        {
            nameof(AccessControl.GetDefaultPermission), nameof(AccessControl.SetDefaultPermission),
            nameof(AccessControl.IsDefaultPermission), nameof(AccessControl.GetSetPermission),
            nameof(AccessControl.SetPermission), nameof(AccessControl.ClearPermission),
        };

        private static Dictionary<MethodInfo, MethodInfo> redirects;

        /// <summary>The game's public AccessControl permission methods, each with its shim below (same name, the control first).</summary>
        private static Dictionary<MethodInfo, MethodInfo> Redirects()
        {
            if (redirects != null)
            {
                return redirects;
            }
            redirects = new Dictionary<MethodInfo, MethodInfo>();
            foreach (MethodInfo shim in typeof(RocketHatchAccess).GetMethods(BindingFlags.NonPublic | BindingFlags.Static))
            {
                if (Array.IndexOf(RedirectedNames, shim.Name) < 0)
                {
                    continue;
                }
                ParameterInfo[] parameters = shim.GetParameters();
                var types = new Type[parameters.Length - 1];
                for (int i = 1; i < parameters.Length; i++)
                {
                    types[i - 1] = parameters[i].ParameterType;
                }
                MethodInfo original = AccessTools.Method(typeof(AccessControl), shim.Name, types);
                if (original == null || original.IsPrivate)
                {
                    throw new InvalidOperationException("AccessControl." + shim.Name + " changed");
                }
                redirects[original] = shim;
            }
            return redirects;
        }

        /// <summary>The screen's methods, its lambdas' included, that call one of the redirected methods.</summary>
        private static List<MethodInfo> ScreenMethodsCallingAccessControl()
        {
            Dictionary<MethodInfo, MethodInfo> map = Redirects();
            var result = new List<MethodInfo>();
            var types = new List<Type> { typeof(AccessControlSideScreen) };
            for (int t = 0; t < types.Count; t++)
            {
                types.AddRange(types[t].GetNestedTypes(BindingFlags.Public | BindingFlags.NonPublic));
                foreach (MethodInfo method in types[t].GetMethods(BindingFlags.Public | BindingFlags.NonPublic
                    | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly))
                {
                    if (method.IsAbstract || method.ContainsGenericParameters)
                    {
                        continue;
                    }
                    foreach (CodeInstruction instruction in PatchProcessor.GetOriginalInstructions(method))
                    {
                        if (instruction.operand is MethodInfo called && map.ContainsKey(called))
                        {
                            result.Add(method);
                            break;
                        }
                    }
                }
            }
            return result;
        }

        private static IEnumerable<CodeInstruction> Screen_Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            Dictionary<MethodInfo, MethodInfo> map = Redirects();
            foreach (CodeInstruction instruction in instructions)
            {
                if (instruction.operand is MethodInfo called && map.TryGetValue(called, out MethodInfo shim))
                {
                    instruction.opcode = OpCodes.Call;
                    instruction.operand = shim;
                }
                yield return instruction;
            }
        }

        private static int IdOf(MinionAssignablesProxy key) => key.GetComponent<KPrefabID>().InstanceID;

        /// <summary>The rules to change, made on first use; the doors follow at once.</summary>
        private static void Edit(AccessControl control, Action<RocketHatchPermissions> change)
        {
            RocketHatchPermissions rules = Rules(control) ?? Module(control).gameObject.AddComponent<RocketHatchPermissions>();
            change(rules);
            rules.Reapply();
        }

        // Shims: a hatch reads and writes its rules, anything else the game's AccessControl. Robots (Tag keys) never
        // use a hatch: they read as allowed and their changes are dropped.

        internal static AccessControl.Permission GetDefaultPermission(AccessControl control, Tag groupTag)
        {
            if (!IsHatch(control))
            {
                return control.GetDefaultPermission(groupTag);
            }
            RocketHatchPermissions rules = Rules(control);
            return rules != null ? rules.GetDefault(groupTag) : AccessControl.Permission.Both;
        }

        internal static void SetDefaultPermission(AccessControl control, Tag groupTag, AccessControl.Permission permission)
        {
            if (!IsHatch(control))
            {
                control.SetDefaultPermission(groupTag, permission);
                return;
            }
            Edit(control, rules => rules.SetDefault(groupTag, permission));
        }

        internal static bool IsDefaultPermission(AccessControl control, MinionAssignablesProxy key)
        {
            if (!IsHatch(control))
            {
                return control.IsDefaultPermission(key);
            }
            RocketHatchPermissions rules = Rules(control);
            return rules == null || rules.IsDefault(IdOf(key));
        }

        internal static bool IsDefaultPermission(AccessControl control, Tag robotTag) =>
            !IsHatch(control) ? control.IsDefaultPermission(robotTag) : true;

        internal static AccessControl.Permission GetSetPermission(AccessControl control, MinionAssignablesProxy key)
        {
            if (!IsHatch(control))
            {
                return control.GetSetPermission(key);
            }
            RocketHatchPermissions rules = Rules(control);
            return rules != null ? rules.Get(IdOf(key), key.GetMinionModel()) : AccessControl.Permission.Both;
        }

        internal static AccessControl.Permission GetSetPermission(AccessControl control, Tag robotTag) =>
            !IsHatch(control) ? control.GetSetPermission(robotTag) : AccessControl.Permission.Both;

        internal static void SetPermission(AccessControl control, MinionAssignablesProxy key, AccessControl.Permission permission)
        {
            if (!IsHatch(control))
            {
                control.SetPermission(key, permission);
                return;
            }
            Edit(control, rules => rules.Set(IdOf(key), permission));
        }

        internal static void SetPermission(AccessControl control, Tag gameTag, AccessControl.Permission permission)
        {
            if (!IsHatch(control))
            {
                control.SetPermission(gameTag, permission);
            }
        }

        internal static void ClearPermission(AccessControl control, MinionAssignablesProxy key)
        {
            if (!IsHatch(control))
            {
                control.ClearPermission(key);
                return;
            }
            Edit(control, rules => rules.Clear(IdOf(key)));
        }

        internal static void ClearPermission(AccessControl control, Tag tag, Tag defaultKey)
        {
            if (!IsHatch(control))
            {
                control.ClearPermission(tag, defaultKey);
            }
        }
    }
}
