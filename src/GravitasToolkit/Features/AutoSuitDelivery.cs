using System;
using System.Collections.Generic;
using HarmonyLib;
using KSerialization;
using GravitasToolkit.Core;

namespace GravitasToolkit.Features
{
    /// <summary>
    /// Keeps suit docks stocked without clicks.
    ///
    /// In the base game a dock only fetches a suit while it is "waiting for a suit" (the Deliver Suit
    /// button, SuitLocker.ConfigRequestSuit). The wait ends as soon as a suit arrives, and when a
    /// Duplicant later takes that suit the dock stays empty, waiting for a suit to be returned.
    /// Suits are returned to whichever checkpoint the Duplicant passes, and a worn-out suit is not
    /// returned at all, so over time some docks stay empty for good.
    ///
    /// With the feature on, a dock that has been empty for the configured time asks for a suit again.
    /// The request is a fetch chore owned by <see cref="AutoSuitDock"/>, built like the game's own
    /// (SuitLocker.CreateFetchChore), while the dock itself stays in its ordinary empty state. That
    /// matters: the empty state is what offers the "return your suit" errands (ReturnSuitUrgent and
    /// ReturnSuitIdle) and what lets a Duplicant passing the checkpoint dock their suit
    /// (SuitLocker.CanDropOffSuit). The game's waiting state would switch both off. Whichever suit
    /// reaches the dock first wins: the dock's storage change cancels the other request, and a
    /// Duplicant carrying the fetched suit drops it, unassigned, for later use.
    ///
    /// The player's last choice on the dock decides whether it asks: Deliver Suit opts in; Leave
    /// Empty, Cancel Request and Undock Suit opt out. A dock whose choice was never seen (built before the
    /// feature was on, or saved by an earlier version) is left empty unless it is new or waiting for a suit
    /// (see <see cref="AutoSuitDock.choiceKnown"/>): a dock set to Leave Empty is never filled. While an automatic request is open the side
    /// screen shows it as the game's "Awaiting Delivery" status and offers Cancel Request. Docks beside a
    /// checkpoint set to Clearance: Vacancy, and docks switched off, are never filled automatically.
    /// Each checkpoint also gets a button (<see cref="AutoSuitCheckpoint"/>, saved per checkpoint,
    /// carried by Copy Settings) that turns automatic delivery off for all docks beside it; docks with
    /// no checkpoint follow the option and their own choice only.
    /// Nothing about a request is saved in the game's own state, so turning the option off or removing
    /// the mod leaves ordinary empty docks behind.
    /// </summary>
    [FeatureInfo(FeatureCategory.Storage, "sprite:overlay_suit|building:SuitLocker", IdeaBy = "llunak", IdeaMod = "Auto Suit Delivery", Stage = FeatureStage.Beta)]
    internal sealed class AutoSuitDelivery : Feature
    {
        internal static LocString RequestedTooltipExtra = "Requested automatically because this dock has been empty for a while. A Duplicant returning a suit can still dock it here.";

        // Checkpoint button. Like the game's own toggles, the button names what pressing it does.
        internal const string CheckpointButtonIcon = "action_move_to_storage";
        internal static LocString CheckpointStartText = "Auto-Deliver Suits";
        internal static LocString CheckpointStartTooltip = "Empty docks at this checkpoint ask for a suit by themselves after staying empty for a while";
        internal static LocString CheckpointStopText = "Stop Auto-Delivery";
        internal static LocString CheckpointStopTooltip = "Empty docks at this checkpoint stop asking for suits by themselves\n\nDocks still take suits that Duplicants return, and suits ordered with Deliver Suit";

        private static readonly Tag CheckpointCopyGroup = new Tag("GravitasToolkit_SuitCheckpoint");

        private static AutoSuitDelivery instance;

        /// <summary>Set while SuitLocker.UnequipFrom runs: its own call to ConfigRequestSuit (worn-out suit) is not a player choice.</summary>
        private static bool inUnequip;

        // The side screen's Update runs every frame while it is open; remember the last lookup.
        private static SuitLocker sideScreenLocker;
        private static AutoSuitDock sideScreenDock;

        public AutoSuitDelivery()
        {
            instance = this;
        }

        public override string Id => "AutoSuitDelivery";

        public override string[] ConflictingMods => new[] { "llunak.AutoSuitDelivery" };

        public override bool IsWanted(Options options) => options.AutoSuitDelivery;

        internal static bool IsActive => instance != null && instance.Active;

        /// <summary>Seconds of game time a dock stays empty before it asks for a suit.</summary>
        internal static float DelaySeconds => Options.Instance.AutoSuitDeliveryDelay * 600f;

        protected override void InstallPatches()
        {
            Postfix(AccessTools.Method(typeof(BuildingConfigManager), nameof(BuildingConfigManager.RegisterBuilding)),
                nameof(RegisterBuilding_Postfix), "BuildingConfigManager.RegisterBuilding");
            Prefix(AccessTools.Method(typeof(SuitLocker), nameof(SuitLocker.ConfigRequestSuit)),
                nameof(ConfigRequestSuit_Prefix), "SuitLocker.ConfigRequestSuit");
            Postfix(AccessTools.Method(typeof(SuitLocker), nameof(SuitLocker.ConfigNoSuit)),
                nameof(OptOut_Postfix), "SuitLocker.ConfigNoSuit");
            Postfix(AccessTools.Method(typeof(SuitLocker), nameof(SuitLocker.DropSuit)),
                nameof(OptOut_Postfix), "SuitLocker.DropSuit");
            var unequip = AccessTools.Method(typeof(SuitLocker), nameof(SuitLocker.UnequipFrom));
            Prefix(unequip, nameof(UnequipFrom_Prefix), "SuitLocker.UnequipFrom");
            Finalizer(unequip, nameof(UnequipFrom_Finalizer), "SuitLocker.UnequipFrom");
            Postfix(AccessTools.Method(typeof(SuitLockerSideScreen), nameof(SuitLockerSideScreen.Update)),
                nameof(SideScreenUpdate_Postfix), "SuitLockerSideScreen.Update");
            Prefix(AccessTools.Method(typeof(CopyBuildingSettings), nameof(CopyBuildingSettings.OnRefreshUserMenu)),
                nameof(CopyButton_Prefix), "CopyBuildingSettings.OnRefreshUserMenu");
        }

        /// <summary>A checkpoint selected while the option changes shows its buttons as they were until the menu is rebuilt.</summary>
        protected override void OnActiveChanged()
        {
            if (Active)
            {
                PrefabComponents.Attach(partPrefabs, AddParts);
            }
            UnityEngine.GameObject selected = SelectTool.Instance != null && SelectTool.Instance.selected != null
                ? SelectTool.Instance.selected.gameObject
                : null;
            if (selected != null && Game.Instance != null && selected.GetComponent<AutoSuitCheckpoint>() != null)
            {
                Game.Instance.userMenu.Refresh(selected);
            }
        }

        /// <summary>The Copy Settings button this feature added to checkpoints only carries its toggle: hide it while the feature is off.</summary>
        private static bool CopyButton_Prefix(CopyBuildingSettings __instance)
        {
            try
            {
                if (!IsActive)
                {
                    AutoSuitCheckpoint checkpoint = __instance.GetComponent<AutoSuitCheckpoint>();
                    return checkpoint == null || !checkpoint.addedCopySettings;
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("AutoSuitDelivery.CopyButton", e);
            }
            return true;
        }

        /// <summary>Dock and checkpoint prefabs, recorded as they are registered.</summary>
        private static readonly System.Collections.Generic.List<Tag> partPrefabs = new System.Collections.Generic.List<Tag>();

        // The components are on the prefabs only while the option is on, so a colony that never used it is as in the
        // base game; turned on later, OnActiveChanged adds them to the prefabs and the docks already built.
        private static void RegisterBuilding_Postfix(BuildingConfigManager __instance, IBuildingConfig config)
        {
            try
            {
                if (config == null || !__instance.configTable.TryGetValue(config, out BuildingDef def)
                    || def == null || def.BuildingComplete == null)
                {
                    return;
                }
                UnityEngine.GameObject go = def.BuildingComplete;
                if (go.GetComponent<SuitLocker>() == null && go.GetComponent<SuitMarker>() == null)
                {
                    return;
                }
                partPrefabs.Add(go.PrefabID());
                if (IsActive)
                {
                    AddParts(go);
                }
                else
                {
                    // Off: only docks and checkpoints loaded with saved choices get them back, unused.
                    if (go.GetComponent<SuitLocker>() != null)
                    {
                        PrefabComponents.KeepIfSaved<AutoSuitDock>(go);
                    }
                    if (go.GetComponent<SuitMarker>() != null)
                    {
                        PrefabComponents.KeepIfSaved<AutoSuitCheckpoint>(go);
                    }
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("AutoSuitDelivery.RegisterBuilding", e);
            }
        }

        private static void AddParts(UnityEngine.GameObject go)
        {
            if (go.GetComponent<SuitLocker>() != null)
            {
                go.AddOrGet<AutoSuitDock>();
            }
            if (go.GetComponent<SuitMarker>() != null)
            {
                AutoSuitCheckpoint checkpoint = go.AddOrGet<AutoSuitCheckpoint>();
                // Checkpoints have no Copy Settings in the base game. When we add it, all checkpoint
                // types share one copy group, and its button is hidden while the feature is off.
                if (go.GetComponent<CopyBuildingSettings>() == null)
                {
                    go.AddComponent<CopyBuildingSettings>().copyGroupTag = CheckpointCopyGroup;
                    checkpoint.addedCopySettings = true;
                }
            }
        }

        // The player's choices are recorded even while the feature is off, so turning it on later
        // respects them.

        /// <summary>
        /// The side screen's request button calls ConfigRequestSuit whenever the game's own wait flag is
        /// off, which it is during an automatic request; the button then reads Cancel Request (see the
        /// side screen postfix), so the press means cancel and opt out, and the original is skipped.
        /// Otherwise it is a Deliver Suit press: the game's request replaces the automatic one.
        /// </summary>
        private static bool ConfigRequestSuit_Prefix(SuitLocker __instance)
        {
            try
            {
                AutoSuitDock dock = __instance.GetComponent<AutoSuitDock>();
                if (dock == null)
                {
                    return true;
                }
                if (inUnequip)
                {
                    // A worn-out suit was handed in: the game asks for a replacement itself.
                    dock.StopAutoRequest();
                    return true;
                }
                if (IsActive && dock.HasAutoRequest)
                {
                    dock.OptOut();
                    return false;
                }
                dock.StopAutoRequest();
                dock.SetChoice(true);
            }
            catch (Exception e)
            {
                Log.WarnOnce("AutoSuitDelivery.ConfigRequestSuit", e);
            }
            return true;
        }

        private static void OptOut_Postfix(SuitLocker __instance)
        {
            try
            {
                AutoSuitDock dock = __instance.GetComponent<AutoSuitDock>();
                if (dock != null)
                {
                    dock.OptOut();
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("AutoSuitDelivery.OptOut", e);
            }
        }

        private static void UnequipFrom_Prefix()
        {
            inUnequip = true;
        }

        private static void UnequipFrom_Finalizer()
        {
            inUnequip = false;
        }

        /// <summary>While an automatic request is open the request button offers to cancel it, as it does for the game's own request.</summary>
        private static void SideScreenUpdate_Postfix(SuitLockerSideScreen __instance)
        {
            if (!IsActive)
            {
                return;
            }
            try
            {
                SuitLocker locker = __instance.suitLocker;
                if (locker == null)
                {
                    return;
                }
                if (locker != sideScreenLocker)
                {
                    sideScreenLocker = locker;
                    sideScreenDock = locker.GetComponent<AutoSuitDock>();
                }
                if (sideScreenDock == null || !sideScreenDock.HasAutoRequest)
                {
                    return;
                }
                KButton button = __instance.regularConfigRequestSuitButton;
                button.GetComponentInChildren<LocText>().text = STRINGS.UI.UISIDESCREENS.SUIT_SIDE_SCREEN.CONFIG_CANCEL_REQUEST;
                button.GetComponentInChildren<ToolTip>().SetSimpleTooltip(STRINGS.UI.UISIDESCREENS.SUIT_SIDE_SCREEN.CONFIG_CANCEL_REQUEST_TOOLTIP);
            }
            catch (Exception e)
            {
                Log.WarnOnce("AutoSuitDelivery.SideScreen", e);
            }
        }
    }

    /// <summary>
    /// Per-dock state, saved with the colony. Top-level class: the save file names components by type
    /// name, so this name and the field names must not change. A save loads without the mod: the game
    /// skips the unknown component, and since the automatic request is a chore that is never saved,
    /// the dock is left in the game's ordinary empty state.
    /// </summary>
    [SerializationConfig(MemberSerialization.OptIn)]
    public sealed class AutoSuitDock : KMonoBehaviour, ISim4000ms
    {
        /// <summary>The player wants this dock kept stocked. Only meaningful once <see cref="choiceKnown"/> is set.</summary>
        [Serialize]
        public bool wantsSuit = true;

        /// <summary>
        /// <see cref="wantsSuit"/> comes from a choice seen on this dock. When it does not (a dock that existed before
        /// this component, or one saved by an earlier version), the choice is read from the dock's own state once:
        /// the game keeps the same state for "Leave Empty" and for "the suit came and was taken", so such a dock is
        /// treated as Leave Empty unless it is new or waiting for a suit it was asked to fetch.
        /// </summary>
        [Serialize]
        public bool choiceKnown;

        /// <summary>An automatic request is open. Saved so that it is placed again at once after loading.</summary>
        [Serialize]
        public bool autoRequested;

        /// <summary>Game time at which the dock was first seen empty and not requesting; negative when it is not.</summary>
        [Serialize]
        public float emptySince = -1f;

        // Filled in by the game when the component spawns.
#pragma warning disable CS0649
        [MyCmpGet]
        private SuitLocker locker;

        [MyCmpGet]
        private Operational operational;

        [MyCmpGet]
        private KSelectable selectable;
#pragma warning restore CS0649

        private FetchChore fetchChore;

        /// <summary>The main status the request status replaced ("Current Status: Empty"), put back when the request ends.</summary>
        private StatusItem replacedStatus;
        private object replacedStatusData;
        private bool showingStatus;

        private static StatusItem requestedStatus;

        private static readonly Action<object, object> OnCopySettingsDelegate = (component, data) => ((AutoSuitDock)component).OnCopySettings(data);
        private static readonly Action<object, object> OnStorageChangeDelegate = (component, data) => ((AutoSuitDock)component).OnStorageChange();

        internal bool HasAutoRequest => fetchChore != null;

        /// <summary>The game's "Awaiting Delivery" status, with a line saying the request is automatic.</summary>
        private static StatusItem RequestedStatus
        {
            get
            {
                if (requestedStatus == null)
                {
                    requestedStatus = new StatusItem("GravitasToolkit_AutoSuitRequested",
                        STRINGS.BUILDING.STATUSITEMS.SUIT_LOCKER.SUIT_REQUESTED.NAME,
                        STRINGS.BUILDING.STATUSITEMS.SUIT_LOCKER.SUIT_REQUESTED.TOOLTIP + "\n\n" + AutoSuitDelivery.RequestedTooltipExtra,
                        "", StatusItem.IconType.Info, NotificationType.Neutral, false, default(HashedString));
                }
                return requestedStatus;
            }
        }

        protected override void OnSpawn()
        {
            base.OnSpawn();
            Subscribe((int)GameHashes.CopySettings, OnCopySettingsDelegate, this);
            Subscribe((int)GameHashes.OnStorageChange, OnStorageChangeDelegate, this);
            try
            {
                EnsureChoiceKnown();
            }
            catch (Exception e)
            {
                Log.WarnOnce("AutoSuitDelivery.Spawn", e);
            }
        }

        /// <summary>Records the player's choice: true for Deliver Suit, false for Leave Empty and the like.</summary>
        internal void SetChoice(bool wants)
        {
            wantsSuit = wants;
            choiceKnown = true;
        }

        /// <summary>
        /// Reads the choice from the dock's state when none was seen (<see cref="choiceKnown"/>). The dock's
        /// SuitLocker spawns before this component, so its state machine has started.
        /// </summary>
        internal void EnsureChoiceKnown()
        {
            if (choiceKnown || locker == null || locker.smi == null)
            {
                return;
            }
            SetChoice(wantsSuit && ChoiceFromState(locker));
        }

        /// <summary>A dock never set up, or one waiting for a suit, wants one; any other may have been set to Leave Empty.</summary>
        private static bool ChoiceFromState(SuitLocker dock)
        {
            SuitLocker.StatesInstance smi = dock.smi;
            return !smi.sm.isConfigured.Get(smi) || smi.sm.isWaitingForSuit.Get(smi);
        }

        protected override void OnCleanUp()
        {
            // Only the chore goes; the saved flag stays so a reload places the request again.
            try
            {
                CancelChore();
            }
            catch (Exception e)
            {
                Log.WarnOnce("AutoSuitDelivery.CleanUp", e);
            }
            base.OnCleanUp();
        }

        /// <summary>The player chose to keep this dock empty.</summary>
        internal void OptOut()
        {
            SetChoice(false);
            StopAutoRequest();
        }

        /// <summary>Ends an open automatic request, if any, and restarts the empty-dock wait.</summary>
        internal void StopAutoRequest()
        {
            CancelChore();
            autoRequested = false;
            emptySince = -1f;
        }

        private void CancelChore()
        {
            if (fetchChore != null)
            {
                FetchChore chore = fetchChore;
                fetchChore = null;
                // A Duplicant already carrying the suit drops it (FetchAreaChore stops when its only delivery is cancelled).
                chore.Cancel("AutoSuitDock.CancelChore");
            }
            HideStatus();
        }

        // Fires for every change to the dock's storage (oxygen too), so it does nothing unless a request is open.
        // Cancelling here, inside the Store call, is what the game does with its own request
        // (waitingforsuit leaves on the same event and cancels its fetch chore).
        private void OnStorageChange()
        {
            if (fetchChore == null)
            {
                return;
            }
            try
            {
                if (locker != null && locker.GetStoredOutfit() != null)
                {
                    StopAutoRequest();
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("AutoSuitDelivery.StorageChange", e);
            }
        }

        private void OnCopySettings(object data)
        {
            try
            {
                UnityEngine.GameObject source = data as UnityEngine.GameObject;
                SuitLocker sourceLocker = source != null ? source.GetComponent<SuitLocker>() : null;
                if (sourceLocker == null || sourceLocker.smi == null)
                {
                    return;
                }
                AutoSuitDock sourceDock = source.GetComponent<AutoSuitDock>();
                if (sourceDock != null)
                {
                    sourceDock.EnsureChoiceKnown();
                }
                SetChoice(sourceDock != null && sourceDock.choiceKnown ? sourceDock.wantsSuit : ChoiceFromState(sourceLocker));
                bool sourceWaiting = sourceLocker.smi.sm.isWaitingForSuit.Get(sourceLocker.smi);
                // The game's own copy may just have placed a request on this dock; never run two.
                if (!wantsSuit || sourceWaiting)
                {
                    StopAutoRequest();
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("AutoSuitDelivery.CopySettings", e);
            }
        }

        public void Sim4000ms(float dt)
        {
            if (locker == null)
            {
                return;
            }
            try
            {
                if (!AutoSuitDelivery.IsActive)
                {
                    if (fetchChore != null || autoRequested)
                    {
                        StopAutoRequest();
                    }
                    return;
                }
                Check();
            }
            catch (Exception e)
            {
                Log.WarnOnce("AutoSuitDelivery.Check", e);
            }
        }

        private void Check()
        {
            SuitLocker.StatesInstance smi = locker.smi;
            if (smi == null)
            {
                return;
            }
            EnsureChoiceKnown();
            bool waiting = smi.sm.isWaitingForSuit.Get(smi);
            bool hasOutfit = locker.GetStoredOutfit() != null;
            if (waiting && autoRequested && fetchChore == null && !hasOutfit)
            {
                // A save from an earlier version of this feature, which put the dock in the game's
                // waiting state. Return it to the empty state (the game cancels its own fetch chore on
                // the way out) and carry on with a request of our own.
                smi.sm.isWaitingForSuit.Set(false, smi);
                waiting = false;
            }
            if (waiting || hasOutfit || !choiceKnown || !wantsSuit || IsSwitchedOff() || CheckpointHoldsBack())
            {
                if (fetchChore != null || autoRequested)
                {
                    StopAutoRequest();
                }
                emptySince = -1f;
                return;
            }
            if (fetchChore != null)
            {
                return;
            }
            if (!smi.sm.isConfigured.Get(smi))
            {
                // Never set up: a newly built dock. Set the flag directly; ConfigNoSuit would count as Leave Empty.
                smi.sm.isConfigured.Set(true, smi);
                StartAutoRequest();
                return;
            }
            if (autoRequested)
            {
                // The request was open when the colony was saved.
                StartAutoRequest();
                return;
            }
            float now = GameClock.Instance.GetTime();
            if (emptySince < 0f || emptySince > now)
            {
                emptySince = now;
                return;
            }
            if (now - emptySince >= AutoSuitDelivery.DelaySeconds)
            {
                StartAutoRequest();
            }
        }

        /// <summary>The same fetch as SuitLocker.CreateFetchChore, but owned here so the dock stays in its empty state.</summary>
        private void StartAutoRequest()
        {
            Tag[] outfitTags = locker.OutfitTags;
            if (outfitTags == null || outfitTags.Length == 0)
            {
                return;
            }
            Storage storage = locker.GetComponent<Storage>();
            if (storage == null)
            {
                return;
            }
            fetchChore = new FetchChore(Db.Get().ChoreTypes.EquipmentFetch, storage, locker.OutfitMass,
                new HashSet<Tag>(outfitTags), FetchChore.MatchCriteria.MatchID, Tag.Invalid,
                new Tag[] { GameTags.Assigned }, null, true, OnChoreComplete, null, null, Operational.State.None);
            fetchChore.allowMultifetch = false;
            autoRequested = true;
            emptySince = -1f;
            ShowStatus();
        }

        private void OnChoreComplete(Chore chore)
        {
            if (chore == fetchChore)
            {
                StopAutoRequest();
            }
        }

        private void ShowStatus()
        {
            if (showingStatus || selectable == null)
            {
                return;
            }
            StatusItemCategory main = Db.Get().StatusItemCategories.Main;
            StatusItemGroup.Entry current = selectable.GetStatusItem(main);
            replacedStatus = current.item;
            replacedStatusData = current.data;
            selectable.SetStatusItem(main, RequestedStatus, this);
            showingStatus = true;
        }

        private void HideStatus()
        {
            if (!showingStatus)
            {
                return;
            }
            showingStatus = false;
            StatusItem previous = replacedStatus;
            object previousData = replacedStatusData;
            replacedStatus = null;
            replacedStatusData = null;
            // KSelectable.OnCleanUp nulls its status group; a dock destroyed with a request open cleans up after it.
            if (selectable == null || selectable.GetStatusItemGroup() == null)
            {
                return;
            }
            StatusItemCategory main = Db.Get().StatusItemCategories.Main;
            // If the dock's state machine has since moved on (charging), it has set its own main status.
            if (selectable.GetStatusItem(main).item == requestedStatus)
            {
                selectable.SetStatusItem(main, previous, previousData);
            }
        }

        private bool IsSwitchedOff()
        {
            return operational != null && operational.Flags.TryGetValue(BuildingEnabledButton.EnabledFlag, out bool enabled) && !enabled;
        }

        /// <summary>
        /// Whether a checkpoint at either end of this dock's row keeps it from asking: set to
        /// Clearance: Vacancy, or with automatic delivery turned off. Walks the row of docks the way
        /// SuitLocker.UpdateSuitMarkerStates does; a dock with no checkpoint is not held back.
        /// </summary>
        private bool CheckpointHoldsBack()
        {
            int cell = Grid.PosToCell(this);
            return MarkerHoldsBack(FindMarker(cell, -1)) || MarkerHoldsBack(FindMarker(cell, 1));
        }

        private static bool MarkerHoldsBack(SuitMarker marker)
        {
            if (marker == null)
            {
                return false;
            }
            if (marker.onlyTraverseIfUnequipAvailable)
            {
                return true;
            }
            AutoSuitCheckpoint checkpoint = marker.GetComponent<AutoSuitCheckpoint>();
            return checkpoint != null && !checkpoint.autoDeliver;
        }

        /// <summary>The checkpoint that ends the row of docks next to <paramref name="cell"/> in direction <paramref name="dir"/>, or null.</summary>
        private static SuitMarker FindMarker(int cell, int dir)
        {
            int current = cell;
            // A row is short; the bound only guards against a malformed grid.
            for (int step = 0; step < 64; step++)
            {
                current = Grid.OffsetCell(current, dir, 0);
                if (!Grid.IsValidCell(current))
                {
                    return null;
                }
                UnityEngine.GameObject go = Grid.Objects[current, (int)ObjectLayer.Building];
                if (go == null)
                {
                    return null;
                }
                SuitMarker marker = go.GetComponent<SuitMarker>();
                if (marker != null)
                {
                    return marker;
                }
                if (go.GetComponent<SuitLocker>() == null)
                {
                    return null;
                }
            }
            return null;
        }

        /// <summary>
        /// Ends the automatic requests of the docks in the rows on both sides of a checkpoint, the
        /// same docks whose <see cref="FindMarker"/> walk reaches it.
        /// </summary>
        internal static void StopRequestsBeside(int markerCell)
        {
            StopRequestsInDirection(markerCell, -1);
            StopRequestsInDirection(markerCell, 1);
        }

        private static void StopRequestsInDirection(int markerCell, int dir)
        {
            int current = markerCell;
            UnityEngine.GameObject previous = null;
            for (int step = 0; step < 64; step++)
            {
                current = Grid.OffsetCell(current, dir, 0);
                if (!Grid.IsValidCell(current))
                {
                    return;
                }
                UnityEngine.GameObject go = Grid.Objects[current, (int)ObjectLayer.Building];
                if (go == null || go.GetComponent<SuitLocker>() == null)
                {
                    return;
                }
                if (go == previous)
                {
                    continue;
                }
                previous = go;
                AutoSuitDock dock = go.GetComponent<AutoSuitDock>();
                if (dock != null && (dock.fetchChore != null || dock.autoRequested))
                {
                    dock.StopAutoRequest();
                }
            }
        }
    }

    /// <summary>
    /// Per-checkpoint switch for automatic suit delivery, saved with the colony and shown as a button
    /// on every suit checkpoint (SuitMarker) while the feature is on. Off: the docks in the rows beside
    /// this checkpoint never ask for a suit by themselves. Top-level class: the save file names
    /// components by type name, so this name and the field name must not change. A save loads
    /// without the mod: the game skips the unknown component.
    /// </summary>
    [SerializationConfig(MemberSerialization.OptIn)]
    public sealed class AutoSuitCheckpoint : KMonoBehaviour
    {
        /// <summary>Docks at this checkpoint ask for suits by themselves. On for new checkpoints and for colonies saved without it.</summary>
        [Serialize]
        public bool autoDeliver = true;

        /// <summary>Set on the prefab (copied to each instance, not saved): this mod added the checkpoint's CopyBuildingSettings.</summary>
        public bool addedCopySettings;

        private static readonly Action<object, object> OnRefreshUserMenuDelegate = (component, data) => ((AutoSuitCheckpoint)component).OnRefreshUserMenu();
        private static readonly Action<object, object> OnCopySettingsDelegate = (component, data) => ((AutoSuitCheckpoint)component).OnCopySettings(data);

        protected override void OnSpawn()
        {
            base.OnSpawn();
            Subscribe((int)GameHashes.RefreshUserMenu, OnRefreshUserMenuDelegate, this);
            Subscribe((int)GameHashes.CopySettings, OnCopySettingsDelegate, this);
        }

        /// <summary>Added the way SuitMarker adds its Clearance button, with the same default sort order so the two sit together.</summary>
        private void OnRefreshUserMenu()
        {
            try
            {
                if (!AutoSuitDelivery.IsActive || Game.Instance == null)
                {
                    return;
                }
                KIconButtonMenu.ButtonInfo button = autoDeliver
                    ? new KIconButtonMenu.ButtonInfo(AutoSuitDelivery.CheckpointButtonIcon, AutoSuitDelivery.CheckpointStopText,
                        () => SetAutoDeliver(false), tooltipText: AutoSuitDelivery.CheckpointStopTooltip)
                    : new KIconButtonMenu.ButtonInfo(AutoSuitDelivery.CheckpointButtonIcon, AutoSuitDelivery.CheckpointStartText,
                        () => SetAutoDeliver(true), tooltipText: AutoSuitDelivery.CheckpointStartTooltip);
                // AddButton wraps the click so that the menu is refreshed afterwards.
                Game.Instance.userMenu.AddButton(gameObject, button);
            }
            catch (Exception e)
            {
                Log.WarnOnce("AutoSuitDelivery.CheckpointMenu", e);
            }
        }

        private void OnCopySettings(object data)
        {
            try
            {
                UnityEngine.GameObject source = data as UnityEngine.GameObject;
                AutoSuitCheckpoint sourceCheckpoint = source != null ? source.GetComponent<AutoSuitCheckpoint>() : null;
                if (sourceCheckpoint == null)
                {
                    return;
                }
                SetAutoDeliver(sourceCheckpoint.autoDeliver);
                if (Game.Instance != null)
                {
                    Game.Instance.userMenu.Refresh(gameObject);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("AutoSuitDelivery.CheckpointCopySettings", e);
            }
        }

        private void SetAutoDeliver(bool value)
        {
            try
            {
                autoDeliver = value;
                if (!value)
                {
                    // Cancel at once rather than on each dock's next check.
                    AutoSuitDock.StopRequestsBeside(Grid.PosToCell(this));
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("AutoSuitDelivery.CheckpointToggle", e);
            }
        }
    }
}
