using System;
using HarmonyLib;
using GravitasToolkit.Core;

namespace GravitasToolkit.Features
{
    /// <summary>
    /// Jorge, the Duplicant of the Mysterious Hermit story trait, knows Mechatronics Engineering from the start. The skill
    /// is granted like the game's own skill-granting traits do it (no skill point, no morale need, saved by the game) and
    /// stays when the option is turned off.
    /// Jorge's Charismatic trait also works in conversations, as its description says. The game sends it each line spoken as
    /// a StartedTalkingEvent, but the trait only reads a Duplicant (what a greeting in passing sends) and ignores the rest.
    /// The odds stay the game's: 1 % per line for each Duplicant concerned to be Overjoyed.
    /// </summary>
    [FeatureInfo(FeatureCategory.Duplicants, "sprite:dreamIcon_Jorge|sprite:hat_role_engineering1", Tags = FeatureTags.ChangesBalance)]
    internal sealed class JorgeEngineer : Feature
    {
        private const string SkillId = "Engineering1";

        private static readonly HashedString jorge = LonelyMinionConfig.PERSONALITY_ID;

        private static JorgeEngineer instance;

        public JorgeEngineer()
        {
            instance = this;
        }

        public override string Id => "JorgeEngineer";

        public override bool IsWanted(Options options) => options.JorgeEngineer;

        protected override void InstallPatches()
        {
            // A new Duplicant spawns first and is told who it is after; one from a save knows at its spawn.
            Postfix(AccessTools.Method(typeof(MinionStartingStats), nameof(MinionStartingStats.Apply)), nameof(MinionStartingStats_Apply_Postfix), "MinionStartingStats.Apply");
            Postfix(AccessTools.Method(typeof(MinionResume), nameof(MinionResume.OnSpawn)), nameof(MinionResume_OnSpawn_Postfix), "MinionResume.OnSpawn");
            Postfix(AccessTools.Method(typeof(ConversationManager), nameof(ConversationManager.DoTalking)), nameof(DoTalking_Postfix), "ConversationManager.DoTalking");
        }

        protected override void OnActiveChanged()
        {
            if (!Active)
            {
                return;
            }
            foreach (MinionIdentity dupe in Components.LiveMinionIdentities.Items)
            {
                if (dupe != null && dupe.TryGetComponent(out MinionResume resume))
                {
                    Teach(resume);
                }
            }
        }

        private static void MinionStartingStats_Apply_Postfix(UnityEngine.GameObject go)
        {
            if (instance.Active && go.TryGetComponent(out MinionResume resume))
            {
                TryTeach(resume);
            }
        }

        private static void MinionResume_OnSpawn_Postfix(MinionResume __instance)
        {
            if (instance.Active)
            {
                TryTeach(__instance);
            }
        }

        /// <summary>A line the Charismatic one speaks counts for everyone in the conversation, a line heard for its speaker.</summary>
        private static void DoTalking_Postfix(Conversation conversation, MinionIdentity new_speaker, bool __result)
        {
            try
            {
                if (!instance.Active || !__result)
                {
                    return;
                }
                foreach (MinionIdentity dupe in conversation.minions)
                {
                    if (dupe == null || !dupe.TryGetComponent(out Chatty charismatic))
                    {
                        continue;
                    }
                    foreach (MinionIdentity other in conversation.minions)
                    {
                        if (other != null && other != dupe && (dupe == new_speaker || other == new_speaker))
                        {
                            charismatic.conversationPartners.Add(other);
                        }
                    }
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("JorgeEngineer.Talk", e);
            }
        }

        private static void TryTeach(MinionResume resume)
        {
            try
            {
                Teach(resume);
            }
            catch (Exception e)
            {
                Log.WarnOnce("JorgeEngineer.Teach", e);
            }
        }

        private static void Teach(MinionResume resume)
        {
            if (resume.TryGetComponent(out MinionIdentity dupe) && dupe.personalityResourceId == jorge)
            {
                resume.GrantSkill(SkillId);
            }
        }
    }
}
