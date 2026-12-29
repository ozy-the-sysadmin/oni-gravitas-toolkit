using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using OniKit.Ui;
using STRINGS;
using TMPro;
using UnityEngine;

namespace GravitasToolkit.Features.PcHud
{
    /// <summary>
    /// The Settings tab: rockets, their modules, crews and platforms, as one page in the order a flight is prepared. The
    /// words are the starmap panel's. Launching: <see cref="PcRocketLaunch"/>; crew: <see cref="PcRocketCrew"/>; what a rocket carries: <see cref="PcRocketCargo"/>.
    /// </summary>
    internal static class PcSettingsRockets
    {
        /// <summary>Where the last line ended: the next one follows without a rule between them.</summary>
        private static PcPage linesOn;
        private static float linesEnd;

        private static PcTheme T => PcTheme.Current;

        /// <summary>Another object is selected.</summary>
        public static void Reset()
        {
            linesOn = null;
            PcRocketCrew.Reset();
            PcRocketCargo.Reset();
        }

        /// <summary>The place of a setting on the page, between the capacity (0) and the other settings (1); null for one of another kind.</summary>
        public static float? Order(SideScreenContent screen)
        {
            switch (screen)
            {
                case SpecialCargoBayClusterSideScreen _: return 0.1f;
                case LaunchButtonSideScreen _: return 0.2f;
                case CommandModuleSideScreen _: return 0.2f;
                case LaunchPadSideScreen _: return 0.3f;
                case ClusterDestinationSideScreen _: return 0.4f;
                case RailGunSideScreen _: return 0.45f;
                case AssignPilotAndCrewSideScreen _: return 0.5f;
                case SummonCrewSideScreen _: return 0.55f;
                case RocketInteriorSectionSideScreen _: return 0.6f;
                case RocketRestrictionSideScreen _: return 0.65f;
                case AccessControlSideScreen hatch when hatch.target != null && RocketHatchAccess.IsHatch(hatch.target): return 0.58f;
                case ModuleFlightUtilitySideScreen _: return 0.7f;
                case RocketModuleSideScreen _: return 0.8f;
                case SelfDestructButtonSideScreen _: return 5f;
                default: return null;
            }
        }

        /// <summary>Draws a setting; false when it is not one of these.</summary>
        public static bool Draw(PcPage page, SideScreenContent screen, GameObject target, System.Action redraw)
        {
            switch (screen)
            {
                case LaunchPadSideScreen pad: DrawPlatform(page, pad, target.GetComponent<LaunchPad>(), redraw); return true;
                case ClusterDestinationSideScreen destination: DrawDestination(page, destination, redraw); return true;
                case RailGunSideScreen gun: DrawLauncher(page, gun); return true;
                case RocketInteriorSectionSideScreen inside: DrawInside(page, inside); return true;
                case RocketModuleSideScreen module: DrawModule(page, module, redraw); return true;
                default: return PcRocketLaunch.Draw(page, screen, redraw) || PcRocketCrew.Draw(page, screen, redraw) || PcRocketCargo.Draw(page, screen, target, redraw);
            }
        }

        /// <summary>A number that changes when the card must be drawn again for this setting; 0 for one of another kind.</summary>
        public static int Shape(SideScreenContent screen, GameObject target)
        {
            switch (screen)
            {
                case LaunchPadSideScreen _: return ShapeOf(target.GetComponent<LaunchPad>());
                case ClusterDestinationSideScreen destination: return ShapeOf(destination);
                case RocketInteriorSectionSideScreen inside: return (inside.GetPassengerModule() != null ? 1 : 0) + (inside.button.isInteractable ? 2 : 0);
                case RocketModuleSideScreen module:
                    ReorderableBuilding part = module.reorderable;
                    return part == null ? 0 : (part.CanChangeModule() ? 1 : 0) + (part.CanSwapUp() ? 2 : 0) + (part.CanSwapDown() ? 4 : 0);
                default: return PcRocketLaunch.Shape(screen) + PcRocketCrew.Shape(screen) + PcRocketCargo.Shape(screen, target);
            }
        }

        // ---- Shared by the parts of the page ----

        /// <summary>
        /// A line of the page: what it is about, how that stands, what is chosen. It opens the list called
        /// <paramref name="key"/> beside the card, or does <paramref name="click"/>.
        /// </summary>
        public static RectTransform Line(PcPage page, string key, Sprite picture, Color? tint, string name, Func<string> small, Func<string> value, System.Action redraw, Color? smallColour = null, System.Action click = null)
        {
            if (linesOn != page || !Mathf.Approximately(linesEnd, page.Y))
            {
                page.Section(null);
                page.Space(-6f);
            }
            System.Action act = click ?? (key != null ? () => PcSideCard.Toggle(key, redraw) : (System.Action)null);
            RectTransform row = page.Thing(picture, tint, name, small, value, () => smallColour ?? T.T2, () => T.T1, act, opens: act != null);
            if (key != null && PcSideCard.IsOpen(key) && row.TryGetComponent(out PcButton button))
            {
                button.RestColour = button.HoverColour = PcTheme.A(T.Ink, 0.09f);
                button.Refresh();
            }
            linesOn = page;
            linesEnd = page.Y;
            return row;
        }

        /// <summary>A line that opens something: a list under it (<paramref name="open"/> set) or another panel.</summary>
        public static RectTransform Opener(PcPage page, string name, Func<string> value, bool? open, System.Action click, bool enabled = true)
        {
            RectTransform row = page.Row(name, value, null, null, null, enabled ? click : null, 0f, 22f, enabled ? T.T1 : T.T3);
            RectTransform mark = PcKit.Icon(row, "Chevron", PcGlyphs.Chevron, row.sizeDelta.x - 19f, (row.sizeDelta.y - 13f) / 2f, 13f, 13f, enabled ? T.T2 : T.T3).rectTransform;
            mark.localEulerAngles = new Vector3(0f, 0f, open == true ? 0f : 90f);
            return row;
        }

        /// <summary>A line that needs the player.</summary>
        public static RectTransform Attention(PcPage page, string text, Color colour)
        {
            RectTransform row = page.Row(text, null, null, null, null, null, 22f, 0f, T.T0);
            PcKit.Icon(row, "Attention", PcGlyphs.Dot, -15f, (row.sizeDelta.y - 10f) / 2f, 10f, 10f, colour);
            return row;
        }

        /// <summary>A button in the accent of a warning; <paramref name="sure"/>: the next press does it.</summary>
        public static PcButton Destructive(PcPage page, string text, bool sure, System.Action click)
        {
            PcButton button = page.Button(text, null, true, click);
            if (sure)
            {
                button.RestColour = T.Danger;
                button.HoverColour = Color.Lerp(T.Danger, Color.white, 0.14f);
                button.Refresh();
            }
            button.transform.Find("Text").GetComponent<LocText>().color = sure ? T.OnDanger : PcTheme.Of(PcSurface.Button).Bad;
            return button;
        }

        /// <summary>Through the game's own button, so that its rules and other mods' patches hold.</summary>
        public static void Press(KButton button) => button.SignalClick(KKeyCode.Mouse0);

        public static string ButtonText(KButton button) => PcSettings.Calm(UiText.Plain(button.GetComponentInChildren<LocText>(true).text));

        // ---- A platform ----

        /// <summary>The rockets the game offers to land here: those in orbit, and those on their way to it.</summary>
        private static List<Clustercraft> Orbiting(LaunchPad pad)
        {
            AxialI here = pad.GetMyWorldLocation();
            return ClusterGrid.Instance.GetEntitiesInRange(here).OfType<Clustercraft>()
                .Where(craft => craft.Status == Clustercraft.CraftStatus.InFlight && (!craft.IsFlightInProgress() || craft.Destination == here)).ToList();
        }

        private static bool LandsAt(Clustercraft craft, LaunchPad pad) => craft.ModuleInterface.GetClusterDestinationSelector().GetDestinationPad() == pad;

        private static int ShapeOf(LaunchPad pad)
        {
            int n = (pad.LandedRocket != null ? 1 : 0) + (pad.GetComponent<Operational>().IsOperational ? 2 : 0) + (DebugHandler.InstantBuildMode ? 4 : 0);
            foreach (Clustercraft craft in Orbiting(pad))
            {
                n = (n * 31 + craft.GetInstanceID()) * 31 + (LandsAt(craft, pad) ? 1 : 0) + (craft.CanLandAtPad(pad, out _) != Clustercraft.PadLandingStatus.CanNeverLand ? 2 : 0);
            }
            return n;
        }

        private static void DrawPlatform(PcPage page, LaunchPadSideScreen screen, LaunchPad pad, System.Action redraw)
        {
            List<Clustercraft> crafts = Orbiting(pad);
            page.Section(PcRocketText.Orbiting, crafts.Count == 0 ? () => PcRocketText.NoneInOrbit : (Func<string>)null);
            foreach (Clustercraft one in crafts)
            {
                Clustercraft craft = one;
                bool lands = LandsAt(craft, pad), can = craft.CanLandAtPad(pad, out string why) != Clustercraft.PadLandingStatus.CanNeverLand;
                Sprite picture = PcStarmapData.PictureOf(craft);
                RectTransform row = page.Thing(picture, PcStarmapData.TintOf(picture), PcStarmapData.NameOf(craft), () => PcStarmapData.Status(craft), null);
                RowButton(row, lands ? PcRocketText.CancelLanding : PcRocketText.LandHere, can ? null : why, can, () =>
                {
                    if (craft != null && LandsAt(craft, pad))
                    {
                        craft.GetComponent<ClusterDestinationSelector>().SetDestination(craft.Location);
                    }
                    else if (craft != null)
                    {
                        craft.LandAtPad(pad);
                    }
                    redraw();
                });
            }
            if (pad.LandedRocket != null)
            {
                return;
            }
            screen.RefreshRocketButton();
            page.Space(4f);
            bool works = screen.startNewRocketbutton.isInteractable;
            page.Button(PcRocketText.NewRocket, works ? null : (string)UI.UISIDESCREENS.CLUSTERDESTINATIONSIDESCREEN.DROPDOWN_TOOLTIP_PAD_DISABLED, works, () => Press(screen.startNewRocketbutton), true);
            if (DebugHandler.InstantBuildMode)
            {
                page.Button(ButtonText(screen.devAutoRocketButton), null, screen.devAutoRocketButton.isInteractable, () => Press(screen.devAutoRocketButton));
            }
        }

        /// <summary>A button at the right end of a line, over its name if that is long.</summary>
        private static RectTransform RowButton(RectTransform row, string text, string tooltip, bool enabled, System.Action click, float? end = null)
        {
            float w = UiText.Width(text, UiText.Body(15, T.T0, true)) + 28f;
            RectTransform rt = PcKit.Rect(row, "Button " + text, (end ?? row.sizeDelta.x - 8f) - w, (row.sizeDelta.y - 34f) / 2f, w, 34f);
            LocText name = row.Find("Name").GetComponent<LocText>();
            name.rectTransform.sizeDelta = new Vector2(Mathf.Min(name.rectTransform.sizeDelta.x, rt.anchoredPosition.x - name.rectTransform.anchoredPosition.x - 10f), name.rectTransform.sizeDelta.y);
            PcButton button = rt.gameObject.AddComponent<PcButton>();
            button.Back = UiKit.Image(rt, Color.clear, PcShapes.Fill(8f, 0f), true);
            button.RestColour = enabled ? T.Button : PcTheme.A(T.Ink, 0.03f);
            button.HoverColour = enabled ? T.ButtonOver : PcTheme.A(T.Ink, 0.03f);
            button.Clicked = enabled ? click : null;
            button.Refresh();
            PcKit.Label(rt, "Text", text, 0f, 0f, w, 34f, 15f, enabled ? PcTheme.Of(PcSurface.Button).T1 : T.T3, true, false, TextAlignmentOptions.Center);
            PcKit.Tip(rt.gameObject, tooltip);
            return rt;
        }

        // ---- Where it goes ----

        /// <summary>It has somewhere to go; one that aims at a thing (a missile) needs that thing.</summary>
        private static bool Away(ClusterDestinationSelector selector)
        {
            return selector is EntityClusterDestinationSelector ? selector.GetClusterEntityTarget() != null : !selector.IsAtDestination();
        }

        private static int ShapeOf(ClusterDestinationSideScreen screen)
        {
            ClusterDestinationSelector selector = screen.targetSelector;
            if (selector == null)
            {
                return 0;
            }
            int n = selector.GetDestination().GetHashCode() * 31 + (Away(selector) ? 1 : 0) + (screen.changeDestinationButton.isInteractable ? 2 : 0) + (selector.assignable ? 4 : 0);
            if (screen.targetRocketSelector is RocketClusterDestinationSelector rocket)
            {
                Clustercraft craft = rocket.GetComponent<Clustercraft>();
                n = (n * 31 + (PcStarmapData.Returning(craft) ? 1 : 0) + (PcStarmapData.TooFar(craft) ? 2 : 0) + (PcStarmapData.Traveler(craft).CurrentPath == null ? 4 : 0)) * 31 + (rocket.GetDestinationPad()?.GetInstanceID() ?? 0);
                foreach (LaunchPad pad in LaunchPad.GetLaunchPadsForDestination(rocket.GetDestination()))
                {
                    n = n * 31 + pad.GetInstanceID();
                }
            }
            return n;
        }

        private static void DrawDestination(PcPage page, ClusterDestinationSideScreen screen, System.Action redraw)
        {
            ClusterDestinationSelector selector = screen.targetSelector;
            RocketClusterDestinationSelector rocket = screen.targetRocketSelector;
            Clustercraft craft = rocket != null ? rocket.GetComponent<Clustercraft>() : null;
            bool away = Away(selector), back = craft != null && PcStarmapData.Returning(craft);
            string title = back ? PcStarmapText.ReturnsTo : rocket != null ? PcStarmapText.Destination : UiText.Plain(selector.sidescreenTitleString);
            Sprite picture = null;
            string place = PcStarmapText.NoDestination;
            Func<string> way = () => PcRocketText.ChooseOnMap;
            bool bad = false;
            if (away || back)
            {
                Place(selector, craft, back ? rocket.PreviousDestination : selector.GetDestination(), away, out picture, out place, out way, out bad);
            }
            bool can = selector.assignable && screen.changeDestinationButton.isInteractable;
            System.Action choose = () => Press(screen.changeDestinationButton);
            // Without a destination there is nothing to set but that.
            bool list = away || rocket != null && rocket.Repeat;
            RectTransform row = Line(page, list ? "destination" : null, picture ?? PcGlyphs.Pin, picture != null ? (Color?)null : T.T2, title,
                () => way() + (rocket != null && rocket.Repeat ? ", " + PcStarmapText.RoundTrip.ToString().ToLower(CultureInfo.CurrentCulture) : string.Empty), () => place, redraw, bad ? T.Bad : rocket != null && !away && !back ? T.Att : T.T2, list || !can ? null : choose);
            PcKit.Tip(row.gameObject, list ? null : UiText.Plain(selector.changeTargetButtonTooltipString));
            PcSideCard.Offer("destination", title, () => place, side =>
            {
                side.Space(8f);
                side.Button(away ? PcStarmapText.ChangeDestination : PcStarmapText.ChooseDestination, UiText.Plain(selector.changeTargetButtonTooltipString), can, choose, true);
                if (away)
                {
                    side.Button(PcStarmapText.ClearDestination, UiText.Plain(selector.clearTargetButtonTooltipString), screen.clearDestinationButton.isInteractable, () =>
                    {
                        Press(screen.clearDestinationButton);
                        redraw();
                    });
                }
                if (rocket == null)
                {
                    return;
                }
                side.Space(4f);
                side.Switch(PcStarmapText.RoundTrip, () => rocket != null && rocket.Repeat, on =>
                {
                    if (rocket.Repeat != on)
                    {
                        Press(screen.repeatButton);
                        redraw();
                    }
                }, UI.UISIDESCREENS.CLUSTERDESTINATIONSIDESCREEN.ROUNDTRIP_BUTTON_TOOLTIP_ROUNDTRIP);
                if (away)
                {
                    DrawPads(side, craft, rocket, redraw);
                }
            });
        }

        private static void Place(ClusterDestinationSelector selector, Clustercraft craft, AxialI at, bool away, out Sprite picture, out string name, out Func<string> way, out bool bad)
        {
            ClusterGridEntity target = away ? selector.GetClusterEntityTarget() : null;
            ClusterGrid.Instance.GetLocationDescription(at, out picture, out string label, out _);
            name = target != null ? PcStarmapData.NameOf(target) : UiText.Plain(label);
            picture = target != null ? PcStarmapData.PictureOf(target) : picture;
            bool lost = away && craft != null && PcStarmapData.Traveler(craft).CurrentPath == null;
            bad = lost || away && PcStarmapData.TooFar(craft);
            way = () => string.Empty;
            if (away && craft != null)
            {
                way = () => lost ? PcRocketText.NoRoute : PcStarmapData.WayLeft(craft);
            }
            else if (away)
            {
                int hexes = PcStarmapData.Way(selector, at, out _);
                bad = hexes < 0;
                string text = bad ? (string)PcRocketText.NoRoute : PcStarmapData.Hexes(hexes);
                way = () => text;
            }
        }

        private static void DrawPads(PcPage page, Clustercraft craft, RocketClusterDestinationSelector rocket, System.Action redraw)
        {
            List<LaunchPad> pads = LaunchPad.GetLaunchPadsForDestination(rocket.GetDestination());
            if (pads.Count == 0)
            {
                return;
            }
            LaunchPad chosen = rocket.GetDestinationPad();
            page.Section(PcStarmapText.LandingPad);
            Action<LaunchPad> take = pad =>
            {
                PcStarmapData.TakePad(rocket, pad);
                redraw();
            };
            page.Thing(Assets.GetBuildingDef("LaunchPad").GetUISprite(), null, PcStarmapText.AnyPad, null, null, click: () => take(null), choice: chosen == null,
                tip: UI.UISIDESCREENS.CLUSTERDESTINATIONSIDESCREEN.DROPDOWN_TOOLTIP_FIRST_AVAILABLE);
            foreach (LaunchPad pad in pads)
            {
                bool never = craft.CanLandAtPad(pad, out string why) == Clustercraft.PadLandingStatus.CanNeverLand;
                page.Thing(pad.GetComponent<Building>().Def.GetUISprite(), null, UiText.Plain(pad.GetProperName()), null, null, click: never ? (System.Action)null : () => take(pad), choice: chosen == pad,
                    dim: never, tip: never ? why : string.Format(UI.UISIDESCREENS.CLUSTERDESTINATIONSIDESCREEN.DROPDOWN_TOOLTIP_VALID_SITE, pad.GetProperName()));
            }
        }

        /// <summary>The Interplanetary Launcher's payload.</summary>
        private static void DrawLauncher(PcPage page, RailGunSideScreen screen)
        {
            RailGun gun = screen.selectedGun;
            float min = gun.MinLaunchMass, max = gun.MaxLaunchMass;
            page.Section(null);
            page.Slider(PcRocketText.LaunchMass, () => gun.launchMass, value => screen.UpdateMaxCapacity(Mathf.Clamp(value, min, max)), value => (value - min) / (max - min),
                share => Mathf.Round(Mathf.Lerp(min, max, share)), value => value.ToString("0.#", CultureInfo.InvariantCulture), GameUtil.GetCurrentMassUnit(), null);
            page.Row(PcRocketText.LaunchCost, () => string.Format(PcRocketText.LaunchCostValue, Mathf.Round(gun.EnergyCost).ToString("N0"), Mathf.Floor(gun.CurrentEnergy).ToString("N0")), null, null, null, null, 0f, 0f, T.T2);
        }

        // ---- Its inside and its modules ----

        private static void DrawInside(PcPage page, RocketInteriorSectionSideScreen screen)
        {
            if (screen.GetPassengerModule() == null)
            {
                return;
            }
            // The other world and what is selected in it draw the card again.
            RectTransform row = Line(page, null, PcGlyphs.Eye, T.T2, screen.IsInterior ? PcRocketText.ViewOutside : PcStarmapText.ViewInside, null, null, null, null, screen.button.isInteractable ? () => Press(screen.button) : (System.Action)null);
            PcMirror.Tip(row.gameObject, screen.tooltip);
        }

        /// <summary>The order to deconstruct it is among the card's buttons, on every tab.</summary>
        private static void DrawModule(PcPage page, RocketModuleSideScreen screen, System.Action redraw)
        {
            screen.UpdateButtonStates();
            RectTransform row = Line(page, null, screen.reorderable.GetComponent<Building>().Def.GetUISprite(), null, PcRocketText.Module, null, null, null);
            Move(row, screen.moveModuleUpButton, 78f, 180f, redraw);
            Move(row, screen.moveModuleDownButton, 38f, 0f, redraw);
            float end = row.sizeDelta.x - 88f;
            end = Opened(row, end, PcRocketText.Change, screen.changeModuleButton);
            Opened(row, end, PcRocketText.Add, screen.addNewModuleButton);
        }

        private static float Opened(RectTransform row, float end, string name, KButton game)
        {
            RectTransform button = RowButton(row, name, null, game.isInteractable, () => Press(game), end);
            PcMirror.Tip(button.gameObject, game.GetComponent<ToolTip>());
            return button.anchoredPosition.x - 5f;
        }

        private static void Move(RectTransform row, KButton game, float fromRight, float turned, System.Action redraw)
        {
            bool can = game.isInteractable;
            PcButton button = PcKit.Button(row, turned == 0f ? "Down" : "Up", row.sizeDelta.x - 6f - fromRight, (row.sizeDelta.y - 34f) / 2f, 36f, 34f, PcGlyphs.Chevron, 18f, null, null, can ? () =>
            {
                Press(game);
                redraw();
            } : (System.Action)null);
            button.RestColour = PcTheme.A(T.Ink, can ? 0.055f : 0.02f);
            button.HoverColour = PcTheme.A(T.Ink, can ? 0.14f : 0.02f);
            button.IconTint = can ? T.T1 : PcTheme.A(T.T3, 0.5f);
            button.IconImage.rectTransform.localEulerAngles = new Vector3(0f, 0f, turned);
            button.Refresh();
            PcMirror.Tip(button.gameObject, game.GetComponent<ToolTip>());
        }
    }
}
