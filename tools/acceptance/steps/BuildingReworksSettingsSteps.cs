// Steps for the settings of the reworked buildings, the Athletic Manual Generator and the suit docks
// (tools/acceptance/BuildingReworks*.feature, AthleticGenerator.feature, SuitTrashOutput.feature).
using System.Collections;
using GravitasToolkit.Core;
using GravitasToolkit.Features.BuildingReworks;
using OniTests.Acceptance;
using UnityEngine;

namespace OniTests
{
    public static class BuildingReworksSettingsSteps
    {
        private static void Set(string property, float value) => GermBalanceSteps.SetValueOption(property, value);

        [Given("a powered Incubator is set to hatch eggs {float} times as fast")]
        public static void IncubatorSpeed(float times) => Set(nameof(Options.BuildingReworksIncubatorPowerSpeed), times);

        [Given("a lullaby in an Incubator is set to last {int} cycles")]
        public static void SongCycles(int cycles) => Set(nameof(Options.BuildingReworksIncubatorSongCycles), cycles);

        [Given("the Ice-E Fan's cooling without a Duplicant is set to {int} %")]
        public static void FanCooling(int percent) => Set(nameof(Options.BuildingReworksIceFanCooling), percent);

        [When("the player sets the Ice-E Fan to hold {int} kg of ice")]
        public static void FanIce(int kg) => Set(nameof(Options.BuildingReworksIceFanIce), kg);

        [Given("the Hydrofan's heat exchange is set to {int} %")]
        public static void HydrofanExchange(int percent) => Set(nameof(Options.BuildingReworksHydrofanExchange), percent);

        [Given("the Steam Engine is set to gain 1 power per {int} °C of steam heat")]
        public static void SteamDegrees(int degrees) => Set(nameof(Options.BuildingReworksSteamEngineDegrees), degrees);

        [When("the player sets the Radiation Lamp to {int} rads with Uranium Ore")]
        public static void OreRads(int rads) => Set(nameof(Options.BuildingReworksRadiationLampOreRads), rads);

        [When("the player sets the Radiation Lamp to {int} rads with Enriched Uranium")]
        public static void EnrichedRads(int rads) => Set(nameof(Options.BuildingReworksRadiationLampEnrichedRads), rads);

        [When("the player sets the Algae Terrarium to absorb {int} % more Carbon Dioxide")]
        public static void TerrariumIntake(int percent) => Set(nameof(Options.BuildingReworksTerrariumCarbonDioxide), percent);

        [Given("each point of Athletics is set to add {float} % to a Manual Generator")]
        public static void AthleticsPoint(float percent) => Set(nameof(Options.AthleticGeneratorPerPoint), percent);

        [Given("suit docks are set to collect waste within {int} tiles")]
        public static void DockReach(int tiles) => Set(nameof(Options.SuitTrashOutputDistance), tiles);

        /// <summary>The figure of the fan's "Ice cooling" status, against the full rate of the metal it is built from.</summary>
        [Then("the ice cools the Ice-E Fan's body at {int} % of the normal rate within {int} seconds")]
        public static IEnumerator FanCoolsAt(int percent, int seconds)
        {
            IceFanRework.IceBody body = ScenarioContext.Get("the Ice-E Fan").GetComponent<IceFanRework.IceBody>();
            float wanted = body.maxKilowatts * percent / 100f, most = 0f;
            yield return Wait.GameTime(seconds, () =>
            {
                most = Mathf.Max(most, body.BodyKilowatts);
                return most > wanted * 0.95f;
            }, () => "the ice takes " + most.ToString("0.0") + " kDTU/s at most, not " + wanted.ToString("0.0"));
        }

        [Then("the Hydrofan takes more than {int} kDTU\\/s from the room within {int} seconds")]
        public static IEnumerator HydrofanTakes(int kilowatts, int seconds)
        {
            HydrofanRework.Radiator radiator = ScenarioContext.Get("the Hydrofan").GetComponent<HydrofanRework.Radiator>();
            float most = 0f;
            yield return Wait.GameTime(seconds, () =>
            {
                PortRobotSteps.KeepPowered();
                most = Mathf.Max(most, radiator.Kilowatts);
                return most > kilowatts;
            }, () => "the Hydrofan takes " + most.ToString("0.0") + " kDTU/s at most");
        }

        /// <summary>The rate its panel shows, averaged by the game over a few seconds.</summary>
        [Then("the Algae Terrarium absorbs {float} g of Carbon Dioxide a second within {int} seconds")]
        public static IEnumerator TerrariumAbsorbs(float grams, int seconds)
        {
            ElementConsumer intake = null;
            foreach (ElementConsumer consumer in ScenarioContext.Get("the Algae Terrarium").GetComponents<ElementConsumer>())
                if (consumer.elementToConsume == SimHashes.CarbonDioxide) intake = consumer;
            yield return Wait.GameTime(seconds, () => Mathf.Abs(intake.AverageConsumeRate * 1000f - grams) < 0.05f * grams,
                () => "it absorbs " + (intake.AverageConsumeRate * 1000f).ToString("0.000") + " g/s");
        }
    }
}
