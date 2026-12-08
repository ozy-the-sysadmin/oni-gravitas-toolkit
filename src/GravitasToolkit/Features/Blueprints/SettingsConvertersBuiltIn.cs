using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;

namespace GravitasToolkit.Features.Blueprints
{
    /// <summary>A converter whose values change meaning when the blueprint is mirrored left-right
    /// (DirectionControl's Left/Right). <see cref="BlueprintTransforms.Mirror"/> calls it.</summary>
    public interface IMirrorableSettings
    {
        void Mirror(IDictionary<string, string> settings);
    }

    /// <summary>
    /// The converters shipped with the feature. Each mirrors the vanilla OnCopySettings handler of its component
    /// (read in the U60 decompile) and clamps to the target's own range. Out of scope by design: AccessControl
    /// (per Duplicant), PlantablePlot seeds and receptacle requests (colony-specific), priority (from the tool).
    /// </summary>
    internal static class BuiltInSettingsConverters
    {
        internal static IEnumerable<ISettingsConverter> Create()
        {
            yield return new FilterableConverter();
            yield return new FlatTagFilterableConverter();
            yield return new TreeFilterableConverter();
            yield return new ThresholdConverter();
            yield return new ActivationRangeConverter();
            yield return new CapacityConverter();
            yield return new TimerConverter();
            yield return new TimeOfDayConverter();
            yield return new CounterConverter();
            yield return new GateDelayConverter();
            yield return new LogicSwitchConverter();
            yield return new CircuitSwitchConverter();
            yield return new DoorConverter();
            yield return new SweepOnlyConverter();
            yield return new ValveConverter();
            yield return new LimitValveConverter();
            yield return new CritterSensorConverter();
            yield return new AutomatableConverter();
            yield return new NameConverter();
            yield return new FabricatorConverter();
            yield return new IncubatorConverter();
            yield return new DirectionConverter();
            yield return new RibbonBitConverter();
        }

        /// <summary>Filterable (element filters, element sensors): the vanilla reconstruct key, so a site placed by a
        /// blueprint gets it applied by the game itself too (Constructable.FinishConstruction).</summary>
        private sealed class FilterableConverter : ISettingsConverter
        {
            private const string Key = "Filterable.selectedTag";

            public string Id => "Filterable";

            public void Capture(GameObject source, IDictionary<string, string> into)
            {
                Filterable f = source.GetComponent<Filterable>();
                if (f != null && f.SelectedTag.IsValid && f.SelectedTag != GameTags.Void)
                {
                    into[Key] = f.SelectedTag.Name;
                }
            }

            public void Apply(GameObject target, IReadOnlyDictionary<string, string> from)
            {
                Filterable f = target.GetComponent<Filterable>();
                if (f == null || !from.TryGetValue(Key, out string name) || string.IsNullOrEmpty(name))
                {
                    return;
                }
                Tag tag = new Tag(name);
                foreach (HashSet<Tag> options in f.GetTagOptions().Values)
                {
                    if (options.Contains(tag))
                    {
                        f.SelectedTag = tag;
                        return;
                    }
                }
            }

            public void Describe(IReadOnlyDictionary<string, string> from, List<string> lines)
            {
                if (from.TryGetValue(Key, out string name))
                {
                    lines.Add(string.Format(BlueprintsText.SettingFilter, SettingsConverters.TagName(name)));
                }
            }
        }

        /// <summary>FlatTagFilterable (it drives the building's TreeFilterable; handled before it).</summary>
        private sealed class FlatTagFilterableConverter : ISettingsConverter
        {
            private const string Key = "FlatTagFilterable.tags";

            public string Id => "FlatTagFilterable";

            public void Capture(GameObject source, IDictionary<string, string> into)
            {
                FlatTagFilterable f = source.GetComponent<FlatTagFilterable>();
                if (f != null && f.selectedTags.Count > 0)
                {
                    into[Key] = JoinTags(f.selectedTags);
                }
            }

            public void Apply(GameObject target, IReadOnlyDictionary<string, string> from)
            {
                FlatTagFilterable f = target.GetComponent<FlatTagFilterable>();
                if (f == null || !from.TryGetValue(Key, out string list))
                {
                    return;
                }
                HashSet<Tag> wanted = SplitTags(list);
                f.selectedTags.Clear();
                foreach (Tag tag in f.tagOptions)
                {
                    if (wanted.Contains(tag))
                    {
                        f.SelectTag(tag, true);
                    }
                }
                TreeFilterable tree = target.GetComponent<TreeFilterable>();
                if (tree != null)
                {
                    tree.UpdateFilters(new HashSet<Tag>(f.selectedTags));
                }
            }

            public void Describe(IReadOnlyDictionary<string, string> from, List<string> lines)
            {
                if (from.TryGetValue(Key, out string list))
                {
                    lines.Add(string.Format(BlueprintsText.SettingAccepts, DescribeTags(list)));
                }
            }
        }

        /// <summary>TreeFilterable (storage bins, refrigerators, ration boxes, conveyor loaders...).</summary>
        private sealed class TreeFilterableConverter : ISettingsConverter
        {
            private const string Key = "TreeFilterable.tags";

            public string Id => "TreeFilterable";

            public void Capture(GameObject source, IDictionary<string, string> into)
            {
                TreeFilterable f = source.GetComponent<TreeFilterable>();
                if (f != null && f.copySettingsEnabled && source.GetComponent<FlatTagFilterable>() == null)
                {
                    into[Key] = JoinTags(f.GetTags());
                }
            }

            public void Apply(GameObject target, IReadOnlyDictionary<string, string> from)
            {
                TreeFilterable f = target.GetComponent<TreeFilterable>();
                if (f == null || !f.copySettingsEnabled || target.GetComponent<FlatTagFilterable>() != null
                    || !from.TryGetValue(Key, out string list))
                {
                    return;
                }
                HashSet<Tag> tags = new HashSet<Tag>();
                foreach (string name in list.Split(','))
                {
                    if (name.Length == 0)
                    {
                        continue;
                    }
                    // Accepted entries are items, elements or the game's category tags; anything else is dropped.
                    Tag tag = new Tag(name);
                    if (SettingsConverters.KnownTag(name).HasValue || DiscoveredResources.Instance != null
                        && DiscoveredResources.Instance.GetDiscoveredResourcesFromTag(tag).Count > 0)
                    {
                        tags.Add(tag);
                    }
                }
                f.UpdateFilters(tags);
            }

            public void Describe(IReadOnlyDictionary<string, string> from, List<string> lines)
            {
                if (from.TryGetValue(Key, out string list))
                {
                    lines.Add(list.Length == 0 ? BlueprintsText.SettingAcceptsNothing : string.Format(BlueprintsText.SettingAccepts, DescribeTags(list)));
                }
            }
        }

        /// <summary>Every IThresholdSwitch: temperature, pressure, light, wattage, germ, radiation, mass, particle and
        /// critter sensors, pipe sensors, thermo switches.</summary>
        private sealed class ThresholdConverter : ISettingsConverter
        {
            private const string Value = "Threshold.value";
            private const string Above = "Threshold.above";

            public string Id => "Threshold";

            public void Capture(GameObject source, IDictionary<string, string> into)
            {
                IThresholdSwitch s = source.GetComponent<IThresholdSwitch>();
                if (s != null)
                {
                    into[Value] = SettingsConverters.F(s.Threshold);
                    into[Above] = SettingsConverters.B(s.ActivateAboveThreshold);
                }
            }

            public void Apply(GameObject target, IReadOnlyDictionary<string, string> from)
            {
                IThresholdSwitch s = target.GetComponent<IThresholdSwitch>();
                if (s == null)
                {
                    return;
                }
                if (SettingsConverters.TryFloat(from, Value, out float value))
                {
                    s.Threshold = SettingsConverters.Clamp(value, s.RangeMin, s.RangeMax);
                }
                if (SettingsConverters.TryBool(from, Above, out bool above))
                {
                    s.ActivateAboveThreshold = above;
                }
            }

            public void Describe(IReadOnlyDictionary<string, string> from, List<string> lines)
            {
                if (SettingsConverters.TryFloat(from, Value, out float value))
                {
                    SettingsConverters.TryBool(from, Above, out bool above);
                    lines.Add(string.Format(above ? BlueprintsText.SettingAbove : BlueprintsText.SettingBelow,
                        value.ToString("0.###", CultureInfo.CurrentCulture)));
                }
            }
        }

        /// <summary>IActivationRangeTarget: Smart Battery, Smart Reservoir, Smart Storage Bin, massage table.</summary>
        private sealed class ActivationRangeConverter : ISettingsConverter
        {
            private const string On = "ActivationRange.activate";
            private const string Off = "ActivationRange.deactivate";

            public string Id => "ActivationRange";

            public void Capture(GameObject source, IDictionary<string, string> into)
            {
                IActivationRangeTarget r = source.GetComponent<IActivationRangeTarget>();
                if (r != null)
                {
                    into[On] = SettingsConverters.F(r.ActivateValue);
                    into[Off] = SettingsConverters.F(r.DeactivateValue);
                }
            }

            public void Apply(GameObject target, IReadOnlyDictionary<string, string> from)
            {
                IActivationRangeTarget r = target.GetComponent<IActivationRangeTarget>();
                if (r == null)
                {
                    return;
                }
                if (SettingsConverters.TryFloat(from, On, out float on))
                {
                    r.ActivateValue = SettingsConverters.Clamp(on, r.MinValue, r.MaxValue);
                }
                if (SettingsConverters.TryFloat(from, Off, out float off))
                {
                    r.DeactivateValue = SettingsConverters.Clamp(off, r.MinValue, r.MaxValue);
                }
            }

            public void Describe(IReadOnlyDictionary<string, string> from, List<string> lines)
            {
                if (SettingsConverters.TryFloat(from, On, out float on) && SettingsConverters.TryFloat(from, Off, out float off))
                {
                    lines.Add(string.Format(BlueprintsText.SettingRange, on.ToString("0.#", CultureInfo.CurrentCulture),
                        off.ToString("0.#", CultureInfo.CurrentCulture)));
                }
            }
        }

        /// <summary>IUserControlledCapacity: storage bins, fridges, ration boxes, dispensers, critter drop-off limits.</summary>
        private sealed class CapacityConverter : ISettingsConverter
        {
            private const string Max = "Capacity.max";

            public string Id => "Capacity";

            public void Capture(GameObject source, IDictionary<string, string> into)
            {
                IUserControlledCapacity c = source.GetComponent<IUserControlledCapacity>();
                if (c != null && c.UserMaxCapacity < c.MaxCapacity)
                {
                    into[Max] = SettingsConverters.F(c.UserMaxCapacity);
                }
            }

            public void Apply(GameObject target, IReadOnlyDictionary<string, string> from)
            {
                IUserControlledCapacity c = target.GetComponent<IUserControlledCapacity>();
                if (c != null && SettingsConverters.TryFloat(from, Max, out float max))
                {
                    max = SettingsConverters.Clamp(max, c.MinCapacity, c.MaxCapacity);
                    c.UserMaxCapacity = c.WholeValues ? Mathf.Round(max) : max;
                }
            }

            public void Describe(IReadOnlyDictionary<string, string> from, List<string> lines)
            {
                if (SettingsConverters.TryFloat(from, Max, out float max))
                {
                    lines.Add(string.Format(BlueprintsText.SettingCapacity, max.ToString("0.#", CultureInfo.CurrentCulture)));
                }
            }
        }

        /// <summary>Timer Sensor: on and off durations and the cycles display (not the time elapsed).</summary>
        private sealed class TimerConverter : ISettingsConverter
        {
            private const string On = "LogicTimerSensor.on";
            private const string Off = "LogicTimerSensor.off";
            private const string Cycles = "LogicTimerSensor.cycles";

            /// <summary>Upper bound for a duration from a file: 100 cycles in seconds.</summary>
            private const float MaxSeconds = 60000f;

            public string Id => "LogicTimerSensor";

            public void Capture(GameObject source, IDictionary<string, string> into)
            {
                LogicTimerSensor t = source.GetComponent<LogicTimerSensor>();
                if (t != null)
                {
                    into[On] = SettingsConverters.F(t.onDuration);
                    into[Off] = SettingsConverters.F(t.offDuration);
                    into[Cycles] = SettingsConverters.B(t.displayCyclesMode);
                }
            }

            public void Apply(GameObject target, IReadOnlyDictionary<string, string> from)
            {
                LogicTimerSensor t = target.GetComponent<LogicTimerSensor>();
                if (t == null)
                {
                    return;
                }
                if (SettingsConverters.TryFloat(from, On, out float on))
                {
                    t.onDuration = Mathf.Clamp(on, 0f, MaxSeconds);
                }
                if (SettingsConverters.TryFloat(from, Off, out float off))
                {
                    t.offDuration = Mathf.Clamp(off, 0f, MaxSeconds);
                }
                if (SettingsConverters.TryBool(from, Cycles, out bool cycles))
                {
                    t.displayCyclesMode = cycles;
                }
            }

            public void Describe(IReadOnlyDictionary<string, string> from, List<string> lines)
            {
                if (SettingsConverters.TryFloat(from, On, out float on) && SettingsConverters.TryFloat(from, Off, out float off))
                {
                    lines.Add(string.Format(BlueprintsText.SettingTimer, on.ToString("0.#", CultureInfo.CurrentCulture),
                        off.ToString("0.#", CultureInfo.CurrentCulture)));
                }
            }
        }

        /// <summary>Cycle Sensor: start and duration as fractions of a cycle.</summary>
        private sealed class TimeOfDayConverter : ISettingsConverter
        {
            private const string Start = "LogicTimeOfDaySensor.start";
            private const string Duration = "LogicTimeOfDaySensor.duration";

            public string Id => "LogicTimeOfDaySensor";

            public void Capture(GameObject source, IDictionary<string, string> into)
            {
                LogicTimeOfDaySensor t = source.GetComponent<LogicTimeOfDaySensor>();
                if (t != null)
                {
                    into[Start] = SettingsConverters.F(t.startTime);
                    into[Duration] = SettingsConverters.F(t.duration);
                }
            }

            public void Apply(GameObject target, IReadOnlyDictionary<string, string> from)
            {
                LogicTimeOfDaySensor t = target.GetComponent<LogicTimeOfDaySensor>();
                if (t == null)
                {
                    return;
                }
                if (SettingsConverters.TryFloat(from, Start, out float start))
                {
                    t.startTime = Mathf.Clamp01(start);
                }
                if (SettingsConverters.TryFloat(from, Duration, out float duration))
                {
                    t.duration = Mathf.Clamp01(duration);
                }
            }

            public void Describe(IReadOnlyDictionary<string, string> from, List<string> lines)
            {
                if (SettingsConverters.TryFloat(from, Start, out float start) && SettingsConverters.TryFloat(from, Duration, out float duration))
                {
                    lines.Add(string.Format(BlueprintsText.SettingCycle, (start * 100f).ToString("0", CultureInfo.CurrentCulture),
                        (duration * 100f).ToString("0", CultureInfo.CurrentCulture)));
                }
            }
        }

        /// <summary>Signal Counter: maximum count (1 to 10, as its side screen allows), reset, advanced mode.</summary>
        private sealed class CounterConverter : ISettingsConverter
        {
            private const string Max = "LogicCounter.max";
            private const string Reset = "LogicCounter.reset";
            private const string Advanced = "LogicCounter.advanced";

            public string Id => "LogicCounter";

            public void Capture(GameObject source, IDictionary<string, string> into)
            {
                LogicCounter c = source.GetComponent<LogicCounter>();
                if (c != null)
                {
                    into[Max] = c.maxCount.ToString(CultureInfo.InvariantCulture);
                    into[Reset] = SettingsConverters.B(c.resetCountAtMax);
                    into[Advanced] = SettingsConverters.B(c.advancedMode);
                }
            }

            public void Apply(GameObject target, IReadOnlyDictionary<string, string> from)
            {
                LogicCounter c = target.GetComponent<LogicCounter>();
                if (c == null)
                {
                    return;
                }
                if (SettingsConverters.TryInt(from, Max, out int max))
                {
                    c.maxCount = Mathf.Clamp(max, 1, 10);
                }
                if (SettingsConverters.TryBool(from, Reset, out bool reset))
                {
                    c.resetCountAtMax = reset;
                }
                if (SettingsConverters.TryBool(from, Advanced, out bool advanced))
                {
                    c.advancedMode = advanced;
                }
            }

            public void Describe(IReadOnlyDictionary<string, string> from, List<string> lines)
            {
                if (SettingsConverters.TryInt(from, Max, out int max))
                {
                    lines.Add(string.Format(BlueprintsText.SettingCounter, max));
                }
            }
        }

        /// <summary>Buffer and Filter gates: the delay, clamped to their slider range.</summary>
        private sealed class GateDelayConverter : ISettingsConverter
        {
            private const string Delay = "GateDelay.seconds";

            public string Id => "GateDelay";

            public void Capture(GameObject source, IDictionary<string, string> into)
            {
                LogicGateBuffer buffer = source.GetComponent<LogicGateBuffer>();
                if (buffer != null)
                {
                    into[Delay] = SettingsConverters.F(buffer.DelayAmount);
                    return;
                }
                LogicGateFilter filter = source.GetComponent<LogicGateFilter>();
                if (filter != null)
                {
                    into[Delay] = SettingsConverters.F(filter.DelayAmount);
                }
            }

            public void Apply(GameObject target, IReadOnlyDictionary<string, string> from)
            {
                if (!SettingsConverters.TryFloat(from, Delay, out float delay))
                {
                    return;
                }
                LogicGateBuffer buffer = target.GetComponent<LogicGateBuffer>();
                if (buffer != null)
                {
                    buffer.DelayAmount = SettingsConverters.Clamp(delay, buffer.GetSliderMin(0), buffer.GetSliderMax(0));
                    return;
                }
                LogicGateFilter filter = target.GetComponent<LogicGateFilter>();
                if (filter != null)
                {
                    filter.DelayAmount = SettingsConverters.Clamp(delay, filter.GetSliderMin(0), filter.GetSliderMax(0));
                }
            }

            public void Describe(IReadOnlyDictionary<string, string> from, List<string> lines)
            {
                if (SettingsConverters.TryFloat(from, Delay, out float delay))
                {
                    lines.Add(string.Format(BlueprintsText.SettingDelay, delay.ToString("0.#", CultureInfo.CurrentCulture)));
                }
            }
        }

        /// <summary>Signal Switch: on or off, as its copy handler sets it (state, animation, circuit).</summary>
        private sealed class LogicSwitchConverter : ISettingsConverter
        {
            private const string On = "LogicSwitch.on";

            public string Id => "LogicSwitch";

            public void Capture(GameObject source, IDictionary<string, string> into)
            {
                LogicSwitch s = source.GetComponent<LogicSwitch>();
                if (s != null)
                {
                    into[On] = SettingsConverters.B(s.IsSwitchedOn);
                }
            }

            public void Apply(GameObject target, IReadOnlyDictionary<string, string> from)
            {
                LogicSwitch s = target.GetComponent<LogicSwitch>();
                if (s != null && SettingsConverters.TryBool(from, On, out bool on) && s.switchedOn != on)
                {
                    s.switchedOn = on;
                    s.UpdateVisualization();
                    s.UpdateLogicCircuit();
                }
            }

            public void Describe(IReadOnlyDictionary<string, string> from, List<string> lines)
            {
                if (SettingsConverters.TryBool(from, On, out bool on))
                {
                    lines.Add(on ? BlueprintsText.SettingSwitchOn : BlueprintsText.SettingSwitchOff);
                }
            }
        }

        /// <summary>Power Shutoff and other CircuitSwitches that accept a copied state.</summary>
        private sealed class CircuitSwitchConverter : ISettingsConverter
        {
            private const string On = "CircuitSwitch.on";

            public string Id => "CircuitSwitch";

            public void Capture(GameObject source, IDictionary<string, string> into)
            {
                CircuitSwitch s = source.GetComponent<CircuitSwitch>();
                if (s != null)
                {
                    into[On] = SettingsConverters.B(s.IsSwitchedOn);
                }
            }

            public void Apply(GameObject target, IReadOnlyDictionary<string, string> from)
            {
                CircuitSwitch s = target.GetComponent<CircuitSwitch>();
                if (s != null && SettingsConverters.TryBool(from, On, out bool on) && s.AcceptsCopiedState() && s.switchedOn != on)
                {
                    s.switchedOn = on;
                    s.UpdateCircuit();
                }
            }

            public void Describe(IReadOnlyDictionary<string, string> from, List<string> lines)
            {
                if (SettingsConverters.TryBool(from, On, out bool on))
                {
                    lines.Add(on ? BlueprintsText.SettingSwitchOn : BlueprintsText.SettingSwitchOff);
                }
            }
        }

        /// <summary>Doors: Auto, Opened or Locked (the requested state when one is pending).</summary>
        private sealed class DoorConverter : ISettingsConverter
        {
            private const string State = "Door.state";

            public string Id => "Door";

            public void Capture(GameObject source, IDictionary<string, string> into)
            {
                Door d = source.GetComponent<Door>();
                if (d != null)
                {
                    Door.ControlState state = d.RequestedState != Door.ControlState.NumStates ? d.RequestedState : d.CurrentState;
                    if (state != Door.ControlState.NumStates)
                    {
                        into[State] = state.ToString();
                    }
                }
            }

            public void Apply(GameObject target, IReadOnlyDictionary<string, string> from)
            {
                Door d = target.GetComponent<Door>();
                if (d == null || !from.TryGetValue(State, out string text) || !TryParseState(text, out Door.ControlState state))
                {
                    return;
                }
                // QueueStateChange toggles back when asked for the state already requested, so ask only once.
                if (d.CurrentState != state && d.RequestedState != state)
                {
                    d.QueueStateChange(state);
                }
            }

            public void Describe(IReadOnlyDictionary<string, string> from, List<string> lines)
            {
                if (from.TryGetValue(State, out string text) && TryParseState(text, out Door.ControlState state))
                {
                    lines.Add(state == Door.ControlState.Opened ? BlueprintsText.SettingDoorOpen
                        : state == Door.ControlState.Locked ? BlueprintsText.SettingDoorLocked : BlueprintsText.SettingDoorAuto);
                }
            }

            private static bool TryParseState(string text, out Door.ControlState state)
            {
                switch (text)
                {
                    case "Auto":
                        state = Door.ControlState.Auto;
                        return true;
                    case "Opened":
                        state = Door.ControlState.Opened;
                        return true;
                    case "Locked":
                        state = Door.ControlState.Locked;
                        return true;
                    default:
                        state = Door.ControlState.NumStates;
                        return false;
                }
            }
        }

        /// <summary>Storage "Sweep Only" on the first storage that lets the player set it. Saved only when on.</summary>
        private sealed class SweepOnlyConverter : ISettingsConverter
        {
            private const string On = "Storage.sweepOnly";

            public string Id => "Storage";

            public void Capture(GameObject source, IDictionary<string, string> into)
            {
                Storage s = Settable(source);
                if (s != null && s.GetOnlyFetchMarkedItems())
                {
                    into[On] = SettingsConverters.B(true);
                }
            }

            public void Apply(GameObject target, IReadOnlyDictionary<string, string> from)
            {
                Storage s = Settable(target);
                if (s != null && SettingsConverters.TryBool(from, On, out bool on))
                {
                    s.SetOnlyFetchMarkedItems(on);
                }
            }

            public void Describe(IReadOnlyDictionary<string, string> from, List<string> lines)
            {
                if (SettingsConverters.TryBool(from, On, out bool on) && on)
                {
                    lines.Add(BlueprintsText.SettingSweepOnly);
                }
            }

            private static Storage Settable(GameObject go)
            {
                foreach (Storage storage in go.GetComponents<Storage>())
                {
                    if (storage.allowSettingOnlyFetchMarkedItems)
                    {
                        return storage;
                    }
                }
                return null;
            }
        }

        /// <summary>Gas and Liquid Valves: flow in kg/s, up to the valve's maximum.</summary>
        private sealed class ValveConverter : ISettingsConverter
        {
            private const string Flow = "Valve.flow";

            public string Id => "Valve";

            public void Capture(GameObject source, IDictionary<string, string> into)
            {
                Valve v = source.GetComponent<Valve>();
                if (v != null)
                {
                    into[Flow] = SettingsConverters.F(v.DesiredFlow);
                }
            }

            public void Apply(GameObject target, IReadOnlyDictionary<string, string> from)
            {
                Valve v = target.GetComponent<Valve>();
                if (v != null && SettingsConverters.TryFloat(from, Flow, out float flow))
                {
                    v.ChangeFlow(Mathf.Clamp(flow, 0f, v.MaxFlow));
                }
            }

            public void Describe(IReadOnlyDictionary<string, string> from, List<string> lines)
            {
                if (SettingsConverters.TryFloat(from, Flow, out float flow))
                {
                    lines.Add(string.Format(BlueprintsText.SettingFlow, (flow * 1000f).ToString("0", CultureInfo.CurrentCulture)));
                }
            }
        }

        /// <summary>Meter valves: the limit in kg (or units).</summary>
        private sealed class LimitValveConverter : ISettingsConverter
        {
            private const string Limit = "LimitValve.limit";

            public string Id => "LimitValve";

            public void Capture(GameObject source, IDictionary<string, string> into)
            {
                LimitValve v = source.GetComponent<LimitValve>();
                if (v != null)
                {
                    into[Limit] = SettingsConverters.F(v.Limit);
                }
            }

            public void Apply(GameObject target, IReadOnlyDictionary<string, string> from)
            {
                LimitValve v = target.GetComponent<LimitValve>();
                if (v != null && SettingsConverters.TryFloat(from, Limit, out float limit))
                {
                    v.Limit = Mathf.Clamp(limit, 0f, v.maxLimitKg);
                }
            }

            public void Describe(IReadOnlyDictionary<string, string> from, List<string> lines)
            {
                if (SettingsConverters.TryFloat(from, Limit, out float limit))
                {
                    lines.Add(string.Format(BlueprintsText.SettingLimit, limit.ToString("0.#", CultureInfo.CurrentCulture)));
                }
            }
        }

        /// <summary>Critter Sensor: what it counts (its threshold goes through <see cref="ThresholdConverter"/>).</summary>
        private sealed class CritterSensorConverter : ISettingsConverter
        {
            private const string Critters = "CritterCountSensor.critters";
            private const string Eggs = "CritterCountSensor.eggs";

            public string Id => "CritterCountSensor";

            public void Capture(GameObject source, IDictionary<string, string> into)
            {
                LogicCritterCountSensor s = source.GetComponent<LogicCritterCountSensor>();
                if (s != null)
                {
                    into[Critters] = SettingsConverters.B(s.countCritters);
                    into[Eggs] = SettingsConverters.B(s.countEggs);
                }
            }

            public void Apply(GameObject target, IReadOnlyDictionary<string, string> from)
            {
                LogicCritterCountSensor s = target.GetComponent<LogicCritterCountSensor>();
                if (s == null)
                {
                    return;
                }
                if (SettingsConverters.TryBool(from, Critters, out bool critters))
                {
                    s.countCritters = critters;
                }
                if (SettingsConverters.TryBool(from, Eggs, out bool eggs))
                {
                    s.countEggs = eggs;
                }
            }

            public void Describe(IReadOnlyDictionary<string, string> from, List<string> lines)
            {
                if (SettingsConverters.TryBool(from, Critters, out bool critters) && SettingsConverters.TryBool(from, Eggs, out bool eggs))
                {
                    lines.Add(critters && eggs ? BlueprintsText.SettingCountsBoth : eggs ? BlueprintsText.SettingCountsEggs : BlueprintsText.SettingCountsCritters);
                }
            }
        }

        /// <summary>"Allow automation only" on buildings with an Automatable component.</summary>
        private sealed class AutomatableConverter : ISettingsConverter
        {
            private const string Only = "Automatable.only";

            public string Id => "Automatable";

            public void Capture(GameObject source, IDictionary<string, string> into)
            {
                Automatable a = source.GetComponent<Automatable>();
                if (a != null)
                {
                    into[Only] = SettingsConverters.B(a.GetAutomationOnly());
                }
            }

            public void Apply(GameObject target, IReadOnlyDictionary<string, string> from)
            {
                Automatable a = target.GetComponent<Automatable>();
                if (a != null && SettingsConverters.TryBool(from, Only, out bool only))
                {
                    a.SetAutomationOnly(only);
                }
            }

            public void Describe(IReadOnlyDictionary<string, string> from, List<string> lines)
            {
                if (SettingsConverters.TryBool(from, Only, out bool only) && only)
                {
                    lines.Add(BlueprintsText.SettingAutomationOnly);
                }
            }
        }

        /// <summary>A name the player gave the building (UserNameable). Not part of vanilla Copy Settings.</summary>
        private sealed class NameConverter : ISettingsConverter
        {
            private const string Name = "UserNameable.name";

            public string Id => "UserNameable";

            public void Capture(GameObject source, IDictionary<string, string> into)
            {
                UserNameable n = source.GetComponent<UserNameable>();
                Building building = source.GetComponent<Building>();
                if (n != null && building != null && !string.IsNullOrEmpty(n.savedName) && n.savedName != building.Def.Name)
                {
                    into[Name] = BlueprintFormat.Clip(n.savedName, BlueprintFormat.MaxString);
                }
            }

            public void Apply(GameObject target, IReadOnlyDictionary<string, string> from)
            {
                UserNameable n = target.GetComponent<UserNameable>();
                if (n != null && from.TryGetValue(Name, out string name) && !string.IsNullOrWhiteSpace(name))
                {
                    n.SetName(BlueprintFormat.Clip(name.Trim(), BlueprintFormat.MaxString));
                }
            }

            public void Describe(IReadOnlyDictionary<string, string> from, List<string> lines)
            {
                if (from.TryGetValue(Name, out string name))
                {
                    lines.Add(string.Format(BlueprintsText.SettingName, name));
                }
            }
        }

        /// <summary>Fabricators: the recipe queue ("id=count;...", -1 for "forever") and "forbid mutant seeds".</summary>
        private sealed class FabricatorConverter : ISettingsConverter
        {
            private const string Queue = "Fabricator.queue";
            private const string NoMutants = "Fabricator.forbidMutants";

            public string Id => "Fabricator";

            public void Capture(GameObject source, IDictionary<string, string> into)
            {
                ComplexFabricator f = source.GetComponent<ComplexFabricator>();
                if (f == null || f.recipe_list == null)
                {
                    return;
                }
                StringBuilder sb = new StringBuilder();
                foreach (ComplexRecipe recipe in f.recipe_list)
                {
                    int count = f.GetRecipeQueueCount(recipe);
                    if (count == 0 || recipe.id.IndexOf('=') >= 0 || recipe.id.IndexOf(';') >= 0)
                    {
                        continue;
                    }
                    string entry = recipe.id + "=" + count.ToString(CultureInfo.InvariantCulture);
                    if (sb.Length + entry.Length + 1 > BlueprintFormat.MaxLongString)
                    {
                        break;
                    }
                    if (sb.Length > 0)
                    {
                        sb.Append(';');
                    }
                    sb.Append(entry);
                }
                if (sb.Length > 0)
                {
                    into[Queue] = sb.ToString();
                }
                if (f.ForbidMutantSeeds)
                {
                    into[NoMutants] = SettingsConverters.B(true);
                }
            }

            public void Apply(GameObject target, IReadOnlyDictionary<string, string> from)
            {
                ComplexFabricator f = target.GetComponent<ComplexFabricator>();
                if (f == null)
                {
                    return;
                }
                if (SettingsConverters.TryBool(from, NoMutants, out bool noMutants))
                {
                    f.ForbidMutantSeeds = noMutants;
                }
                if (f.recipe_list == null || !from.TryGetValue(Queue, out string queue))
                {
                    return;
                }
                Dictionary<string, int> counts = new Dictionary<string, int>();
                foreach (string entry in queue.Split(';'))
                {
                    int eq = entry.IndexOf('=');
                    if (eq > 0 && int.TryParse(entry.Substring(eq + 1), NumberStyles.Integer, CultureInfo.InvariantCulture, out int count))
                    {
                        counts[entry.Substring(0, eq)] = count == ComplexFabricator.QUEUE_INFINITE
                            ? count : Mathf.Clamp(count, 0, ComplexFabricator.MAX_QUEUE_SIZE);
                    }
                }
                // As the vanilla copy: every recipe of this fabricator gets the saved count, the others none.
                foreach (ComplexRecipe recipe in f.recipe_list)
                {
                    counts.TryGetValue(recipe.id, out int count);
                    f.SetRecipeQueueCountInternal(recipe, count);
                }
                f.RefreshQueue();
            }

            public void Describe(IReadOnlyDictionary<string, string> from, List<string> lines)
            {
                if (from.TryGetValue(Queue, out string queue))
                {
                    lines.Add(string.Format(BlueprintsText.SettingRecipes, queue.Split(';').Length));
                }
            }
        }

        /// <summary>Incubator "continuous" (auto-replace the egg). The requested egg itself is colony-specific.</summary>
        private sealed class IncubatorConverter : ISettingsConverter
        {
            private const string Continuous = "EggIncubator.continuous";

            public string Id => "EggIncubator";

            public void Capture(GameObject source, IDictionary<string, string> into)
            {
                EggIncubator e = source.GetComponent<EggIncubator>();
                if (e != null)
                {
                    into[Continuous] = SettingsConverters.B(e.autoReplaceEntity);
                }
            }

            public void Apply(GameObject target, IReadOnlyDictionary<string, string> from)
            {
                EggIncubator e = target.GetComponent<EggIncubator>();
                if (e != null && SettingsConverters.TryBool(from, Continuous, out bool continuous))
                {
                    e.autoReplaceEntity = continuous;
                }
            }

            public void Describe(IReadOnlyDictionary<string, string> from, List<string> lines)
            {
                if (SettingsConverters.TryBool(from, Continuous, out bool continuous) && continuous)
                {
                    lines.Add(BlueprintsText.SettingContinuous);
                }
            }
        }

        /// <summary>Direction controls (airlock and door direction): Any, Left, Right. Left and Right swap when mirrored.</summary>
        private sealed class DirectionConverter : ISettingsConverter, IMirrorableSettings
        {
            private const string Allowed = "DirectionControl.allowed";

            public string Id => "DirectionControl";

            public void Capture(GameObject source, IDictionary<string, string> into)
            {
                DirectionControl d = source.GetComponent<DirectionControl>();
                if (d != null)
                {
                    into[Allowed] = d.allowedDirection.ToString();
                }
            }

            public void Apply(GameObject target, IReadOnlyDictionary<string, string> from)
            {
                DirectionControl d = target.GetComponent<DirectionControl>();
                if (d != null && from.TryGetValue(Allowed, out string text) && TryParse(text, out WorkableReactable.AllowedDirection direction))
                {
                    d.SetAllowedDirection(direction);
                }
            }

            public void Describe(IReadOnlyDictionary<string, string> from, List<string> lines)
            {
                if (from.TryGetValue(Allowed, out string text) && TryParse(text, out WorkableReactable.AllowedDirection direction)
                    && direction != WorkableReactable.AllowedDirection.Any)
                {
                    lines.Add(direction == WorkableReactable.AllowedDirection.Left ? BlueprintsText.SettingDirectionLeft : BlueprintsText.SettingDirectionRight);
                }
            }

            public void Mirror(IDictionary<string, string> settings)
            {
                if (settings.TryGetValue(Allowed, out string text) && TryParse(text, out WorkableReactable.AllowedDirection direction))
                {
                    if (direction == WorkableReactable.AllowedDirection.Left)
                    {
                        settings[Allowed] = WorkableReactable.AllowedDirection.Right.ToString();
                    }
                    else if (direction == WorkableReactable.AllowedDirection.Right)
                    {
                        settings[Allowed] = WorkableReactable.AllowedDirection.Left.ToString();
                    }
                }
            }

            private static bool TryParse(string text, out WorkableReactable.AllowedDirection direction)
            {
                switch (text)
                {
                    case "Any":
                        direction = WorkableReactable.AllowedDirection.Any;
                        return true;
                    case "Left":
                        direction = WorkableReactable.AllowedDirection.Left;
                        return true;
                    case "Right":
                        direction = WorkableReactable.AllowedDirection.Right;
                        return true;
                    default:
                        direction = WorkableReactable.AllowedDirection.Any;
                        return false;
                }
            }
        }

        /// <summary>Ribbon Reader and Ribbon Writer: the selected bit (0 to 3).</summary>
        private sealed class RibbonBitConverter : ISettingsConverter
        {
            private const string Bit = "RibbonBit.bit";

            public string Id => "RibbonBit";

            public void Capture(GameObject source, IDictionary<string, string> into)
            {
                LogicRibbonReader reader = source.GetComponent<LogicRibbonReader>();
                if (reader != null)
                {
                    into[Bit] = reader.selectedBit.ToString(CultureInfo.InvariantCulture);
                    return;
                }
                LogicRibbonWriter writer = source.GetComponent<LogicRibbonWriter>();
                if (writer != null)
                {
                    into[Bit] = writer.selectedBit.ToString(CultureInfo.InvariantCulture);
                }
            }

            public void Apply(GameObject target, IReadOnlyDictionary<string, string> from)
            {
                if (!SettingsConverters.TryInt(from, Bit, out int bit))
                {
                    return;
                }
                bit = Mathf.Clamp(bit, 0, 3);
                LogicRibbonReader reader = target.GetComponent<LogicRibbonReader>();
                if (reader != null)
                {
                    reader.SetBitSelection(bit);
                    return;
                }
                LogicRibbonWriter writer = target.GetComponent<LogicRibbonWriter>();
                if (writer != null)
                {
                    writer.SetBitSelection(bit);
                }
            }

            public void Describe(IReadOnlyDictionary<string, string> from, List<string> lines)
            {
                if (SettingsConverters.TryInt(from, Bit, out int bit))
                {
                    lines.Add(string.Format(BlueprintsText.SettingBit, Mathf.Clamp(bit, 0, 3) + 1));
                }
            }
        }

        // ---- Tag lists -------------------------------------------------------------------------------

        private static string JoinTags(IEnumerable<Tag> tags)
        {
            List<string> names = new List<string>();
            foreach (Tag tag in tags)
            {
                if (tag.IsValid && tag.Name.IndexOf(',') < 0)
                {
                    names.Add(tag.Name);
                }
            }
            names.Sort(StringComparer.Ordinal);
            StringBuilder sb = new StringBuilder();
            foreach (string name in names)
            {
                if (sb.Length + name.Length + 1 > BlueprintFormat.MaxLongString)
                {
                    break;
                }
                if (sb.Length > 0)
                {
                    sb.Append(',');
                }
                sb.Append(name);
            }
            return sb.ToString();
        }

        private static HashSet<Tag> SplitTags(string list)
        {
            HashSet<Tag> tags = new HashSet<Tag>();
            foreach (string name in list.Split(','))
            {
                if (name.Length > 0)
                {
                    tags.Add(new Tag(name));
                }
            }
            return tags;
        }

        private static string DescribeTags(string list)
        {
            string[] names = list.Split(',');
            const int Shown = 3;
            StringBuilder sb = new StringBuilder();
            int shown = 0;
            foreach (string name in names)
            {
                if (name.Length == 0)
                {
                    continue;
                }
                if (shown == Shown)
                {
                    sb.Append(string.Format(BlueprintsText.AndMore, names.Length - Shown));
                    break;
                }
                if (shown > 0)
                {
                    sb.Append(", ");
                }
                sb.Append(SettingsConverters.TagName(name));
                shown++;
            }
            return sb.ToString();
        }
    }
}
