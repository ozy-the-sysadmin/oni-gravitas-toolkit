using System;
using System.Collections.Generic;
using GravitasToolkit.Core;

namespace GravitasToolkit.Features.Loading
{
    /// <summary>
    /// The lines shown while loading. They describe nothing that is really happening; they are about
    /// the Duplicants. Lines with a name are built from the game's own data (the colony's Duplicants
    /// when one is loaded, otherwise any Duplicant the game knows) and from that Duplicant's stress
    /// and joy reactions, so they also fit Duplicants added by a DLC or another mod.
    /// Texts: STRINGS.GRAVITASTOOLKIT.LOADING_SCREEN.LINES.
    /// </summary>
    internal static class LoadingLines
    {
        /// <summary>A Duplicant a line can be about.</summary>
        internal struct Person
        {
            public string Name;
            public Personality Personality;
        }

        /// <summary>{0}: a line; the dots that end every line.</summary>
        private static LocString LineFormat = "{0}...";

        private static LocString General1 = "Counting Hatches. Losing count. Counting again";
        private static LocString General2 = "Untangling the ladders";
        private static LocString General3 = "Warming up the Printing Pod";
        private static LocString General4 = "Sweeping yesterday under the tiles";
        private static LocString General5 = "Explaining property lines to the Pips";
        private static LocString General6 = "Pressurising the awkward silence";
        private static LocString General7 = "Dusting the Neural Vacillator";
        private static LocString General8 = "Apologising to the Morbs";
        private static LocString General9 = "Negotiating with the Pufts";
        private static LocString General10 = "Reheating the Mush Bars";
        private static LocString General11 = "Convincing the oxygen to stay put";
        private static LocString General12 = "Misplacing a single grain of sand";
        private static LocString General13 = "Filing complaints about the decor";
        private static LocString General14 = "Checking the Outhouse. Regretting it";
        private static LocString General15 = "Calibrating the stress levels";
        private static LocString General16 = "Waking the Shove Voles, gently";
        private static LocString General17 = "Double-checking which pipe is the toilet one";
        private static LocString General18 = "Asking the Slicksters to tone it down";
        private static LocString General19 = "Hiding the good food at the back";
        private static LocString General20 = "Assigning everyone the same bed";
        private static LocString General21 = "Rounding the errands up to 'too many'";
        private static LocString General22 = "Pretending the last cycle went well";

        /// <summary>{0}: a Duplicant's name.</summary>
        private static LocString Named1 = "Waking {0} up. Again";
        private static LocString Named2 = "Explaining ladders to {0}";
        private static LocString Named3 = "Finding {0}'s other shoe";
        private static LocString Named4 = "Telling {0} it is not break time yet";
        private static LocString Named5 = "Assuring {0} the Printing Pod did not hurt";
        private static LocString Named6 = "Reminding {0} where the Lavatory is";
        private static LocString Named7 = "Letting {0} choose the next errand. It is digging";
        private static LocString Named8 = "Asking {0} to stop licking the Algae Terrarium";
        private static LocString Named9 = "Promising {0} a nicer bedroom. Eventually";
        private static LocString Named10 = "Counting {0}'s fingers. Close enough";

        // By stress reaction ({0}: the name).
        private static LocString StressAggressive1 = "Hiding the breakables from {0}";
        private static LocString StressAggressive2 = "Reinforcing the walls near {0}";
        private static LocString StressStressVomiter1 = "Handing {0} a mop, just in case";
        private static LocString StressStressVomiter2 = "Clearing a wide path around {0}";
        private static LocString StressUglyCrier1 = "Fetching tissues for {0}";
        private static LocString StressUglyCrier2 = "Telling {0} everything is fine. Mostly";
        private static LocString StressBingeEater1 = "Locking the pantry before {0} notices";
        private static LocString StressBingeEater2 = "Counting the Mush Bars {0} left. Zero";
        private static LocString StressBanshee1 = "Soundproofing {0}'s bedroom";
        private static LocString StressBanshee2 = "Handing out earplugs on behalf of {0}";
        private static LocString StressStressShocker1 = "Unplugging everything near {0}";

        // By overjoyed response ({0}: the name).
        private static LocString JoyBalloonArtist1 = "Inflating balloons for {0}";
        private static LocString JoySparkleStreaker1 = "Sweeping up {0}'s sparkles";
        private static LocString JoyStickerBomber1 = "Peeling {0}'s stickers off the generator";
        private static LocString JoySuperProductive1 = "Trying to keep up with {0}";
        private static LocString JoyHappySinger1 = "Tuning {0}'s singing voice. Failing";
        private static LocString JoyDataRainer1 = "Catching the data {0} rained";
        private static LocString JoyRoboDancer1 = "Oiling {0}'s dance moves";

        // The pools are read when lines are built, after any translation has loaded.
        private static string[] General => new string[]
        {
            General1, General2, General3, General4, General5, General6, General7, General8, General9, General10, General11, General12, General13, General14, General15, General16, General17, General18, General19, General20, General21, General22,
        };

        private static string[] Named => new string[]
        {
            Named1, Named2, Named3, Named4, Named5, Named6, Named7, Named8, Named9, Named10,
        };

        private static string[] ByStressTrait(string traitId)
        {
            switch (traitId)
            {
                case "Aggressive": return new string[] { StressAggressive1, StressAggressive2 };
                case "StressVomiter": return new string[] { StressStressVomiter1, StressStressVomiter2 };
                case "UglyCrier": return new string[] { StressUglyCrier1, StressUglyCrier2 };
                case "BingeEater": return new string[] { StressBingeEater1, StressBingeEater2 };
                case "Banshee": return new string[] { StressBanshee1, StressBanshee2 };
                case "StressShocker": return new string[] { StressStressShocker1 };
                default: return null;
            }
        }

        private static string[] ByJoyTrait(string traitId)
        {
            switch (traitId)
            {
                case "BalloonArtist": return new string[] { JoyBalloonArtist1 };
                case "SparkleStreaker": return new string[] { JoySparkleStreaker1 };
                case "StickerBomber": return new string[] { JoyStickerBomber1 };
                case "SuperProductive": return new string[] { JoySuperProductive1 };
                case "HappySinger": return new string[] { JoyHappySinger1 };
                case "DataRainer": return new string[] { JoyDataRainer1 };
                case "RoboDancer": return new string[] { JoyRoboDancer1 };
                default: return null;
            }
        }

        /// <summary>The Duplicants lines can be about: the loaded colony's, else the game's whole cast. Main thread.</summary>
        public static List<Person> FindPeople()
        {
            List<Person> people = new List<Person>();
            try
            {
                Database.Personalities personalities = Db.Get().Personalities;
                foreach (MinionIdentity minion in Components.LiveMinionIdentities.Items)
                {
                    if (minion != null)
                    {
                        people.Add(new Person
                        {
                            Name = minion.GetProperName(),
                            Personality = personalities.TryGet(minion.personalityResourceId),
                        });
                    }
                }
                if (people.Count == 0)
                {
                    foreach (Personality personality in personalities.resources)
                    {
                        if (!personality.Disabled && !string.IsNullOrEmpty(personality.Name))
                        {
                            people.Add(new Person { Name = personality.Name, Personality = personality });
                        }
                    }
                }
            }
            catch (Exception e)
            {
                // The game's data is not ready (very early) or changed shape: lines without names still work.
                Log.WarnOnce("LoadingLines.FindPeople", e);
            }
            return people;
        }

        /// <summary>A shuffled set of lines, roughly half of them about a Duplicant when any are known.</summary>
        public static List<string> Build(System.Random random, List<Person> people, int count)
        {
            List<string> general = new List<string>(General);
            Shuffle(general, random);
            List<string> lines = new List<string>(count);
            HashSet<string> used = new HashSet<string>();
            int nextGeneral = 0;
            for (int i = 0; i < count; i++)
            {
                string line = null;
                if (people.Count > 0 && i % 2 == 0)
                {
                    line = AboutPerson(people[random.Next(people.Count)], random);
                }
                if (line == null || !used.Add(line))
                {
                    line = general[nextGeneral++ % general.Count];
                    used.Add(line);
                }
                lines.Add(string.Format(LineFormat, line));
            }
            return lines;
        }

        private static string AboutPerson(Person person, System.Random random)
        {
            if (string.IsNullOrEmpty(person.Name))
            {
                return null;
            }
            string[] pool = Named;
            if (person.Personality != null && random.Next(3) != 0)
            {
                // Two times in three, something about how this Duplicant reacts to stress or joy.
                string[] specific = null;
                bool stress = random.Next(2) == 0;
                if (stress && person.Personality.stresstrait != null)
                {
                    specific = ByStressTrait(person.Personality.stresstrait);
                }
                if (specific == null && person.Personality.joyTrait != null)
                {
                    specific = ByJoyTrait(person.Personality.joyTrait);
                }
                if (specific == null && person.Personality.stresstrait != null)
                {
                    specific = ByStressTrait(person.Personality.stresstrait);
                }
                if (specific != null)
                {
                    pool = specific;
                }
            }
            return string.Format(pool[random.Next(pool.Length)], person.Name);
        }

        private static void Shuffle(List<string> list, System.Random random)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = random.Next(i + 1);
                string swap = list[i];
                list[i] = list[j];
                list[j] = swap;
            }
        }
    }
}
