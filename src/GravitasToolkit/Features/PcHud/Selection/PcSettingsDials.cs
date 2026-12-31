using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using OniKit.Ui;
using STRINGS;
using TMPro;
using UnityEngine;

namespace GravitasToolkit.Features.PcHud
{
    /// <summary>The Settings tab: switches, sliders, timers, directions and doors. Changes go through the game's own side screen or component.</summary>
    internal static class PcSettingsDials
    {
        /// <summary>The colour a Pixel Pack is painted with.</summary>
        private static Color? paint;

        private static PcTheme T => PcTheme.Current;

        /// <summary>Another object is selected.</summary>
        public static void Reset()
        {
            PcAccess.Reset();
            paint = null;
        }

        /// <summary>Draws a setting; false when it is not one of these.</summary>
        public static bool Draw(PcPage page, SideScreenContent screen, GameObject target, System.Action redraw)
        {
            switch (screen)
            {
                case DoorToggleSideScreen _: DrawDoor(page, target.GetComponent<Door>(), redraw); return true;
                case SealedDoorSideScreen _: DrawSealed(page, target.GetComponent<Door>(), redraw); return true;
                case AccessControlSideScreen _: PcAccess.Draw(page, target, redraw); return true;
                case ActiveRangeSideScreen _: DrawRange(page, target.GetComponent<IActivationRangeTarget>()); return true;
                case ValveSideScreen _: DrawValve(page, target.GetComponent<Valve>()); return true;
                case LimitValveSideScreen _: DrawLimit(page, target.GetComponent<LimitValve>()); return true;
                case TimerSideScreen timer: DrawTimer(page, timer, target.GetComponent<LogicTimerSensor>(), redraw); return true;
                case TimeRangeSideScreen _: DrawDaytime(page, target.GetComponent<LogicTimeOfDaySensor>()); return true;
                case CritterSensorSideScreen critters: DrawCritters(page, critters); return true;
                case PlayerControlledToggleSideScreen toggle: DrawToggle(page, toggle, redraw); return true;
                case TurboModeSideScreen turbo: DrawTurbo(page, turbo); return true;
                case HighEnergyParticleDirectionSideScreen _: DrawDirection(page, target); return true;
                case AlarmSideScreen alarm: DrawAlarm(page, alarm); return true;
                case CheckboxListGroupSideScreen _: DrawChecklist(page, screen, target); return true;
                case CometDetectorSideScreen _: DrawDetector(page, target, redraw); return true;
                case CounterSideScreen counter: DrawCounter(page, counter); return true;
                case DualSliderSideScreen dual: DrawSliders(page, screen, dual.sliderSets.Select(set => target.GetComponent<IDualSliderControl>()).ToArray<ISliderControl>()); return true;
                case MultiSliderSideScreen _: DrawSliders(page, screen, target.GetComponent<IMultiSliderControl>().sliderControls); return true;
                case LogicBitSelectorSideScreen bits: DrawBits(page, screen, bits); return true;
                case LogicBroadcastChannelSideScreen _: DrawChannels(page, target.GetComponent<LogicBroadcastReceiver>(), redraw); return true;
                case NToggleSideScreen _: DrawOptions(page, screen, target.GetComponent<INToggleSideScreenControl>()); return true;
                case ProgressBarSideScreen _: DrawProgress(page, target.GetComponent<IProgressBarSideScreen>()); return true;
                case PrinterceptorSideScreen _: DrawPrinterceptor(page, target.GetSMI<HijackedHeadquarters.Instance>(), redraw); return true;
                case ResearchSideScreen _: DrawResearch(page, target); return true;
                case TelescopeSideScreen _: DrawTelescope(page); return true;
                case RemoteWorkTerminalSidescreen _: DrawTerminal(page, target.GetComponent<RemoteWorkTerminal>(), redraw); return true;
                case PixelPackSideScreen pixels: DrawPixels(page, pixels, redraw); return true;
                case BaseGameImpactorImperativeSideScreen impactor: DrawImpactor(page, impactor); return true;
                default: return false;
            }
        }

        /// <summary>A number that changes when the card must be drawn again for this setting; 0 for one of another kind.</summary>
        public static int Shape(SideScreenContent screen, GameObject target)
        {
            switch (screen)
            {
                case DoorToggleSideScreen _:
                case SealedDoorSideScreen _:
                    Door door = target.GetComponent<Door>();
                    return ((int)door.CurrentState * 5 + (int)door.RequestedState) * 4 + (door.isSealed ? 2 : 0) + (door.do_melt_check ? 1 : 0);
                case AccessControlSideScreen _: return PcAccess.Shape(target);
                case ValveSideScreen _:
                    Valve valve = target.GetComponent<Valve>();
                    return valve.DesiredFlow != valve.valveBase.CurrentFlow ? 1 : 0;
                case TimerSideScreen _:
                    LogicTimerSensor timer = target.GetComponent<LogicTimerSensor>();
                    return (timer.displayCyclesMode ? 1 : 0) + (timer.onDuration + timer.offDuration == 0f ? 2 : 0);
                case PlayerControlledToggleSideScreen toggle: return toggle.target != null && toggle.target.ToggleRequested ? 1 : 0;
                case CheckboxListGroupSideScreen _: return Checklists(target).Aggregate(0, (n, list) => list.GetData().Aggregate(n, (m, group) =>
                    group.checkboxItems.Aggregate(m * 31 + TitleOf(group).GetHashCode(), (k, item) => (k * 31 + (item.text ?? string.Empty).GetHashCode()) * 2 + (item.isOn ? 1 : 0))));
                case CometDetectorSideScreen _: return Targets(target).Aggregate(0, (n, one) => (n * 31 + one.Name.GetHashCode()) * 2 + (one.On ? 1 : 0));
                case LogicBroadcastChannelSideScreen _:
                    LogicBroadcastReceiver receiver = target.GetComponent<LogicBroadcastReceiver>();
                    return Senders().Aggregate(0, (n, sender) => (n * 31 + sender.GetProperName().GetHashCode()) * 4 + (receiver.GetChannel() == sender ? 2 : 0)
                        + (LogicBroadcastReceiver.CheckRange(sender.gameObject, target) ? 1 : 0));
                case PrinterceptorSideScreen _:
                    HijackedHeadquarters.Instance hijacked = target.GetSMI<HijackedHeadquarters.Instance>();
                    return (CanIntercept(hijacked) ? 1 : 0) + (CanPrint(hijacked) ? 2 : 0) + (hijacked.sm.passcodeUnlocked.Get(hijacked) ? 4 : 0) + (hijacked.sm.interceptCharges.Get(hijacked) >= MaxCharges ? 8 : 0);
                case ResearchSideScreen _: return Research.Instance.GetActiveResearch()?.tech.Id.GetHashCode() ?? 0;
                case TelescopeSideScreen _: return SpacecraftManager.instance.HasAnalysisTarget() ? 1 : 0;
                case RemoteWorkTerminalSidescreen _:
                    RemoteWorkTerminal terminal = target.GetComponent<RemoteWorkTerminal>();
                    return Docks(terminal).Aggregate(0, (n, dock) => n * 31 + dock.GetInstanceID() + (terminal.FutureDock == dock ? 1 : 0));
                case PixelPackSideScreen pixels when pixels.targetPixelPack != null:
                    return pixels.targetPixelPack.colorSettings.Aggregate(0, (n, pair) => (n * 31 + pair.activeColor.GetHashCode()) * 31 + pair.standbyColor.GetHashCode());
                default: return 0;
            }
        }

        // ---- Doors ----

        private static void DrawDoor(PcPage page, Door door, System.Action redraw)
        {
            if (door.isSealed)
            {
                return;
            }
            page.Section(PcDialsText.Door);
            if (door.building.Def.PrefabID == POIDoorInternalConfig.ID)
            {
                page.Paragraph(UI.UISIDESCREENS.DOOR_TOGGLE_SIDE_SCREEN.POI_INTERNAL, T.T2);
                return;
            }
            List<Door.ControlState> states = new List<Door.ControlState> { Door.ControlState.Opened, Door.ControlState.Auto, Door.ControlState.Locked };
            if (!door.allowAutoControl)
            {
                states.Remove(Door.ControlState.Auto);
            }
            page.Choice(states.Select(NameOf).ToList(), () => door != null ? states.IndexOf(door.RequestedState) : -1, i =>
            {
                door.QueueStateChange(states[i]);
                redraw();
            }, 16f, states.Select(TipOf).ToList());
            if (door.RequestedState != door.CurrentState)
            {
                page.Paragraph(PcSelectionText.WaitingWorker, T.Att, 15f);
            }
        }

        private static string NameOf(Door.ControlState state)
        {
            return state == Door.ControlState.Opened ? BUILDINGS.PREFABS.DOOR.CONTROL_STATE.OPEN.NAME : state == Door.ControlState.Auto ? BUILDINGS.PREFABS.DOOR.CONTROL_STATE.AUTO.NAME
                : BUILDINGS.PREFABS.DOOR.CONTROL_STATE.CLOSE.NAME;
        }

        private static string TipOf(Door.ControlState state)
        {
            string text = state == Door.ControlState.Opened ? UI.UISIDESCREENS.DOOR_TOGGLE_SIDE_SCREEN.OPEN : state == Door.ControlState.Auto ? UI.UISIDESCREENS.DOOR_TOGGLE_SIDE_SCREEN.AUTO
                : UI.UISIDESCREENS.DOOR_TOGGLE_SIDE_SCREEN.CLOSE;
            return text.Trim();
        }

        private static void DrawSealed(PcPage page, Door door, System.Action redraw)
        {
            if (!door.isSealed)
            {
                return;
            }
            page.Section(UI.UISIDESCREENS.SEALEDDOORSIDESCREEN.TITLE);
            page.Paragraph(UI.UISIDESCREENS.SEALEDDOORSIDESCREEN.LABEL, T.T2);
            page.Space(4f);
            page.Button(PcSettings.Calm(UI.UISIDESCREENS.SEALEDDOORSIDESCREEN.BUTTON), null, true, () =>
            {
                door.OrderUnseal();
                redraw();
            }, true);
        }

        // ---- Sliders ----

        private static string Number(float value, string format) => value.ToString(format, CultureInfo.InvariantCulture);

        private static void DrawRange(PcPage page, IActivationRangeTarget range)
        {
            page.Section(range.ActivationRangeTitleText);
            float min = range.MinValue, max = range.MaxValue;
            // Either stops at the other, as in the game.
            Range(page, range, range.ActivateSliderLabelText, () => range.ActivateValue, value => range.ActivateValue = Mathf.Clamp(value, Mathf.Max(min, range.DeactivateValue), max),
                () => string.Format(range.ActivateTooltip, range.ActivateValue, range.DeactivateValue));
            Range(page, range, range.DeactivateSliderLabelText, () => range.DeactivateValue, value => range.DeactivateValue = Mathf.Clamp(value, min, Mathf.Min(max, range.ActivateValue)),
                () => string.Format(range.DeactivateTooltip, range.DeactivateValue, range.ActivateValue));
        }

        private static void Range(PcPage page, IActivationRangeTarget range, string name, Func<float> get, Action<float> set, Func<string> tip)
        {
            page.Slider(UiText.Plain(name).TrimEnd(':', ' '), get, value => set(range.UseWholeNumbers ? Mathf.Round(value) : value), value => Mathf.InverseLerp(range.MinValue, range.MaxValue, value),
                share => Mathf.Lerp(range.MinValue, range.MaxValue, share), value => Number(value, "0.##"), UI.UNITSUFFIXES.PERCENT.text.Trim(), null).gameObject.AddOrGet<ToolTip>().OnToolTip = tip;
        }

        private static void DrawValve(PcPage page, Valve valve)
        {
            page.Section(UI.UISIDESCREENS.VALVESIDESCREEN.TITLE, () => valve != null
                ? string.Format(PcDialsText.PerCycle, GameUtil.GetFormattedMass(Mathf.Max(0f, valve.DesiredFlow) * Constants.SECONDS_PER_CYCLE)) : string.Empty);
            page.Slider(null, () => Mathf.Max(0f, valve.DesiredFlow) * 1000f, value => valve.ChangeFlow(value / 1000f), value => value / 1000f / valve.MaxFlow,
                share => Mathf.Round(share * valve.MaxFlow * 1000f), value => Number(value, "0.#"), GameUtil.AddTimeSliceText(UI.UNITSUFFIXES.MASS.GRAM, GameUtil.TimeSlice.PerSecond).Trim(), null);
            if (valve.DesiredFlow != valve.valveBase.CurrentFlow)
            {
                page.Paragraph(PcSelectionText.WaitingWorker, T.Att, 15f);
            }
        }

        private static void DrawLimit(PcPage page, LimitValve valve)
        {
            bool units = valve.displayUnitsInsteadOfMass;
            Func<float, string> amount = value => units ? GameUtil.GetFormattedUnits(value, GameUtil.TimeSlice.None, true, LimitValveSideScreen.FLOAT_FORMAT)
                : GameUtil.GetFormattedMass(value, GameUtil.TimeSlice.None, GameUtil.MetricMassFormat.Kilogram, true, LimitValveSideScreen.FLOAT_FORMAT);
            page.Section(UI.UISIDESCREENS.LIMIT_VALVE_SIDE_SCREEN.TITLE);
            page.Row(PcDialsText.Passed, () => valve != null ? string.Format(PcDialsText.TimeOf, amount(valve.Amount), amount(valve.Limit)) : string.Empty);
            Bar(page, () => valve != null && valve.Limit > 0f ? valve.Amount / valve.Limit : 0f, () => T.Acc);
            NonLinearSlider.Range[] ranges = valve.GetRanges();
            page.Slider(PcDialsText.StopAt, () => valve.Limit, value => valve.Limit = Mathf.Clamp(value, 0f, valve.maxLimitKg), value => PcSettings.Share(ranges, 0f, valve.maxLimitKg, value),
                share => Mathf.Round(PcSettings.ValueAt(ranges, 0f, valve.maxLimitKg, share)), value => Number(value, "0.###"), (units ? UI.UNITSUFFIXES.UNITS : UI.UNITSUFFIXES.MASS.KILOGRAM).text.Trim(),
                units ? (string)UI.UISIDESCREENS.LIMIT_VALVE_SIDE_SCREEN.SLIDER_TOOLTIP_UNITS : null);
            page.Button(UI.UISIDESCREENS.LIMIT_VALVE_SIDE_SCREEN.RESET_BUTTON, null, true, () =>
            {
                valve.ResetAmount();
                page.Refresh();
            });
        }

        private static void DrawSliders(PcPage page, SideScreenContent screen, ISliderControl[] sliders)
        {
            page.Section(screen.GetTitle());
            for (int i = 0; i < sliders.Length; i++)
            {
                PcSettings.Slide(page, sliders[i], i, sliders[i].SliderTitleKey != null ? UiText.Plain(Strings.Get(sliders[i].SliderTitleKey)) : null);
            }
        }

        // ---- Time ----

        private static Color SignalOn => Solid(GlobalAssets.Instance.colorSet.logicOnSidescreen);

        private static Color SignalOff => Solid(GlobalAssets.Instance.colorSet.logicOffSidescreen);

        private static Color Solid(Color colour) => new Color(colour.r, colour.g, colour.b, 1f);

        /// <summary>A thin bar filled from the left.</summary>
        private static void Bar(PcPage page, Func<float> share, Func<Color> colour)
        {
            RectTransform track = PcKit.Rect(page.Content, "Bar", PcPage.Side, page.Y + 2f, page.Inner, 6f);
            UiKit.Image(track, PcTheme.A(T.Ink, 0.12f), PcShapes.Fill(3f, 0f));
            RectTransform fill = PcKit.Rect(track, "Fill", 0f, 0f, 6f, 6f);
            UnityEngine.UI.Image image = UiKit.Image(fill, Color.clear, PcShapes.Fill(3f, 0f));
            page.Every(() =>
            {
                float at = Mathf.Clamp01(share());
                fill.sizeDelta = new Vector2(Mathf.Max(6f, at * page.Inner), 6f);
                image.color = at > 0f ? colour() : Color.clear;
            });
            page.Space(16f);
        }

        /// <summary>The round of a timer or of a day as a strip: green where the signal is, a mark where it is now.</summary>
        private static void Strip(PcPage page, Func<float> from, Func<float> length, Func<float> now)
        {
            RectTransform strip = PcKit.Rect(page.Content, "Strip", PcPage.Side, page.Y + 8f, page.Inner, 12f);
            UiKit.Image(strip, SignalOff, PcShapes.Fill(4f, 0f));
            // Past the end it goes on at the start.
            RectTransform green = PcKit.Rect(strip, "Green", 0f, 0f, 1f, 12f), rest = PcKit.Rect(strip, "GreenRest", 0f, 0f, 1f, 12f);
            UiKit.Image(green, SignalOn, PcShapes.Fill(4f, 0f));
            UiKit.Image(rest, SignalOn, PcShapes.Fill(4f, 0f));
            RectTransform mark = PcKit.Rect(strip, "Now", 0f, -6f, 4f, 24f);
            UiKit.Image(mark, T.T0, PcShapes.Fill(2f, 0f));
            page.Every(() =>
            {
                float start = Mathf.Clamp01(from()), end = start + Mathf.Clamp01(length());
                Stretch(green, start, Mathf.Min(1f, end), page.Inner);
                Stretch(rest, 0f, end - 1f, page.Inner);
                mark.anchoredPosition = new Vector2(Mathf.Clamp01(now()) * (page.Inner - 4f) + 4f * mark.pivot.x, mark.anchoredPosition.y);
            });
            page.Space(32f);
        }

        private static void Stretch(RectTransform part, float from, float to, float w)
        {
            float size = Mathf.Max(0f, to - from) * w;
            part.gameObject.SetActive(size >= 1f);
            part.sizeDelta = new Vector2(size, part.sizeDelta.y);
            part.anchoredPosition = new Vector2(from * w + size * part.pivot.x, part.anchoredPosition.y);
        }

        private static void DrawTimer(PcPage page, TimerSideScreen screen, LogicTimerSensor timer, System.Action redraw)
        {
            bool cycles = timer.displayCyclesMode;
            float unit = cycles ? Constants.SECONDS_PER_CYCLE : 1f;
            float min = cycles ? screen.minCycles : screen.minSeconds, max = cycles ? screen.maxCycles : screen.maxSeconds;
            string suffix = cycles ? string.Empty : (string)UI.UNITSUFFIXES.SECOND;
            Func<float, string> time = value => Number(value / unit, cycles ? "0.00" : "0") + suffix;
            page.Section(UI.UISIDESCREENS.TIMER_SIDE_SCREEN.TITLE, () => timer == null ? string.Empty : timer.onDuration + timer.offDuration == 0f ? UI.UISIDESCREENS.TIMER_SIDE_SCREEN.DISABLED
                : string.Format(PcDialsText.TimeOf, time(Mathf.Min(timer.timeElapsedInCurrentState, timer.IsSwitchedOn ? timer.onDuration : timer.offDuration)), time(timer.IsSwitchedOn ? timer.onDuration : timer.offDuration)));
            Strip(page, () => 0f, () => timer == null ? 0f : timer.onDuration + timer.offDuration == 0f ? timer.IsSwitchedOn ? 1f : 0f : timer.onDuration / (timer.onDuration + timer.offDuration), () =>
            {
                float round = timer != null ? timer.onDuration + timer.offDuration : 0f;
                return round == 0f ? 0f : ((timer.IsSwitchedOn ? 0f : timer.onDuration) + timer.timeElapsedInCurrentState) / round;
            });
            Action<System.Action> change = write =>
            {
                write();
                if (timer.onDuration + timer.offDuration == 0f)
                {
                    timer.timeElapsedInCurrentState = 0f;
                }
            };
            Func<float, float> share = value => Mathf.InverseLerp(min, max, value), at = s => cycles ? Mathf.Round(Mathf.Lerp(min, max, s) * 20f) / 20f : Mathf.Round(Mathf.Lerp(min, max, s));
            page.Slider(PcDialsText.GreenFor, () => timer.onDuration / unit, value => change(() => timer.onDuration = Mathf.Clamp(value, min, max) * unit), share, at,
                value => Number(value, cycles ? "0.##" : "0.#"), suffix.Trim(), UiText.Plain(string.Format(UI.UISIDESCREENS.TIMER_SIDE_SCREEN.GREEN_DURATION_TOOLTIP, string.Empty)).Split('\n')[0]);
            page.Slider(PcDialsText.RedFor, () => timer.offDuration / unit, value => change(() => timer.offDuration = Mathf.Clamp(value, min, max) * unit), share, at,
                value => Number(value, cycles ? "0.##" : "0.#"), suffix.Trim(), UiText.Plain(string.Format(UI.UISIDESCREENS.TIMER_SIDE_SCREEN.RED_DURATION_TOOLTIP, string.Empty)).Split('\n')[0]);
            page.Space(4f);
            page.Choice(new string[] { PcDialsText.Seconds, PcDialsText.Cycles }, () => cycles ? 1 : 0, i =>
            {
                timer.displayCyclesMode = i == 1;
                redraw();
            });
            page.Space(4f);
            page.Button(PcDialsText.StartAgain, null, true, timer.ResetTimer);
        }

        private static void DrawDaytime(PcPage page, LogicTimeOfDaySensor sensor)
        {
            page.Section(UI.UISIDESCREENS.TIME_RANGE_SIDE_SCREEN.TITLE, () => PcSelectionText.Now + " " + GameUtil.GetFormattedPercent(GameClock.Instance.GetCurrentCycleAsPercentage() * 100f));
            Strip(page, () => sensor != null ? sensor.startTime : 0f, () => sensor != null ? sensor.duration : 0f, GameClock.Instance.GetCurrentCycleAsPercentage);
            Percent(page, PcDialsText.GreenFrom, () => sensor.startTime, value => sensor.startTime = value,
                () => string.Format(UI.UISIDESCREENS.TIME_RANGE_SIDE_SCREEN.ON_TOOLTIP, GameUtil.GetFormattedPercent(sensor.startTime * 100f)));
            Percent(page, PcDialsText.GreenFor, () => sensor.duration, value => sensor.duration = value,
                () => string.Format(UI.UISIDESCREENS.TIME_RANGE_SIDE_SCREEN.DURATION_TOOLTIP, GameUtil.GetFormattedPercent(sensor.duration * 100f)));
        }

        private static void Percent(PcPage page, string name, Func<float> get, Action<float> set, Func<string> tip)
        {
            page.Slider(name, () => get() * 100f, value => set(Mathf.Clamp01(value / 100f)), value => value / 100f, share => Mathf.Round(share * 100f), value => Number(value, "0.#"),
                UI.UNITSUFFIXES.PERCENT.text.Trim(), null).gameObject.AddOrGet<ToolTip>().OnToolTip = tip;
        }

        // ---- Signals ----

        private static void DrawToggle(PcPage page, PlayerControlledToggleSideScreen screen, System.Action redraw)
        {
            page.Section(screen.GetTitle());
            IPlayerControlledToggle toggle = screen.target;
            Func<bool> on = () => screen.target != null && screen.target.ToggledOn() != screen.target.ToggleRequested;
            bool signal = toggle is LogicSwitch;
            page.Switch(signal ? PcDialsText.Signal : PcDialsText.On, on, _ =>
            {
                screen.ClickToggle();
                redraw();
            });
            if (toggle.ToggleRequested)
            {
                page.Paragraph(PcDialsText.WhenUnpaused, T.Att, 15f);
            }
        }

        private static void DrawTurbo(PcPage page, TurboModeSideScreen screen)
        {
            page.Section(null);
            page.Switch(PcDialsText.TurboMode, () => screen.target != null && screen.target.IsTurboModeActive, _ => screen.OnClick(), UI.UISIDESCREENS.TURBOMODE_SIDE_SCREEN.TOGGLE_TOOLTIP);
        }

        private static void DrawCritters(PcPage page, CritterSensorSideScreen screen)
        {
            page.Section(null);
            page.Switch(PcDialsText.CountCritters, () => screen.targetSensor != null && screen.targetSensor.countCritters, _ => screen.ToggleCritters());
            page.Switch(PcDialsText.CountEggs, () => screen.targetSensor != null && screen.targetSensor.countEggs, _ => screen.ToggleEggs());
        }

        private static void DrawCounter(PcPage page, CounterSideScreen screen)
        {
            LogicCounter counter = screen.targetLogicCounter;
            page.Section(UI.UISIDESCREENS.COUNTER_SIDE_SCREEN.TITLE, () => counter != null ? string.Format(PcDialsText.TimeOf, counter.currentCount, counter.maxCount) : string.Empty);
            page.Slider(PcDialsText.GreenAt, () => counter.maxCount, value => screen.SetMaxCount(Mathf.Clamp(Mathf.RoundToInt(value), 1, 10)), value => (value - 1f) / 9f, share => Mathf.Round(1f + share * 9f),
                value => Number(value, "0"), null, null);
            page.Switch(UI.UISIDESCREENS.COUNTER_SIDE_SCREEN.ADVANCED_MODE, () => counter != null && counter.advancedMode, _ => screen.ToggleAdvanced(),
                UI.UISIDESCREENS.COUNTER_SIDE_SCREEN.TOOLTIPS.ADVANCED_MODE);
            page.Space(4f);
            page.Button(PcDialsText.BackToZero, null, true, () =>
            {
                screen.ResetCounter();
                page.Refresh();
            });
        }

        private static void DrawBits(PcPage page, SideScreenContent screen, LogicBitSelectorSideScreen bits)
        {
            ILogicRibbonBitSelector ribbon = bits.target;
            bool reads = ribbon.SideScreenDisplayReaderDescription();
            Func<bool, string> word = on => PcPage.Tint((string)(on ? PcDialsText.Green : PcDialsText.Red), on ? SignalOn : SignalOff);
            page.Section(screen.GetTitle(), () => bits.target == null || bits.target.Equals(null) ? string.Empty : word((reads ? bits.target.GetOutputValue() : bits.target.GetInputValue()) > 0));
            page.Paragraph(reads ? UI.UISIDESCREENS.LOGICBITSELECTORSIDESCREEN.RIBBON_READER_DESCRIPTION : UI.UISIDESCREENS.LOGICBITSELECTORSIDESCREEN.RIBBON_WRITER_DESCRIPTION, T.T2, 15f);
            page.Space(6f);
            page.Choice(Enumerable.Range(1, ribbon.GetBitDepth()).Select(n => string.Format(UI.UISIDESCREENS.LOGICBITSELECTORSIDESCREEN.BIT, n)).ToList(), () => bits.target == null || bits.target.Equals(null) ? -1 : bits.target.GetBitSelection(),
                bits.SelectToggle);
            // The signal of each bit, under its button.
            int count = ribbon.GetBitDepth();
            const float gap = 5f;
            float w = (page.Inner - gap * (count - 1)) / count;
            for (int i = 0; i < count; i++)
            {
                int bit = i;
                UnityEngine.UI.Image light = UiKit.Image(PcKit.Rect(page.Content, "Bit", PcPage.Side + i * (w + gap), page.Y, w, 5f), Color.clear, PcShapes.Fill(2f, 0f));
                page.Every(() => light.color = bits.target != null && !bits.target.Equals(null) && bits.target.IsBitActive(bit) ? SignalOn : SignalOff);
            }
            page.Space(10f);
        }

        private static IEnumerable<LogicBroadcaster> Senders()
        {
            return Components.LogicBroadcasters.Items.Where(sender => !sender.IsNullOrDestroyed()).OrderBy(sender => sender.GetProperName(), StringComparer.CurrentCulture);
        }

        private static void DrawChannels(PcPage page, LogicBroadcastReceiver receiver, System.Action redraw)
        {
            page.Section(UI.UISIDESCREENS.LOGICBROADCASTCHANNELSIDESCREEN.TITLE);
            bool any = false;
            foreach (LogicBroadcaster each in Senders())
            {
                any = true;
                LogicBroadcaster sender = each;
                bool near = LogicBroadcastReceiver.CheckRange(sender.gameObject, receiver.gameObject);
                WorldContainer world = sender.GetMyWorld();
                Tuple<Sprite, Color> icon = Def.GetUISprite(sender.gameObject);
                page.Thing(icon?.first, icon?.second, UiText.Plain(sender.GetProperName()), () => world != null ? world.GetProperName() : string.Empty,
                    () => "<size=14.5>" + (near ? UI.UISIDESCREENS.LOGICBROADCASTCHANNELSIDESCREEN.IN_RANGE : UI.UISIDESCREENS.LOGICBROADCASTCHANNELSIDESCREEN.OUT_OF_RANGE) + "</size>", null, () => near ? T.T2 : T.Att, () =>
                    {
                        receiver.SetChannel(sender);
                        redraw();
                    }, choice: receiver.GetChannel() == sender);
            }
            if (!any)
            {
                page.Paragraph(PcDialsText.NoSender, T.T2);
                page.Paragraph(UI.UISIDESCREENS.LOGICBROADCASTCHANNELSIDESCREEN.NO_SENDERS_DESC, T.T2, 15f);
            }
        }

        private static void DrawOptions(PcPage page, SideScreenContent screen, INToggleSideScreenControl options)
        {
            page.Section(screen.GetTitle());
            page.Choice(options.Options.Select(option => option.text).ToList(), () => options.QueuedOption, options.QueueSelectedOption, 16f, options.Tooltips.Select(tip => tip.text).ToList());
            if (!string.IsNullOrEmpty(options.Description))
            {
                page.Paragraph(options.Description, T.T2, 15f);
            }
        }

        // ---- Direction ----

        private static void DrawDirection(PcPage page, GameObject target)
        {
            IHighEnergyParticleDirection beam = target.GetComponent<IHighEnergyParticleDirection>();
            page.Section(PcDialsText.Direction);
            const float cell = 42f, gap = 5f;
            float left = PcPage.Side + (page.Inner - 3f * cell - 2f * gap) / 2f, top = page.Y;
            Tuple<Sprite, Color> picture = Def.GetUISprite(target);
            PcKit.Icon(page.Content, "Building", picture?.first, left + cell + gap + 3f, top + cell + gap + 3f, cell - 6f, cell - 6f, picture?.second);
            for (int i = 0; i < 8; i++)
            {
                EightDirection way = EightDirectionUtil.AngleToDirection(i * 45);
                // From up, against the clock.
                Vector2 step = Quaternion.Euler(0f, 0f, i * 45f) * Vector2.up;
                RectTransform rt = PcKit.Rect(page.Content, "Way " + way, left + (Mathf.RoundToInt(step.x) + 1) * (cell + gap), top + (1 - Mathf.RoundToInt(step.y)) * (cell + gap), cell, cell);
                PcButton button = rt.gameObject.AddComponent<PcButton>();
                button.Back = UiKit.Image(rt, Color.clear, PcShapes.Fill(8f, 0f), true);
                UnityEngine.UI.Image arrow = PcKit.Icon(rt, "Arrow", PcGlyphs.To, (cell - 20f) / 2f, (cell - 20f) / 2f, 20f, 20f, T.T2);
                arrow.rectTransform.localEulerAngles = new Vector3(0f, 0f, 90f + i * 45f);
                button.Clicked = () =>
                {
                    beam.Direction = way;
                    global::Game.Instance.ForceOverlayUpdate(true);
                    page.Refresh();
                };
                page.Every(() =>
                {
                    bool on = target != null && beam.Direction == way;
                    button.RestColour = on ? T.T1 : PcTheme.A(T.Ink, 0.055f);
                    button.HoverColour = on ? T.T1 : PcTheme.A(T.Ink, 0.14f);
                    button.Refresh();
                    arrow.color = on ? T.OnLight : T.T2;
                });
            }
            page.Space(3f * cell + 2f * gap + 6f);
        }

        // ---- Notifier ----

        private static readonly NotificationType[] kinds = { NotificationType.Neutral, NotificationType.Bad, NotificationType.DuplicantThreatening };

        private static void DrawAlarm(PcPage page, AlarmSideScreen screen)
        {
            LogicAlarm alarm = screen.targetAlarm;
            page.Section(PcDialsText.Notification);
            Typed(page, PcDialsText.NotificationName, alarm.notificationName, 30, text => alarm.notificationName = text, screen);
            Typed(page, PcDialsText.NotificationTip, alarm.notificationTooltip, 90, text => alarm.notificationTooltip = text, screen);
            page.Space(6f);
            page.Choice(new string[] { PcDialsText.KindNeutral, PcDialsText.KindBad, PcDialsText.KindThreat }, () => alarm != null ? Array.IndexOf(kinds, alarm.notificationType) : -1, i =>
            {
                screen.SelectType(kinds[i]);
                string sound = GlobalAssets.GetSound(NotificationScreen.Instance.GetNotificationSound(kinds[i]), true);
                if (sound != null)
                {
                    KMonoBehaviour.PlaySound(sound);
                }
            });
            page.Space(4f);
            page.Switch(PcDialsText.PausesGame, () => alarm != null && alarm.pauseOnNotify, _ => screen.TogglePause());
            page.Switch(PcDialsText.MovesView, () => alarm != null && alarm.zoomOnNotify, _ => screen.ToggleZoom());
        }

        private static void Typed(PcPage page, string name, string text, int max, Action<string> set, AlarmSideScreen screen)
        {
            const float nameW = 112f;
            PcKit.SetLines(PcKit.Label(page.Content, "FieldName", string.Empty, PcPage.Side, page.Y, nameW - 8f, 36f, 16f, T.T1), name);
            RectTransform box = PcKit.Rect(page.Content, "Field " + name, PcPage.Side + nameW, page.Y, page.Inner - nameW, 36f);
            UiKit.Image(box, T.FieldBack(0.4f), PcShapes.Fill(8f, 0f), true);
            UiKit.Image(UiKit.Fill(box, "Edge"), T.EdgeOf(T.Line2), PcShapes.Outline(8f, 0f, 1f));
            PcPage.Field(box, text, string.Empty, max, 10f, page.Inner - nameW - 20f, 36f, TextAlignmentOptions.Left).onEndEdit.Listen(typed =>
            {
                set(typed);
                screen.UpdateNotification(true);
            });
            page.Space(42f);
        }

        // ---- Lists ----

        private static IEnumerable<ICheckboxListGroupControl> Checklists(GameObject target)
        {
            return target.GetAllSMI<ICheckboxListGroupControl>().Concat(target.GetComponents<ICheckboxListGroupControl>());
        }

        private static string TitleOf(ICheckboxListGroupControl.ListGroup group) => (group.resolveTitleCallback != null ? group.resolveTitleCallback(group.title) : group.title) ?? string.Empty;

        /// <summary>A quest's goals: what is done has a tick.</summary>
        private static void DrawChecklist(PcPage page, SideScreenContent screen, GameObject target)
        {
            page.Section(screen.GetTitle());
            bool first = true;
            foreach (ICheckboxListGroupControl list in Checklists(target))
            {
                if (first && !string.IsNullOrWhiteSpace(list.Description))
                {
                    page.Paragraph(list.Description, T.T2, 15f);
                }
                first = false;
                foreach (ICheckboxListGroupControl.ListGroup group in list.GetData())
                {
                    page.Space(6f);
                    page.Paragraph(TitleOf(group), null, 16f, true);
                    foreach (ICheckboxListGroupControl.CheckboxItem each in group.checkboxItems)
                    {
                        ICheckboxListGroupControl.CheckboxItem item = each;
                        Match link = item.overrideLinkActions != null ? Regex.Match(item.text ?? string.Empty, "<link=\"([^\"]+)\"") : Match.Empty;
                        RectTransform row = page.Row(UiText.Plain(item.text), null, null, item.isOn ? UiGlyphs.Check : PcGlyphs.Ring, item.isOn ? T.Good : T.T3,
                            link.Success ? () => item.overrideLinkActions(link.Groups[1].Value) : (System.Action)null, 0f, 0f, item.isOn ? T.T2 : T.T0);
                        row.gameObject.AddOrGet<ToolTip>().OnToolTip = () => item.resolveTooltipCallback != null ? item.resolveTooltipCallback(item.tooltip, list) : item.tooltip ?? string.Empty;
                    }
                }
            }
        }

        private struct Detected
        {
            public string Name;
            public Sprite Icon;
            public bool On;
            public System.Action Pick;
        }

        private static List<Detected> Targets(GameObject target)
        {
            List<Detected> list = new List<Detected>();
            Sprite meteors = Assets.GetSprite("meteors"), rocket = Assets.GetSprite("rocket_landing");
            if (DlcManager.IsExpansion1Active())
            {
                ClusterCometDetector.Instance detector = target.GetSMI<ClusterCometDetector.Instance>();
                Action<string, Sprite, ClusterCometDetector.Instance.ClusterCometDetectorState, Clustercraft> add = (name, icon, state, craft) => list.Add(new Detected
                {
                    Name = name,
                    Icon = icon,
                    On = detector.GetDetectorState() == state && detector.GetClustercraftTarget() == craft,
                    Pick = () =>
                    {
                        detector.SetDetectorState(state);
                        detector.SetClustercraftTarget(craft);
                    },
                });
                add(UI.UISIDESCREENS.COMETDETECTORSIDESCREEN.COMETS, meteors, ClusterCometDetector.Instance.ClusterCometDetectorState.MeteorShower, null);
                add(UI.UISIDESCREENS.COMETDETECTORSIDESCREEN.DUPEMADE, Assets.GetSprite("dupe_made_ballistics"), ClusterCometDetector.Instance.ClusterCometDetectorState.BallisticObject, null);
                foreach (Clustercraft craft in Components.Clustercrafts)
                {
                    add(craft.Name, rocket, ClusterCometDetector.Instance.ClusterCometDetectorState.Rocket, craft);
                }
                return list;
            }
            CometDetector.Instance old = target.GetSMI<CometDetector.Instance>();
            list.Add(new Detected { Name = UI.UISIDESCREENS.COMETDETECTORSIDESCREEN.COMETS, Icon = meteors, On = old.GetTargetCraft() == null, Pick = () => old.SetTargetCraft(null) });
            foreach (Spacecraft craft in SpacecraftManager.instance.GetSpacecraft())
            {
                LaunchConditionManager ship = craft.launchConditions;
                list.Add(new Detected { Name = craft.GetRocketName(), Icon = rocket, On = old.GetTargetCraft() == ship, Pick = () => old.SetTargetCraft(ship) });
            }
            return list;
        }

        private static void DrawDetector(PcPage page, GameObject target, System.Action redraw)
        {
            page.Section(PcDialsText.Detects);
            foreach (Detected each in Targets(target))
            {
                Detected one = each;
                page.Thing(one.Icon, T.T1, UiText.Plain(one.Name), null, null, click: () =>
                {
                    one.Pick();
                    redraw();
                }, choice: one.On);
            }
        }

        private static IEnumerable<RemoteWorkerDock> Docks(RemoteWorkTerminal terminal) => Components.RemoteWorkerDocks.GetItems(terminal.GetMyWorldId())
            .Concat(RemoteWork.OtherDocks(terminal));

        private static void DrawTerminal(PcPage page, RemoteWorkTerminal terminal, System.Action redraw)
        {
            page.Section(UI.UISIDESCREENS.REMOTE_WORK_TERMINAL_SIDE_SCREEN.TITLE);
            Action<RemoteWorkerDock> pick = dock =>
            {
                // A second click shows it, as in the game.
                if (dock != null && terminal.FutureDock == dock)
                {
                    CameraController.Instance.ActiveWorldStarWipe(dock.GetMyWorldId(), dock.transform.GetPosition());
                }
                terminal.FutureDock = dock;
                redraw();
            };
            page.Thing(null, null, UI.UISIDESCREENS.REMOTE_WORK_TERMINAL_SIDE_SCREEN.NOTHING_SELECTED, null, null, click: () => pick(null), choice: terminal.FutureDock == null, bare: true);
            foreach (RemoteWorkerDock each in Docks(terminal))
            {
                RemoteWorkerDock dock = each;
                Tuple<Sprite, Color> icon = Def.GetUISprite(dock.gameObject);
                string place = null, cost = null, tip = UI.UISIDESCREENS.REMOTE_WORK_TERMINAL_SIDE_SCREEN.DOCK_TOOLTIP;
                if (dock.GetMyWorldId() != terminal.GetMyWorldId())
                {
                    RemoteWork.Describe(terminal, dock, out place, out cost, out tip);
                }
                page.Thing(icon?.first, icon?.second, UiText.Plain(dock.GetProperName()), place == null ? (Func<string>)null : () => place, cost == null ? (Func<string>)null : () => cost,
                    click: () => pick(dock), choice: terminal.FutureDock == dock, tip: tip);
            }
        }

        // ---- Progress, research, printing ----

        private static void DrawProgress(PcPage page, IProgressBarSideScreen progress)
        {
            page.Section(null);
            RectTransform row = page.Row(UiText.Plain(progress.GetProgressBarTitleLabel()).TrimEnd(':', ' '), () => UiText.Plain(progress.GetProgressBarLabel()));
            row.gameObject.AddOrGet<ToolTip>().OnToolTip = progress.GetProgressBarTooltip;
            Bar(page, progress.GetProgressBarFillPercentage, () => T.Acc);
        }

        private static void DrawResearch(PcPage page, GameObject target)
        {
            string kind = target.TryGetComponent(out ResearchCenter station) ? station.research_point_type_id : target.GetComponent<NuclearResearchCenter>().researchTypeID;
            TechInstance now = Research.Instance.GetActiveResearch();
            page.Section(PcSelectionText.Research);
            if (now == null)
            {
                page.Paragraph(PcDialsText.NoResearch, T.Att);
            }
            else
            {
                page.Paragraph(now.tech.Name, T.T0, 17f, true);
                bool needed = false;
                foreach (KeyValuePair<string, float> cost in now.tech.costsByResearchTypeID.Where(cost => cost.Value > 0f).OrderBy(cost => cost.Key == kind ? 0 : 1))
                {
                    ResearchType type = Research.Instance.researchTypes.GetResearchType(cost.Key);
                    bool own = cost.Key == kind;
                    needed |= own;
                    page.Row(UiText.Plain(type.name), () => string.Format(PcDialsText.TimeOf, Number(now.progressInventory.PointsByTypeID[cost.Key], "0.#"), Number(cost.Value, "0.#")), own ? T.T0 : T.T3, type.sprite,
                        PcTheme.A(Color.white, own ? 1f : 0.5f), ink: own ? T.T1 : T.T3);
                    if (own)
                    {
                        Bar(page, () => now.progressInventory.PointsByTypeID[cost.Key] / cost.Value, () => T.Acc);
                    }
                }
                if (!needed)
                {
                    page.Paragraph(PcDialsText.NotNeededHere, T.Att, 15f);
                }
            }
            page.Space(6f);
            page.Button(PcMessagesText.OpenResearch, null, true, () => ManagementMenu.Instance.ToggleResearch(), now == null);
        }

        private static void DrawTelescope(PcPage page)
        {
            bool chosen = SpacecraftManager.instance.HasAnalysisTarget();
            page.Section(null);
            page.Paragraph(chosen ? UI.UISIDESCREENS.TELESCOPESIDESCREEN.ANALYSIS_TARGET_SELECTED : UI.UISIDESCREENS.TELESCOPESIDESCREEN.NO_SELECTED_ANALYSIS_TARGET, chosen ? T.T1 : T.Att);
            page.Space(4f);
            page.Button(PcDialsText.OpenStarmap, null, true, () => ManagementMenu.Instance.ToggleStarmap(), !chosen);
        }

        private const int MaxCharges = 3;

        private static bool CanIntercept(HijackedHeadquarters.Instance smi)
        {
            return smi.sm.passcodeUnlocked.Get(smi) && Immigration.Instance.ImmigrantsAvailable && smi.sm.interceptCharges.Get(smi) < MaxCharges;
        }

        private static bool CanPrint(HijackedHeadquarters.Instance smi) => smi.IsInsideState(smi.sm.operational.readyToPrint.pre) || smi.IsInsideState(smi.sm.operational.readyToPrint.loop);

        private static void DrawPrinterceptor(PcPage page, HijackedHeadquarters.Instance smi, System.Action redraw)
        {
            page.Section(null);
            if (!smi.sm.passcodeUnlocked.Get(smi))
            {
                page.Paragraph(UI.UISIDESCREENS.PRINTERCEPTORSIDESCREEN.LOCKED_LABEL, T.Att);
                return;
            }
            Tuple<Sprite, Color> pod = Def.GetUISprite("Headquarters");
            page.Row(PcDialsText.Charges, () => string.Format(PcDialsText.TimeOf, smi.sm.interceptCharges.Get(smi), MaxCharges), null, pod.first, pod.second);
            page.Space(6f);
            bool print = CanPrint(smi), intercept = CanIntercept(smi);
            page.Button(PcSettings.Calm(UI.UISIDESCREENS.PRINTERCEPTORSIDESCREEN.BUTTON_PRINT), print ? UI.UISIDESCREENS.PRINTERCEPTORSIDESCREEN.PRINT_TOOLTIP : UI.UISIDESCREENS.PRINTERCEPTORSIDESCREEN.PRINT_TOOLTIP_DISABLED,
                print, smi.ActivatePrintInterface, true);
            page.Button(PcSettings.Calm(UI.UISIDESCREENS.PRINTERCEPTORSIDESCREEN.BUTTON_INTERCEPTOR), intercept ? UI.UISIDESCREENS.PRINTERCEPTORSIDESCREEN.INTERCEPT_TOOLTIP
                : smi.sm.interceptCharges.Get(smi) >= MaxCharges ? UI.UISIDESCREENS.PRINTERCEPTORSIDESCREEN.INTERCEPT_TOOLTIP_DISABLED_TOO_FULL : UI.UISIDESCREENS.PRINTERCEPTORSIDESCREEN.INTERCEPT_TOOLTIP_DISABLED,
                intercept, () =>
                {
                    smi.Intercept();
                    redraw();
                });
        }

        private static void DrawImpactor(PcPage page, BaseGameImpactorImperativeSideScreen screen)
        {
            LargeImpactorStatus.Instance status = screen.StatusMonitor;
            if (status == null)
            {
                return;
            }
            page.Section(null);
            page.Row(PcDialsText.ImpactorHealth, () => string.Format(PcDialsText.TimeOf, status.Health, status.def.MAX_HEALTH));
            Bar(page, () => (float)status.Health / status.def.MAX_HEALTH, () => T.Bad);
            page.Row(PcDialsText.ImpactorTime, () => GameUtil.GetFormattedCycles(status.TimeRemainingBeforeCollision));
            Bar(page, () => status.TimeRemainingBeforeCollision / LargeImpactorEvent.GetImpactTime(), () => T.Acc);
        }

        // ---- Pixel Pack ----

        private static void DrawPixels(PcPage page, PixelPackSideScreen screen, System.Action redraw)
        {
            PixelPack pack = screen.targetPixelPack;
            Color with = paint ?? screen.paintingColor;
            page.Section(UiText.Plain(BUILDINGS.PREFABS.PIXELPACK.NAME));
            Pixels(page, PcDialsText.ColoursGreen, pack, pair => pair.activeColor, (pair, colour) => new PixelPack.ColorPair { activeColor = colour, standbyColor = pair.standbyColor }, with, redraw);
            Pixels(page, PcDialsText.ColoursRed, pack, pair => pair.standbyColor, (pair, colour) => new PixelPack.ColorPair { activeColor = pair.activeColor, standbyColor = colour }, with, redraw);
            page.Space(4f);
            page.Choice(new string[] { PcDialsText.CopyToRed, PcDialsText.CopyToGreen }, () => -1, i =>
            {
                if (i == 0)
                {
                    screen.CopyActiveToStandby();
                }
                else
                {
                    screen.CopyStandbyToActive();
                }
                redraw();
            });
            page.Choice(new string[] { PcDialsText.SwapColours }, () => -1, _ =>
            {
                screen.SwapColors();
                redraw();
            });
            page.Section(PcDialsText.PaintWith);
            const int columns = 14;
            const float gap = 4f;
            float cell = (page.Inner - gap * (columns - 1)) / columns, top = page.Y;
            HashSet<Color> used = new HashSet<Color>(pack.colorSettings.SelectMany(pair => new[] { pair.activeColor, pair.standbyColor }));
            for (int i = 0; i < screen.colorSwatch.Count; i++)
            {
                Color colour = screen.colorSwatch[i];
                RectTransform rt = Swatch(page, colour, PcPage.Side + i % columns * (cell + gap), top + i / columns * (cell + gap), cell, cell, () =>
                {
                    paint = colour;
                    redraw();
                });
                if (colour == with)
                {
                    UiKit.Image(PcKit.Rect(rt, "Ring", -3f, -3f, cell + 6f, cell + 6f), T.T0, PcShapes.Outline(6f, 0f, 2f));
                }
                if (used.Contains(colour))
                {
                    PcKit.Icon(rt, "Used", PcGlyphs.Dot, (cell - 9f) / 2f, (cell - 9f) / 2f, 9f, 9f, colour.grayscale > 0.5f ? Color.black : Color.white);
                }
            }
            page.Space(Mathf.Ceil(screen.colorSwatch.Count / (float)columns) * (cell + gap));
        }

        private static void Pixels(PcPage page, string name, PixelPack pack, Func<PixelPack.ColorPair, Color> get, Func<PixelPack.ColorPair, Color, PixelPack.ColorPair> set, Color with, System.Action redraw)
        {
            const float nameW = 86f, h = 38f;
            PcKit.SetLines(PcKit.Label(page.Content, "Side", string.Empty, PcPage.Side, page.Y, nameW - 6f, h, 16f, T.T1), name);
            float w = (page.Inner - nameW) / pack.colorSettings.Count;
            for (int i = 0; i < pack.colorSettings.Count; i++)
            {
                int at = i;
                Swatch(page, get(pack.colorSettings[i]), PcPage.Side + nameW + i * w, page.Y, w - 4f, h, () =>
                {
                    pack.colorSettings[at] = set(pack.colorSettings[at], with);
                    pack.UpdateColors();
                    redraw();
                });
            }
            page.Space(h + 6f);
        }

        private static RectTransform Swatch(PcPage page, Color colour, float x, float y, float w, float h, System.Action click)
        {
            RectTransform rt = PcKit.Rect(page.Content, "Colour", x, y, w, h);
            PcButton button = rt.gameObject.AddComponent<PcButton>();
            button.Back = UiKit.Image(rt, Color.clear, PcShapes.Fill(4f, 0f), true);
            button.RestColour = colour;
            button.HoverColour = Color.Lerp(colour, Color.white, 0.2f);
            button.Clicked = click;
            button.Refresh();
            UiKit.Image(UiKit.Fill(rt, "Edge"), PcTheme.A(T.Ink, 0.3f), PcShapes.Outline(4f, 0f, 1f));
            return rt;
        }
    }
}
