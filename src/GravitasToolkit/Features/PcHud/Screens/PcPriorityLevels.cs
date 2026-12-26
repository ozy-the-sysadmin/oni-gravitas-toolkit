using System;
using System.Collections.Generic;
using UnityEngine;

namespace GravitasToolkit.Features.PcHud
{
    /// <summary>
    /// What the Priorities window reads and sets. A Duplicant has one level per errand type, the game's own. An asteroid
    /// has one too: setting it gives it to every Duplicant there now, and a new Duplicant starts with it. Moving later
    /// changes nothing. Until the first change the asteroids have no levels: new Duplicants get the game's, and the window
    /// shows those, or where they are Standard, what most Duplicants there have.
    /// </summary>
    internal static class PcPriorityLevels
    {
        public const int Standard = 3;
        public const int Highest = 5;
        private const float CheckSeconds = 0.5f;

        private static readonly List<GameObject> arrivals = new List<GameObject>();
        private static readonly List<ChoreGroup> errands = new List<ChoreGroup>();
        private static float nextCheck;

        /// <summary>The errand types the player can set, in the game's order.</summary>
        public static List<ChoreGroup> Errands
        {
            get
            {
                if (errands.Count == 0)
                {
                    foreach (ChoreGroup errand in Db.Get().ChoreGroups.resources)
                    {
                        if (errand.userPrioritizable)
                        {
                            errands.Add(errand);
                        }
                    }
                }
                return errands;
            }
        }

        /// <summary>Errand types no attribute makes faster: no skill to show.</summary>
        public static bool HasSkill(ChoreGroup errand)
        {
            Database.ChoreGroups all = Db.Get().ChoreGroups;
            return errand != all.LifeSupport && errand != all.Toggle;
        }

        public static ChoreConsumer Of(MinionIdentity who) => who.GetComponent<ChoreConsumer>();

        public static bool Can(MinionIdentity who, ChoreGroup errand) => !Of(who).IsChoreGroupDisabled(errand);

        public static int Level(MinionIdentity who, ChoreGroup errand) => Of(who).GetPersonalPriority(errand);

        public static int Skill(MinionIdentity who, ChoreGroup errand) => Of(who).GetAssociatedSkillLevel(errand);

        /// <summary>The asteroid's level.</summary>
        public static int Level(PcPlace place, ChoreGroup errand)
        {
            if (PcPriorityRules.Instance != null && PcPriorityRules.Instance.TryGet(place.World, errand.Id, out int level))
            {
                return level;
            }
            level = ((IPersonalPriorityManager)Immigration.Instance).GetPersonalPriority(errand);
            return level != Standard ? level : MostCommon(place.Crew, errand);
        }

        private static int MostCommon(List<MinionIdentity> crew, ChoreGroup errand)
        {
            int[] count = new int[Highest + 1];
            foreach (MinionIdentity who in crew)
            {
                if (Can(who, errand) && !arrivals.Contains(who.gameObject))
                {
                    count[Level(who, errand)]++;
                }
            }
            int best = Standard;
            for (int i = 0; i < count.Length; i++)
            {
                // As many: the one nearer to Standard.
                if (count[i] > count[best] || count[i] == count[best] && Mathf.Abs(i - Standard) < Mathf.Abs(best - Standard))
                {
                    best = i;
                }
            }
            return best;
        }

        /// <summary>Before the first change on an asteroid, its levels are written down: they must not follow its Duplicants from then on.</summary>
        public static void Keep(List<PcPlace> places)
        {
            PcPriorityRules rules = PcPriorityRules.Instance != null ? PcPriorityRules.Instance : SaveGame.Instance.gameObject.AddComponent<PcPriorityRules>();
            foreach (PcPlace place in places)
            {
                if (place.Crew.Count == 0 || rules.Knows(place.World))
                {
                    continue;
                }
                // Read all of them first: the first one written makes the asteroid known.
                List<int> levels = Errands.ConvertAll(errand => Level(place, errand));
                for (int i = 0; i < levels.Count; i++)
                {
                    rules.Set(place.World, Errands[i].Id, levels[i]);
                }
            }
        }

        public static void Set(MinionIdentity who, ChoreGroup errand, int level) => Of(who).SetPersonalPriority(errand, level);

        /// <summary>Sets the asteroid's level and that of every Duplicant there.</summary>
        public static void Set(PcPlace place, ChoreGroup errand, int level)
        {
            PcPriorityRules.Instance.Set(place.World, errand.Id, level);
            foreach (MinionIdentity who in place.Crew)
            {
                if (Can(who, errand))
                {
                    Set(who, errand, level);
                }
            }
        }

        public static System.Action Snapshot()
        {
            Dictionary<int, Dictionary<string, int>> rules = PcPriorityRules.Instance != null ? PcPriorityRules.Instance.Copy() : null;
            Dictionary<ChoreConsumer, int[]> levels = new Dictionary<ChoreConsumer, int[]>();
            foreach (MinionIdentity who in Components.LiveMinionIdentities.Items)
            {
                if (who != null)
                {
                    levels[Of(who)] = Errands.ConvertAll(errand => Level(who, errand)).ToArray();
                }
            }
            return () =>
            {
                if (PcPriorityRules.Instance != null && rules != null)
                {
                    PcPriorityRules.Instance.Restore(rules);
                }
                foreach (KeyValuePair<ChoreConsumer, int[]> of in levels)
                {
                    for (int i = 0; of.Key != null && i < of.Value.Length; i++)
                    {
                        if (of.Key.GetPersonalPriority(Errands[i]) != of.Value[i])
                        {
                            of.Key.SetPersonalPriority(Errands[i], of.Value[i]);
                        }
                    }
                }
            };
        }

        /// <summary>The game gave a new Duplicant its default levels; where they arrive is known a moment later.</summary>
        public static void Arrived(GameObject who)
        {
            if (!arrivals.Contains(who))
            {
                arrivals.Add(who);
            }
        }

        public static void Tick()
        {
            if (arrivals.Count > 0)
            {
                Welcome();
            }
            if (Time.unscaledTime >= nextCheck)
            {
                nextCheck = Time.unscaledTime + CheckSeconds;
                PcPriorityRules rules = PcPriorityRules.Instance;
                if (rules != null)
                {
                    rules.Prune();
                }
            }
        }

        private static void Welcome()
        {
            PcPriorityRules rules = PcPriorityRules.Instance;
            if (rules == null)
            {
                arrivals.Clear();
                return;
            }
            foreach (PcPlace place in PcPlaces.List(rules.Knows))
            {
                if (!rules.Knows(place.World))
                {
                    continue;
                }
                List<MinionIdentity> here = place.Crew.FindAll(who => arrivals.Contains(who.gameObject));
                if (here.Count == 0)
                {
                    continue;
                }
                List<int> levels = Errands.ConvertAll(errand => Level(place, errand));
                foreach (MinionIdentity who in here)
                {
                    for (int i = 0; i < levels.Count; i++)
                    {
                        Set(who, Errands[i], levels[i]);
                    }
                }
            }
            // The game may list a Duplicant only a frame after giving them its levels: they wait until then.
            arrivals.RemoveAll(who => who == null || Components.LiveMinionIdentities.Items.Contains(who.GetComponent<MinionIdentity>()));
        }

        public static void Forget()
        {
            arrivals.Clear();
            errands.Clear();
        }
    }
}
