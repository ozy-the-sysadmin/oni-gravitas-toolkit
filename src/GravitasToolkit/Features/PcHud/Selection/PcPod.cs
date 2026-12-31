using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Database;
using OniKit.Ui;
using STRINGS;
using TMPro;
using UnityEngine;

namespace GravitasToolkit.Features.PcHud
{
    /// <summary>
    /// The Printing Pod's card: the printables under the header on every tab, then the ways to Skills, Research and the colony
    /// summary, and the colony's goals. In place of the game's <see cref="TelepadSideScreen"/>.
    /// </summary>
    internal static class PcPod
    {
        private const float TileHeight = 62f;
        private const float GoalHeight = 40f;

        private static readonly Regex counted = new Regex(@"(\d[\d.,]*)\s*/\s*(\d[\d.,]*)", RegexOptions.Compiled);

        /// <summary>The goals whose steps are shown.</summary>
        private static readonly HashSet<string> opened = new HashSet<string>();

        private static PcTheme T => PcTheme.Current;

        private static bool Lost => GameFlowManager.Instance != null && GameFlowManager.Instance.IsGameOver();

        private static bool Ready => Immigration.Instance.ImmigrantsAvailable && !Lost;

        public static bool Serves(GameObject target) => target.TryGetComponent(out Telepad _);

        /// <summary>The states this card tells in its own way.</summary>
        public static bool Tells(StatusItem state)
        {
            BuildingStatusItems all = Db.Get().BuildingStatusItems;
            return state == all.NewDuplicantsAvailable || state == all.SkillPointsAvailable;
        }

        /// <summary>A number that changes when the card must be drawn again.</summary>
        public static int Shape()
        {
            int n = (Ready ? 1 : 0) + (Lost ? 2 : 0) + (NewAchievements ? 4 : 0) + (ManagementMenu.Instance.CheckHasResearchCenter() ? 8 : 0) + WithPoints() * 16;
            foreach (ColonyAchievement goal in Goals())
            {
                foreach (ColonyAchievementRequirement step in goal.requirementChecklist)
                {
                    n = n * 31 + (step.Success() ? 1 : 0);
                }
            }
            return n;
        }

        // ---- Under the header ----

        public static void DrawPrintables(Transform card, PcPage head, GameObject target, float w)
        {
            const float x = 14f;
            if (Ready)
            {
                RectTransform rt = PcKit.Rect(card, "Printables", x, head.Y, w - 2f * x, 54f);
                PcButton button = rt.gameObject.AddComponent<PcButton>();
                button.Back = UiKit.Image(rt, Color.clear, PcShapes.Fill(Mathf.Min(10f, T.RadiusS), 0f), true);
                button.RestColour = T.Main;
                button.HoverColour = Color.Lerp(T.Main, Color.white, 0.14f);
                button.Clicked = () =>
                {
                    ImmigrantScreen.InitializeImmigrantScreen(target.GetComponent<Telepad>());
                    Game.Instance.Trigger((int)GameHashes.UIClear);
                };
                button.Refresh();
                PcKit.SetFitted(PcKit.Label(rt, "Text", string.Empty, 10f, 0f, w - 2f * x - 20f, 54f, 19f, T.MainText, true, false, TextAlignmentOptions.Center), PcSelectionText.ChoosePrintable, w - 2f * x - 20f, 19f, 13f, 54f);
                head.Space(66f);
                return;
            }
            RectTransform row = PcKit.Rect(card, "NextPrint", x, head.Y, w - 2f * x, 44f);
            UiKit.Image(row, PcTheme.A(T.Ink, 0.055f), PcShapes.Fill(Mathf.Min(10f, T.RadiusS), 0f), true);
            PcKit.Label(row, "Name", Lost ? UI.UISIDESCREENS.TELEPADSIDESCREEN.GAMEOVER : PcSelectionText.NextPrint, 16f, 0f, 220f, 44f, 17f, T.T1, true);
            if (!Lost)
            {
                LocText left = PcKit.Label(row, "Left", string.Empty, w - 2f * x - 216f, 0f, 200f, 44f, 17f, T.T0, true, false, TextAlignmentOptions.Right);
                string shown = null;
                head.Every(() =>
                {
                    string now = GameUtil.GetFormattedCycles(Immigration.Instance.GetTimeRemaining());
                    if (now != shown)
                    {
                        shown = now;
                        UiKit.SetText(left, now);
                    }
                });
            }
            head.Space(56f);
        }

        // ---- Settings ----

        public static void Draw(PcPage page, System.Action redraw)
        {
            page.Section(null);
            float gap = 7f, x = 14f, w = (page.Width - 2f * x - 2f * gap) / 3f;
            int points = WithPoints();
            Tile(page, PcSelectionText.Skills, "OverviewUI_jobs_icon", points > 0 ? points.ToString() : null, points > 0 ? string.Format(PcSelectionText.HavePoints, points) : null, x, w,
                () => ManagementMenu.Instance.ToggleSkills());
            Tile(page, UI.UISIDESCREENS.TELEPADSIDESCREEN.RESEARCH_BUTTON, "OverviewUI_research_nav_icon", null, null, x + w + gap, w,
                ManagementMenu.Instance.CheckHasResearchCenter() ? () => ManagementMenu.Instance.ToggleResearch() : (System.Action)null);
            Tile(page, UI.UISIDESCREENS.TELEPADSIDESCREEN.SUMMARY_BUTTON, "OverviewUI_reports_icon", NewAchievements ? "!" : null, null, x + 2f * (w + gap), w, () =>
                MainMenu.ActivateRetiredColoniesScreenFromData(PauseScreen.Instance.transform.parent.gameObject, RetireColonyUtility.GetCurrentColonyRetiredColonyData()));
            page.Space(TileHeight);
            List<ColonyAchievement> goals = Goals();
            if (goals.Count == 0)
            {
                return;
            }
            page.Section(PcSelectionText.ColonyGoals);
            foreach (ColonyAchievement goal in goals)
            {
                DrawGoal(page, goal, redraw);
            }
        }

        private static void Tile(PcPage page, string name, string icon, string mark, string tip, float x, float w, System.Action click)
        {
            PcButton button = PcKit.Button(page.Content, "Open " + name, x, page.Y, w, TileHeight, null, 0f, null, tip, click);
            button.RestColour = PcTheme.A(T.Ink, click != null ? 0.07f : 0.03f);
            button.HoverColour = PcTheme.A(T.Ink, click != null ? 0.15f : 0.03f);
            button.Refresh();
            Color ink = click != null ? T.T1 : T.T3;
            PcKit.Icon(button.transform, "Icon", Assets.GetSprite(icon), (w - 28f) / 2f, 8f, 28f, 28f, ink);
            PcKit.SetFitted(PcKit.Label(button.transform, "Name", string.Empty, 4f, 38f, w - 8f, 19f, 14f, ink, true, false, TextAlignmentOptions.Center), name, w - 8f, 14f, 11f, 19f);
            if (mark != null)
            {
                float markW = Mathf.Max(22f, UiText.Width(mark, UiText.Body(14, T.OnAtt, true)) + 12f);
                RectTransform plate = PcKit.Rect(button.transform, "Mark", w - markW - 6f, 6f, markW, 22f);
                UiKit.Image(plate, T.Att, PcShapes.Fill(11f, 0f));
                PcKit.Label(plate, "Number", mark, 0f, 0f, markW, 22f, 14f, T.OnAtt, true, false, TextAlignmentOptions.Center);
            }
        }

        private static void DrawGoal(PcPage page, ColonyAchievement goal, System.Action redraw)
        {
            bool open = opened.Contains(goal.Id);
            float w = page.Inner;
            RectTransform row = PcKit.Rect(page.Content, "Goal " + goal.Id, PcPage.Side - 8f, page.Y, w + 16f, GoalHeight);
            PcButton button = row.gameObject.AddComponent<PcButton>();
            button.Back = UiKit.Image(row, Color.clear, PcShapes.Fill(8f, 0f), true);
            button.RestColour = Color.clear;
            button.HoverColour = PcTheme.A(T.Ink, 0.08f);
            button.Clicked = () =>
            {
                if (!opened.Remove(goal.Id))
                {
                    opened.Add(goal.Id);
                }
                redraw();
            };
            PcKit.Icon(row, "Fold", open ? UiGlyphs.ChevronDown : UiGlyphs.ChevronRight, 9f, 14f, 12f, 12f, T.T2);
            PcKit.SetLines(PcKit.Label(row, "Name", string.Empty, 32f, 0f, w - 104f, GoalHeight, 17f, T.T0, true), UiText.Plain(goal.Name));
            PcKit.Label(row, "Done", string.Format(PcSelectionText.DoneOf, goal.requirementChecklist.Count(step => step.Success()), goal.requirementChecklist.Count), w - 82f, 0f, 90f, GoalHeight, 16f, T.T1, true, false,
                TextAlignmentOptions.Right);
            page.Space(GoalHeight);
            if (!open)
            {
                return;
            }
            foreach (ColonyAchievementRequirement one in goal.requirementChecklist)
            {
                if (!(one is VictoryColonyAchievementRequirement step))
                {
                    continue;
                }
                bool done = step.Success();
                Match numbers = counted.Match(UiText.Plain(step.GetProgress(done)));
                float top = page.Y;
                RectTransform line = page.Row(UiText.Plain(step.Name()), numbers.Success ? () => Count(step) : (System.Func<string>)null, T.T2, null, null, null, 52f);
                PcKit.Tip(line.gameObject, step.GetProgress(done));
                if (done)
                {
                    PcKit.Icon(page.Content, "DoneMark", UiGlyphs.Check, PcPage.Side + 26f, top + 9f, 16f, 16f, T.Good);
                }
                else
                {
                    PcKit.Icon(page.Content, "ToDo", PcGlyphs.Dot, PcPage.Side + 31f, top + 14f, 6f, 6f, T.T3);
                }
            }
            page.Space(4f);
        }

        /// <summary>How far a step is, from the game's own words for it.</summary>
        private static string Count(VictoryColonyAchievementRequirement step)
        {
            Match numbers = counted.Match(UiText.Plain(step.GetProgress(step.Success())));
            return numbers.Success ? string.Format(PcSelectionText.DoneOf, numbers.Groups[1].Value, numbers.Groups[2].Value) : string.Empty;
        }

        // ---- What the game knows ----

        private static List<ColonyAchievement> Goals()
        {
            return Db.Get().ColonyAchievements.resources.Where(goal => goal.isVictoryCondition && !goal.Disabled && goal.IsValidForSave()).ToList();
        }

        private static bool NewAchievements => SaveGame.Instance.ColonyAchievementTracker.achievementsToDisplay.Count > 0;

        /// <summary>The Duplicants with a skill point to spend.</summary>
        private static int WithPoints() => Components.MinionResumes.Items.Count(who => !who.HasTag(GameTags.Dead) && who.AvailableSkillpoints > 0 && !QuietSkillPoints.IsQuiet(who));
    }
}
