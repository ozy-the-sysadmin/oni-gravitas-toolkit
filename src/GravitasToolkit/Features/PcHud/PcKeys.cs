namespace GravitasToolkit.Features.PcHud
{
    /// <summary>
    /// Short key names for the corner key caps, from the player's own bindings (so a rebound key shows as rebound):
    /// "." not "PERIOD KEY", "1" not "ALPHA1", "Esc", "F6", "⇧F1" for Shift, "Caps 1" for Caps Lock, "`1" for the
    /// backtick modifier. Words the game localises (Enter, Space...) come from the game.
    /// </summary>
    internal static class PcKeys
    {
        /// <summary>The key bound to <paramref name="action"/>, or "" when none (keyboard and mouse only).</summary>
        public static string Of(global::Action action)
        {
            if (action == global::Action.NumActions)
            {
                return string.Empty;
            }
            BindingEntry binding = GameUtil.ActionToBinding(action);
            string key = Key(binding.mKeyCode);
            if (string.IsNullOrEmpty(key))
            {
                return string.Empty;
            }
            switch (binding.mModifier)
            {
                case Modifier.Shift: return "⇧" + key;
                case Modifier.Ctrl: return "Ctrl " + key;
                case Modifier.Alt: return "Alt " + key;
                case Modifier.CapsLock: return "Caps " + key;
                case Modifier.Backtick: return "`" + key;
                default: return key;
            }
        }

        /// <summary>The modifier part alone ("⇧", "Caps"), for a group that shows its modifier once.</summary>
        public static Modifier ModifierOf(global::Action action)
        {
            return action == global::Action.NumActions ? Modifier.None : GameUtil.ActionToBinding(action).mModifier;
        }

        /// <summary>The key without its modifier.</summary>
        public static string KeyOnly(global::Action action)
        {
            return action == global::Action.NumActions ? string.Empty : Key(GameUtil.ActionToBinding(action).mKeyCode);
        }

        private static string Key(KKeyCode code)
        {
            switch (code)
            {
                case KKeyCode.None: return string.Empty;
                case KKeyCode.Period: return ".";
                case KKeyCode.Comma: return ",";
                case KKeyCode.BackQuote: return "`";
                case KKeyCode.Escape: return "Esc";
                case KKeyCode.Insert: return "Ins";
                case KKeyCode.Delete: return "Del";
                case KKeyCode.Minus: return "-";
                case KKeyCode.Equals: return "=";
                case KKeyCode.Slash: return "/";
                case KKeyCode.Backslash: return "\\";
                case KKeyCode.Semicolon: return ";";
                case KKeyCode.LeftBracket: return "[";
                case KKeyCode.RightBracket: return "]";
                case KKeyCode.Plus: return "+";
            }
            string name = code.ToString();
            if (name.StartsWith("Alpha", System.StringComparison.Ordinal) && name.Length == 6)
            {
                return name.Substring(5);
            }
            if (name.Length <= 3)
            {
                return name.ToUpperInvariant();
            }
            return GameUtil.GetKeycodeLocalized(code);
        }
    }
}
