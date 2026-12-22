using System;
using System.Collections.Generic;
using HarmonyLib;
using GravitasToolkit.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GravitasToolkit.Features
{
    /// <summary>
    /// In the automation overlay, writes each sensor's or gate's setting on the building: a sensor's
    /// threshold and direction, a buffer or filter gate's delay, a timer's on and off times, a
    /// counter's count, the element an element sensor looks for, a smart battery's or reservoir's
    /// range, a ribbon reader's or writer's bit.
    ///
    /// How it sits in the game: OverlayModes.Logic.Update runs every frame while the overlay is open
    /// and keeps the list of logic buildings on screen (gameObjTargets) and of the ports on screen
    /// (ioTargets). The feature runs after it and gives each of those buildings a text label, reusing
    /// the label prefab of the power overlay (world-space text on the same canvas). Labels are taken
    /// from a pool each frame and the unused ones hidden, the way the game's suit overlay does it, and
    /// a label's text is rebuilt only when the setting behind it changes.
    /// </summary>
    [FeatureInfo(FeatureCategory.Automation, "sprite:overlay_logic", IdeaBy = "Aze", IdeaMod = "Better Automation Overlay")]
    internal sealed class LogicLabels : Feature
    {
        /// <summary>Where the label's middle sits above the building's top edge, in cells: clear of its ports.</summary>
        private const float LabelAbove = 0.3f;

        private enum Kind
        {
            None,
            Threshold,
            Delay,
            Timer,
            TimeOfDay,
            Counter,
            Element,
            Range,
            Bit,
        }

        /// <summary>One building's setting source and the text last built from it.</summary>
        private sealed class Entry
        {
            public Kind kind;
            public Transform transform;
            /// <summary>World height of the building's top edge.</summary>
            public float top;
            public object source;
            public float a = float.NaN;
            public float b = float.NaN;
            public bool flag;
            public Tag tag;
            public string text;
        }

        private static LogicLabels instance;

        private readonly Dictionary<int, Entry> entries = new Dictionary<int, Entry>();
        private readonly HashSet<int> drawnThisFrame = new HashSet<int>();
        private readonly List<LocText> pool = new List<LocText>();
        /// <summary>The text last given to each pooled label, to skip the costly text rebuild when it is unchanged.</summary>
        private readonly List<string> poolText = new List<string>();
        private readonly List<Graphic> graphics = new List<Graphic>();
        private int used;
        /// <summary>The label's scale as the power overlay has it.</summary>
        private Vector3 ownScale;
        /// <summary>The size option the pooled labels have, 1 for the power overlay's size.</summary>
        private float size = 1f;

        public LogicLabels()
        {
            instance = this;
        }

        /// <summary>A ribbon reader's or writer's bit, {0} from 1.</summary>
        private static LocString BitFormat = "Bit {0}";

        public override string Id => "LogicLabels";

        public override string[] ConflictingMods => new[] { "Aze.BetterLogicOverlay" };

        public override bool IsWanted(Options options) => options.LogicLabels;

        protected override void InstallPatches()
        {
            Postfix(AccessTools.Method(typeof(OverlayModes.Logic), nameof(OverlayModes.Logic.Update)),
                nameof(Logic_Update_Postfix), "OverlayModes.Logic.Update");
            Postfix(AccessTools.Method(typeof(OverlayModes.Logic), nameof(OverlayModes.Logic.Disable)),
                nameof(Logic_Disable_Postfix), "OverlayModes.Logic.Disable");
        }

        protected override void OnActiveChanged()
        {
            if (!Active)
            {
                HideAll();
            }
        }

        private static void Logic_Update_Postfix(OverlayModes.Logic __instance)
        {
            try
            {
                if (instance.Active)
                {
                    instance.Draw(__instance);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("LogicLabels.Update", e);
            }
        }

        private static void Logic_Disable_Postfix()
        {
            try
            {
                instance.HideAll();
                instance.entries.Clear();
            }
            catch (Exception e)
            {
                Log.WarnOnce("LogicLabels.Disable", e);
            }
        }

        private void HideAll()
        {
            used = 0;
            HideUnused();
        }

        private void HideUnused()
        {
            for (int i = used; i < pool.Count; i++)
            {
                LocText label = pool[i];
                if (label != null && label.gameObject.activeSelf)
                {
                    label.gameObject.SetActive(false);
                }
            }
        }

        private void Draw(OverlayModes.Logic overlay)
        {
            // Labels live on a canvas of the colony's scene; after another colony is loaded they are gone.
            if (pool.Count > 0 && pool[0] == null)
            {
                pool.Clear();
                poolText.Clear();
            }
            float wanted = Options.Instance.LogicLabelsSize / 100f;
            if (size != wanted)
            {
                size = wanted;
                foreach (LocText label in pool)
                {
                    label.rectTransform.localScale = ownScale * size;
                }
            }
            used = 0;
            drawnThisFrame.Clear();

            // Sensors, gates and the like.
            List<SaveLoadRoot> buildings = overlay.gameObjTargets.list;
            for (int i = 0; i < buildings.Count; i++)
            {
                SaveLoadRoot building = buildings[i];
                if (building != null)
                {
                    DrawFor(building.gameObject);
                }
            }
            // Buildings that merely have automation ports (smart battery, smart reservoir...) are not in
            // that list; reach them through the ports on screen.
            List<ILogicUIElement> ports = overlay.ioTargets.list;
            for (int i = 0; i < ports.Count; i++)
            {
                ILogicUIElement port = ports[i];
                if (port == null)
                {
                    continue;
                }
                int cell = port.GetLogicUICell();
                if (Grid.IsValidCell(cell))
                {
                    GameObject building = Grid.Objects[cell, (int)ObjectLayer.Building];
                    if (building != null)
                    {
                        DrawFor(building);
                    }
                }
            }
            HideUnused();
        }

        private void DrawFor(GameObject building)
        {
            int id = building.GetInstanceID();
            if (!drawnThisFrame.Add(id))
            {
                return;
            }
            if (!entries.TryGetValue(id, out Entry entry))
            {
                entry = Resolve(building);
                entries.Add(id, entry);
            }
            if (entry.kind == Kind.None || entry.transform == null)
            {
                return;
            }
            string text = TextFor(entry);
            if (string.IsNullOrEmpty(text))
            {
                return;
            }
            LocText label = NextLabel();
            if (label == null)
            {
                return;
            }
            Vector3 position = entry.transform.GetPosition();
            // The label is centred on its position: its lower edge stays where it is at the normal size.
            position.y = entry.top + LabelAbove + GeyserOverlay.LabelWorldHeight * (size - 1f) * 0.5f;
            position.z = OverlayScreen.Instance.powerLabelOffset.z;
            label.rectTransform.SetPosition(position);
            // Reference comparison is enough: the entry keeps handing back the same string until its setting changes.
            int slot = used - 1;
            if (!ReferenceEquals(poolText[slot], text))
            {
                poolText[slot] = text;
                label.SetText(text);
            }
        }

        /// <summary>Finds which kind of setting, if any, the building has. Done once per building while the overlay is open.</summary>
        private static Entry Resolve(GameObject building)
        {
            Entry entry = new Entry { transform = building.transform };
            if (building.TryGetComponent(out Building b))
            {
                Extents extents = b.GetExtents();
                entry.top = (extents.y + extents.height) * Grid.CellSizeInMeters;
            }
            else
            {
                entry.top = building.transform.GetPosition().y + Grid.CellSizeInMeters;
            }
            Component component;
            if ((component = building.GetComponent<LogicGateBuffer>()) != null || (component = building.GetComponent<LogicGateFilter>()) != null)
            {
                entry.kind = Kind.Delay;
            }
            else if ((component = building.GetComponent<LogicTimerSensor>()) != null)
            {
                entry.kind = Kind.Timer;
            }
            else if ((component = building.GetComponent<LogicTimeOfDaySensor>()) != null)
            {
                entry.kind = Kind.TimeOfDay;
            }
            else if ((component = building.GetComponent<LogicCounter>()) != null)
            {
                entry.kind = Kind.Counter;
            }
            else if ((component = building.GetComponent<LogicRibbonReader>()) != null || (component = building.GetComponent<LogicRibbonWriter>()) != null)
            {
                entry.kind = Kind.Bit;
            }
            else if (building.GetComponent<LogicElementSensor>() != null || building.GetComponent<ConduitElementSensor>() != null)
            {
                component = building.GetComponent<Filterable>();
                entry.kind = component != null ? Kind.Element : Kind.None;
            }
            else if (building.GetComponent<IThresholdSwitch>() is IThresholdSwitch threshold)
            {
                entry.kind = Kind.Threshold;
                entry.source = threshold;
                return entry;
            }
            else if (building.GetComponent<IActivationRangeTarget>() is IActivationRangeTarget range)
            {
                entry.kind = Kind.Range;
                entry.source = range;
                return entry;
            }
            entry.source = component;
            return entry;
        }

        /// <summary>Reads the current setting; rebuilds the text only if it differs from the last reading.</summary>
        private static string TextFor(Entry entry)
        {
            float a = 0f;
            float b = 0f;
            bool flag = false;
            Tag tag = default;
            switch (entry.kind)
            {
                case Kind.Threshold:
                    IThresholdSwitch threshold = (IThresholdSwitch)entry.source;
                    a = threshold.Threshold;
                    flag = threshold.ActivateAboveThreshold;
                    break;
                case Kind.Delay:
                    a = entry.source is LogicGateBuffer buffer ? buffer.DelayAmount : ((LogicGateFilter)entry.source).DelayAmount;
                    break;
                case Kind.Timer:
                    LogicTimerSensor timer = (LogicTimerSensor)entry.source;
                    a = timer.onDuration;
                    b = timer.offDuration;
                    break;
                case Kind.TimeOfDay:
                    LogicTimeOfDaySensor timeOfDay = (LogicTimeOfDaySensor)entry.source;
                    a = timeOfDay.startTime;
                    b = timeOfDay.duration;
                    break;
                case Kind.Counter:
                    LogicCounter counter = (LogicCounter)entry.source;
                    a = counter.currentCount;
                    b = counter.maxCount;
                    break;
                case Kind.Element:
                    tag = ((Filterable)entry.source).SelectedTag;
                    break;
                case Kind.Range:
                    IActivationRangeTarget range = (IActivationRangeTarget)entry.source;
                    a = range.ActivateValue;
                    b = range.DeactivateValue;
                    break;
                case Kind.Bit:
                    a = entry.source is LogicRibbonReader reader ? reader.selectedBit : ((LogicRibbonWriter)entry.source).selectedBit;
                    break;
                default:
                    return null;
            }
            if (entry.text != null && a == entry.a && b == entry.b && flag == entry.flag && tag == entry.tag)
            {
                return entry.text;
            }
            entry.a = a;
            entry.b = b;
            entry.flag = flag;
            entry.tag = tag;
            entry.text = Format(entry.kind, entry.source, a, b, flag, tag);
            return entry.text;
        }

        private static string Format(Kind kind, object source, float a, float b, bool flag, Tag tag)
        {
            switch (kind)
            {
                case Kind.Threshold:
                    return (flag ? "> " : "< ") + ((IThresholdSwitch)source).Format(a, true);
                case Kind.Delay:
                    return GameUtil.GetFormattedTime(a, "F1");
                case Kind.Timer:
                    return GameUtil.GetFormattedTime(a) + " / " + GameUtil.GetFormattedTime(b);
                case Kind.TimeOfDay:
                    return GameUtil.GetFormattedPercent(a * 100f) + " + " + GameUtil.GetFormattedPercent(b * 100f);
                case Kind.Counter:
                    return (int)a + " / " + (int)b;
                case Kind.Element:
                    return tag.IsValid ? tag.ProperName() : null;
                case Kind.Range:
                    return GameUtil.GetFormattedPercent(Mathf.Min(a, b)) + " – " + GameUtil.GetFormattedPercent(Mathf.Max(a, b));
                case Kind.Bit:
                    return string.Format(BitFormat, (int)a + 1);
                default:
                    return null;
            }
        }

        private LocText NextLabel()
        {
            if (used < pool.Count)
            {
                LocText pooled = pool[used++];
                if (!pooled.gameObject.activeSelf)
                {
                    pooled.gameObject.SetActive(true);
                }
                return pooled;
            }
            OverlayScreen screen = OverlayScreen.Instance;
            if (screen == null || screen.powerLabelPrefab == null || screen.powerLabelParent == null)
            {
                return null;
            }
            LocText label = Util.KInstantiateUI<LocText>(screen.powerLabelPrefab.gameObject, screen.powerLabelParent.gameObject);
            label.gameObject.name = "GravitasToolkitLogicLabel";
            // The power overlay's label has a second text for the unit; it is not used here.
            for (int i = 0; i < label.transform.childCount; i++)
            {
                label.transform.GetChild(i).gameObject.SetActive(false);
            }
            // World-space UI that accepts raycasts swallows clicks meant for the world underneath.
            graphics.Clear();
            label.GetComponentsInChildren(true, graphics);
            foreach (Graphic graphic in graphics)
            {
                graphic.raycastTarget = false;
            }
            graphics.Clear();
            ToolTip toolTip = label.GetComponent<ToolTip>();
            if (toolTip != null)
            {
                toolTip.enabled = false;
            }
            label.key = string.Empty;
            label.alignment = TextAlignmentOptions.Center;
            label.color = Color.white;
            ownScale = label.rectTransform.localScale;
            label.rectTransform.localScale = ownScale * size;
            label.gameObject.SetActive(true);
            pool.Add(label);
            poolText.Add(null);
            used++;
            return label;
        }
    }
}
