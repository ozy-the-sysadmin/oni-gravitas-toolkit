using System;
using OniKit.Ui;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GravitasToolkit.Features.PcHud
{
    /// <summary>
    /// The bar's key caps (mock .kq, .mmk): one small cap in a button's top-right corner, at most about half the
    /// button's width, over a plate of the panel colour so it reads on any icon; and the modifier mark drawn once in the
    /// gap before a group of keys that share it (Shift + F1-F4). Keys are read from the player's bindings when drawn, so
    /// rebinding shows up at the next build.
    /// </summary>
    internal static class PcBarKeys
    {
        /// <summary>The key of an action, short ("F6", "G", "Ins", "1"), and its modifier; empty when unbound.</summary>
        public static string Short(global::Action action, out Modifier modifier)
        {
            modifier = Modifier.None;
            if (action == global::Action.NumActions)
            {
                return string.Empty;
            }
            BindingEntry binding;
            try
            {
                binding = GameUtil.ActionToBinding(action);
            }
            catch (ArgumentException)
            {
                return string.Empty;
            }
            if (binding.mKeyCode == KKeyCode.None)
            {
                return string.Empty;
            }
            modifier = binding.mModifier;
            string text = GameUtil.GetKeycodeLocalized(binding.mKeyCode) ?? string.Empty;
            if (text.StartsWith("Alpha", StringComparison.Ordinal) && text.Length == 6)
            {
                text = text.Substring(5);
            }
            if (text.Length > 3)
            {
                text = text.Substring(0, 1).ToUpperInvariant() + text.Substring(1, 2).ToLowerInvariant();
            }
            else
            {
                text = text.ToUpperInvariant();
            }
            return text;
        }

        /// <summary>The prefix written for a modifier the group mark does not carry (Ctrl, Alt, Caps).</summary>
        public static string Prefix(Modifier modifier)
        {
            switch (modifier)
            {
                case Modifier.Ctrl: return "Ctrl+";
                case Modifier.Alt: return "Alt+";
                case Modifier.CapsLock: return "Caps+";
                default: return string.Empty;
            }
        }

        /// <summary>
        /// A key cap in the top-right corner of a button <paramref name="buttonWidth"/> wide. A Shift key shows a small
        /// arrow before the letter unless <paramref name="groupHasShift"/> (the group's mark says it).
        /// </summary>
        public static void Corner(Transform button, string key, Modifier modifier, float buttonWidth, bool big, bool groupHasShift)
        {
            if (string.IsNullOrEmpty(key))
            {
                return;
            }
            PcTheme t = PcKit.T;
            bool arrow = modifier == Modifier.Shift && !groupHasShift;
            string text = modifier == Modifier.Shift ? key : Prefix(modifier) + key;
            float size = big ? 13f : 11.5f;
            float h = big ? 17f : 15f;
            float pad = big ? 3f : 2f;
            float arrowW = arrow ? 9f : 0f;
            RectTransform plate = PcKit.Rect(button, "Key", 0f, pad, 10f, h);
            UiKit.Image(plate, PcTheme.A(t.PanelBase, 0.82f), PcShapes.Fill(4f, 0f));
            LocText label = PcKit.Label(plate, "Text", text, arrowW, 0f, 60f, h, size, t.KcText, true, false, TextAlignmentOptions.Center);
            label.overflowMode = TextOverflowModes.Overflow;
            float w = Mathf.Min(Mathf.Round(buttonWidth * 0.5f), Mathf.Ceil(PcKit.Width(label, text)) + arrowW + 4f);
            UiKit.Place(plate, buttonWidth - pad - w, pad, w, h);
            float line = Mathf.Max(h, Mathf.Ceil(size * 1.4f));
            UiKit.Place((RectTransform)label.transform, arrowW, -(line - h) / 2f, w - arrowW, line);
            if (arrow)
            {
                PcKit.Icon(plate, "Shift", PcGlyphs.ArrowUp, 2f, (h - 8f) / 2f, 8f, 8f, t.KcText);
            }
        }

        /// <summary>The modifier mark in the gap before a group (mock .mmk): Shift as an up arrow, else its word.</summary>
        public static void GroupMark(Transform parent, Modifier modifier, float x, float y, float w, float h)
        {
            PcTheme t = PcKit.T;
            if (modifier == Modifier.Shift)
            {
                Image mark = PcKit.Icon(parent, "ShiftMark", PcGlyphs.ArrowUp, x + (w - 11f) / 2f, y + (h - 11f) / 2f, 11f, 11f, t.T2);
                PcKit.Tip(mark.gameObject, PcToolsText.ShiftPlus);
                mark.raycastTarget = true;
            }
        }
    }
}
