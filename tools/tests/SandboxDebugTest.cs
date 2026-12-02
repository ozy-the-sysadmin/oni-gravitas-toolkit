// SandboxDebug: the DEBUG button beside SANDBOX. Hidden while sandbox is locked; a click turns the game's debug mode
// on and off; locking sandbox or turning the option off ends debug mode and instant build and hides the button.
using System.Collections;
using System.Text;
using UnityEngine;

namespace OniTests
{
    public static class SandboxDebugTest
    {
        static MultiToggle Button()
        {
            Transform t = TopLeftControlScreen.Instance.sandboxToggle.transform.parent.Find("GravitasToolkitDebugButton");
            return t != null ? t.GetComponent<MultiToggle>() : null;
        }

        static bool Shown() { MultiToggle b = Button(); return b != null && b.gameObject.activeInHierarchy; }

        static void SetSandbox(bool unlocked)
        {
            SaveGame.Instance.sandboxEnabled = unlocked;
            TopLeftControlScreen.Instance.UpdateSandboxToggleState();
        }

        public static IEnumerator Run(string arg, StringBuilder output)
        {
            var r = new Report("SandboxDebug", output);
            bool sandboxBefore = SaveGame.Instance.sandboxEnabled;
            try
            {
                r.Equal(false, DebugHandler.enabled, "game not in debug mode at the start");
                SetSandbox(false);
                yield return Kit.Frames(2);
                r.Equal(false, Shown(), "hidden while sandbox is locked");

                SetSandbox(true);
                yield return Kit.Frames(2);
                r.Equal(true, Shown(), "shown with sandbox unlocked");
                MultiToggle b = Button();
                r.Equal(1, b.CurrentState, "off state");
                r.Equal(b.transform.GetSiblingIndex(), TopLeftControlScreen.Instance.sandboxToggle.transform.GetSiblingIndex() + 1, "right after SANDBOX");
                float w = b.rectTransform().rect.width, sw = TopLeftControlScreen.Instance.sandboxToggle.rectTransform().rect.width;
                output.Append("  widths: debug ").Append(w).Append(" sandbox ").Append(sw).Append('\n');
                r.Check(w > 40f && w < sw, "narrower than SANDBOX");

                b.onClick();
                yield return Kit.Frames(2);
                r.Equal(true, DebugHandler.enabled, "click turns debug on");
                r.Equal(2, b.CurrentState, "on state");
                output.Append("  tooltip: ").Append(b.GetComponent<ToolTip>().GetMultiString(0).Replace("\n", " | ")).Append('\n');

                b.onClick();
                yield return Kit.Frames(2);
                r.Equal(false, DebugHandler.enabled, "second click turns debug off");

                b.onClick();
                DebugHandler.ToggleInstantBuildMode();
                r.Equal(true, DebugHandler.InstantBuildMode, "instant build on");
                SetSandbox(false);
                yield return Kit.Frames(2);
                r.Equal(false, DebugHandler.enabled, "locking sandbox ends debug");
                r.Equal(false, DebugHandler.InstantBuildMode, "and instant build");
                r.Equal(false, Shown(), "and hides the button");

                SetSandbox(true);
                Button().onClick();
                TestLab.SetOpt("SandboxDebug=false", output);
                yield return Kit.Frames(2);
                r.Equal(false, DebugHandler.enabled, "option off ends debug");
                r.Equal(false, Shown(), "option off hides the button");
                TestLab.SetOpt("SandboxDebug=true", output);
                yield return Kit.Frames(2);
                r.Equal(true, Shown(), "option on shows it again");
                r.Equal(false, DebugHandler.enabled, "still off after option on");

                DebugHandler.SetDebugEnabled(true);
                TopLeftControlScreen.Instance.UpdateSandboxToggleState();
                yield return Kit.Frames(2);
                r.Equal(false, Shown(), "hidden when the game itself is in debug mode");
                DebugHandler.SetDebugEnabled(false);
                TopLeftControlScreen.Instance.UpdateSandboxToggleState();

                if (arg == "leaveon")
                {
                    SetSandbox(true);
                    Button().onClick();
                    r.Equal(true, DebugHandler.enabled, "left on for the screenshot");
                }
            }
            finally
            {
                if (arg != "leaveon")
                {
                    SetSandbox(sandboxBefore);
                }
            }
            r.Summary();
        }
    }
}
