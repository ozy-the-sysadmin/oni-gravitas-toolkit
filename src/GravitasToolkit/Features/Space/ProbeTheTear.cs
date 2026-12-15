using System;
using System.Collections.Generic;
using GravitasToolkit.Core;
using HarmonyLib;
using KSerialization;
using UnityEngine;

namespace GravitasToolkit.Features.Space
{
    /// <summary>
    /// "Probe the Tear" (Spaced Out, colonies made with a sun): once the Temporal Tear is open, a rocket stopped at it is
    /// offered a probe, once per colony. Sent in, it stays on the Tear's hex, held (Clustercraft.CanTravel answers no),
    /// for <see cref="HoldCycles"/> cycles with a countdown on the rocket, then comes back with a reward:
    /// - 200 kg Fullerene and 50 Data Banks left in the Tear's hex for the cargo bays;
    /// - crewed: a space trait each for up to 3 Duplicants aboard, and a rare artifact in the cabin;
    /// - without crew: a colony bonus.
    /// A modest, late capstone (the Tear opens near the end of the game) far below the Tear's own victory, whose Enter
    /// button stays untouched. No way to fail: the crew keeps living in the cabin (the offer says to pack food and
    /// oxygen) and a notice recalls the rocket at any time, without reward. Offers and the countdown come from a
    /// once-a-second clock over the few rockets; nothing is added to the Tear or to rockets. Off, or without the mod:
    /// the hold ends at once, without reward. documentation/space.md.
    /// </summary>
    [FeatureInfo(FeatureCategory.WorldGeneration, "sprite:ic_rocket", Tags = FeatureTags.SavedWithColony | FeatureTags.ChangesBalance,
        Dlc = FeatureDlc.SpacedOut, Summary = "Once the Temporal Tear is open, send a rocket into it for 5 cycles, once per colony, for a reward.")]
    internal sealed class ProbeTheTear : Feature
    {
        public const float HoldCycles = 5f;
        public const float FullereneKg = 200f;
        public const float Databanks = 50f;
        public const int MostTraits = 3;
        public const float DatabanksPerMissingTrait = 20f;
        private const string Art = "warpworldreveal_kanim";

        private static readonly string[] RareArtifacts =
        {
            "artifact_dnamodel", "artifact_rainboweggrock", "artifact_plasmalamp", "artifact_moodring",
            "artifact_solarsystem", "artifact_moonmoonmoon", "artifact_reactormodel",
        };

        private static ProbeTheTear instance;
        private static ProbeClock clock;
        private static StatusItem lostInTime;

        /// <summary>The rocket held in the Tear right now (mirror of the saved reference, read by the CanTravel patch).</summary>
        private static Clustercraft holding;
        private static Guid statusHandle;
        private static Notification holdNotice;

        /// <summary>Offer notices of rockets stopped at the open Tear.</summary>
        private static readonly Dictionary<Clustercraft, Notification> offers = new Dictionary<Clustercraft, Notification>();
        private static readonly List<Clustercraft> gone = new List<Clustercraft>();
        private static readonly HashSet<Clustercraft> stopped = new HashSet<Clustercraft>();

        public ProbeTheTear()
        {
            instance = this;
        }

        public override string Id => "ProbeTheTear";

        public override bool IsWanted(Options options) => ExpandedStarmap.On(options) && options.ProbeTheTear;

        public static bool IsActive => instance != null && instance.Active;

        public static bool InColony => IsActive && SpaceColonyData.Instance != null && SpaceColonyData.Instance.HasStar && DlcManager.FeatureClusterSpaceEnabled();

        protected override void InstallPatches()
        {
            PrefabComponents.KeepOnSaveGame<ProbeTheTearData>();
            Postfix(AccessTools.Method(typeof(Clustercraft), "CanTravel"), nameof(CanTravel_Postfix), "Clustercraft.CanTravel");
            Postfix(AccessTools.Method(typeof(Game), nameof(Game.OnSpawn)), nameof(Game_OnSpawn_Postfix), "Game.OnSpawn");
            ForgetOnSceneLoad(() =>
            {
                clock = null;
                holding = null;
                statusHandle = Guid.Empty;
                holdNotice = null;
                offers.Clear();
            });
        }

        protected override void OnActiveChanged()
        {
            Refresh();
        }

        private static void Game_OnSpawn_Postfix()
        {
            try
            {
                Refresh();
            }
            catch (Exception e)
            {
                Log.WarnOnce("ProbeTheTear.GameSpawn", e);
            }
        }

        private static void CanTravel_Postfix(Clustercraft __instance, ref bool __result)
        {
            if (__result && holding != null && holding == __instance)
            {
                __result = false;
            }
        }

        /// <summary>Starts the clock in a colony with a sun, or stops it and releases a held rocket when off.</summary>
        public static void Refresh()
        {
            if (InColony && Game.Instance != null && SaveGame.Instance != null)
            {
                if (clock == null)
                {
                    GameObject go = new GameObject("GravitasToolkitProbeClock");
                    clock = go.AddComponent<ProbeClock>();
                }
                ProbeTheTearData data = SaveGame.Instance.GetComponent<ProbeTheTearData>();
                holding = data != null ? data.held.Get() : null;
                return;
            }
            if (clock != null)
            {
                Util.KDestroyGameObject(clock.gameObject);
                clock = null;
            }
            DropOffers();
            ProbeTheTearData stale = SaveGame.Instance != null ? SaveGame.Instance.GetComponent<ProbeTheTearData>() : null;
            if (stale != null && stale.held.Get() != null)
            {
                EndHold(stale);
            }
            holding = null;
        }

        private static TemporalTear Tear() => ClusterManager.Instance != null ? ClusterManager.Instance.GetComponent<ClusterPOIManager>()?.GetTemporalTear() : null;

        // ------------------------------------------------------------------------------------------------
        // Once a second
        // ------------------------------------------------------------------------------------------------

        public static void Tick()
        {
            if (!InColony)
            {
                return;
            }
            try
            {
                TemporalTear tear = Tear();
                ProbeTheTearData data = SaveGame.Instance.GetComponent<ProbeTheTearData>();
                if (data != null && data.held.Get() != null)
                {
                    Hold(data, tear);
                    DropOffers();
                    return;
                }
                if (tear == null || !tear.IsOpen() || (data != null && data.done))
                {
                    DropOffers();
                    return;
                }
                stopped.Clear();
                foreach (Clustercraft craft in Components.Clustercrafts.Items)
                {
                    if (craft != null && craft.Location == tear.Location && SpaceCrew.IsStopped(craft))
                    {
                        stopped.Add(craft);
                        if (!offers.ContainsKey(craft))
                        {
                            Offer(craft);
                        }
                    }
                }
                gone.Clear();
                foreach (Clustercraft craft in offers.Keys)
                {
                    if (!stopped.Contains(craft))
                    {
                        gone.Add(craft);
                    }
                }
                foreach (Clustercraft craft in gone)
                {
                    Drop(offers[craft]);
                    offers.Remove(craft);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("ProbeTheTear.Tick", e);
            }
        }

        private static void Hold(ProbeTheTearData data, TemporalTear tear)
        {
            Clustercraft craft = data.held.Get();
            holding = craft;
            if (tear == null || craft.Location != tear.Location || craft.Status != Clustercraft.CraftStatus.InFlight)
            {
                EndHold(data);
                return;
            }
            KSelectable selectable = craft.GetComponent<KSelectable>();
            if (selectable != null && statusHandle == Guid.Empty)
            {
                statusHandle = selectable.AddStatusItem(LostInTime(), craft);
            }
            if (holdNotice == null && NotificationManager.Instance != null)
            {
                holdNotice = new Notification(string.Format(ProbeTheTearText.HoldNoticeFormat, craft.Name), NotificationType.Neutral,
                    (list, d) => string.Format(ProbeTheTearText.HoldNoticeTooltipFormat, SpaceDiscoveriesText.Cycles(CyclesLeft(), "0.0")), expires: false,
                    custom_click_callback: _ => ShowRecall());
                NotificationManager.Instance.AddNotification(holdNotice);
            }
            if (GameClock.Instance.GetTimeInCycles() - data.since >= HoldCycles)
            {
                Finish(data, craft, tear);
            }
        }

        public static float CyclesLeft()
        {
            ProbeTheTearData data = SaveGame.Instance != null ? SaveGame.Instance.GetComponent<ProbeTheTearData>() : null;
            if (data == null || data.held.Get() == null)
            {
                return 0f;
            }
            return Mathf.Max(0f, HoldCycles - (GameClock.Instance.GetTimeInCycles() - data.since));
        }

        private static StatusItem LostInTime()
        {
            if (lostInTime == null)
            {
                lostInTime = new StatusItem("GravitasToolkit_LostInTime", ProbeTheTearText.StatusName, ProbeTheTearText.StatusTooltip, "",
                    StatusItem.IconType.Info, NotificationType.Neutral, false, OverlayModes.None.ID, 129022, false);
                lostInTime.resolveStringCallback = (text, _) => string.Format(text, SpaceDiscoveriesText.Cycles(CyclesLeft(), "0.0"));
                lostInTime.resolveTooltipCallback = (text, _) => string.Format(text, SpaceDiscoveriesText.Cycles(CyclesLeft(), "0.0"));
            }
            return lostInTime;
        }

        /// <summary>Releases the held rocket (no reward by itself) and removes its countdown and notice.</summary>
        private static void EndHold(ProbeTheTearData data)
        {
            Clustercraft craft = data.held.Get();
            if (craft != null && statusHandle != Guid.Empty)
            {
                craft.GetComponent<KSelectable>()?.RemoveStatusItem(statusHandle);
            }
            statusHandle = Guid.Empty;
            Drop(holdNotice);
            holdNotice = null;
            data.held.Set(null);
            data.since = -1f;
            holding = null;
        }

        // ------------------------------------------------------------------------------------------------
        // The offer
        // ------------------------------------------------------------------------------------------------

        private static void Offer(Clustercraft craft)
        {
            if (NotificationManager.Instance == null)
            {
                return;
            }
            Notification notice = new Notification(ProbeTheTearText.OfferNotice, NotificationType.Event, (list, d) => ProbeTheTearText.OfferNoticeTooltip,
                expires: false, custom_click_callback: _ => ShowOffer(craft));
            offers[craft] = notice;
            NotificationManager.Instance.AddNotification(notice);
        }

        private static void ShowOffer(Clustercraft craft)
        {
            try
            {
                if (craft == null || !offers.TryGetValue(craft, out Notification notice))
                {
                    return;
                }
                Drop(notice);
                List<MinionIdentity> crew = new List<MinionIdentity>();
                SpaceCrew.Get(craft, crew);
                string text = ProbeTheTearText.OfferFlavour + "\n\n" + string.Format(ProbeTheTearText.HoldLineFormat, SpaceDiscoveriesText.Cycles(HoldCycles))
                    + "\n" + (crew.Count > 0 ? string.Format(ProbeTheTearText.CrewLineFormat, SpaceDiscoveriesText.Cycles(HoldCycles)) : (string)ProbeTheTearText.NoCrewLine)
                    + "\n" + ProbeTheTearText.RecallLine + "\n\n" + (crew.Count > 0 ? (string)ProbeTheTearText.RewardCrew : ProbeTheTearText.RewardNoCrew);
                EventInfoData data = new EventInfoData(ProbeTheTearText.OfferTitle, text, Art);
                data.location = craft.Name;
                if (crew.Count > 0)
                {
                    List<GameObject> shown = new List<GameObject>();
                    for (int i = 0; i < crew.Count && i < 2; i++)
                    {
                        shown.Add(crew[i].gameObject);
                    }
                    data.minions = shown.ToArray();
                }
                EventInfoData.Option send = data.AddOption(string.Format(ProbeTheTearText.SendFormat, SpaceDiscoveriesText.Cycles(HoldCycles)));
                send.AddPositiveIcon(DiscoveryRewards.Icon(SimHashes.Fullerene.CreateTag().Name), GameUtil.GetFormattedMass(FullereneKg) + " " + SimHashes.Fullerene.CreateTag().ProperName());
                send.AddPositiveIcon(DiscoveryRewards.Icon(DatabankHelper.ID), DiscoveryRewards.Describe(new RewardItem { Tag = DatabankHelper.ID, Amount = Databanks }));
                send.callback = () => Start(craft);
                data.AddDefaultConsiderLaterOption(() => { offers.Remove(craft); });
                EventInfoScreen.ShowPopup(data);
            }
            catch (Exception e)
            {
                Log.WarnOnce("ProbeTheTear.Offer", e);
            }
        }

        private static void Start(Clustercraft craft)
        {
            try
            {
                TemporalTear tear = Tear();
                if (craft == null || tear == null || !tear.IsOpen() || craft.Location != tear.Location || !SpaceCrew.IsStopped(craft))
                {
                    return;
                }
                ProbeTheTearData data = SaveGame.Instance.gameObject.AddOrGet<ProbeTheTearData>();
                if (data.done || data.held.Get() != null)
                {
                    return;
                }
                data.held.Set(craft);
                data.since = GameClock.Instance.GetTimeInCycles();
                holding = craft;
                offers.Remove(craft);
                DropOffers();
                Hold(data, tear);
                Log.Info("Probe the Tear: " + craft.Name + " sent in");
            }
            catch (Exception e)
            {
                Log.WarnOnce("ProbeTheTear.Start", e);
            }
        }

        private static void ShowRecall()
        {
            try
            {
                ProbeTheTearData data = SaveGame.Instance != null ? SaveGame.Instance.GetComponent<ProbeTheTearData>() : null;
                Clustercraft craft = data?.held.Get();
                if (craft == null)
                {
                    return;
                }
                EventInfoData popup = new EventInfoData(ProbeTheTearText.RecallTitle, string.Format(ProbeTheTearText.RecallTextFormat, craft.Name, SpaceDiscoveriesText.Cycles(CyclesLeft(), "0.0")), Art);
                popup.location = craft.Name;
                popup.AddOption(ProbeTheTearText.RecallNow).callback = () =>
                {
                    ProbeTheTearData now = SaveGame.Instance.GetComponent<ProbeTheTearData>();
                    if (now != null && now.held.Get() != null)
                    {
                        EndHold(now);
                        Log.Info("Probe the Tear: recalled");
                    }
                };
                popup.AddOption(ProbeTheTearText.KeepWaiting);
                EventInfoScreen.ShowPopup(popup);
            }
            catch (Exception e)
            {
                Log.WarnOnce("ProbeTheTear.Recall", e);
            }
        }

        // ------------------------------------------------------------------------------------------------
        // The reward
        // ------------------------------------------------------------------------------------------------

        private static void Finish(ProbeTheTearData data, Clustercraft craft, TemporalTear tear)
        {
            data.done = true;
            EndHold(data);
            List<string> lines = new List<string>();
            List<RewardItem> items = new List<RewardItem>
            {
                new RewardItem { Tag = SimHashes.Fullerene.CreateTag().Name, Amount = FullereneKg },
                new RewardItem { Tag = DatabankHelper.ID, Amount = Databanks },
            };
            List<MinionIdentity> crew = new List<MinionIdentity>();
            SpaceCrew.Get(craft, crew);
            System.Random random = new System.Random(unchecked((SpaceColonyData.Instance?.seed ?? 0) * 7 + 4099));
            List<GameObject> shown = new List<GameObject>();
            if (crew.Count > 0)
            {
                int given = 0;
                foreach (MinionIdentity minion in crew)
                {
                    if (given >= MostTraits || minion == null)
                    {
                        continue;
                    }
                    given++;
                    string trait = SpaceTraits.Offered ? MissingTrait(minion.gameObject, random) : null;
                    if (trait != null && SpaceTraits.Grant(minion.gameObject, trait))
                    {
                        lines.Add(string.Format(SpaceDiscoveriesText.TraitGainedFormat, minion.GetProperName(), SpaceTraits.Name(trait)));
                        if (shown.Count < 2)
                        {
                            shown.Add(minion.gameObject);
                        }
                    }
                    else
                    {
                        items.Add(new RewardItem { Tag = DatabankHelper.ID, Amount = DatabanksPerMissingTrait });
                    }
                }
                string artifact = SpawnArtifact(crew[0], random);
                if (artifact != null)
                {
                    lines.Add(string.Format(ProbeTheTearText.ArtifactFormat, artifact));
                }
            }
            else
            {
                string bonus = null;
                if (SpaceTraits.Offered)
                {
                    SaveGame.Instance.gameObject.AddOrGet<SpaceDiscoveriesData>();
                    bonus = SpaceBonuses.Missing(random);
                }
                if (bonus != null)
                {
                    SpaceBonuses.Grant(bonus);
                    lines.Add(string.Format(SpaceDiscoveriesText.BonusGainedFormat, SpaceBonuses.Name(bonus), SpaceBonuses.Description(bonus)));
                }
                else
                {
                    items.Add(new RewardItem { Tag = DatabankHelper.ID, Amount = DatabanksPerMissingTrait });
                }
            }
            DiscoveryRewards.LeaveInHex(tear.Location, items);
            lines.Insert(0, string.Format(SpaceDiscoveriesText.ItemsLeftFormat, DiscoveryRewards.Describe(items)));
            EventInfoData result = new EventInfoData(ProbeTheTearText.BackTitle, ProbeTheTearText.BackFlavour + "\n\n" + string.Join("\n\n", lines), Art);
            result.location = craft.Name;
            if (shown.Count > 0)
            {
                result.minions = shown.ToArray();
            }
            EventInfoScreen.ShowPopup(result);
            Log.Info("Probe the Tear: " + craft.Name + " came back");
        }

        private static string MissingTrait(GameObject minion, System.Random random)
        {
            List<string> missing = new List<string>();
            foreach (string id in SpaceTraits.All)
            {
                if (!SpaceTraits.Has(minion, id))
                {
                    missing.Add(id);
                }
            }
            return missing.Count == 0 ? null : missing[random.Next(missing.Count)];
        }

        /// <summary>A tier 4-5 artifact at a crew member's feet; returns its name, or null when none could be made.</summary>
        private static string SpawnArtifact(MinionIdentity minion, System.Random random)
        {
            List<GameObject> prefabs = new List<GameObject>();
            foreach (string id in RareArtifacts)
            {
                GameObject prefab = Assets.TryGetPrefab(id);
                KPrefabID kpid = prefab != null ? prefab.GetComponent<KPrefabID>() : null;
                if (kpid != null && Game.IsCorrectDlcActiveForCurrentSave(kpid))
                {
                    prefabs.Add(prefab);
                }
            }
            if (prefabs.Count == 0 || minion == null)
            {
                return null;
            }
            GameObject chosen = prefabs[random.Next(prefabs.Count)];
            int cell = Grid.PosToCell(minion.gameObject);
            GameObject item = GameUtil.KInstantiate(chosen, Grid.CellToPosCBC(cell, Grid.SceneLayer.Ore), Grid.SceneLayer.Ore);
            item.SetActive(true);
            return item.GetProperName();
        }

        // ------------------------------------------------------------------------------------------------

        private static void DropOffers()
        {
            foreach (Notification notice in offers.Values)
            {
                Drop(notice);
            }
            offers.Clear();
        }

        private static void Drop(Notification notice)
        {
            if (notice != null && NotificationManager.Instance != null)
            {
                NotificationManager.Instance.RemoveNotification(notice);
            }
        }
    }

    /// <summary>The once-a-second clock of Probe the Tear: an object of the running game, never saved.</summary>
    internal sealed class ProbeClock : KMonoBehaviour, ISim1000ms
    {
        public void Sim1000ms(float dt) => ProbeTheTear.Tick();
    }

    /// <summary>
    /// Probe the Tear in one colony, on its SaveGame object (PrefabComponents.KeepOnSaveGame), added when a rocket is
    /// first sent in: the rocket held and since when (in cycles), and whether the probe was done. Without the mod the
    /// game skips it and the rocket is free.
    /// </summary>
    [SerializationConfig(MemberSerialization.OptIn)]
    internal sealed class ProbeTheTearData : KMonoBehaviour
    {
        [Serialize] public Ref<Clustercraft> held = new Ref<Clustercraft>();
        [Serialize] public float since = -1f;
        [Serialize] public bool done;
    }

    /// <summary>Player-facing texts of Probe the Tear.</summary>
    internal static class ProbeTheTearText
    {
        public static LocString OfferNotice = "Probe the Temporal Tear";
        public static LocString OfferNoticeTooltip = "A rocket is stopped at the open Temporal Tear. Click to see what it could do.";
        public static LocString OfferTitle = "Probe the Temporal Tear";
        public static LocString OfferFlavour = "The Tear hums beside the hull. The rocket could ride its edge a little way out of time and bring back whatever it finds there.";
        /// <summary>{0}: a duration (SpaceDiscoveriesText.Cycles).</summary>
        public static LocString HoldLineFormat = "The rocket stays here, lost in time, for {0}.";
        /// <summary>{0}: a duration.</summary>
        public static LocString CrewLineFormat = "The crew keeps eating and breathing: pack food and oxygen for {0}.";
        public static LocString NoCrewLine = "No one is aboard.";
        public static LocString RecallLine = "You can recall it at any time, but then it brings nothing back. Only once per colony.";
        public static LocString RewardCrew = "It brings back Fullerene and Data Banks, a rare artifact, and a space trait for each Duplicant aboard (up to 3).";
        public static LocString RewardNoCrew = "It brings back Fullerene and Data Banks, and a colony bonus.";
        /// <summary>{0}: a duration.</summary>
        public static LocString SendFormat = "Send it in ({0})";
        /// <summary>{0}: the rocket.</summary>
        public static LocString HoldNoticeFormat = "{0} is lost in time";
        /// <summary>{0}: the time left.</summary>
        public static LocString HoldNoticeTooltipFormat = "Back in {0}. Click to recall it now, without reward.";
        /// <summary>{0}: the time left.</summary>
        public static LocString StatusName = "Lost in time: {0}";
        /// <summary>{0}: the time left.</summary>
        public static LocString StatusTooltip = "Held in the Temporal Tear for {0} more. It cannot move until then. Its notice recalls it.";
        public static LocString RecallTitle = "Recall the rocket?";
        /// <summary>{0}: the rocket, {1}: the time left.</summary>
        public static LocString RecallTextFormat = "{0} has {1} left in the Tear. Recalled now, it brings nothing back, and it can try again later.";
        public static LocString RecallNow = "Recall now";
        public static LocString KeepWaiting = "Keep waiting";
        public static LocString BackTitle = "Back from the Tear";
        public static LocString BackFlavour = "The rocket shudders back into the present, its hull frosted with something that is not quite ice.";
        /// <summary>{0}: the artifact.</summary>
        public static LocString ArtifactFormat = "Found in the cabin: {0}.";
    }
}
