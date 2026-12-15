using System;
using System.Collections.Generic;
using GravitasToolkit.Features.DupeLife.Social;
using HarmonyLib;
using Klei.AI;
using UnityEngine;

namespace GravitasToolkit.Features.DupeLife.Life
{
    /// <summary>
    /// Where the game tells a <see cref="LifeRecord"/> about its Duplicant's day: events subscribed on each Duplicant,
    /// a few postfixes on what the game does once (a finished work, a meal at a table, a room effect, a decor day), and
    /// the colony's NewDay, which closes every record's day. Hooks follow real-play-events.md. Every body returns early
    /// without a record and never throws into the game.
    /// </summary>
    internal static class LifeHooks
    {
        private const int EffectAdded = -1901442097;
        private const int StartedTalking = -594200555;
        private const int SleepDisturbedByLight = -1063113160;
        private const int SleepDisturbedByCold = 157165762;
        private const int SleepDisturbedByNoise = 1621815900;
        private const int SleepDisturbedByMovement = -717201811;
        private const int SleepDisturbedByFearOfDark = -1307593733;
        private const int SleepFinished = -2090444759;
        private const int LevelUp = -110704193;
        private const int EatCompleteEater = 1121894420;
        private const int Stressed = 402754227;
        private const int CatchyTune = -1278274506;
        private const int NewDay = 631075836;
        private const int SkillPointAquired = 1505456302;
        /// <summary>Stamina (of 100) on getting up that counts as a full night.</summary>
        private const float RestedStamina = 95f;

        private static readonly HashedString StressConcern = "StressConcern";
        private const string ResearchGroup = "Research";
        private static readonly HashSet<string> CookingStations = new HashSet<string>
        {
            CookingStationConfig.ID, GourmetCookingStationConfig.ID, MicrobeMusherConfig.ID, DeepfryerConfig.ID, SmokerConfig.ID,
        };

        /// <summary>Effects whose arrival is an event (effect id hash to event).</summary>
        private static Dictionary<HashedString, LifeEvent> effectEvents;
        /// <summary>Recreation effects (one per use of a recreation building) and the building that gives each.</summary>
        internal static readonly Dictionary<string, string> PastimeBuildings = new Dictionary<string, string>
        {
            { "PlayedArcade", ArcadeMachineConfig.ID }, { "Danced", PhonoboxConfig.ID }, { "Espresso", EspressoMachineConfig.ID },
            { "Juicer", JuicerConfig.ID }, { "SodaFountain", SodaFountainConfig.ID }, { "HotTub", HotTubConfig.ID },
            { "Sauna", SaunaConfig.ID }, { "MechanicalSurfboard", MechanicalSurfboardConfig.ID },
            { "BeachChairLit", BeachChairConfig.ID }, { "BeachChairUnlit", BeachChairConfig.ID },
            { "VerticalWindTunnel", VerticalWindTunnelConfig.ID }, { "Trampoline", TrampolineConfig.ID },
            { "PlayedSandbox", SandboxBuildingConfig.ID }, { Places.GameTable.PlayedEffect, Places.GameTableConfig.ID },
        };

        private static GameClock clock;
        private static Game game;

        /// <summary>Duplicants seated at a table now, with the room (cavity) they eat in.</summary>
        private static readonly List<Diner> seated = new List<Diner>();
        /// <summary>Duplicants at work now, with the cell they work from.</summary>
        private static readonly List<Worker> working = new List<Worker>();

        private sealed class Diner
        {
            public LifeRecord Record;
            public CavityInfo Room;
            public bool Company;
        }

        private sealed class Worker
        {
            public LifeRecord Record;
            public int Cell;
            public int World;
        }

        /// <summary>Records whose last meal was at a table (cleared when the meal is eaten).</summary>
        private static readonly HashSet<LifeRecord> atTable = new HashSet<LifeRecord>();

        private static readonly Stack<Diner> spareDiners = new Stack<Diner>();
        private static readonly Stack<Worker> spareWorkers = new Stack<Worker>();

        /// <summary>Called when a colony is left (its objects go without OnCleanUp).</summary>
        internal static void ForgetColony()
        {
            seated.Clear();
            working.Clear();
            atTable.Clear();
        }

        // ---- Install ----

        /// <summary>The record on the Duplicant prefab, installed whatever the options: on, it is added; off, it is only kept where a save holds one.</summary>
        public static void InstallPrefab()
        {
            DupeLifeFeature.Patch(AccessTools.Method(typeof(BaseMinionConfig), nameof(BaseMinionConfig.BaseMinion)), "BaseMinionConfig.BaseMinion",
                typeof(LifeHooks), postfix: nameof(BaseMinion_Postfix));
            DupeLifeFeature.Patch(AccessTools.Method(typeof(SaveGame), "OnPrefabInit"), "SaveGame.OnPrefabInit", typeof(LifeHooks),
                postfix: nameof(SaveGame_Postfix));
            // A Duplicant moved into storage (a base-game rocket, a drop pod, a tourist module) and back is copied part by
            // part onto a new object; the record goes with it, on or off.
            DupeLifeFeature.Patch(AccessTools.Method(typeof(StoredMinionConfig), nameof(StoredMinionConfig.CreatePrefab)),
                "StoredMinionConfig.CreatePrefab", typeof(LifeHooks), postfix: nameof(StoredMinion_Postfix));
            DupeLifeFeature.Patch(AccessTools.Method(typeof(MinionStorage), "CopyMinion", new[] { typeof(MinionIdentity), typeof(StoredMinionIdentity) }),
                "MinionStorage.CopyMinion(store)", typeof(LifeHooks), postfix: nameof(CopyMinionStore_Postfix));
            DupeLifeFeature.Patch(AccessTools.Method(typeof(MinionStorage), "CopyMinion", new[] { typeof(StoredMinionIdentity), typeof(MinionIdentity) }),
                "MinionStorage.CopyMinion(restore)", typeof(LifeHooks), postfix: nameof(CopyMinionRestore_Postfix));
        }

        private static void CopyMinionStore_Postfix(MinionIdentity src_id, StoredMinionIdentity dest_id) => CopyRecord(src_id, dest_id);

        private static void CopyMinionRestore_Postfix(StoredMinionIdentity src_id, MinionIdentity dest_id) => CopyRecord(src_id, dest_id);

        private static void CopyRecord(Component from, Component to)
        {
            try
            {
                if (from != null && to != null && from.TryGetComponent(out LifeRecord record))
                {
                    to.gameObject.AddOrGet<LifeRecord>().CopyFrom(record);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("Life.CopyMinion", e);
            }
        }

        public static void Install()
        {
            DupeLifeFeature.Patch(AccessTools.Method(typeof(EatChore.StatesInstance), nameof(EatChore.StatesInstance.OnEnterMessStation)),
                "EatChore.OnEnterMessStation", typeof(LifeHooks), postfix: nameof(OnEnterMessStation_Postfix));
            DupeLifeFeature.Patch(AccessTools.Method(typeof(EatChore.StatesInstance), nameof(EatChore.StatesInstance.OnExitMessStation)),
                "EatChore.OnExitMessStation", typeof(LifeHooks), postfix: nameof(OnExitMessStation_Postfix));
            DupeLifeFeature.Patch(AccessTools.Method(typeof(RoomType), nameof(RoomType.TriggerRoomEffects),
                    new[] { typeof(KPrefabID), typeof(Effects), typeof(List<EffectInstance>).MakeByRefType() }),
                "RoomType.TriggerRoomEffects", typeof(LifeHooks), postfix: nameof(TriggerRoomEffects_Postfix));
            DupeLifeFeature.Patch(AccessTools.Method(typeof(Bed), "AddEffects"), "Bed.AddEffects", typeof(LifeHooks),
                postfix: nameof(BedAddEffects_Postfix));
            DupeLifeFeature.Patch(AccessTools.Method(typeof(Workable), nameof(Workable.CompleteWork)), "Workable.CompleteWork",
                typeof(LifeHooks), postfix: nameof(CompleteWork_Postfix));
            DupeLifeFeature.Patch(AccessTools.Method(typeof(Workable), nameof(Workable.StartWork)), "Workable.StartWork",
                typeof(LifeHooks), postfix: nameof(StartWork_Postfix));
            DupeLifeFeature.Patch(AccessTools.Method(typeof(Workable), nameof(Workable.StopWork)), "Workable.StopWork",
                typeof(LifeHooks), postfix: nameof(StopWork_Postfix));
            DupeLifeFeature.Patch(AccessTools.Method(typeof(Reactable), nameof(Reactable.Begin)), "Reactable.Begin",
                typeof(LifeHooks), postfix: nameof(ReactableBegin_Postfix));
            DupeLifeFeature.Patch(AccessTools.Method(typeof(MinionResume), nameof(MinionResume.MasterSkill)), "MinionResume.MasterSkill",
                typeof(LifeHooks), postfix: nameof(MasterSkill_Postfix));
            DupeLifeFeature.Patch(AccessTools.Method(typeof(DecorMonitor.Instance), nameof(DecorMonitor.Instance.OnNewDay)),
                "DecorMonitor.OnNewDay", typeof(LifeHooks), postfix: nameof(DecorNewDay_Postfix));
            DupeLifeFeature.Patch(AccessTools.Method(typeof(RanchStation.Instance), nameof(RanchStation.Instance.RanchCreature)),
                "RanchStation.RanchCreature", typeof(LifeHooks), prefix: nameof(RanchCreature_Prefix));
        }

        private static void BaseMinion_Postfix(GameObject __result)
        {
            AddRecord(__result);
            try
            {
                // Thriving's and Quick Study's skill-experience bonus needs the attribute on every Duplicant before effects are restored.
                if (LifeOptions.Fulfilment && LifePerks.SkillExperience != null && __result.TryGetComponent(out Modifiers modifiers)
                    && !modifiers.initialAttributes.Contains(LifePerks.SkillExperienceId))
                {
                    modifiers.initialAttributes.Add(LifePerks.SkillExperienceId);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("Life.Attribute", e);
            }
        }

        /// <summary>The colony's perk standing order: added while Fulfilment is on, else kept where a save holds one.</summary>
        private static void SaveGame_Postfix(SaveGame __instance)
        {
            try
            {
                if (LifeOptions.Fulfilment)
                {
                    __instance.gameObject.AddOrGet<LifeColony>();
                }
                else
                {
                    PrefabComponents.KeepIfSaved<LifeColony>(__instance.gameObject);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("Life.Colony", e);
            }
        }

        private static void StoredMinion_Postfix(GameObject __result) => AddRecord(__result);

        private static void AddRecord(GameObject prefab)
        {
            try
            {
                if (LifeRecord.Running)
                {
                    prefab.AddOrGet<LifeRecord>();
                }
                else
                {
                    PrefabComponents.KeepIfSaved<LifeRecord>(prefab);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("Life.Prefab", e);
            }
        }

        // ---- Per Duplicant ----

        /// <summary>Subscribes a spawned record to its Duplicant's events (they go with the object), and the colony's clock once.</summary>
        public static void Subscribe(LifeRecord r)
        {
            try
            {
                r.Subscribe(EffectAdded, OnEffectAdded, r);
                r.Subscribe(StartedTalking, OnStartedTalking, r);
                r.Subscribe(SleepDisturbedByLight, (c, _) => ((LifeRecord)c).NoteWoken(LifeEvent.WokenByLight), r);
                r.Subscribe(SleepDisturbedByCold, (c, _) => ((LifeRecord)c).NoteWoken(LifeEvent.WokenByCold), r);
                r.Subscribe(SleepDisturbedByNoise, (c, _) => ((LifeRecord)c).NoteWoken(LifeEvent.WokenByNoise), r);
                r.Subscribe(SleepDisturbedByMovement, (c, _) => ((LifeRecord)c).NoteWoken(LifeEvent.WokenByClimber), r);
                // Afraid of the dark (Night Light trait) is rare: it spoils the night but is no event of its own.
                r.Subscribe(SleepDisturbedByFearOfDark, (c, _) => ((LifeRecord)c).NoteWoken(LifeEvent.WokenByLight), r);
                r.Subscribe(SleepFinished, OnSleepFinished, r);
                r.Subscribe(LevelUp, (c, _) => ((LifeRecord)c).Add(LifeEvent.LevelUp), r);
                r.Subscribe(Stressed, (c, _) => ((LifeRecord)c).Add(LifeEvent.Stressed), r);
                r.Subscribe(CatchyTune, (c, _) => ((LifeRecord)c).Add(LifeEvent.Cheered), r);
                r.Subscribe(EatCompleteEater, OnAte, r);
                EnsureColonyEvents();
            }
            catch (Exception e)
            {
                Log.WarnOnce("Life.Subscribe", e);
            }
        }

        /// <summary>A record going away leaves the lists of diners and workers.</summary>
        public static void Forget(LifeRecord r)
        {
            seated.RemoveAll(d => d.Record == r);
            working.RemoveAll(w => w.Record == r);
            atTable.Remove(r);
        }

        private static void EnsureColonyEvents()
        {
            if (GameClock.Instance != null && clock != GameClock.Instance)
            {
                clock = GameClock.Instance;
                clock.Subscribe(NewDay, OnNewDay);
                // A new colony: the lists of the last one point at destroyed objects.
                seated.Clear();
                working.Clear();
                atTable.Clear();
            }
            if (Game.Instance != null && game != Game.Instance)
            {
                game = Game.Instance;
                game.Subscribe(SkillPointAquired, OnSkillPoint);
            }
        }

        private static Dictionary<HashedString, LifeEvent> EffectEvents()
        {
            if (effectEvents != null)
            {
                return effectEvents;
            }
            effectEvents = new Dictionary<HashedString, LifeEvent>
            {
                { "Socialized", LifeEvent.Socialised },
                { "WarmTouch", LifeEvent.WarmedUp },
                { "SmelledFlowers", LifeEvent.SmelledFlowers },
                { "CommunalDining", LifeEvent.AteTogether },
                { "MessTableSalt", LifeEvent.SaltedMeal },
                { "WorkEncouraged", LifeEvent.Encouraged },
                { "SawSparkleStreaker", LifeEvent.Cheered },
                { "TelephoneChat", LifeEvent.PhoneChat },
                { "TelephoneLongDistance", LifeEvent.PhoneChat },
                { "TelephoneBabble", LifeEvent.PhoneChat },
                { "NewCrewArrival", LifeEvent.NewCrew },
                { "StarryEyed", LifeEvent.StarryEyed },
                { "ColdAir", LifeEvent.TooCold },
                { "WarmAir", LifeEvent.TooHot },
                { "WetFeet", LifeEvent.WetFeet },
                { "SoakingWet", LifeEvent.WetFeet },
                { "RecentlySlippedTracker", LifeEvent.Slipped },
                { "PoppedEarDrums", LifeEvent.PoppedEardrums },
                { "ContaminatedLungs", LifeEvent.PollutedAir },
                { "MinorIrritation", LifeEvent.EyeIrritation },
                { "MajorIrritation", LifeEvent.EyeIrritation },
                { "FullBladder", LifeEvent.FullBladder },
                { "SoiledSuit", LifeEvent.SoiledSuit },
                { "SmelledStinky", LifeEvent.SmelledStinky },
                { "NoLubricationMinor", LifeEvent.LowOnOil },
                { "NoLubricationMajor", LifeEvent.LowOnOil },
                { "GunkSick", LifeEvent.GunkTrouble },
                { "BionicWaterStress", LifeEvent.WaterDamage },
                { "DupeMosquitoBite", LifeEvent.MosquitoBite },
            };
            return effectEvents;
        }

        private static void OnEffectAdded(object context, object data)
        {
            try
            {
                if (!LifeRecord.Running || !(data is Effect effect))
                {
                    return;
                }
                LifeRecord r = (LifeRecord)context;
                if (EffectEvents().TryGetValue(effect.IdHash, out LifeEvent e))
                {
                    r.Add(e);
                }
                else if (PastimeBuildings.ContainsKey(effect.Id))
                {
                    r.NotePastime(effect.Id);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("Life.EffectAdded", e);
            }
        }

        /// <summary>
        /// Each member of a conversation hears each line (data: StartedTalkingEvent with the talker and "happy" or
        /// "unhappy"); a greeting sends the other Duplicant itself, to both.
        /// </summary>
        private static void OnStartedTalking(object context, object data)
        {
            try
            {
                if (!LifeRecord.Running)
                {
                    return;
                }
                LifeRecord r = (LifeRecord)context;
                if (data is ConversationManager.StartedTalkingEvent line)
                {
                    // A quarrel at a water cooler is its own event (Argued), not a chat.
                    if (line.talker != null && line.talker != r.gameObject && line.talker.HasTag(GameTags.BaseMinion)
                        && !Social.Competition.Quarrelling(line.talker.transform, r))
                    {
                        r.Add(line.anim == "happy" ? LifeEvent.GoodChat : LifeEvent.Disagreement, line.talker);
                    }
                }
                else if (data is MinionIdentity other && other.gameObject != r.gameObject)
                {
                    r.Add(LifeEvent.Greeted, other.gameObject);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("Life.StartedTalking", e);
            }
        }

        private static void OnSleepFinished(object context, object data)
        {
            try
            {
                if (!LifeRecord.Running)
                {
                    return;
                }
                LifeRecord r = (LifeRecord)context;
                AmountInstance stamina = Db.Get().Amounts.Stamina.Lookup(r.gameObject);
                r.NoteSleepFinished(stamina == null || stamina.value >= RestedStamina);
            }
            catch (Exception e)
            {
                Log.WarnOnce("Life.SleepFinished", e);
            }
        }

        /// <summary>A finished meal (data: the Edible): quality as the game rates it for this eater, and whether it was at a table.</summary>
        private static void OnAte(object context, object data)
        {
            try
            {
                if (!LifeRecord.Running || !(data is Edible edible))
                {
                    return;
                }
                LifeRecord r = (LifeRecord)context;
                AttributeInstance expectation = Db.Get().Attributes.FoodExpectation.Lookup(r.gameObject);
                int quality = edible.FoodInfo.Quality + (expectation != null ? Mathf.RoundToInt(expectation.GetTotalValue()) : 0);
                bool table = atTable.Remove(r);
                r.NoteMeal(edible.PrefabID().Name, quality, table);
            }
            catch (Exception e)
            {
                Log.WarnOnce("Life.Ate", e);
            }
        }

        // ---- Colony ----

        /// <summary>
        /// A new cycle: every record closes its day on the next frame, so the game's own NewDay work (yesterday's decor)
        /// lands in the day it belongs to first.
        /// </summary>
        private static void OnNewDay(object data)
        {
            try
            {
                if (LifeRecord.Running && GameScheduler.Instance != null)
                {
                    GameScheduler.Instance.ScheduleNextGameTick("DupeLife.CloseDay", CloseDays);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("Life.NewDay", e);
            }
        }

        private static void CloseDays(object data)
        {
            try
            {
                IReadOnlyList<LifeRecord> live = LifeRecord.Live;
                for (int i = 0; i < live.Count; i++)
                {
                    if (live[i] != null)
                    {
                        live[i].RollIfNewDay();
                    }
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("Life.CloseDays", e);
            }
        }

        private static void OnSkillPoint(object data)
        {
            if (data is MinionResume resume)
            {
                Guard("SkillPoint", () => LifeRecord.Note(resume.gameObject, LifeEvent.SkillPoint));
            }
        }

        /// <summary>A moment from the social ledger's presence check and hooks (Social part on).</summary>
        public static void OnMoment(MinionIdentity x, MinionIdentity y, MomentKind kind, MinionIdentity actor)
        {
            if (!LifeRecord.Running || x == null || y == null)
            {
                return;
            }
            try
            {
                switch (kind)
                {
                    case MomentKind.SharedMeal:
                        LifeRecord.Note(x.gameObject, LifeEvent.AteTogether, y.gameObject);
                        LifeRecord.Note(y.gameObject, LifeEvent.AteTogether, x.gameObject);
                        break;
                    case MomentKind.SharedBreak:
                    case MomentKind.Partied:
                        LifeRecord.Note(x.gameObject, LifeEvent.BreakTogether, y.gameObject);
                        LifeRecord.Note(y.gameObject, LifeEvent.BreakTogether, x.gameObject);
                        break;
                    case MomentKind.FlewTogether:
                        LifeRecord.Note(x.gameObject, LifeEvent.FlewTogether, y.gameObject);
                        LifeRecord.Note(y.gameObject, LifeEvent.FlewTogether, x.gameObject);
                        break;
                    case MomentKind.PhoneChat:
                    case MomentKind.LongDistance:
                        LifeRecord.Note(x.gameObject, LifeEvent.PhoneChat, y.gameObject);
                        LifeRecord.Note(y.gameObject, LifeEvent.PhoneChat, x.gameObject);
                        break;
                    case MomentKind.Balloon:
                        MinionIdentity receiver = actor == x ? y : x;
                        LifeRecord.Note(receiver.gameObject, LifeEvent.Cheered, actor != null ? actor.gameObject : null);
                        break;
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("Life.Moment", e);
            }
        }

        // ---- Postfixes ----

        /// <summary>Seated at a table: shares the meal with whoever eats in the same room now.</summary>
        private static void OnEnterMessStation_Postfix(GameObject messStation, GameObject diner)
        {
            try
            {
                LifeRecord r = LifeRecord.Running ? LifeRecord.Of(diner) : null;
                if (r == null || messStation == null)
                {
                    return;
                }
                atTable.Add(r);
                CavityInfo room = Game.Instance.roomProber.GetCavityForCell(Grid.PosToCell(messStation));
                Diner me = spareDiners.Count > 0 ? spareDiners.Pop() : new Diner();
                me.Record = r;
                me.Room = room;
                me.Company = false;
                for (int i = seated.Count - 1; i >= 0; i--)
                {
                    Diner other = seated[i];
                    if (other.Record == null)
                    {
                        seated.RemoveAt(i);
                        continue;
                    }
                    if (other.Record == r)
                    {
                        seated.RemoveAt(i);
                        spareDiners.Push(other);
                        continue;
                    }
                    if (room != null && other.Room == room)
                    {
                        r.Add(LifeEvent.AteTogether, other.Record.gameObject);
                        other.Record.Add(LifeEvent.AteTogether, r.gameObject);
                        me.Company = true;
                        other.Company = true;
                    }
                }
                seated.Add(me);
            }
            catch (Exception e)
            {
                Log.WarnOnce("Life.EnterMessStation", e);
            }
        }

        /// <summary>Got up from the table: nobody shared the meal means they ate alone.</summary>
        private static void OnExitMessStation_Postfix(GameObject diner)
        {
            try
            {
                for (int i = seated.Count - 1; i >= 0; i--)
                {
                    Diner d = seated[i];
                    if (d.Record == null || d.Record.gameObject == diner)
                    {
                        seated.RemoveAt(i);
                        if (d.Record != null && !d.Company && LifeRecord.Running)
                        {
                            d.Record.Add(LifeEvent.AteAlone);
                        }
                        d.Record = null;
                        d.Room = null;
                        spareDiners.Push(d);
                    }
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("Life.ExitMessStation", e);
            }
        }

        /// <summary>A room gave its effects (bed, table, toilet, park sign): which room it was is the event.</summary>
        private static void TriggerRoomEffects_Postfix(RoomType __instance, Effects target, ref List<EffectInstance> result)
        {
            try
            {
                if (result == null || target == null || !LifeRecord.Running)
                {
                    return;
                }
                Database.RoomTypes types = Db.Get().RoomTypes;
                LifeEvent e;
                if (__instance == types.PrivateBedroom) e = LifeEvent.SleptInPrivateBedroom;
                else if (__instance == types.Bedroom || __instance == types.Barracks) e = LifeEvent.SleptInBedroom;
                else if (__instance == types.GreatHall || __instance == types.BanquetHall) e = LifeEvent.AteInGreatHall;
                else if (__instance == types.MessHall) e = LifeEvent.AteInMessHall;
                else if (__instance == types.PlumbedBathroom) e = LifeEvent.UsedWashroom;
                else if (__instance == types.Latrine) e = LifeEvent.UsedLatrine;
                else if (__instance == types.Park || __instance == types.NatureReserve) e = LifeEvent.VisitedPark;
                else return;
                LifeRecord.Note(target.gameObject, e);
            }
            catch (Exception ex)
            {
                Log.WarnOnce("Life.RoomEffects", ex);
            }
        }

        /// <summary>Lay down in a bed: which bed, and whether it is a Comfy Bed.</summary>
        private static void BedAddEffects_Postfix(Bed __instance)
        {
            try
            {
                WorkerBase sleeper = __instance.targetWorker;
                LifeRecord r = LifeRecord.Running && sleeper != null ? LifeRecord.Of(sleeper) : null;
                if (r == null)
                {
                    return;
                }
                KPrefabID bed = __instance.GetComponent<KPrefabID>();
                r.NoteBed(bed.PrefabID().Name);
                if (bed.HasTag(RoomConstraints.ConstraintTags.LuxuryBedType))
                {
                    r.Add(LifeEvent.SleptInComfyBed);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("Life.Bed", e);
            }
        }

        /// <summary>Real work (skill or attribute training), not sleeping, eating or relaxing.</summary>
        private static bool IsWork(Workable w) => w.attributeConverter != null || !string.IsNullOrEmpty(w.skillExperienceSkillGroup);

        private static void CompleteWork_Postfix(Workable __instance, WorkerBase worker)
        {
            try
            {
                LifeRecord r = LifeRecord.Running && worker != null ? LifeRecord.Of(worker) : null;
                if (r == null)
                {
                    return;
                }
                switch (__instance)
                {
                    case Shower _: r.Add(LifeEvent.Showered); break;
                    case HandSanitizer.Work _:
                        r.NoteWashed();
                        r.Add(LifeEvent.WashedHands);
                        break;
                    case ToiletWorkableUse _: r.NoteToilet(__instance.PrefabID().Name); break;
                    case Harvestable _: r.Add(LifeEvent.Harvested); break;
                    case Tinkerable tinkerable: r.Add(tinkerable.addedEffect == "FarmTinker" ? LifeEvent.TendedPlants : LifeEvent.Tinkered); break;
                    case DoctorStationDoctorWorkable _: r.Add(LifeEvent.Doctored); break;
                    case MassageTable _: r.Add(LifeEvent.Massage); break;
                    case OilChangerWorkableUse _: r.Add(LifeEvent.FreshOil); break;
                    case GunkEmptierWorkable _: r.Add(LifeEvent.EmptiedGunk); break;
                    case ArtifactAnalysisStationWorkable _: r.Add(LifeEvent.AnalysedArtifact); break;
                    case ComplexFabricatorWorkable _:
                        if (CookingStations.Contains(__instance.PrefabID().Name))
                        {
                            r.Add(LifeEvent.Cooked);
                        }
                        break;
                    case Artable art:
                        Database.ArtableStage stage = art.CurrentStage != null ? Db.GetArtableStages().TryGet(art.CurrentStage) : null;
                        if (stage != null)
                        {
                            r.Add(stage.cheerOnComplete ? LifeEvent.FineArt : LifeEvent.DisappointingArt);
                        }
                        break;
                }
                if (!IsWork(__instance))
                {
                    return;
                }
                r.NoteWorkGroup(__instance.skillExperienceSkillGroup);
                if (__instance.lightEfficiencyBonus)
                {
                    int cell = Grid.PosToCell(worker);
                    if (Grid.IsValidCell(cell))
                    {
                        r.NoteWork(Grid.LightIntensity[cell] > TUNING.DUPLICANTSTATS.STANDARD.Light.NO_LIGHT);
                    }
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("Life.CompleteWork", e);
            }
        }

        /// <summary>
        /// Started work: anyone already working a few cells away works side by side with them. Research and work in one
        /// of their interests are counted here: much of it never completes (a research station's work time is endless,
        /// operating a generator or a machine runs until the Duplicant is called away).
        /// </summary>
        private static void StartWork_Postfix(Workable __instance, WorkerBase worker_to_start)
        {
            try
            {
                LifeRecord r = LifeRecord.Running && worker_to_start != null && IsWork(__instance) ? LifeRecord.Of(worker_to_start) : null;
                if (r == null)
                {
                    return;
                }
                string group = __instance.skillExperienceSkillGroup;
                if (group == ResearchGroup)
                {
                    r.Add(LifeEvent.Researched);
                    r.NoteWorkGroup(ResearchGroup);
                }
                if (!string.IsNullOrEmpty(group) && worker_to_start.TryGetComponent(out MinionResume resume)
                    && resume.AptitudeBySkillGroup.TryGetValue(new HashedString(group), out float aptitude) && aptitude > 0f)
                {
                    r.Add(LifeEvent.WorkedInInterest);
                }
                int cell = Grid.PosToCell(worker_to_start);
                if (!Grid.IsValidCell(cell))
                {
                    return;
                }
                int world = Grid.WorldIdx[cell];
                Grid.CellToXY(cell, out int x, out int y);
                Worker me = null;
                for (int i = working.Count - 1; i >= 0; i--)
                {
                    Worker w = working[i];
                    if (w.Record == null)
                    {
                        working.RemoveAt(i);
                        continue;
                    }
                    if (w.Record == r)
                    {
                        me = w;
                        continue;
                    }
                    Grid.CellToXY(w.Cell, out int wx, out int wy);
                    if (w.World == world && Math.Abs(wx - x) <= Tuning.NearCells && Math.Abs(wy - y) <= Tuning.NearRows)
                    {
                        r.Add(LifeEvent.WorkedSideBySide, w.Record.gameObject);
                        w.Record.Add(LifeEvent.WorkedSideBySide, r.gameObject);
                    }
                }
                if (me == null)
                {
                    me = spareWorkers.Count > 0 ? spareWorkers.Pop() : new Worker();
                    me.Record = r;
                    working.Add(me);
                }
                me.Cell = cell;
                me.World = world;
            }
            catch (Exception e)
            {
                Log.WarnOnce("Life.StartWork", e);
            }
        }

        private static void StopWork_Postfix(WorkerBase workerToStop)
        {
            try
            {
                if (workerToStop == null || working.Count == 0)
                {
                    return;
                }
                for (int i = working.Count - 1; i >= 0; i--)
                {
                    Worker w = working[i];
                    if (w.Record == null || w.Record.gameObject == workerToStop.gameObject)
                    {
                        working.RemoveAt(i);
                        w.Record = null;
                        spareWorkers.Push(w);
                    }
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("Life.StopWork", e);
            }
        }

        /// <summary>
        /// A passer-by reacted to a stressed Duplicant with concern: the stressed one was comforted, the passer-by
        /// comforted someone, and a Comforter takes some of the stress away.
        /// </summary>
        private static void ReactableBegin_Postfix(Reactable __instance, GameObject reactor)
        {
            try
            {
                if (LifeRecord.Running && __instance.id == StressConcern && reactor != null && __instance.gameObject != null
                    && reactor != __instance.gameObject && reactor.HasTag(GameTags.BaseMinion))
                {
                    Comfort(__instance.gameObject, reactor);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("Life.Reactable", e);
            }
        }

        /// <summary>A Duplicant showed concern for a stressed one.</summary>
        public static void Comfort(GameObject stressed, GameObject comforter)
        {
            LifeRecord.Note(stressed, LifeEvent.Comforted, comforter);
            LifeRecord.Note(comforter, LifeEvent.ComfortedSomeone, stressed);
            if (LifeOptions.Fulfilment && comforter.HasTag(LifePerks.ComforterTag))
            {
                Db.Get().Amounts.Stress.Lookup(stressed)?.ApplyDelta(-LifePerks.ComforterStress);
            }
        }

        private static void MasterSkill_Postfix(MinionResume __instance)
        {
            Guard("MasterSkill", () => LifeRecord.Note(__instance.gameObject, LifeEvent.LearnedSkill));
        }

        /// <summary>
        /// The game rates yesterday's decor at NewDay (its average plus the Duplicant's decor expectation, against its
        /// table of effects): the same rating is the closing day's decor event.
        /// </summary>
        private static void DecorNewDay_Postfix(DecorMonitor.Instance __instance)
        {
            try
            {
                LifeRecord r = LifeRecord.Running ? LifeRecord.Of(__instance.gameObject) : null;
                if (r == null)
                {
                    return;
                }
                AttributeInstance expectation = Db.Get().Attributes.DecorExpectation.Lookup(__instance.gameObject);
                float rating = __instance.GetYesterdaysAverageDecor() + (expectation != null ? expectation.GetTotalValue() : 0f);
                foreach (KeyValuePair<float, string> step in __instance.effectLookup)
                {
                    if (rating < step.Key)
                    {
                        if (step.Value == "DecorMinus1")
                        {
                            r.AddToClosingDay(LifeEvent.DullDecor);
                        }
                        else if (step.Value != "Decor0" && step.Value != "Decor1")
                        {
                            r.AddToClosingDay(LifeEvent.PleasantDecor);
                        }
                        break;
                    }
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("Life.Decor", e);
            }
        }

        private static void RanchCreature_Prefix(RanchStation.Instance __instance)
        {
            try
            {
                if (LifeRecord.Running && !__instance.activeRanchable.IsNullOrStopped() && __instance.rancher != null)
                {
                    LifeRecord.Note(__instance.rancher.gameObject, LifeEvent.GroomedCritter);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("Life.Ranch", e);
            }
        }

        private static void Guard(string what, System.Action action)
        {
            try
            {
                if (LifeRecord.Running)
                {
                    action();
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("Life." + what, e);
            }
        }
    }
}
