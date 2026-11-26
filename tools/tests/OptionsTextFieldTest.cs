// A text option in the GravitasToolkit options screen (follow-up of test session 1): with the screen open (UiShots opt:open), types
// into BlueprintsCreatorName's field the way the field reports an edit (onEndEdit), and checks the working copy and the
// pending count. Nothing is applied or written; close with UiShots opt:close.
using System.Collections;
using System.Linq;
using System.Text;
using GravitasToolkit.Core;
using TMPro;

namespace ToolkitTests
{
    public static class OptionsTextFieldTest
    {
        public static IEnumerator Run(string arg, StringBuilder output)
        {
            Report r = new Report("OptionsTextField", output);
            OptionsScreen screen = OptionsScreen.current;
            if (!r.Require(screen != null, "options screen open")) { r.Summary(); yield break; }
            OptionEntry option = screen.model.AllOptions.First(o => o.Property.Name == "BlueprintsCreatorName");
            r.Equal(OptionKind.Text, option.Kind, "string option is a text field");
            var control = screen.cards.SelectMany(c => c.Controls).First(c => c.Option == option);
            if (!r.Require(control.Field != null, "field built")) { r.Summary(); yield break; }
            int pending = screen.model.PendingCount();
            control.Field.text = "  Test maker  ";
            control.Field.onEndEdit.Invoke(control.Field.text);
            yield return Kit.Frames(2);
            r.Equal("Test maker", screen.model.Working.BlueprintsCreatorName, "typed text stored, trimmed");
            r.Equal(pending + 1, screen.model.PendingCount(), "counted as a pending change");
            r.Check(control.Hint != null && control.Hint.text.Contains("empty"), "default shown as empty", control.Hint?.text);
            control.Field.text = new string('x', 80);
            control.Field.onEndEdit.Invoke(control.Field.text);
            yield return Kit.Frames(2);
            r.Equal(OptionEntry.TextMaxLength, screen.model.Working.BlueprintsCreatorName.Length, "cut to the maximum length");
            control.Field.text = string.Empty;
            control.Field.onEndEdit.Invoke(string.Empty);
            yield return Kit.Frames(2);
            r.Equal(pending, screen.model.PendingCount(), "back to the default: nothing pending");
            r.Equal(Options.Instance.BlueprintsCreatorName ?? string.Empty, string.Empty, "running options untouched");
            r.Summary();
        }
    }
}
