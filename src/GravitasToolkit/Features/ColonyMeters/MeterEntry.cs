using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace GravitasToolkit.Features
{
    /// <summary>
    /// One of the mod's entries at the end of the game's colony meters (Duplicants, stress, sickness, calories): a copy of
    /// the game's calories entry with its icon, number and tooltip, so font, size, spacing, tooltip style and interface
    /// scale are the game's own. The entries share one <see cref="MeterGroup"/>, in <see cref="Order"/>, and move together.
    /// </summary>
    internal abstract class MeterEntry : MonoBehaviour
    {
        /// <summary>The visible part of the game's 32-unit meter icons (their sprites carry a margin; the clock has none).</summary>
        internal const float GlyphSize = 25f;

        /// <summary>The tint of the game's meter icons.</summary>
        internal static readonly Color IconTint = new Color(0.78f, 0.8f, 0.87f, 1f);

        protected LocText Label { get; private set; }
        protected ToolTip Tooltip { get; private set; }
        protected TextStyleSetting HeaderStyle { get; private set; }
        protected TextStyleSetting PropertyStyle { get; private set; }

        /// <summary>The icon's image, <see cref="GlyphSize"/> square, centred in the icon slot; null without an icon.</summary>
        protected Image Glyph { get; private set; }

        /// <summary>Place among the mod's entries, left to right.</summary>
        internal abstract int Order { get; }

        /// <summary>The entries sit in the row below the meters for lack of room (tests).</summary>
        public bool InSpareRow
        {
            get
            {
                MeterGroup group = transform.parent != null ? transform.parent.GetComponent<MeterGroup>() : null;
                return group != null && group.InSpareRow;
            }
        }

        public string Text => Label != null ? Label.text : null;

        /// <summary>Adds an entry to the current colony's meter row; null when the row has no entry to copy.</summary>
        protected static T Create<T>(string name, Sprite icon, string logKey) where T : MeterEntry
        {
            MeterScreen_ValueTrackerDisplayer template = Template(MeterScreen.Instance);
            if (template == null || template.Label == null)
            {
                return null;
            }
            GameObject holder = new GameObject("GravitasToolkitMeterHolder");
            holder.SetActive(false);
            try
            {
                MeterGroup group = MeterGroup.For((RectTransform)template.transform.parent);
                GameObject go = Instantiate(template.gameObject, holder.transform, false);
                go.name = name;
                T entry = go.AddComponent<T>();
                entry.Build(template, go, icon);
                group.Add(entry);
                go.SetActive(true);
                return entry;
            }
            catch (Exception e)
            {
                Log.WarnOnce(logKey, e);
                return null;
            }
            finally
            {
                Destroy(holder);
            }
        }

        private static MeterScreen_ValueTrackerDisplayer Template(MeterScreen screen)
        {
            if (screen == null || screen.valueDisplayers == null)
            {
                return null;
            }
            MeterScreen_ValueTrackerDisplayer any = null;
            foreach (MeterScreen_ValueTrackerDisplayer d in screen.valueDisplayers)
            {
                if (d == null)
                {
                    continue;
                }
                if (d is MeterScreen_Rations)
                {
                    return d;
                }
                if (any == null && d.gameObject.activeSelf)
                {
                    any = d;
                }
            }
            return any;
        }

        private void Build(MeterScreen_ValueTrackerDisplayer template, GameObject go, Sprite icon)
        {
            Transform root = go.transform;
            Label = Twin(template.transform, root, template.Label.transform).GetComponent<LocText>();
            HeaderStyle = template.ToolTipStyle_Header;
            PropertyStyle = template.ToolTipStyle_Property;
            if (template.diagnosticGraph != null)
            {
                // The graph and everything after it (the calories entry's sparkline and its trailing spacer).
                int graph = Twin(template.transform, root, template.diagnosticGraph.transform).GetSiblingIndex();
                for (int i = root.childCount - 1; i >= graph; i--)
                {
                    DestroyImmediate(root.GetChild(i).gameObject);
                }
            }
            DestroyImmediate(go.GetComponent<MeterScreen_ValueTrackerDisplayer>());
            EventTrigger trigger = go.GetComponent<EventTrigger>();
            if (trigger != null)
            {
                DestroyImmediate(trigger);
            }
            Glyph = SetIcon(root.Find("Icon"), icon);
            Tooltip = go.GetComponent<ToolTip>();
            if (Tooltip != null)
            {
                Tooltip.OnToolTip = OnTooltip;
            }
        }

        /// <summary>The copy's counterpart of <paramref name="part"/>, a child of <paramref name="from"/>.</summary>
        private static Transform Twin(Transform from, Transform copy, Transform part)
        {
            if (part == from)
            {
                return copy;
            }
            Transform parent = Twin(from, copy, part.parent);
            return parent.GetChild(part.GetSiblingIndex());
        }

        private static Image SetIcon(Transform icon, Sprite sprite)
        {
            if (icon == null)
            {
                return null;
            }
            if (sprite == null)
            {
                icon.gameObject.SetActive(false);
                return null;
            }
            Image slot = icon.GetComponent<Image>();
            if (slot != null)
            {
                slot.sprite = null;
                slot.color = Color.clear;
            }
            Image image = AddImage(icon, "Glyph", sprite);
            ((RectTransform)image.transform).sizeDelta = new Vector2(GlyphSize, GlyphSize);
            return image;
        }

        /// <summary>A tinted image, centred on <paramref name="parent"/>, that does not catch the mouse.</summary>
        protected static Image AddImage(Transform parent, string name, Sprite sprite)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            go.layer = parent.gameObject.layer;
            RectTransform rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            Image image = go.GetComponent<Image>();
            image.sprite = sprite;
            image.color = IconTint;
            image.preserveAspect = true;
            image.raycastTarget = false;
            return image;
        }

        /// <summary>Builds the tooltip with <see cref="Tooltip"/>'s multi-string lines; called on hover.</summary>
        protected abstract string OnTooltip();
    }
}
