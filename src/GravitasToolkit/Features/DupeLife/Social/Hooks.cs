using System;
using System.Collections.Generic;
using HarmonyLib;
using Klei.AI;
using UnityEngine;

namespace GravitasToolkit.Features.DupeLife.Social
{
    /// <summary>
    /// Where the game tells us what happens between Duplicants. Postfixes only; each body returns early without a
    /// ledger and never throws into the game.
    /// </summary>
    internal static class Hooks
    {
        private const int StartedTalking = -594200555;
        private const int Died = 1623392196;
        private const int SleepDisturbedByNoise = 1621815900;
        /// <summary>Stinky.Emit's reach: 1.5 tiles, squared.</summary>
        private const float StinkyRangeSq = 2.25f;

        /// <summary>
        /// The ledger on the colony's SaveGame object, installed whatever the Social option: on, it is added; off, it is
        /// only kept where a save holds one (inert: <see cref="SocialLedger"/> does nothing while Social is off).
        /// </summary>
        public static void InstallLedger()
        {
            DupeLifeFeature.Patch(AccessTools.Method(typeof(SaveGame), "OnPrefabInit"), "SaveGame.OnPrefabInit", typeof(Hooks),
                postfix: nameof(SaveGame_OnPrefabInit_Postfix));
        }

        public static void Install()
        {
            DupeLifeFeature.Patch(AccessTools.Method(typeof(MinionIdentity), "OnSpawn"), "MinionIdentity.OnSpawn", typeof(Hooks),
                postfix: nameof(MinionIdentity_OnSpawn_Postfix));
            DupeLifeFeature.Patch(AccessTools.Method(typeof(BansheeChore.StatesInstance), nameof(BansheeChore.StatesInstance.BotherAudience)),
                "BansheeChore.BotherAudience", typeof(Hooks), prefix: nameof(BotherAudience_Prefix), postfix: nameof(BotherAudience_Postfix));
            DupeLifeFeature.Patch(AccessTools.Method(typeof(StressShockChore.StatesInstance), nameof(StressShockChore.StatesInstance.ShockUpdate200)),
                "StressShockChore.ShockUpdate200", typeof(Hooks), postfix: nameof(ShockUpdate200_Postfix));
            DupeLifeFeature.Patch(AccessTools.Method(typeof(GetBalloonWorkable), "OnCompleteWork"), "GetBalloonWorkable.OnCompleteWork",
                typeof(Hooks), postfix: nameof(GetBalloon_Postfix));
            DupeLifeFeature.Patch(AccessTools.Method(typeof(TelephoneCallerWorkable), "OnCompleteWork"), "TelephoneCallerWorkable.OnCompleteWork",
                typeof(Hooks), postfix: nameof(Telephone_Postfix));
            DupeLifeFeature.Patch(AccessTools.Method(typeof(StandardWorker), "GetReactionEffect"), "StandardWorker.GetReactionEffect",
                typeof(Hooks), postfix: nameof(WorkEncouraged_Postfix));
            DupeLifeFeature.Patch(AccessTools.Method(typeof(LadderBed.Instance), "OnMoverChanged"), "LadderBed.OnMoverChanged",
                typeof(Hooks), postfix: nameof(LadderBedMover_Postfix));
            DupeLifeFeature.Patch(AccessTools.Method(typeof(Stinky), "Emit"), "Stinky.Emit", typeof(Hooks), postfix: nameof(StinkyEmit_Postfix));
        }

        private static void SaveGame_OnPrefabInit_Postfix(SaveGame __instance)
        {
            try
            {
                if (LifeOptions.Social)
                {
                    __instance.gameObject.AddOrGet<SocialLedger>();
                }
                else
                {
                    PrefabComponents.KeepIfSaved<SocialLedger>(__instance.gameObject);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("Hooks.SaveGame", e);
            }
        }

        private static void MinionIdentity_OnSpawn_Postfix(MinionIdentity __instance)
        {
            try
            {
                MinionIdentity self = __instance;
                self.Subscribe(StartedTalking, data => OnStartedTalking(self, data));
                self.Subscribe(Died, _ => Guard("Died", () => SocialLedger.Instance?.OnDied(self)));
                self.Subscribe(SleepDisturbedByNoise, data => OnWokenUp(self, data));
            }
            catch (Exception e)
            {
                Log.WarnOnce("Hooks.MinionSpawn", e);
            }
        }

        /// <summary>
        /// Every member of a conversation hears each line (data: StartedTalkingEvent, the talker and "happy" or "unhappy");
        /// a greeting sends the other Duplicant itself, to both of them.
        /// </summary>
        private static void OnStartedTalking(MinionIdentity listener, object data)
        {
            try
            {
                SocialLedger ledger = SocialLedger.Instance;
                if (ledger == null)
                {
                    return;
                }
                if (data is ConversationManager.StartedTalkingEvent line)
                {
                    if (line.talker != null && line.talker != listener.gameObject && line.talker.TryGetComponent(out MinionIdentity talker))
                    {
                        // Quarrelling at a water cooler, their first line is the argument and every line a disagreement.
                        bool quarrel = Competition.OnLine(talker, listener);
                        ledger.OnChatLine(talker, listener, line.anim == "happy" && !quarrel, 1f);
                    }
                }
                else if (data is MinionIdentity other && other != listener)
                {
                    // Both get the event: half a greeting each.
                    ledger.OnChatLine(other, listener, true, Tuning.GreetingWeight * 0.5f);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("Hooks.StartedTalking", e);
            }
        }

        /// <summary>
        /// A noise woke a sleeper (data: the noisy Duplicant). The game's three sources tell themselves apart by the
        /// emitter: a snorer is asleep (Snorer), a Banshee is on her wail chore (counted as WailedAt instead), anyone else
        /// sneezed (SneezeMonitor).
        /// </summary>
        private static void OnWokenUp(MinionIdentity sleeper, object data)
        {
            try
            {
                SocialLedger ledger = SocialLedger.Instance;
                if (ledger == null || !(data is GameObject source) || !source.TryGetComponent(out MinionIdentity noisy) || noisy == sleeper)
                {
                    return;
                }
                StaminaMonitor.Instance stamina = noisy.GetSMI<StaminaMonitor.Instance>();
                if (stamina != null && stamina.IsSleeping())
                {
                    ledger.AddMoment(noisy, sleeper, MomentKind.WokenBySnore, noisy);
                }
                else if (!(noisy.TryGetComponent(out ChoreDriver driver) && driver.GetCurrentChore() is BansheeChore))
                {
                    ledger.AddMoment(noisy, sleeper, MomentKind.WokenBySneeze, noisy);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("Hooks.WokenUp", e);
            }
        }

        /// <summary>
        /// A Duplicant climbed past an occupied ladder bed: the game wakes its sleeper (SleepDisturbedByMovement, which
        /// carries no data), so the same test names the climber.
        /// </summary>
        private static void LadderBedMover_Postfix(LadderBed.Instance __instance, object obj)
        {
            try
            {
                WorkerBase sleeper = __instance.m_sleepable != null ? __instance.m_sleepable.worker : null;
                if (SocialLedger.Instance == null || sleeper == null || !(obj is Pickupable mover) || mover.gameObject == sleeper.gameObject
                    || !mover.KPrefabID.HasTag(GameTags.BaseMinion) || !mover.TryGetComponent(out Navigator navigator)
                    || navigator.CurrentNavType != NavType.Ladder)
                {
                    return;
                }
                if (mover.TryGetComponent(out MinionIdentity climber) && sleeper.TryGetComponent(out MinionIdentity woken))
                {
                    SocialLedger.Instance.AddMoment(climber, woken, MomentKind.WokenByClimber, climber);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("Hooks.LadderBed", e);
            }
        }

        /// <summary>A Stinky Duplicant's puff (data: the Stinky one): the game gives SmelledStinky to everyone within 1.5 tiles.</summary>
        private static void StinkyEmit_Postfix(object data)
        {
            try
            {
                if (SocialLedger.Instance == null || !(data is GameObject go) || !go.TryGetComponent(out MinionIdentity stinky))
                {
                    return;
                }
                Vector2 at = go.transform.GetPosition();
                foreach (MinionIdentity m in Components.LiveMinionIdentities.Items)
                {
                    if (m != null && m != stinky && Vector2.SqrMagnitude(at - (Vector2)m.transform.GetPosition()) <= StinkyRangeSq)
                    {
                        SocialLedger.Instance.AddMoment(stinky, m, MomentKind.SmelledStinky, stinky);
                    }
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("Hooks.Stinky", e);
            }
        }

        // ---- Banshee wail: who got WailedAt during this tick ----

        private static readonly List<MinionIdentity> notYetWailedAt = new List<MinionIdentity>();

        /// <summary>Called when a colony is left (its objects go without OnCleanUp).</summary>
        internal static void ForgetColony()
        {
            notYetWailedAt.Clear();
        }

        private static void BotherAudience_Prefix()
        {
            try
            {
                notYetWailedAt.Clear();
                if (SocialLedger.Instance == null)
                {
                    return;
                }
                foreach (MinionIdentity m in Components.LiveMinionIdentities.Items)
                {
                    if (m != null && m.TryGetComponent(out Effects e) && !e.HasEffect("WailedAt"))
                    {
                        notYetWailedAt.Add(m);
                    }
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("Hooks.Banshee", e);
            }
        }

        private static void BotherAudience_Postfix(BansheeChore.StatesInstance __instance)
        {
            try
            {
                if (SocialLedger.Instance == null || notYetWailedAt.Count == 0 || !__instance.master.gameObject.TryGetComponent(out MinionIdentity banshee))
                {
                    return;
                }
                foreach (MinionIdentity m in notYetWailedAt)
                {
                    if (m != null && m != banshee && m.TryGetComponent(out Effects e) && e.HasEffect("WailedAt"))
                    {
                        SocialLedger.Instance.AddMoment(banshee, m, MomentKind.WailedAt, banshee);
                    }
                }
                notYetWailedAt.Clear();
            }
            catch (Exception e)
            {
                Log.WarnOnce("Hooks.Banshee", e);
            }
        }

        private static void ShockUpdate200_Postfix(StressShockChore.StatesInstance smi)
        {
            try
            {
                if (SocialLedger.Instance == null)
                {
                    return;
                }
                GameObject target = smi.sm.beamTarget.Get(smi);
                GameObject shocker = smi.sm.shocker.Get(smi);
                if (target != null && shocker != null && target != shocker && target.TryGetComponent(out MinionIdentity victim)
                    && shocker.TryGetComponent(out MinionIdentity zapper))
                {
                    SocialLedger.Instance.AddMoment(zapper, victim, MomentKind.Zapped, zapper);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("Hooks.Shock", e);
            }
        }

        private static void GetBalloon_Postfix(GetBalloonWorkable __instance, WorkerBase worker)
        {
            try
            {
                GameObject artistGo = __instance.balloonArtist?.balloonArtist;
                if (SocialLedger.Instance != null && worker != null && artistGo != null && worker.TryGetComponent(out MinionIdentity receiver)
                    && artistGo.TryGetComponent(out MinionIdentity artist) && artist != receiver)
                {
                    SocialLedger.Instance.AddMoment(artist, receiver, MomentKind.Balloon, artist);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("Hooks.Balloon", e);
            }
        }

        /// <summary>A finished call that someone answered: a moment with whoever is on the other phones.</summary>
        private static void Telephone_Postfix(TelephoneCallerWorkable __instance, WorkerBase worker)
        {
            try
            {
                Telephone phone = __instance.telephone;
                if (SocialLedger.Instance == null || phone == null || worker == null || !worker.TryGetComponent(out MinionIdentity caller))
                {
                    return;
                }
                bool longDistance = phone.HasTag(GameTags.LongDistanceCall);
                if (!longDistance && !phone.wasAnswered)
                {
                    return;
                }
                foreach (Telephone other in Components.Telephones.Items)
                {
                    if (other == null || other == phone || !other.isInUse || !other.TryGetComponent(out TelephoneCallerWorkable workable))
                    {
                        continue;
                    }
                    if (workable.worker != null && workable.worker.TryGetComponent(out MinionIdentity callee) && callee != caller)
                    {
                        SocialLedger.Instance.AddMoment(caller, callee, longDistance ? MomentKind.LongDistance : MomentKind.PhoneChat);
                    }
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("Hooks.Telephone", e);
            }
        }

        /// <summary>A passer-by gave a working Duplicant the thumbs-up.</summary>
        private static void WorkEncouraged_Postfix(StandardWorker __instance, GameObject reactor)
        {
            try
            {
                if (SocialLedger.Instance != null && reactor != null && reactor.TryGetComponent(out MinionIdentity cheerer)
                    && __instance.TryGetComponent(out MinionIdentity worker) && cheerer != worker)
                {
                    SocialLedger.Instance.AddMoment(cheerer, worker, MomentKind.WorkEncouraged, cheerer);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("Hooks.WorkEncouraged", e);
            }
        }

        private static void Guard(string what, System.Action action)
        {
            try
            {
                action();
            }
            catch (Exception e)
            {
                Log.WarnOnce("Hooks." + what, e);
            }
        }
    }
}
