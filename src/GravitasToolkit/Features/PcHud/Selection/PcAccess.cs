using System;
using System.Collections.Generic;
using System.Linq;
using OniKit.Ui;
using STRINGS;
using UnityEngine;

namespace GravitasToolkit.Features.PcHud
{
    /// <summary>
    /// Who may pass a door (the game's AccessControlSideScreen): a row per kind with its two directions, the Duplicants with a
    /// rule of their own under it, and the others when the row is opened or searched. An arrow pressed on a Duplicant gives
    /// them their own rule. A rocket's hatch has its rules in <see cref="RocketHatchAccess"/>, in a list beside the card.
    /// </summary>
    internal static class PcAccess
    {
        private const int ManyPeople = 8;
        private const float ArrowW = 38f, RowH = 40f;

        private static readonly HashSet<Tag> opened = new HashSet<Tag>();

        private static PcTheme T => PcTheme.Current;

        public static void Reset() => opened.Clear();

        /// <summary>Someone, or a kind of robot, with the kind whose rule they follow.</summary>
        private readonly struct One
        {
            public readonly MinionAssignablesProxy Who;
            public readonly Tag Robot;
            public readonly string Name;

            public One(MinionAssignablesProxy who)
            {
                Who = who;
                Robot = Tag.Invalid;
                Name = who.GetProperName();
            }

            public One(Tag robot)
            {
                Who = null;
                Robot = robot;
                Name = UiText.Plain(robot.ProperName());
            }

            public bool Own(AccessControl door) => !(Who != null ? RocketHatchAccess.IsDefaultPermission(door, Who) : RocketHatchAccess.IsDefaultPermission(door, Robot));

            public AccessControl.Permission Get(AccessControl door) => Who != null ? RocketHatchAccess.GetSetPermission(door, Who) : RocketHatchAccess.GetSetPermission(door, Robot);

            public void Set(AccessControl door, AccessControl.Permission rule)
            {
                if (Who != null)
                {
                    RocketHatchAccess.SetPermission(door, Who, rule);
                }
                else
                {
                    RocketHatchAccess.SetPermission(door, Robot, rule);
                }
            }

            public void Clear(AccessControl door)
            {
                if (Who != null)
                {
                    RocketHatchAccess.ClearPermission(door, Who);
                }
                else
                {
                    RocketHatchAccess.ClearPermission(door, Robot, GameTags.Robot);
                }
            }
        }

        public static int Shape(GameObject target)
        {
            AccessControl door = target.GetComponent<AccessControl>();
            int n = (int)door.overrideAccess;
            foreach (KeyValuePair<Tag, List<One>> kind in Kinds(door))
            {
                n = n * 31 + (int)RocketHatchAccess.GetDefaultPermission(door, kind.Key);
                foreach (One one in kind.Value)
                {
                    n = (n * 31 + one.Name.GetHashCode()) * 8 + (int)one.Get(door) * 2 + (one.Own(door) ? 1 : 0);
                }
            }
            return n;
        }

        public static void Draw(PcPage page, GameObject target, System.Action redraw)
        {
            AccessControl door = target.GetComponent<AccessControl>();
            bool hatch = RocketHatchAccess.IsHatch(door);
            bool ignored = door.overrideAccess != Door.ControlState.Auto;
            if (hatch)
            {
                int own = Kinds(door).Sum(kind => kind.Value.Count(one => one.Own(door)));
                PcSettingsRockets.Line(page, "hatch", PcGlyphs.To, T.T2, RocketHatchAccess.Title, own > 0 ? () => string.Format(PcDialsText.OwnRules, own) : (Func<string>)null, null, redraw);
                PcSideCard.Offer("hatch", RocketHatchAccess.Title, null, side =>
                {
                    side.Space(8f);
                    DrawKinds(side, door, true, redraw);
                });
                return;
            }
            page.Section(PcDialsText.WhoMayPass,
                ignored ? () => door.overrideAccess == Door.ControlState.Locked ? PcDialsText.LockedForAll : PcDialsText.OpenForAll : (Func<string>)null);
            DrawKinds(page, door, false, redraw);
        }

        private static void DrawKinds(PcPage page, AccessControl door, bool hatch, System.Action redraw)
        {
            List<KeyValuePair<Tag, List<One>>> kinds = Kinds(door);
            string search = string.Empty;
            if (kinds.Sum(kind => kind.Value.Count) > ManyPeople)
            {
                search = PcSettings.DrawSearch(page, PcSelectionText.FindDuplicant, 0f, redraw);
            }
            bool found = search.Length == 0;
            foreach (KeyValuePair<Tag, List<One>> kind in kinds)
            {
                Tag tag = kind.Key;
                List<One> matches = search.Length > 0 ? kind.Value.Where(one => DuplicantListSearch.Matches(one.Name, search)).ToList() : kind.Value;
                if (matches.Count == 0)
                {
                    continue;
                }
                found = true;
                if (search.Length == 0)
                {
                    int own = kind.Value.Count(one => one.Own(door));
                    bool open = opened.Contains(tag);
                    Row(page, null, KindName(tag), own > 0 ? string.Format(PcDialsText.OwnRules, own) : null, true, open, () =>
                    {
                        if (!opened.Remove(tag))
                        {
                            opened.Add(tag);
                        }
                        redraw();
                    }, null, door, hatch, RocketHatchAccess.GetDefaultPermission(door, tag), false, rule =>
                    {
                        RocketHatchAccess.SetDefaultPermission(door, tag, rule);
                        redraw();
                    });
                    if (!open)
                    {
                        matches = matches.Where(one => one.Own(door)).ToList();
                    }
                }
                foreach (One each in matches)
                {
                    One one = each;
                    bool own = one.Own(door);
                    Row(page, one.Who != null ? PcAssign.Face(one.Who) : Def.GetUISprite(one.Robot)?.first, one.Name, own ? (string)PcDialsText.OwnRule : null, false, false, null, own ? () =>
                    {
                        one.Clear(door);
                        redraw();
                    } : (System.Action)null, door, hatch, one.Get(door), !own, rule =>
                    {
                        one.Set(door, rule);
                        redraw();
                    });
                }
            }
            if (!found)
            {
                page.Paragraph(PcSelectionText.NoDuplicant, T.T2);
            }
        }

        private static string KindName(Tag tag)
        {
            return UiText.Plain(tag == GameTags.Robot ? ROBOTS.CATEGORY_NAME : tag == GameTags.Minions.Models.Bionic ? DUPLICANTS.MODEL.BIONIC.NAME_ADJECTIVE : DUPLICANTS.MODEL.STANDARD.NAME_ADJECTIVE);
        }

        private static List<KeyValuePair<Tag, List<One>>> Kinds(AccessControl door)
        {
            List<One> standard = new List<One>(), bionic = new List<One>(), robots = new List<One>();
            foreach (MinionAssignablesProxy who in Components.MinionAssignablesProxy.Items)
            {
                if (who != null && !who.HasTag(GameTags.Dead) && who.GetTargetGameObject() != null)
                {
                    (who.GetMinionModel() == GameTags.Minions.Models.Bionic ? bionic : standard).Add(new One(who));
                }
            }
            if (!RocketHatchAccess.IsHatch(door))
            {
                if (global::Game.IsDlcActiveForCurrentSave(DlcManager.DLC3_ID))
                {
                    robots.Add(new One(GameTags.Robots.Models.FetchDrone));
                }
                if (global::Game.IsDlcActiveForCurrentSave(DlcManager.EXPANSION1_ID))
                {
                    robots.Add(new One(GameTags.Robots.Models.ScoutRover));
                }
                robots.Add(new One(GameTags.Robots.Models.MorbRover));
            }
            Comparison<One> byName = (a, b) => string.Compare(a.Name, b.Name, StringComparison.CurrentCulture);
            standard.Sort(byName);
            bionic.Sort(byName);
            return new List<KeyValuePair<Tag, List<One>>>
            {
                new KeyValuePair<Tag, List<One>>(GameTags.Minions.Models.Standard, standard),
                new KeyValuePair<Tag, List<One>>(GameTags.Minions.Models.Bionic, bionic),
                new KeyValuePair<Tag, List<One>>(GameTags.Robot, robots),
            }.Where(kind => kind.Value.Count > 0).ToList();
        }

        /// <param name="kind">The row of a kind, which opens; the others stand under it.</param>
        /// <param name="follows">Its rule is the kind's: its arrows are faint.</param>
        private static void Row(PcPage page, Sprite face, string name, string note, bool kind, bool open, System.Action click, System.Action clear, AccessControl door, bool hatch,
            AccessControl.Permission rule, bool follows, Action<AccessControl.Permission> set)
        {
            const float pad = 8f;
            float w = page.Inner + 2f * pad, y = page.Y;
            RectTransform row = PcKit.Rect(page.Content, "Access " + name, PcPage.Side - pad, y, w, RowH);
            UnityEngine.UI.Image back = UiKit.Image(row, Color.clear, PcShapes.Fill(T.RadiusS, 0f), true);
            float x = pad;
            if (kind)
            {
                UnityEngine.UI.Image chevron = PcKit.Icon(row, "Chevron", PcGlyphs.Chevron, x, (RowH - 13f) / 2f, 13f, 13f, T.T3);
                chevron.rectTransform.localEulerAngles = new Vector3(0f, 0f, open ? 0f : 90f);
                x += 21f;
                PcButton button = row.gameObject.AddComponent<PcButton>();
                button.Back = back;
                button.RestColour = Color.clear;
                button.HoverColour = PcTheme.A(T.Ink, 0.06f);
                button.Clicked = click;
            }
            else
            {
                x += 21f;
                if (face != null)
                {
                    PcKit.Icon(row, "Face", face, x, (RowH - 30f) / 2f, 30f, 30f);
                }
                x += 40f;
            }
            float right = w - pad - 2f * ArrowW - 6f;
            Arrow(row, right, false, door, hatch, rule, follows, set);
            Arrow(row, right + ArrowW + 6f, true, door, hatch, rule, follows, set);
            if (clear != null)
            {
                right -= 34f;
                RectTransform rt = PcKit.Rect(row, "Clear", right, 5f, 30f, 30f);
                PcButton button = rt.gameObject.AddComponent<PcButton>();
                button.Back = UiKit.Image(rt, Color.clear, PcShapes.Fill(8f, 0f), true);
                button.RestColour = Color.clear;
                button.HoverColour = PcTheme.A(T.Ink, 0.1f);
                button.Clicked = clear;
                PcKit.Icon(rt, "Icon", PcGlyphs.PutBack, 7f, 7f, 16f, 16f, T.T2);
                PcKit.Tip(rt.gameObject, PcDialsText.LikeOthers);
            }
            float room = right - x - 8f;
            LocText label = PcKit.Label(row, "Name", string.Empty, x, 0f, room, RowH, 17f, follows ? T.T1 : T.T0, true);
            PcKit.SetLines(label, name);
            float after = PcKit.Width(label, name) + 9f;
            if (note != null && room - after > UiText.Width(note, UiText.Body(14, T.T2)))
            {
                PcKit.Label(row, "Note", note, x + after, 1f, room - after, RowH, 14.5f, T.T2);
            }
            page.Space(RowH);
        }

        /// <summary>One direction: lit when allowed, crossed when not.</summary>
        private static void Arrow(RectTransform row, float x, bool second, AccessControl door, bool hatch, AccessControl.Permission rule, bool follows, Action<AccessControl.Permission> set)
        {
            bool first = rule == AccessControl.Permission.Both || rule == AccessControl.Permission.GoLeft;
            bool other = rule == AccessControl.Permission.Both || rule == AccessControl.Permission.GoRight;
            bool on = second ? other : first;
            // A door lying flat goes up and down.
            bool flat = !hatch && door.TryGetComponent(out Rotatable turned) && turned.GetOrientation() != Orientation.Neutral;
            RectTransform rt = PcKit.Rect(row, second ? "GoRight" : "GoLeft", x, 4f, ArrowW, RowH - 8f);
            PcButton button = rt.gameObject.AddComponent<PcButton>();
            button.Back = UiKit.Image(rt, Color.clear, PcShapes.Fill(8f, 0f), true);
            Color ink = on ? T.OnLight : T.Bad;
            button.RestColour = on ? T.T1 : PcTheme.A(T.Bad, 0.13f);
            button.HoverColour = on ? T.T0 : PcTheme.A(T.Bad, 0.24f);
            if (follows)
            {
                ink = on ? T.T2 : PcTheme.A(T.Bad, 0.7f);
                button.RestColour = PcTheme.A(T.Ink, 0.055f);
                button.HoverColour = PcTheme.A(T.Ink, 0.14f);
            }
            button.Refresh();
            UnityEngine.UI.Image arrow = PcKit.Icon(rt, "Arrow", PcGlyphs.To, (ArrowW - 18f) / 2f, (RowH - 26f) / 2f, 18f, 18f, ink);
            arrow.rectTransform.localEulerAngles = new Vector3(0f, 0f, (second ? 0f : 180f) - (flat ? 90f : 0f));
            if (!on)
            {
                PcKit.Icon(rt, "Slash", PcGlyphs.Slash, (ArrowW - 22f) / 2f, (RowH - 30f) / 2f, 22f, 22f, ink);
            }
            button.Clicked = () =>
            {
                bool left = second ? first : !first, right = second ? !other : other;
                set(left && right ? AccessControl.Permission.Both : left ? AccessControl.Permission.GoLeft : right ? AccessControl.Permission.GoRight : AccessControl.Permission.Neither);
            };
            PcKit.Tip(rt.gameObject, Tip(second, on, hatch, flat));
        }

        private static string Tip(bool second, bool on, bool hatch, bool flat)
        {
            if (hatch)
            {
                return second ? on ? RocketHatchAccess.MayBoard : RocketHatchAccess.MayNotBoard : on ? RocketHatchAccess.MayLeave : RocketHatchAccess.MayNotLeave;
            }
            if (flat)
            {
                return second ? on ? UI.UISIDESCREENS.ACCESS_CONTROL_SIDE_SCREEN.GO_DOWN_ENABLED : UI.UISIDESCREENS.ACCESS_CONTROL_SIDE_SCREEN.GO_DOWN_DISABLED
                    : on ? UI.UISIDESCREENS.ACCESS_CONTROL_SIDE_SCREEN.GO_UP_ENABLED : UI.UISIDESCREENS.ACCESS_CONTROL_SIDE_SCREEN.GO_UP_DISABLED;
            }
            return second ? on ? UI.UISIDESCREENS.ACCESS_CONTROL_SIDE_SCREEN.GO_RIGHT_ENABLED : UI.UISIDESCREENS.ACCESS_CONTROL_SIDE_SCREEN.GO_RIGHT_DISABLED
                : on ? UI.UISIDESCREENS.ACCESS_CONTROL_SIDE_SCREEN.GO_LEFT_ENABLED : UI.UISIDESCREENS.ACCESS_CONTROL_SIDE_SCREEN.GO_LEFT_DISABLED;
        }
    }
}
