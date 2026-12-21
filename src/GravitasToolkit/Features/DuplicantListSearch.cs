using System;
using System.Collections.Generic;
using System.Globalization;
using HarmonyLib;
using GravitasToolkit.Core;
using UnityEngine;

namespace GravitasToolkit.Features
{
    /// <summary>
    /// A search field above the lists of Duplicants (and robots) in three side screens: door permissions
    /// (AccessControlSideScreen, also the rocket hatch's Boarding Permissions), building assignment
    /// (AssignableSideScreen) and rocket crew (AssignmentGroupControllerSideScreen). Typing part of a name hides the rows
    /// that do not match it, case and accents ignored; section headers stay. The field is a copy of the storage filter
    /// screen's own search row (TreeFilterableSideScreen "SearchRow"), so it looks like the game's, and its
    /// KInputTextField opens Steam's keyboard by itself. While it has focus the details screen is "editing", which
    /// makes it take every key (KScreen.OnKeyDown), as it does while a name is typed in its title. The text clears when the screen
    /// opens or gets a new target, not when the game sets the same target again to refresh it. The rows are filtered after each of the game's own refreshes and when the text changes, never
    /// per frame.
    /// </summary>
    [FeatureInfo(FeatureCategory.Interface, "sprite:ui_duplicant_minion_selection|sprite:icon_category_misc", Stage = FeatureStage.Beta)]
    internal sealed class DuplicantListSearch : Feature
    {
        private static DuplicantListSearch instance;

        /// <summary>Every field made, to hide them when the option is turned off.</summary>
        private static readonly List<DupeSearchField> fields = new List<DupeSearchField>();

        private static GameObject searchRowPrefab;

        /// <summary>Reused by <see cref="ApplyAccess"/>: the door permission screen's rows and section headers.</summary>
        private static readonly HashSet<GameObject> accessRows = new HashSet<GameObject>();
        private static readonly GameObject[] sections = new GameObject[3];

        public DuplicantListSearch()
        {
            instance = this;
        }

        public override string Id => "DuplicantListSearch";

        public override bool IsWanted(Options options) => options.DuplicantListSearch;

        internal static bool On => instance != null && instance.Active;

        protected override void InstallPatches()
        {
            Type access = typeof(AccessControlSideScreen);
            Prefix(AccessTools.Method(access, nameof(AccessControlSideScreen.SetTarget)),
                nameof(AccessSetTarget_Prefix), "AccessControlSideScreen.SetTarget");
            Postfix(AccessTools.Method(access, nameof(AccessControlSideScreen.Refresh)),
                nameof(AccessRefresh_Postfix), "AccessControlSideScreen.Refresh");

            Type assignable = typeof(AssignableSideScreen);
            Prefix(AccessTools.Method(assignable, nameof(AssignableSideScreen.SetTarget)),
                nameof(AssignableSetTarget_Prefix), "AssignableSideScreen.SetTarget");
            Postfix(AccessTools.Method(assignable, nameof(AssignableSideScreen.Refresh)),
                nameof(AssignableRefresh_Postfix), "AssignableSideScreen.Refresh");

            Type crew = typeof(AssignmentGroupControllerSideScreen);
            Prefix(AccessTools.Method(crew, nameof(AssignmentGroupControllerSideScreen.SetTarget)),
                nameof(CrewSetTarget_Prefix), "AssignmentGroupControllerSideScreen.SetTarget");
            Postfix(AccessTools.Method(crew, nameof(AssignmentGroupControllerSideScreen.RefreshRows)),
                nameof(CrewRefreshRows_Postfix), "AssignmentGroupControllerSideScreen.RefreshRows");

            ForgetOnSceneLoad(() =>
            {
                fields.Clear();
                accessRows.Clear();
                Array.Clear(sections, 0, sections.Length);
                searchRowPrefab = null;
            });
        }

        protected override void OnActiveChanged()
        {
            bool on = Active;
            for (int i = fields.Count - 1; i >= 0; i--)
            {
                DupeSearchField field = fields[i];
                if (field == null)
                {
                    fields.RemoveAt(i);
                    continue;
                }
                if (!on)
                {
                    field.Clear();
                }
                field.gameObject.SetActive(on);
            }
        }

        /// <summary>True when <paramref name="name"/> contains <paramref name="filter"/>, case and accents ignored.</summary>
        internal static bool Matches(string name, string filter)
        {
            if (string.IsNullOrEmpty(filter))
            {
                return true;
            }
            return !string.IsNullOrEmpty(name) && CultureInfo.InvariantCulture.CompareInfo.IndexOf(name, filter,
                CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) >= 0;
        }

        // ---- Door permissions ----

        private static void AccessSetTarget_Prefix(AccessControlSideScreen __instance, GameObject target)
        {
            try
            {
                if (!On)
                {
                    return;
                }
                // Contents: DupeAccessHeader, DefaultControls, ScrollingPart, ...; the field goes under the title.
                Transform contents = __instance.transform.Find("Contents");
                DupeSearchField field = Ensure(__instance, contents, 1, () => ApplyAccess(__instance));
                field?.OpenedFor(target);
            }
            catch (Exception e)
            {
                Log.WarnOnce("DuplicantListSearch.AccessSetTarget", e);
            }
        }

        private static void AccessRefresh_Postfix(AccessControlSideScreen __instance)
        {
            try
            {
                ApplyAccess(__instance);
            }
            catch (Exception e)
            {
                Log.WarnOnce("DuplicantListSearch.AccessRefresh", e);
            }
        }

        private static void ApplyAccess(AccessControlSideScreen screen)
        {
            DupeSearchField field = Find(screen);
            if (field == null || screen.target == null)
            {
                return;
            }
            string filter = field.Filter;
            accessRows.Clear();
            foreach (KeyValuePair<MinionAssignablesProxy, GameObject> row in screen.minionIdentityRows)
            {
                row.Value.SetActive(Matches(row.Key != null ? row.Key.GetProperName() : null, filter));
                accessRows.Add(row.Value);
            }
            foreach (KeyValuePair<Tag, GameObject> row in screen.robotRows)
            {
                row.Value.SetActive(Matches(STRINGS.UI.StripLinkFormatting(row.Key.ProperName()), filter));
                accessRows.Add(row.Value);
            }
            sections[0] = screen.standardMinionSectionHeader;
            sections[1] = screen.bionicMinionSectionHeader;
            sections[2] = screen.robotSectionHeader;
            field.ShowSections(sections, accessRows);
        }

        // ---- Building assignment ----

        private static void AssignableSetTarget_Prefix(AssignableSideScreen __instance, GameObject target)
        {
            try
            {
                if (!On)
                {
                    return;
                }
                // ValidContent: AssignedToText, SortHeader, Contents; the field goes above the sort header.
                Transform valid = __instance.transform.Find("ValidContent");
                DupeSearchField field = Ensure(__instance, valid, 1, () => ApplyAssignable(__instance));
                field?.OpenedFor(target);
            }
            catch (Exception e)
            {
                Log.WarnOnce("DuplicantListSearch.AssignableSetTarget", e);
            }
        }

        private static void AssignableRefresh_Postfix(AssignableSideScreen __instance)
        {
            try
            {
                ApplyAssignable(__instance);
            }
            catch (Exception e)
            {
                Log.WarnOnce("DuplicantListSearch.AssignableRefresh", e);
            }
        }

        private static void ApplyAssignable(AssignableSideScreen screen)
        {
            DupeSearchField field = Find(screen);
            if (field == null)
            {
                return;
            }
            string filter = field.Filter;
            bool anyDuplicant = false;
            foreach (KeyValuePair<IAssignableIdentity, AssignableSideScreenRow> row in screen.identityRowMap)
            {
                // Public and the room's own row are not Duplicants: they always show.
                if (row.Key is MinionAssignablesProxy proxy)
                {
                    anyDuplicant = true;
                    row.Value.gameObject.SetActive(Matches(proxy.GetProperName(), filter));
                }
            }
            // A building that needs its room's main building lists no Duplicant: no field then.
            field.gameObject.SetActive(anyDuplicant || !string.IsNullOrEmpty(filter));
        }

        // ---- Rocket crew ----

        private static void CrewSetTarget_Prefix(AssignmentGroupControllerSideScreen __instance, GameObject target)
        {
            try
            {
                if (!On)
                {
                    return;
                }
                // Header, Body, Footer; the field goes above the list.
                DupeSearchField field = Ensure(__instance, __instance.transform, 1, () =>
                {
                    if (__instance.target != null)
                    {
                        __instance.RefreshRows();
                    }
                });
                field?.OpenedFor(target);
            }
            catch (Exception e)
            {
                Log.WarnOnce("DuplicantListSearch.CrewSetTarget", e);
            }
        }

        private static void CrewRefreshRows_Postfix(AssignmentGroupControllerSideScreen __instance)
        {
            try
            {
                DupeSearchField field = Find(__instance);
                string filter = field != null ? field.Filter : null;
                if (string.IsNullOrEmpty(filter))
                {
                    return;
                }
                // RefreshRows leaves exactly the rows it used active.
                List<GameObject> rows = __instance.identityRowMap;
                for (int i = 0; i < rows.Count; i++)
                {
                    GameObject row = rows[i];
                    if (row == null || !row.activeSelf)
                    {
                        continue;
                    }
                    CrewPortrait portrait = row.GetComponent<HierarchyReferences>().GetReference<CrewPortrait>("Portrait");
                    IAssignableIdentity identity = portrait != null ? portrait.identityObject : null;
                    row.SetActive(Matches(identity != null ? identity.GetProperName() : null, filter));
                }
                __instance.minionRowContainer.GetComponent<QuickLayout>().ForceUpdate();
            }
            catch (Exception e)
            {
                Log.WarnOnce("DuplicantListSearch.CrewRefreshRows", e);
            }
        }

        // ---- The field ----

        private static DupeSearchField Find(KScreen screen)
        {
            for (int i = 0; i < fields.Count; i++)
            {
                DupeSearchField field = fields[i];
                if (field != null && field.Screen == screen)
                {
                    return field;
                }
            }
            return null;
        }

        /// <summary>The screen's field, made under <paramref name="parent"/> at <paramref name="index"/> the first time.</summary>
        private static DupeSearchField Ensure(KScreen screen, Transform parent, int index, System.Action apply)
        {
            DupeSearchField field = Find(screen);
            if (field != null)
            {
                field.gameObject.SetActive(true);
                return field;
            }
            GameObject prefab = SearchRowPrefab();
            if (prefab == null || parent == null)
            {
                Log.Warn("DuplicantListSearch: the storage filter's search row or the screen's layout was not found; no search field");
                return null;
            }
            GameObject row = Util.KInstantiateUI(prefab, parent.gameObject, force_active: true);
            row.name = "GravitasToolkitDupeSearch";
            row.transform.SetSiblingIndex(Mathf.Min(index, parent.childCount - 1));
            field = row.AddComponent<DupeSearchField>();
            field.Init(screen, apply);
            fields.Add(field);
            return field;
        }

        private static GameObject SearchRowPrefab()
        {
            if (searchRowPrefab != null)
            {
                return searchRowPrefab;
            }
            DetailsScreen details = DetailsScreen.Instance;
            if (details == null || details.sideScreens == null)
            {
                return null;
            }
            foreach (DetailsScreen.SideScreenRef entry in details.sideScreens)
            {
                if (entry != null && entry.screenPrefab is TreeFilterableSideScreen tree && tree.inputField != null)
                {
                    searchRowPrefab = tree.inputField.transform.parent.gameObject;
                    break;
                }
            }
            return searchRowPrefab;
        }
    }
}
