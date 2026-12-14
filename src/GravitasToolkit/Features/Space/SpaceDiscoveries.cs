using System;
using System.Collections.Generic;
using GravitasToolkit.Core;
using HarmonyLib;
using UnityEngine;

namespace GravitasToolkit.Features.Space
{
    /// <summary>
    /// "Space discoveries" (Spaced Out, colonies made with a sun): derelict Gravitas wrecks and drifting cryo pods hidden on
    /// free hexes of the starmap, rolled once per colony (DiscoveryPlacement) and saved as records (SpaceDiscoveriesData).
    /// - When a hex with one is revealed, an "Unknown signal" shows there (SpaceMarker, never saved) with a notice.
    /// - Any rocket that goes there identifies it: its art and name show. So does an operational telescope (either kind)
    ///   whose reach covers it.
    /// - A rocket with a Duplicant aboard stopped there gets a notice that opens its event (DiscoveryEvents): one
    ///   requirement (bring, stay, or have someone aboard), the reward, and "Leave for now". It comes back at each new stop,
    ///   and when the requirement becomes met while the rocket waits there.
    /// - Rewards: a stash left in the hex for the cargo bays, plus a flight log, a space trait, a colony bonus or a
    ///   Vacillator Recharge (SpaceTraits, SpaceBonuses); a cryo pod's sleeper joins the crew (SpaceCryoPod).
    /// - Anomalies studied by a parked research module, code fragments from the Gravitas stations and the vault they reveal
    ///   are records of the same kind, with their own sub-options (SpaceAnomalies, SpaceStations).
    /// Checked once per second over the few records and rockets; nothing per frame. Off: the markers and notices go; the
    /// records stay, inert, and come back when it is on again; what the colony got stays. Without the mod: no markers;
    /// items in hexes stay collectible; the sleeper loads as a base-game look-alike. documentation/space.md.
    /// </summary>
    [FeatureInfo(FeatureCategory.WorldGeneration, "building:ClusterTelescope|sprite:ic_rocket", Tags = FeatureTags.SavedWithColony | FeatureTags.AddsContent | FeatureTags.ChangesBalance,
        Dlc = FeatureDlc.SpacedOut, Summary = "Signals on the starmap: derelict Gravitas wrecks and cryo pods for crewed rockets to explore.")]
    internal sealed class SpaceDiscoveries : Feature
    {
        private static SpaceDiscoveries instance;

        /// <summary>The live markers, by record id.</summary>
        private static readonly Dictionary<int, SpaceMarker> markers = new Dictionary<int, SpaceMarker>();

        /// <summary>The unclaimed records whose marker or event may matter, by hex.</summary>
        private static readonly Dictionary<AxialI, DiscoveryRecord> byHex = new Dictionary<AxialI, DiscoveryRecord>();

        /// <summary>A crewed rocket stopped at a record's hex: its notice, and whether the requirement was met when last checked.</summary>
        private sealed class Visit
        {
            public Clustercraft Craft;
            public Notification Notice;
            public bool Met;
            public bool Seen;
        }

        private static readonly Dictionary<int, Visit> visits = new Dictionary<int, Visit>();
        private static readonly List<int> ended = new List<int>();
        private static readonly HashSet<int> parkedThisTick = new HashSet<int>();
        private static readonly List<MinionIdentity> crew = new List<MinionIdentity>();
        private static readonly List<Notification> notices = new List<Notification>();

        /// <summary>The built telescopes (either kind), kept from their workable's spawn and clean-up.</summary>
        private static readonly List<ClusterTelescope.ClusterTelescopeWorkable> telescopes = new List<ClusterTelescope.ClusterTelescopeWorkable>();

        /// <summary>Markers whose starmap picture has its tint (anomalies, the vault): the picture is made when the starmap first shows it.</summary>
        private static readonly HashSet<int> tinted = new HashSet<int>();
        internal static readonly Color AnomalyTint = new Color(0.8f, 0.55f, 1f);

        public SpaceDiscoveries()
        {
            instance = this;
        }

        public override string Id => "SpaceDiscoveries";

        public override bool IsWanted(Options options) => options.SpaceDiscoveries;

        public static bool IsActive => instance != null && instance.Active;

        /// <summary>The loaded colony has a sun and the feature is on.</summary>
        public static bool InColony => IsActive && SpaceColonyData.Instance != null && SpaceColonyData.Instance.HasStar && DlcManager.FeatureClusterSpaceEnabled();

        private static bool CryoPodsOn => Options.Instance.SpaceDiscoveriesCryoPod;

        public static bool AnomaliesOn => Options.Instance.SpaceDiscoveriesAnomalies;

        /// <summary>Gravitas stations give code fragments, and the vault exists.</summary>
        public static bool VaultOn => Options.Instance.SpaceDiscoveriesVault;

        protected override void InstallPatches()
        {
            PrefabComponents.KeepOnSaveGame<SpaceDiscoveriesData>();
            Postfix(AccessTools.Method(typeof(Db), nameof(Db.Initialize)), nameof(Db_Initialize_Postfix), "Db.Initialize");
            // The cryo pods' sleepers are saved as base-game stand-ins (Core/ModPersonalitySaves), whatever the option says.
            Postfix(AccessTools.Method(typeof(MinionConfig), nameof(MinionConfig.CreatePrefab)), nameof(CreatePrefab_Postfix), "MinionConfig.CreatePrefab");
            Postfix(AccessTools.Method(typeof(StoredMinionConfig), nameof(StoredMinionConfig.CreatePrefab)), nameof(CreatePrefab_Postfix), "StoredMinionConfig.CreatePrefab");
            BracketSave(ModPersonalitySaves.BeforeSave, ModPersonalitySaves.AfterSave);
            Postfix(AccessTools.Method(typeof(Game), nameof(Game.OnSpawn)), nameof(Game_OnSpawn_Postfix), "Game.OnSpawn");
            Postfix(AccessTools.Method(typeof(ClusterMapScreen), "OnShow"), nameof(ClusterMapScreen_OnShow_Postfix), "ClusterMapScreen.OnShow");
            Type telescope = typeof(ClusterTelescope.ClusterTelescopeWorkable);
            Postfix(AccessTools.Method(telescope, "OnSpawn"), nameof(Telescope_OnSpawn_Postfix), "ClusterTelescope.ClusterTelescopeWorkable.OnSpawn");
            Postfix(AccessTools.Method(telescope, "OnCleanUp"), nameof(Telescope_OnCleanUp_Postfix), "ClusterTelescope.ClusterTelescopeWorkable.OnCleanUp");
            ForgetOnSceneLoad(() =>
            {
                telescopes.Clear();
                markers.Clear();
                byHex.Clear();
                visits.Clear();
                notices.Clear();
                tinted.Clear();
                SpaceStations.Forget();
                SpaceDiscoveriesData.Forget();
                DiscoveryLog.Forget();
            });
        }

        protected override void OnActiveChanged()
        {
            Refresh();
        }

        public override void OnOptionsChanged()
        {
            Refresh();
        }

        private static void Db_Initialize_Postfix()
        {
            try
            {
                SpaceCryoPod.RegisterPersonalities();
            }
            catch (Exception e)
            {
                Log.WarnOnce("SpaceDiscoveries.Personalities", e);
            }
        }

        private static void CreatePrefab_Postfix(GameObject __result)
        {
            try
            {
                PrefabComponents.KeepIfSaved<ExtraDuplicantIdentity>(__result);
            }
            catch (Exception e)
            {
                Log.WarnOnce("SpaceDiscoveries.Prefab", e);
            }
        }

        private static void ClusterMapScreen_OnShow_Postfix(bool show)
        {
            try
            {
                DiscoveryLog.OnStarmapShown(show);
            }
            catch (Exception e)
            {
                Log.WarnOnce("SpaceDiscoveries.Log", e);
            }
        }

        private static void Game_OnSpawn_Postfix()
        {
            try
            {
                Refresh();
            }
            catch (Exception e)
            {
                Log.WarnOnce("SpaceDiscoveries.GameSpawn", e);
            }
        }

        // ------------------------------------------------------------------------------------------------
        // Records and markers
        // ------------------------------------------------------------------------------------------------

        /// <summary>Rolls the colony's records the first time, then puts the markers up or takes them down to match the option.</summary>
        public static void Refresh()
        {
            SpaceBonuses.ApplySurvey();
            if (!InColony || ClusterGrid.Instance == null || SaveGame.Instance == null)
            {
                ClearMarkers();
                DiscoveryLog.Sync();
                return;
            }
            SpaceDiscoveriesData data = SaveGame.Instance.gameObject.AddOrGet<SpaceDiscoveriesData>();
            if (!data.placed && SpaceColonyData.StarmapReady)
            {
                DiscoveryPlacement.Place(data, SpaceColonyData.Instance.seed, Options.Instance.SpaceDiscoveriesAmount);
            }
            if (data.placed && !data.anomaliesPlaced && AnomaliesOn)
            {
                SpaceAnomalies.Place(data, SpaceColonyData.Instance.seed, Options.Instance.SpaceDiscoveriesAmount);
            }
            if (data.placed && !data.vaultPlaced && VaultOn)
            {
                SpaceStations.PlaceVault(data, SpaceColonyData.Instance.seed);
            }
            if (data.placed)
            {
                SpaceArk.EnsurePlaced(data);
            }
            ClearMarkers();
            byHex.Clear();
            foreach (DiscoveryRecord record in data.Records)
            {
                if (!Shown(record))
                {
                    continue;
                }
                // A claimed record keeps its marker (a landmark) but has no event any more.
                if (record.State != DiscoveryState.Claimed)
                {
                    byHex[record.Hex] = record;
                }
                if (record.State != DiscoveryState.Hidden)
                {
                    MakeMarker(record);
                }
            }
            if (VaultOn)
            {
                SpaceStations.RevealVault(data, notify: false);
            }
            DiscoveryLog.Sync();
        }

        /// <summary>The live marker of a record, or null.</summary>
        internal static SpaceMarker Marker(int recordId) => markers.TryGetValue(recordId, out SpaceMarker marker) ? marker : null;

        /// <summary>Cryo pods follow their own option; the rest always shows while the feature is on.</summary>
        internal static bool Shown(DiscoveryRecord record)
        {
            switch (record.Kind)
            {
                case DiscoveryKind.CryoPod: return CryoPodsOn;
                case DiscoveryKind.Anomaly: return AnomaliesOn;
                case DiscoveryKind.Vault: return VaultOn;
                case SpaceArk.Kind: return SpaceArk.IsActive;
                default: return true;
            }
        }

        private static void ClearMarkers()
        {
            foreach (SpaceMarker marker in markers.Values)
            {
                StarmapEntities.Destroy(marker);
            }
            markers.Clear();
            tinted.Clear();
            foreach (Visit visit in visits.Values)
            {
                Drop(visit.Notice);
            }
            visits.Clear();
            foreach (Notification notice in notices)
            {
                Drop(notice);
            }
            notices.Clear();
        }

        private static void MakeMarker(DiscoveryRecord record)
        {
            if (markers.TryGetValue(record.Id, out SpaceMarker old) && old != null)
            {
                if (old.State == record.State)
                {
                    return;
                }
                StarmapEntities.Destroy(old);
            }
            tinted.Remove(record.Id);
            GameObject go = new GameObject("GravitasToolkitDiscovery" + record.Id);
            go.SetActive(false);
            go.AddComponent<KPrefabID>().PrefabTag = new Tag("GravitasToolkitDiscovery");
            go.AddComponent<KSelectable>();
            InfoDescription info = go.AddComponent<InfoDescription>();
            info.description = MarkerDescription(record);
            SpaceMarker marker = go.AddComponent<SpaceMarker>();
            marker.Init(record);
            go.SetActive(true);
            markers[record.Id] = marker;
        }

        public static string MarkerName(string kind, DiscoveryState state, int look)
        {
            if (state <= DiscoveryState.Signal)
            {
                return SpaceDiscoveriesText.SignalName;
            }
            string name;
            switch (kind)
            {
                case DiscoveryKind.CryoPod: name = SpaceDiscoveriesText.CryoPodName; break;
                case DiscoveryKind.Anomaly: name = SpaceDiscoveriesText.AnomalyName; break;
                case DiscoveryKind.Vault: name = SpaceDiscoveriesText.VaultName; break;
                case SpaceArk.Kind: name = SpaceArkText.Name; break;
                default: name = DerelictName(look); break;
            }
            return state == DiscoveryState.Claimed ? string.Format(SpaceDiscoveriesText.ExploredFormat, name) : name;
        }

        private static string MarkerDescription(DiscoveryRecord record)
        {
            if (record.State <= DiscoveryState.Signal)
            {
                return SpaceDiscoveriesText.SignalDesc;
            }
            if (record.State == DiscoveryState.Claimed)
            {
                return SpaceDiscoveriesText.ExploredDesc;
            }
            switch (record.Kind)
            {
                case DiscoveryKind.CryoPod: return SpaceDiscoveriesText.CryoPodDesc;
                case DiscoveryKind.Anomaly: return SpaceDiscoveriesText.AnomalyDesc + "\n" + SpaceAnomalies.Progress(record);
                case DiscoveryKind.Vault: return SpaceDiscoveriesText.VaultDesc;
                case SpaceArk.Kind: return SpaceArkText.Desc;
                default: return SpaceDiscoveriesText.DerelictDesc;
            }
        }

        /// <summary>The mod's starmap pictures (<see cref="MarkerKanim"/>); derelicts have <see cref="DiscoveryPlacement.StationLooks"/> of them.</summary>
        private static readonly string[] DerelictPictures =
            { "research_ship", "cargo_tug", "mining_drone", "observatory", "comms_relay", "fuel_depot", "station_section" };

        /// <summary>A derelict's name, after its picture.</summary>
        public static string DerelictName(int look)
        {
            switch (look)
            {
                case 0: return SpaceDiscoveriesText.DerelictResearchShip;
                case 1: return SpaceDiscoveriesText.DerelictCargoTug;
                case 2: return SpaceDiscoveriesText.DerelictMiningDrone;
                case 3: return SpaceDiscoveriesText.DerelictObservatory;
                case 4: return SpaceDiscoveriesText.DerelictCommsRelay;
                case 5: return SpaceDiscoveriesText.DerelictFuelDepot;
                default: return SpaceDiscoveriesText.DerelictStationSection;
            }
        }

        public const string MarkerKanim = "gt_space_markers_kanim";

        /// <summary>The picture in <see cref="MarkerKanim"/> for a found derelict, cryo pod or vault.</summary>
        public static string MarkerPicture(string kind, int look)
        {
            if (kind == DiscoveryKind.CryoPod)
            {
                return look == 0 ? "cryo_pod_1" : "cryo_pod_2";
            }
            if (kind == DiscoveryKind.Vault)
            {
                return "vault";
            }
            return DerelictPictures[Mathf.Clamp(look, 0, DerelictPictures.Length - 1)];
        }

        internal static void SetState(DiscoveryRecord record, DiscoveryState state)
        {
            record.State = state;
            if (Shown(record))
            {
                MakeMarker(record);
            }
        }

        public static void MarkClaimed(DiscoveryRecord record)
        {
            SetState(record, DiscoveryState.Claimed);
            byHex.Remove(record.Hex);
            if (visits.TryGetValue(record.Id, out Visit visit))
            {
                Drop(visit.Notice);
                visits.Remove(record.Id);
            }
        }

        // ------------------------------------------------------------------------------------------------
        // Once per second: reveals, rockets at a record's hex, crewed stops
        // ------------------------------------------------------------------------------------------------

        public static void Tick(SpaceDiscoveriesData data, float dt)
        {
            if (!InColony)
            {
                return;
            }
            try
            {
                if (VaultOn)
                {
                    SpaceStations.EnsureFound();
                }
                ClusterGrid grid = ClusterGrid.Instance;
                foreach (DiscoveryRecord record in byHex.Values)
                {
                    // The vault stays hidden until the code fragments reveal it (SpaceStations).
                    if (record.State == DiscoveryState.Hidden && record.Kind != DiscoveryKind.Vault && grid.GetCellRevealLevel(record.Hex) == ClusterRevealLevel.Visible)
                    {
                        SetState(record, DiscoveryState.Signal);
                        Notice(record, SpaceDiscoveriesText.SignalNotice, SpaceDiscoveriesText.SignalNoticeTooltip);
                    }
                }
                IdentifyByTelescopes();
                foreach (Visit visit in visits.Values)
                {
                    visit.Seen = false;
                }
                parkedThisTick.Clear();
                foreach (Clustercraft craft in Components.Clustercrafts.Items)
                {
                    if (craft == null || craft.Status == Clustercraft.CraftStatus.Grounded)
                    {
                        continue;
                    }
                    if (VaultOn)
                    {
                        SpaceStations.CheckStation(data, craft);
                    }
                    if (!byHex.TryGetValue(craft.Location, out DiscoveryRecord record) || (record.Kind == DiscoveryKind.Vault && record.State == DiscoveryState.Hidden))
                    {
                        continue;
                    }
                    if (record.State <= DiscoveryState.Signal)
                    {
                        SetState(record, DiscoveryState.Identified);
                        Notice(record, string.Format(SpaceDiscoveriesText.IdentifiedNoticeFormat, MarkerName(record.Kind, record.State, record.Look)), SpaceDiscoveriesText.IdentifiedNoticeTooltip);
                    }
                    if (!SpaceCrew.IsStopped(craft))
                    {
                        continue;
                    }
                    // A study counts only while the rocket carries a research module.
                    if ((record.ReqKind != RequirementKind.Study || DiscoveryEvents.HasResearchModule(craft)) && parkedThisTick.Add(record.Id))
                    {
                        record.ParkedSeconds += dt;
                        if (record.Kind == DiscoveryKind.Anomaly && markers.TryGetValue(record.Id, out SpaceMarker studied) && studied != null)
                        {
                            studied.GetComponent<InfoDescription>().description = MarkerDescription(record);
                        }
                    }
                    SpaceCrew.Get(craft, crew);
                    if (crew.Count == 0)
                    {
                        continue;
                    }
                    bool met = DiscoveryEvents.Check(record, craft, crew).Met;
                    if (!visits.TryGetValue(record.Id, out Visit visit))
                    {
                        visit = new Visit { Craft = craft };
                        visits[record.Id] = visit;
                        visit.Met = met;
                        Raise(record, visit);
                    }
                    else if (met && !visit.Met)
                    {
                        visit.Met = true;
                        Raise(record, visit);
                    }
                    visit.Met = met;
                    visit.Craft = craft;
                    visit.Seen = true;
                }
                TintMarkers();
                ended.Clear();
                foreach (KeyValuePair<int, Visit> entry in visits)
                {
                    if (!entry.Value.Seen)
                    {
                        ended.Add(entry.Key);
                    }
                }
                foreach (int id in ended)
                {
                    Drop(visits[id].Notice);
                    visits.Remove(id);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("SpaceDiscoveries.Tick", e);
            }
        }

        /// <summary>Anomalies reuse the Temporal Tear's picture; a tint tells them apart from it.</summary>
        private static void TintMarkers()
        {
            ClusterMapScreen map = ClusterMapScreen.Instance;
            if (map == null || tinted.Count == markers.Count)
            {
                return;
            }
            foreach (SpaceMarker marker in markers.Values)
            {
                if (marker == null || tinted.Contains(marker.RecordId))
                {
                    continue;
                }
                if (marker.Kind != DiscoveryKind.Anomaly || marker.State == DiscoveryState.Signal)
                {
                    tinted.Add(marker.RecordId);
                    continue;
                }
                KBatchedAnimController anim = map.GetEntityVisAnim(marker)?.GetFirstAnimController();
                if (anim != null)
                {
                    anim.TintColour = AnomalyTint;
                    tinted.Add(marker.RecordId);
                }
            }
        }

        /// <summary>An event notice that opens the game's event window (a Gravitas station's code fragment); removed when clicked or when the feature goes off.</summary>
        internal static void AddEventNotice(EventInfoData popup)
        {
            if (NotificationManager.Instance == null)
            {
                return;
            }
            Notification notice = null;
            notice = EventInfoScreen.CreateNotification(popup, _ =>
            {
                Drop(notice);
                notices.Remove(notice);
                EventInfoScreen.ShowPopup(popup);
            });
            notices.Add(notice);
            NotificationManager.Instance.AddNotification(notice);
        }

        /// <summary>A notice that opens the event (it is not saved: a rocket still there on load gets a new one).</summary>
        private static void Raise(DiscoveryRecord record, Visit visit)
        {
            Drop(visit.Notice);
            if (NotificationManager.Instance == null)
            {
                return;
            }
            int id = record.Id;
            visit.Notice = new Notification(DiscoveryEvents.Title(record), NotificationType.Event,
                (list, d) => SpaceDiscoveriesText.OpenEventTooltip, expires: false,
                custom_click_callback: _ => Open(id));
            NotificationManager.Instance.AddNotification(visit.Notice);
        }

        /// <summary>A crewed rocket is stopped at the record's hex right now.</summary>
        public static bool CanOpen(int recordId) => InColony && visits.TryGetValue(recordId, out Visit visit) && visit.Craft != null;

        public static void Open(int recordId)
        {
            try
            {
                SpaceDiscoveriesData data = SpaceDiscoveriesData.Instance;
                DiscoveryRecord record = data?.Find(recordId);
                if (record == null || record.State == DiscoveryState.Claimed || !visits.TryGetValue(recordId, out Visit visit) || visit.Craft == null)
                {
                    return;
                }
                Drop(visit.Notice);
                visit.Notice = null;
                DiscoveryEvents.Show(record, visit.Craft);
            }
            catch (Exception e)
            {
                Log.WarnOnce("SpaceDiscoveries.Open", e);
            }
        }

        /// <summary>A plain notice; clicking it shows the discovery on the starmap.</summary>
        internal static void Notice(DiscoveryRecord record, string title, string tooltip)
        {
            if (NotificationManager.Instance == null)
            {
                return;
            }
            int id = record.Id;
            Notification notice = null;
            notice = new Notification(title, NotificationType.Good, (list, d) => tooltip, expires: false,
                custom_click_callback: _ =>
                {
                    Drop(notice);
                    notices.Remove(notice);
                    ShowOnStarmap(id);
                });
            notices.Add(notice);
            NotificationManager.Instance.AddNotification(notice);
        }

        internal static void ShowOnStarmap(int recordId)
        {
            try
            {
                if (!markers.TryGetValue(recordId, out SpaceMarker marker) || marker == null || ClusterMapScreen.Instance == null)
                {
                    return;
                }
                if (!ManagementMenu.Instance.IsScreenOpen(ClusterMapScreen.Instance))
                {
                    ManagementMenu.Instance.ToggleClusterMap();
                }
                ClusterMapScreen.Instance.SelectEntity(marker, frameDelay: true);
                Ticker.Run(FocusWhenOpen(marker.Location));
            }
            catch (Exception e)
            {
                Log.WarnOnce("SpaceDiscoveries.ShowOnStarmap", e);
            }
        }

        /// <summary>The starmap starts its move in a coroutine, which needs the screen active: wait a frame after opening it.</summary>
        private static System.Collections.IEnumerator FocusWhenOpen(AxialI hex)
        {
            yield return null;
            ClusterMapScreen map = ClusterMapScreen.Instance;
            if (map != null && map.gameObject.activeInHierarchy)
            {
                map.SetTargetFocusPosition(hex);
            }
        }

        private static void Drop(Notification notice)
        {
            if (notice != null && NotificationManager.Instance != null)
            {
                NotificationManager.Instance.RemoveNotification(notice);
            }
        }

        private static void Telescope_OnSpawn_Postfix(ClusterTelescope.ClusterTelescopeWorkable __instance) => telescopes.Add(__instance);

        private static void Telescope_OnCleanUp_Postfix(ClusterTelescope.ClusterTelescopeWorkable __instance) => telescopes.Remove(__instance);

        /// <summary>Each operational telescope names the unknown signals within its reach (the game's radius, with Survey data's +1).</summary>
        private static void IdentifyByTelescopes()
        {
            if (telescopes.Count == 0 || !AnySignal())
            {
                return;
            }
            foreach (ClusterTelescope.ClusterTelescopeWorkable telescope in telescopes)
            {
                Operational operational = telescope != null ? telescope.GetComponent<Operational>() : null;
                if (operational == null || !operational.IsOperational)
                {
                    continue;
                }
                ClusterTelescope.Instance smi = telescope.GetSMI<ClusterTelescope.Instance>();
                if (smi != null)
                {
                    IdentifyWithin(telescope.GetMyWorldLocation(), smi.def.analyzeClusterRadius);
                }
            }
        }

        private static bool AnySignal()
        {
            foreach (DiscoveryRecord record in byHex.Values)
            {
                if (record.State == DiscoveryState.Signal)
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>Unknown signals within <paramref name="radius"/> hexes of <paramref name="from"/> show their kind.</summary>
        private static void IdentifyWithin(AxialI from, int radius)
        {
            foreach (DiscoveryRecord record in byHex.Values)
            {
                if (record.State == DiscoveryState.Signal && AxialUtil.GetDistance(record.Hex, from) <= radius)
                {
                    SetState(record, DiscoveryState.Identified);
                    Notice(record, string.Format(SpaceDiscoveriesText.IdentifiedNoticeFormat, MarkerName(record.Kind, record.State, record.Look)), SpaceDiscoveriesText.IdentifiedNoticeTooltip);
                }
            }
        }
    }
}
