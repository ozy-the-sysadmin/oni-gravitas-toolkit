using GravitasToolkit.Core;
using UnityEngine;
using UnityEngine.UI;

namespace GravitasToolkit.Features
{
    /// <summary>
    /// The "i" on each shift button of the Schedule screen: pointing at it says what the shift is for. The buttons
    /// themselves have no tooltip, as in the base game. Clicks on it go to the button under it.
    /// </summary>
    internal sealed partial class GymSchedule
    {
        private static LocString BathtimeInfo = "Toilet, shower and hand washing, then work.";
        private static LocString WorkInfo = "Errands around the colony.";
        private static LocString ExerciseInfo = "Trains Athletics on Manual Generators in a Gym. Duplicants work when none is free.";
        private static LocString DowntimeInfo = "Free time to eat, relax and socialize. Raises Morale.";
        private static LocString BedtimeInfo = "Sleep, to recover Stamina.";

        private const string InfoName = "InfoGravitasToolkit";
        private const float InfoSize = 16f;
        /// <summary>Right edge of the "i", from the button's right edge: where the game has its checkbox.</summary>
        private const float InfoRight = 4f;
        /// <summary>The game's checkbox (20 units wide) and its right edge once it stands left of the "i".</summary>
        private const string CheckboxName = "ColorChip";
        private const float CheckboxRight = InfoRight + InfoSize + 4f;
        /// <summary>Where the button's name starts and how wide it is, between the icon and the checkbox (the game: 56 and 100).</summary>
        private const float NameLeft = 48f, NameWidth = 64f;

        private static void AddShiftInfos(ScheduleScreenEntry entry, GameObject exercise)
        {
            AddShiftInfo(entry.PaintButtonBathtime, () => BathtimeInfo);
            AddShiftInfo(entry.PaintButtonWorktime, () => WorkInfo);
            AddShiftInfo(exercise, ExerciseTooltip);
            AddShiftInfo(entry.PaintButtonRecreation, () => DowntimeInfo);
            AddShiftInfo(entry.PaintButtonSleep, () => BedtimeInfo);
        }

        /// <summary>What a shift is for, in the PC interface's Schedule window.</summary>
        internal static string InfoOf(ScheduleGroup shift)
        {
            Database.ScheduleGroups groups = Db.Get().ScheduleGroups;
            return shift == groups.Hygene ? BathtimeInfo : shift == groups.Worktime ? WorkInfo : shift == groups.Recreation ? DowntimeInfo
                : shift == groups.Sleep ? BedtimeInfo : Offered() ? ExerciseTooltip() : OffLine.ToString();
        }

        private static string ExerciseTooltip()
            => ExerciseStation.InGym.Count == 0 ? ExerciseInfo + "\n\n" + NoGymLine : ExerciseInfo.ToString();

        private static void AddShiftInfo(GameObject button, System.Func<string> text)
        {
            if (button == null || button.transform.Find(InfoName) != null)
            {
                return;
            }
            // The game's buttons carry an empty tooltip: entered after the "i" (its child), it would replace the text.
            if (button.TryGetComponent(out ToolTip empty))
            {
                empty.enabled = false;
            }
            LocText name = button.TryGetComponent(out HierarchyReferences refs) ? refs.GetReference<LocText>("Label") : null;
            if (name != null)
            {
                RectTransform nameRect = name.rectTransform;
                nameRect.anchoredPosition = new Vector2(NameLeft, nameRect.anchoredPosition.y);
                nameRect.sizeDelta = new Vector2(NameWidth, nameRect.sizeDelta.y);
                // A longer name in another language shrinks instead of running under the checkbox.
                name.fontSizeMax = name.fontSize;
                name.fontSizeMin = 9f;
                name.enableAutoSizing = true;
            }
            if (button.transform.Find(CheckboxName) is RectTransform checkbox)
            {
                checkbox.anchoredPosition = new Vector2(-CheckboxRight, checkbox.anchoredPosition.y);
            }
            RectTransform info = UiKit.Rect(button.transform, InfoName);
            info.anchorMin = info.anchorMax = new Vector2(1f, 0.5f);
            info.pivot = new Vector2(1f, 0.5f);
            info.anchoredPosition = new Vector2(-InfoRight, 0f);
            info.sizeDelta = new Vector2(InfoSize, InfoSize);
            UiKit.Image(info, new Color(1f, 1f, 1f, 0.9f), InfoGlyph, true);
            ToolTip tip = info.gameObject.AddComponent<ToolTip>();
            tip.SizingSetting = ToolTip.ToolTipSizeSetting.MaxWidthWrapContent;
            tip.WrapWidth = 260f;
            tip.OnToolTip = text;
        }

        private static Sprite InfoGlyph => UiGlyphs.Make("ShiftInfo", p =>
        {
            p.Ring(8f, 8f, 6.8f, 1.3f);
            p.Disc(8f, 4.9f, 1.1f);
            p.Line(8f, 7.4f, 8f, 11.6f, 1.8f);
        });
    }
}
