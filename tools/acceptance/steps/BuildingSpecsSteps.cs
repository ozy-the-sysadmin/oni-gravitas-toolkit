// Steps for the specs of the options that add buildings (tools/acceptance/SteelLadder.feature, BuildableVacillator,
// BuildableBackwall, HolidayDecorations, BuildableWoodPile): the build menu, building from it, and finding a building
// again after a load.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using GravitasToolkit.Core;
using OniTests.Acceptance;
using PeterHan.PLib.Options;
using UnityEngine;

namespace OniTests
{
    public static class BuildingSpecsSteps
    {
        // ---------------------------------------------------------------- the build menu

        /// <summary>The build menu's category whose button shows <paramref name="name"/> (as the game shows it, or its id).</summary>
        private static HashedString Category(string name)
        {
            var seen = new List<string>();
            foreach (PlanScreen.PlanInfo info in TUNING.BUILDINGS.PLANORDER)
            {
                string id = HashCache.Get().Get(info.category);
                if (string.IsNullOrEmpty(id)) continue;
                StringEntry entry;
                string shown = Strings.TryGet("STRINGS.UI.BUILDCATEGORIES." + id.ToUpperInvariant() + ".NAME", out entry) ? Names.Plain(entry.String) : id;
                if (string.Equals(shown, name, StringComparison.OrdinalIgnoreCase) || string.Equals(id, name, StringComparison.OrdinalIgnoreCase))
                    return info.category;
                seen.Add(shown);
            }
            throw new StepFailed("the build menu has no \"" + name + "\" category; it has " + string.Join(", ", seen.ToArray()));
        }

        /// <summary>Opens the category as a click on its button does; closed again after the scenario.</summary>
        private static IEnumerator OpenMenu(string name)
        {
            HashedString cat = Category(name);
            PlanScreen screen = Expect.NotNull(PlanScreen.Instance, "the build menu");
            if (!ScenarioContext.Values.ContainsKey("build menu opened"))
            {
                ScenarioContext.Values["build menu opened"] = true;
                ScenarioContext.OnCleanup(() => { if (PlanScreen.Instance != null) PlanScreen.Instance.CloseCategoryPanel(false); });
            }
            screen.OpenCategoryByName(HashCache.Get().Get(cat));
            yield return Kit.Frames(5);
            Expect.That(screen.ActiveCategoryToggleInfo != null && (HashedString)screen.ActiveCategoryToggleInfo.userData == cat,
                "the " + name + " build menu did not open");
        }

        /// <summary>Why the open category does not offer the building, or null when it does.</summary>
        private static string NotOffered(BuildingDef def, string menu)
        {
            HashedString cat = Category(menu);
            string name = Names.Plain(def.Name);
            PlanScreen.PlanInfo info = TUNING.BUILDINGS.PLANORDER.FirstOrDefault(p => p.category == cat);
            bool listed = info.buildingAndSubcategoryData != null && info.buildingAndSubcategoryData.Any(kv => kv.Key == def.PrefabID);
            if (!listed)
            {
                PlanScreen.PlanInfo other = TUNING.BUILDINGS.PLANORDER.FirstOrDefault(p => p.buildingAndSubcategoryData != null && p.buildingAndSubcategoryData.Any(kv => kv.Key == def.PrefabID));
                return "the " + menu + " menu has no " + name + (other.buildingAndSubcategoryData != null ? " (it is listed under " + HashCache.Get().Get(other.category) + ")" : " (no build menu lists it)");
            }
            if (!PlanScreen.Instance.activeCategoryBuildingToggles.ContainsKey(def))
                return "the " + menu + " menu lists " + name + " but does not show it (shown in build menu: " + def.ShouldShowInBuildMenu()
                    + ", available: " + def.IsAvailable() + ", DLC active: " + Game.IsCorrectDlcActiveForCurrentSave(def) + ")";
            return null;
        }

        [When("the player opens the {word} build menu")]
        public static IEnumerator OpensMenu(string menu) => OpenMenu(menu);

        /// <summary>Opens the menu (as the player looks there) and finds the building's button in it, researched or not.</summary>
        [Then("the {word} build menu offers the {building}")]
        public static IEnumerator MenuOffers(string menu, BuildingDef def)
        {
            yield return OpenMenu(menu);
            string why = NotOffered(def, menu);
            Expect.That(why == null, why);
        }

        // ---------------------------------------------------------------- building from the menu

        private static GameObject BuildAt(BuildingDef def, int cell, IList<Tag> mats)
        {
            var log = new System.Text.StringBuilder();
            if (!def.IsValidPlaceLocation(null, cell, Orientation.Neutral, out string why)) log.Append("placement: ").Append(why).Append(". ");
            GameObject go = def.Build(cell, Orientation.Neutral, null, mats, 293.15f, playsound: false, timeBuilt: GameClock.Instance.GetTime());
            Expect.That(go != null, "could not build " + Names.Plain(def.Name) + ": " + log.ToString().Trim());
            return go;
        }

        private static void ExpectInstantBuild() =>
            Expect.That(Game.Instance.SandboxModeActive && SandboxToolParameterMenu.instance != null && SandboxToolParameterMenu.instance.settings.InstantBuild,
                "sandbox mode with Instant Build is off: a player builds at once only there");

        /// <summary>
        /// As the player does: picks the building in that build menu (it must be offered there), then places it with the
        /// sandbox's Instant Build, so it is finished at once. Named "the &lt;building&gt;"; removed after.
        /// </summary>
        [When("the player builds a {building} from the {word} build menu")]
        public static IEnumerator BuildsFromMenu(BuildingDef def, string menu) => BuildFromMenu(def, null, menu);

        /// <summary>The same, in the material the player picks (it must be one the build menu offers for it).</summary>
        [When("the player builds a {building} of {element} from the {word} build menu")]
        public static IEnumerator BuildsOfFromMenu(BuildingDef def, Element element, string menu) => BuildFromMenu(def, element, menu);

        private static IEnumerator BuildFromMenu(BuildingDef def, Element element, string menu)
        {
            ExpectInstantBuild();
            yield return OpenMenu(menu);
            string why = NotOffered(def, menu);
            Expect.That(why == null, "the player cannot pick it: " + why);
            IList<Tag> mats = def.DefaultElements();
            if (element != null)
            {
                List<Tag> valid = MaterialSelector.GetValidMaterials(def.MaterialCategory[0]);
                Expect.That(valid.Contains(element.tag), "the build menu does not offer " + Names.Plain(element.name) + " for the " + Names.Plain(def.Name)
                    + "; it offers " + string.Join(", ", valid.Select(t => t.ProperNameStripLink()).ToArray()));
                mats[0] = element.tag;
            }
            int cell = Lab.NextFloorCell(def.WidthInCells);
            GameObject go = BuildAt(def, cell, mats);
            ScenarioContext.Add("the " + Names.Plain(def.Name), go);
            yield return Kit.Frames(5);
        }

        [Then("the {building} is made of {element}")]
        public static void MadeOf(BuildingDef def, Element element)
        {
            PrimaryElement pe = ScenarioContext.Get("the " + Names.Plain(def.Name)).GetComponent<PrimaryElement>();
            Expect.That(pe.ElementID == element.id, "the " + Names.Plain(def.Name) + " is made of " + Names.Plain(pe.Element.name));
        }

        // ---------------------------------------------------------------- after a load

        /// <summary>The named building, which a load points to the loaded copy of: there and still that building.</summary>
        [Then("the {building} is still there")]
        public static void StillThere(BuildingDef def)
        {
            string name = "the " + Names.Plain(def.Name);
            GameObject go;
            Expect.That(ScenarioContext.Objects.TryGetValue(name, out go) && go != null, "the " + Names.Plain(def.Name) + " is gone");
            Expect.That(go.PrefabID() == def.Tag, "in its place stands " + go.GetProperName());
        }

        // ---------------------------------------------------------------- Steel Ladder

        [Then("Duplicants climb the {building} {float} times as fast as a {building}")]
        public static void ClimbsFaster(BuildingDef def, float times, BuildingDef other)
        {
            Ladder built = Expect.NotNull(ScenarioContext.Get("the " + Names.Plain(def.Name)).GetComponent<Ladder>(), "a ladder in the " + Names.Plain(def.Name));
            Ladder plain = Expect.NotNull(other.BuildingComplete.GetComponent<Ladder>(), "a ladder in the " + Names.Plain(other.Name));
            float up = built.upwardsMovementSpeedMultiplier / plain.upwardsMovementSpeedMultiplier;
            float down = built.downwardsMovementSpeedMultiplier / plain.downwardsMovementSpeedMultiplier;
            Expect.That(Mathf.Abs(up - times) < 0.01f && Mathf.Abs(down - times) < 0.01f,
                "the " + Names.Plain(def.Name) + " is climbed " + up.ToString("0.##") + " times as fast up and " + down.ToString("0.##") + " times down");
        }

        // ---------------------------------------------------------------- Neural Vacillator

        private static List<string> VacillatorTraits() => TUNING.DUPLICANTSTATS.GENESHUFFLERTRAITS.Select(t => t.id).ToList();

        [Then("the {building} waits for a Vacillator Recharge")]
        public static void WaitsForRecharge(BuildingDef def)
        {
            GameObject go = ScenarioContext.Get("the " + Names.Plain(def.Name));
            GeneShuffler vac = Expect.NotNull(go.GetComponent<GeneShuffler>(), "a vacillator in the " + Names.Plain(def.Name));
            ManualDeliveryKG delivery = Expect.NotNull(go.GetComponent<ManualDeliveryKG>(), "a delivery request on the " + Names.Plain(def.Name));
            Expect.That(vac.IsConsumed, "the " + Names.Plain(def.Name) + " was built charged");
            Expect.That(delivery.RequestedItemTag == GeneShufflerRechargeConfig.tag,
                "the " + Names.Plain(def.Name) + " asks for " + delivery.RequestedItemTag.ProperNameStripLink());
        }

        [Given("the Duplicant has none of the Neural Vacillator's traits")]
        public static void NoVacillatorTraits()
        {
            ScenarioContext.SetupOnly("removing traits");
            Klei.AI.Traits traits = ScenarioContext.Get("the Duplicant").GetComponent<Klei.AI.Traits>();
            foreach (string id in VacillatorTraits())
                if (traits.HasTrait(id)) traits.Remove(traits.TraitList.First(t => t.Id == id));
        }

        /// <summary>
        /// A whole use, as the player makes it: assigns the Duplicant (the side screen), waits for the session to end (the
        /// machine then waits in its "complete" state), and presses its eject button. The press gives the trait: the button
        /// calls SetWorkTime(0), which ends the work, and OnCompleteWork applies the trait. With AutoEject on, no press is needed.
        /// </summary>
        [When("the Duplicant uses the Neural Vacillator within {int} minute(s)")]
        public static IEnumerator UsesVacillator(int minutes)
        {
            GeneShuffler vac = ScenarioContext.Get("the Neural Vacillator").GetComponent<GeneShuffler>();
            MinionIdentity dupe = ScenarioContext.Get("the Duplicant").GetComponent<MinionIdentity>();
            vac.assignable.Assign(dupe.assignableProxy.Get());
            yield return Wait.GameTime(minutes * 60f, () => vac.WorkComplete || vac.IsConsumed, () =>
            {
                Chore c = dupe.GetComponent<ChoreDriver>().GetCurrentChore();
                return "the session did not end: " + dupe.GetProperName() + (vac.IsWorking ? " is in the vacillator" : " never sat in it (current errand: " + (c == null ? "none" : c.choreType.Id) + ")");
            });
            if (vac.WorkComplete) vac.SetWorkTime(0f);   // the side screen's eject button
            // The game's "new trait" message pauses the game: closed while waiting, or no game time passes.
            yield return Wait.GameTime(30f, () => { OniProbe.Ui.CloseDialogs(); if (SpeedControlScreen.Instance.IsPaused) Kit.Unpause(); return !vac.IsWorking; }, "the Duplicant to leave the vacillator after the eject");
            OniProbe.Ui.CloseDialogs();
        }

        [Then("the Duplicant has one of the Neural Vacillator's traits")]
        public static void HasVacillatorTrait()
        {
            MinionIdentity dupe = ScenarioContext.Get("the Duplicant").GetComponent<MinionIdentity>();
            Klei.AI.Traits traits = dupe.GetComponent<Klei.AI.Traits>();
            List<string> ids = VacillatorTraits();
            Expect.That(ids.Any(traits.HasTrait), dupe.GetProperName() + " has none of " + string.Join(", ", ids.ToArray()) + "; its traits: " + string.Join(", ", traits.GetTraitIds().ToArray()));
        }

        // ---------------------------------------------------------------- Holiday Tree

        [Then("the {building} lights like a {building}")]
        public static void LightsLike(BuildingDef def, BuildingDef other)
        {
            Light2D light = Expect.NotNull(ScenarioContext.Get("the " + Names.Plain(def.Name)).GetComponent<Light2D>(), "a light on the " + Names.Plain(def.Name));
            Light2D lamp = Expect.NotNull(other.BuildingComplete.GetComponent<Light2D>(), "a light on the " + Names.Plain(other.Name));
            Expect.That(light.Lux == lamp.Lux && Mathf.Approximately(light.Range, lamp.Range) && def.RequiresPowerInput == other.RequiresPowerInput,
                "the " + Names.Plain(def.Name) + " gives " + light.Lux + " lux over " + light.Range + " tiles (power: " + def.RequiresPowerInput + "), the "
                + Names.Plain(other.Name) + " " + lamp.Lux + " lux over " + lamp.Range + " tiles (power: " + other.RequiresPowerInput + ")");
        }

        // ---------------------------------------------------------------- the mod's settings

        private static PropertyInfo Setting(string title)
        {
            PropertyInfo p = typeof(Options).GetProperties(BindingFlags.Public | BindingFlags.Instance).FirstOrDefault(x =>
                x.PropertyType == typeof(bool) && x.GetCustomAttributes(typeof(OptionAttribute), true).OfType<OptionAttribute>()
                    .Any(a => string.Equals(Names.Plain(a.Title), title, StringComparison.OrdinalIgnoreCase)));
            if (p == null) throw new Exception("no on/off setting titled \"" + title + "\" in the options screen");
            return p;
        }

        private static void SetSetting(string title, bool on)
        {
            PropertyInfo p = Setting(title);
            bool was = (bool)p.GetValue(Options.Instance);
            ScenarioContext.OnCleanup(() => { p.SetValue(Options.Instance, was); FeatureRegistry.ApplyOptions(); });
            p.SetValue(Options.Instance, on);
            FeatureRegistry.ApplyOptions();
        }

        /// <summary>A setting under an option (one that is not itself a feature's on/off option); put back after.</summary>
        [Given("the {string} setting is on")]
        public static void SettingOn(string title)
        {
            ScenarioContext.SetupOnly("changing a setting");
            SetSetting(title, true);
        }

        [Given("the {string} setting is off")]
        public static void SettingOff(string title)
        {
            ScenarioContext.SetupOnly("changing a setting");
            SetSetting(title, false);
        }

        /// <summary>As unticking it in the options screen: the feature's on/off option, by its title; put back after.</summary>
        [When("the player turns off {string}")]
        public static IEnumerator TurnsOff(string title)
        {
            PropertyInfo p = Setting(title);
            AcceptanceMod mod = ScenarioContext.Mod ?? throw new Exception("the mod has no AcceptanceMod class");
            Expect.That(mod.OptionIds().Contains(p.Name), "\"" + title + "\" is a setting, not a feature's on/off option");
            bool was = mod.GetOption(p.Name);
            ScenarioContext.OnCleanup(() => mod.SetOption(p.Name, was));
            mod.SetOption(p.Name, false);
            yield return Wait.GameTime(2f);
        }

        // ---------------------------------------------------------------- Natural Backwall

        private static int BareSpot() =>
            ScenarioContext.Values.TryGetValue("the bare spot", out object c) ? (int)c : throw new Exception("no bare spot: \"Given a spot in the lab without backwall\" first");

        /// <summary>A lab floor cell whose Drywall (every lab cell has one) is removed; any natural backwall made there is cleared after.</summary>
        [Given("a spot in the lab without backwall")]
        public static IEnumerator BareSpotInLab()
        {
            ScenarioContext.SetupOnly("removing a backwall");
            int cell = Lab.NextFloorCell(1);
            GameObject wall = Grid.Objects[cell, (int)ObjectLayer.Backwall];
            if (wall != null) Util.KDestroyGameObject(wall);
            ScenarioContext.Values["the bare spot"] = cell;
            ScenarioContext.OnCleanup(() =>
            {
                if (Grid.IsValidCell(cell) && BackwallManager.HasBackwall(cell))
                    SimMessages.SetBackwallData(cell, ElementLoader.GetElementIndex(SimHashes.Vacuum), 0f, 0f);
            });
            yield return Kit.Frames(5);
            Expect.That(Grid.Objects[cell, (int)ObjectLayer.Backwall] == null && !BackwallManager.HasBackwall(cell), "the spot still has a backwall");
        }

        private static GameObject BuildBackwall(BuildingDef def, Element element)
        {
            int cell = BareSpot();
            GameObject go = BuildAt(def, cell, new[] { element.tag });
            // Not named: the order removes itself the moment it becomes backwall; the bare spot's cleanup clears the backwall.
            return go;
        }

        [Given("a natural backwall of {element} built on the bare spot")]
        public static IEnumerator BackwallBuilt(Element element)
        {
            ScenarioContext.SetupOnly("building a backwall");
            BuildBackwall(Names.Building(NaturalBackwallId), element);
            int cell = BareSpot();
            yield return Wait.GameTime(10f, () => BackwallManager.HasBackwall(cell) && BackwallManager.At(cell).Element.id == element.id, "the natural backwall of " + Names.Plain(element.name));
        }

        private const string NaturalBackwallId = GravitasToolkit.Features.NaturalBackwallConfig.ID;

        /// <summary>As the player does: picks it in that build menu (it must be offered there) and places it, in that material, with Instant Build.</summary>
        [When("the player builds {building} of {element} on the bare spot from the {word} build menu")]
        public static IEnumerator BuildsOnBareSpot(BuildingDef def, Element element, string menu)
        {
            ExpectInstantBuild();
            yield return OpenMenu(menu);
            string why = NotOffered(def, menu);
            Expect.That(why == null, "the player cannot pick it: " + why);
            BuildBackwall(def, element);
            yield return Kit.Frames(5);
        }

        [Then("the bare spot has a natural backwall of {element}")]
        public static IEnumerator BareSpotHasBackwall(Element element)
        {
            int cell = BareSpot();
            yield return Wait.GameTime(10f, () => BackwallManager.HasBackwall(cell) && BackwallManager.At(cell).Element.id == element.id,
                () => "the spot's backwall: " + (BackwallManager.HasBackwall(cell) ? Names.Plain(BackwallManager.At(cell).Element.name) : "none"));
        }

        // ---------------------------------------------------------------- Wood Pile

        [Given("the colony has the Frosty Planet Pack")]
        public static void HasFrostyPlanet()
        {
            if (!Game.IsDlcActiveForCurrentSave(DlcManager.DLC2_ID)) throw new Exception("this colony was not started with the Frosty Planet Pack");
        }

        /// <summary>Loose material on the lab's floor, named "the &lt;element&gt;".</summary>
        [Given("{float} kg of {element} on the lab floor")]
        public static IEnumerator MaterialOnFloor(float kg, Element element)
        {
            ScenarioContext.SetupOnly("spawning " + element.name);
            int cell = Lab.NextFloorCell(1);
            GameObject go = element.substance.SpawnResource(Grid.CellToPosCCC(cell, Grid.SceneLayer.Ore), kg, 293f, byte.MaxValue, 0, prevent_merge: true);
            ScenarioContext.Add("the " + Names.Plain(element.name), go);
            yield return Kit.Frames(3);
        }

        [Then("the {building} holds {element} within {int} minute(s)")]
        public static IEnumerator Holds(BuildingDef def, Element element, int minutes)
        {
            Storage storage = Expect.NotNull(ScenarioContext.Get("the " + Names.Plain(def.Name)).GetComponent<Storage>(), "a storage in the " + Names.Plain(def.Name));
            yield return Wait.GameTime(minutes * 60f, () => storage.GetMassAvailable(element.tag) > 0f,
                () => "the " + Names.Plain(def.Name) + " holds " + storage.MassStored().ToString("0.#") + " kg, none of it " + Names.Plain(element.name));
        }
    }
}
