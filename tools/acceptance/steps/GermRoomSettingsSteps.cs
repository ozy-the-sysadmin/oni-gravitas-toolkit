// Steps for the settings of the illness, room, morale and wash station options (tools/acceptance/GermsAbsorbed.feature,
// MoreRooms.feature, MoreRoomsBonuses.feature, GymSchedule.feature, PollenMood.feature, QueueForSinks.feature).
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using GravitasToolkit.Core;
using GravitasToolkit.Features;
using Klei.AI;
using OniTests.Acceptance;
using UnityEngine;

namespace OniTests
{
    public static class GermRoomSettingsSteps
    {
        private static GameObject Dupe() => ScenarioContext.Get("the Duplicant");

        /// <summary>As the options screen sets it; put back after.</summary>
        private static IEnumerator PlayerSets(string property, object value)
        {
            GermBalanceSteps.SetValueOption(property, value);
            yield return Kit.Frames(3);
        }

        private static AbsorbedGerm Tracked(Disease germ) =>
            Expect.NotNull(AbsorbedGermRules.ForIndex(Db.Get().Diseases.GetIndex(germ.id)), Names.Plain(germ.Name) + " tracked by Germs Absorbed");

        private static string Statuses(GameObject go) => string.Join(" | ", Kit.StatusItems(go).ToArray());

        // ---------------------------------------------------------------- GermsAbsorbed

        /// <summary>
        /// The level Germs Absorbed reads, without the save and load the Germs world setting itself needs; its other rules
        /// (how germs live and die) stay as they are.
        /// </summary>
        [Given("illnesses run as at the {word} Germs level")]
        public static void IllnessLevel(string level)
        {
            ScenarioContext.SetupOnly("setting the Germs level");
            GermLevel before = GermDifficulty.Level;
            ScenarioContext.OnCleanup(() => GermDifficulty.Level = before);
            GermDifficulty.Level = (GermLevel)Enum.Parse(typeof(GermLevel), level);
        }

        [Given("the Duplicant is ill from {germ} it has absorbed to {int} % of its threshold")]
        public static void IllFrom(Disease germ, int percent)
        {
            GermBalanceSteps.AbsorbedTo(germ, percent);
            Dupe().GetSicknesses().Infect(new SicknessExposureInfo(Tracked(germ).Sickness.Id, "acceptance"));
        }

        [Given("the {germ} illness has gone {float} cycles untreated")]
        public static void GoneUntreated(Disease germ, float cycles)
        {
            ScenarioContext.SetupOnly("setting the time untreated");
            Dupe().GetComponent<AbsorbedGerms>().untreated[Tracked(germ).Id] = cycles * Constants.SECONDS_PER_CYCLE;
        }

        [Given("an untreated illness kills after {int} cycles")]
        public static void KillsAfter(int cycles) => GermBalanceSteps.SetValueOption(nameof(Options.GermsAbsorbedDeathCycles), cycles);

        [When("the player lowers the cycles untreated before death to {int}")]
        public static IEnumerator LowersDeathCycles(int cycles) => PlayerSets(nameof(Options.GermsAbsorbedDeathCycles), cycles);

        [When("the player sets the germs needed to fall sick to {int} %")]
        public static IEnumerator SetsThreshold(int percent) => PlayerSets(nameof(Options.GermsAbsorbedThreshold), percent);

        [Given("untreated illness cannot kill")]
        public static void CannotKill() => GermBalanceSteps.SetValueOption(nameof(Options.GermsAbsorbedDeath), false);

        [Given("illnesses leave no after-effects")]
        public static void NoAfterEffects() => GermBalanceSteps.SetValueOption(nameof(Options.GermsAbsorbedAfterEffects), false);

        [When("the player turns Internal Contamination off")]
        public static IEnumerator ContaminationOff() => PlayerSets(nameof(Options.GermsAbsorbedContamination), false);

        [When("the player asks for the alerts of serious illnesses only")]
        public static IEnumerator SeriousAlerts() => PlayerSets(nameof(Options.GermsAbsorbedAlerts), IllnessAlerts.Serious);

        /// <summary>The game's own end of an illness, as when its recovery is complete.</summary>
        [When("the Duplicant recovers from {germ}")]
        public static IEnumerator Recovers(Disease germ)
        {
            Expect.That(Dupe().GetSicknesses().Cure(Tracked(germ).Sickness), Dupe().GetProperName() + " was not sick from " + Names.Plain(germ.Name));
            yield return Kit.Frames(3);
        }

        private static void Alive(GameObject go) =>
            Expect.That(go != null && !go.HasTag(GameTags.Dead), "the Duplicant died");

        [Then("the Duplicant lives on with the illness stage {string}")]
        public static void LivesAtStage(string stage)
        {
            GameObject go = Dupe();
            Alive(go);
            Expect.That(Kit.StatusItems(go).Any(s => s.Contains(stage)), go.GetProperName() + "'s status does not show " + stage + "; it shows: " + Statuses(go));
        }

        [Then("the Duplicant has about {int} cycle(s) left before {germ} kills it")]
        public static void CyclesLeft(int cycles, Disease germ)
        {
            GameObject go = Dupe();
            Alive(go);
            float left = Expect.NotNull(go.GetComponent<AbsorbedGerms>(), "absorbed germs on " + go.GetProperName()).SecondsToDeath(Tracked(germ)) / Constants.SECONDS_PER_CYCLE;
            Expect.That(Mathf.Abs(left - cycles) < 0.15f, go.GetProperName() + (left < 0f ? " is not dying" : " has " + left.ToString("0.00") + " cycles left"));
        }

        [Then("the recovered Duplicant has the after-effect {string}")]
        public static void HasAfterEffect(string effect) =>
            Expect.That(AfterEffectOn(effect), Dupe().GetProperName() + " does not have " + effect);

        [Then("the recovered Duplicant has no after-effect {string}")]
        public static void HasNoAfterEffect(string effect) =>
            Expect.That(!AfterEffectOn(effect), Dupe().GetProperName() + " has " + effect);

        private static bool AfterEffectOn(string name)
        {
            Effect effect = Db.Get().effects.resources.FirstOrDefault(e => Names.Plain(e.Name) == name);
            return Dupe().GetComponent<Effects>().HasEffect(Expect.NotNull(effect, "an effect called " + name));
        }

        [Then("the Duplicant's status shows Internal Contamination")]
        public static void ShowsContamination() =>
            Expect.That(Contaminated(), Dupe().GetProperName() + "'s status shows no Internal Contamination; it shows: " + Statuses(Dupe()));

        [Then("the Duplicant's status no longer shows Internal Contamination within {int} seconds")]
        public static IEnumerator NoContamination(int seconds)
        {
            yield return Wait.GameTime(seconds, () => !Contaminated(), () => Dupe().GetProperName() + "'s status still shows: " + Statuses(Dupe()));
        }

        private static bool Contaminated() => Kit.StatusItems(Dupe()).Any(s => s.StartsWith("GravitasToolkitInternalContamination"));

        private static bool Alerted(string stage)
        {
            GameObject go = Dupe();
            NotificationManager manager = NotificationManager.Instance;
            return manager.notifications.Concat(manager.pendingNotifications)
                .Any(n => n != null && n.Notifier != null && n.Notifier.gameObject == go && Names.Plain(n.titleText).Contains(stage));
        }

        [Then("an alert names the illness stage {string}")]
        public static void AlertNamesStage(string stage) => Expect.That(Alerted(stage), "no alert of " + Dupe().GetProperName() + " names " + stage);

        [Then("no alert names the illness stage {string} within {int} seconds")]
        public static IEnumerator NoAlertNamesStage(string stage, int seconds)
        {
            yield return Wait.GameTime(seconds, () => !Alerted(stage), "the alert naming " + stage + " gone");
        }

        // ---------------------------------------------------------------- MoreRooms

        [When("the player sets the new rooms' morale to {int} %")]
        public static IEnumerator SetsRoomMorale(int percent) => PlayerSets(nameof(Options.MoreRoomsMorale), percent);

        [When("the player sets the rooms' work bonuses to {int} %")]
        public static IEnumerator SetsRoomWork(int percent) => PlayerSets(nameof(Options.MoreRoomsWorkBonus), percent);

        private static GameObject PlaceInLab(string prefabId, string name)
        {
            BuildingDef def = Assets.GetBuildingDef(prefabId);
            var log = new System.Text.StringBuilder();
            GameObject go = TestLab.Build(prefabId, Lab.NextFloorCell(def.WidthInCells), log, "lab floor");
            if (go == null) throw new Exception("could not place " + Names.Plain(def.Name) + ": " + log.ToString().Trim());
            ScenarioContext.Add(name, go);
            return go;
        }

        [Given("two finished Sculpting Block artworks in the lab")]
        public static IEnumerator TwoArtworks()
        {
            ScenarioContext.SetupOnly("placing artworks");
            string stage = Db.GetArtableStages().GetPrefabStages(SmallSculptureConfig.ID).First(s => s.id != Artable.defaultArtworkId).id;
            foreach (string name in new[] { "the first artwork", "the second artwork" })
            {
                PlaceInLab(SmallSculptureConfig.ID, name).GetComponent<Artable>().SetStage(stage, skip_effect: true);
            }
            yield return Kit.Frames(5);
        }

        [Given("two finished Wash Basins in the lab")]
        public static IEnumerator TwoBasins()
        {
            ScenarioContext.SetupOnly("placing Wash Basins");
            PlaceInLab(WashBasinConfig.ID, "the first Wash Basin");
            PlaceInLab(WashBasinConfig.ID, "the second Wash Basin");
            yield return Kit.Frames(5);
        }

        [Then("the Duplicant gets {int} room morale from the {string} within {int} seconds")]
        public static IEnumerator RoomMorale(int morale, string room, int seconds)
        {
            GameObject go = Dupe();
            AttributeInstance total = Db.Get().Attributes.QualityOfLife.Lookup(go);
            Func<float> from = () =>
            {
                float sum = 0f;
                for (int i = 0; i < total.Modifiers.Count; i++)
                    if (Names.Plain(total.Modifiers[i].GetDescription()) == room) sum += total.Modifiers[i].Value;
                return sum;
            };
            yield return Wait.GameTime(seconds, () => Mathf.Abs(from() - morale) < 0.01f,
                () => go.GetProperName() + " gets " + from().ToString("0.##") + " morale from the " + room);
        }

        [Then("washing at both Wash Basins is {int} % faster")]
        public static IEnumerator WashingFaster(int percent)
        {
            Workable[] basins = new[] { "the first Wash Basin", "the second Wash Basin" }.Select(n => (Workable)ScenarioContext.Get(n).GetComponent<HandSanitizer.Work>()).ToArray();
            yield return Wait.GameTime(10f, () => basins.All(b => Mathf.Abs(b.GetTotalEfficiencyBoost() * 100f - percent) < 0.5f),
                () => "washing is " + string.Join(" and ", basins.Select(b => (b.GetTotalEfficiencyBoost() * 100f).ToString("0.#") + " %").ToArray()) + " faster");
        }

        [Then("the Batteries in the lab lose {int} % less charge than other Batteries")]
        public static IEnumerator BatteriesLoseLess(int percent)
        {
            float usual = Assets.GetPrefab(BatteryConfig.ID).GetComponent<Battery>().joulesLostPerSecond;
            Battery[] batteries = new[] { "the first Battery", "the second Battery" }.Select(n => ScenarioContext.Get(n).GetComponent<Battery>()).ToArray();
            Func<Battery, float> less = b => (1f - b.joulesLostPerSecond / usual) * 100f;
            yield return Wait.GameTime(10f, () => batteries.All(b => Mathf.Abs(less(b) - percent) < 0.5f),
                () => "the Batteries lose " + string.Join(" and ", batteries.Select(b => less(b).ToString("0.#") + " %").ToArray()) + " less charge");
        }

        // ---------------------------------------------------------------- GymSchedule

        [Given("a Gym gives {int} % extra Athletics experience")]
        public static void GymExtra(int percent) => GermBalanceSteps.SetValueOption(nameof(Options.GymScheduleAthletics), percent);

        [When("the player sets a Gym's extra Athletics experience to {int} %")]
        public static IEnumerator SetsGymExtra(int percent) => PlayerSets(nameof(Options.GymScheduleAthletics), percent);

        private static bool GymBonusShown() =>
            Kit.StatusItems(ScenarioContext.Get("the first Manual Generator")).Any(s => s.StartsWith("GravitasToolkit_GymBonus"));

        [Then("the Manual Generators show the Gym's bonus")]
        public static IEnumerator ShowsGymBonus()
        {
            yield return Wait.GameTime(10f, GymBonusShown, () => "the first Manual Generator shows: " + Statuses(ScenarioContext.Get("the first Manual Generator")));
        }

        [Then("the Manual Generators show no Gym bonus")]
        public static void ShowsNoGymBonus() => Expect.That(!GymBonusShown(), "the first Manual Generator still shows the Gym's bonus");

        /// <summary>Over 20 s of running, against the game's own rate for a Manual Generator at the Duplicant's training speed.</summary>
        [Then("running the generator trains Athletics {int} times as fast as elsewhere")]
        public static IEnumerator TrainsFaster(int times)
        {
            GameObject go = Dupe();
            WorkerBase worker = go.GetComponent<WorkerBase>();
            Func<bool> running = () => worker.GetWorkable() is ManualGenerator;
            yield return Wait.GameTime(120f, running, () => go.GetProperName() + " running a Manual Generator");
            AttributeLevels levels = go.GetComponent<AttributeLevels>();
            string athletics = Db.Get().Attributes.Athletics.Id;
            levels.SetExperience(athletics, 0f);
            float start = GameClock.Instance.GetTime();
            yield return Wait.GameTime(20f);
            Expect.That(running(), go.GetProperName() + " stopped running the Manual Generator while its training was measured");
            float seconds = GameClock.Instance.GetTime() - start;
            float speed = 1f + (Db.Get().AttributeConverters.TrainingSpeed.Lookup(go)?.Evaluate() ?? 0f);
            float usual = seconds * TUNING.DUPLICANTSTATS.ATTRIBUTE_LEVELING.ALL_DAY_EXPERIENCE * speed;
            float ratio = levels.GetAttributeLevel(athletics).experience / usual;
            Expect.That(Mathf.Abs(ratio - times) < 0.2f, "running the generator trained Athletics " + ratio.ToString("0.00") + " times as fast as elsewhere");
        }

        // ---------------------------------------------------------------- PollenMood

        [When("the player sets the morale from Floral Scent to {int}")]
        public static IEnumerator SetsScentMorale(int morale) => PlayerSets(nameof(Options.PollenMoodMorale), morale);

        // ---------------------------------------------------------------- QueueForSinks

        [Given("Duplicants wait up to {int} seconds at a wash station")]
        public static void LongestWait(int seconds) => GermBalanceSteps.SetValueOption(nameof(Options.QueueForSinksMaxWait), seconds);

        [Given("a wash at the Wash Basin takes {int} seconds")]
        public static void WashTakes(int seconds)
        {
            ScenarioContext.SetupOnly("slowing the Wash Basin");
            ScenarioContext.Get("the Wash Basin").GetComponent<HandSanitizer.Work>().SetWorkTime(seconds);
        }
    }
}
