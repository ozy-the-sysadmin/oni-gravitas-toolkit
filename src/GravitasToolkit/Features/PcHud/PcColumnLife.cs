using System.Collections.Generic;
using OniKit.Ui;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GravitasToolkit.Features.PcHud
{
    /// <summary>
    /// The column's Critters &amp; plants tab (mock "lifeTab"): critters of the current asteroid, tame and wild apart, by
    /// kind (each morph its own row: <see cref="CritterCensus"/>, shared with the Critter Inventory feature but read
    /// whether that feature is on or not) with babies and eggs as notes; plants, farmed (planted by a Duplicant) and
    /// wild apart, with how many wilt. Tame and farmed groups carry the accent-free "kept" bar, wild ones a faint bar.
    /// A click on a row selects the next critter or plant of that kind. Counts are taken once a second; the tab is drawn
    /// again only when a count changes.
    /// </summary>
    internal sealed class PcColumnLife
    {
        private const float RowH = 34f;

        private struct Line
        {
            public Tag Icon;
            public string Name;
            public int Count;
            public string Note;
            public bool NoteBad;
            public CritterKind Kind;
            public bool Critter;
            public bool Farmed;
        }

        private readonly List<Line> tame = new List<Line>();
        private readonly List<Line> wild = new List<Line>();
        private readonly List<Line> farmed = new List<Line>();
        private readonly List<Line> wildPlants = new List<Line>();
        private readonly Dictionary<Tag, PcColumnData.PlantCount> farmedCounts = new Dictionary<Tag, PcColumnData.PlantCount>();
        private readonly Dictionary<Tag, PcColumnData.PlantCount> wildCounts = new Dictionary<Tag, PcColumnData.PlantCount>();
        private readonly List<Brain> brains = new List<Brain>();
        private readonly List<KSelectable> plants = new List<KSelectable>();
        private int signature;
        private int total;
        private int countedWorld = -1;
        private float countedAt = float.MinValue;
        private int clickIndex;
        private string lastClicked;

        /// <summary>Critters and plants on the world (for the tab's count).</summary>
        public int Total(int world)
        {
            Count(world);
            return total;
        }

        /// <summary>Counts again at most once a second; returns the signature of what is shown.</summary>
        private int Count(int world)
        {
            if (world == countedWorld && Time.unscaledTime < countedAt + 0.9f)
            {
                return signature;
            }
            countedWorld = world;
            countedAt = Time.unscaledTime;
            tame.Clear();
            wild.Clear();
            farmed.Clear();
            wildPlants.Clear();
            total = 0;
            CritterCensus.EnsureCounted();
            foreach (KeyValuePair<CritterKind, CritterCount> pair in CritterCensus.Counts)
            {
                CritterCount c = pair.Value;
                if (c.Critters == 0 && c.Eggs == 0)
                {
                    continue;
                }
                string note = string.Empty;
                if (c.Babies > 0)
                {
                    note = c.Babies == 1 ? (string)PcColumnText.OneBaby : string.Format(PcColumnText.Babies, c.Babies);
                }
                if (c.Eggs > 0)
                {
                    string eggs = c.Eggs == 1 ? (string)PcColumnText.OneEgg : string.Format(PcColumnText.Eggs, c.Eggs);
                    note = note.Length > 0 ? note + " · " + eggs : eggs;
                }
                Line line = new Line
                {
                    Icon = pair.Key.Adult,
                    Name = pair.Key.Adult.ProperNameStripLink(),
                    Count = c.Critters,
                    Note = note,
                    Kind = pair.Key,
                    Critter = true,
                };
                (pair.Key.Tame ? tame : wild).Add(line);
                total += c.Critters;
            }
            PcColumnData.Plants(world, farmedCounts, wildCounts);
            AddPlants(farmedCounts, farmed, true);
            AddPlants(wildCounts, wildPlants, false);
            foreach (List<Line> list in new[] { tame, wild, farmed, wildPlants })
            {
                list.Sort((a, b) => b.Count != a.Count ? b.Count.CompareTo(a.Count) : string.CompareOrdinal(a.Name, b.Name));
            }
            int n = world;
            foreach (List<Line> list in new[] { tame, wild, farmed, wildPlants })
            {
                n = n * 31 + list.Count;
                foreach (Line l in list)
                {
                    n = n * 31 + l.Icon.GetHashCode();
                    n = n * 31 + l.Count;
                    n = n * 31 + (l.Note != null ? l.Note.GetHashCode() : 0);
                }
            }
            signature = n;
            return n;
        }

        private void AddPlants(Dictionary<Tag, PcColumnData.PlantCount> counts, List<Line> into, bool isFarmed)
        {
            foreach (PcColumnData.PlantCount c in counts.Values)
            {
                if (c.Count == 0)
                {
                    continue;
                }
                into.Add(new Line
                {
                    Icon = c.Prefab,
                    Name = c.Prefab.ProperNameStripLink(),
                    Count = c.Count,
                    Note = c.Wilting > 0 ? string.Format(PcColumnText.Wilting, c.Wilting) : string.Empty,
                    NoteBad = c.Wilting > 0,
                    Farmed = isFarmed,
                });
                total += c.Count;
            }
        }

        private int drawnSignature;

        public void Draw(RectTransform content, List<LocText> faint)
        {
            PcTheme t = PcKit.T;
            int world = ClusterManager.Instance.activeWorldId;
            countedAt = float.MinValue;
            drawnSignature = Count(world);
            float width = content.sizeDelta.x;
            float height = content.sizeDelta.y;
            float y = 0f;
            int hidden = 0;
            if (tame.Count + wild.Count + farmed.Count + wildPlants.Count == 0)
            {
                faint.Add(PcKit.Label(content, "None", PcColumnText.NoLife, 20f, 0f, width - 40f, 22f, 15f, t.T3));
                return;
            }
            Block(content, PcColumnText.Critters, PcColumnText.Tame, tame, PcColumnText.Wild, wild, width, height, ref y, ref hidden, faint);
            Block(content, PcColumnText.Plants, PcColumnText.Farmed, farmed, PcColumnText.Wild, wildPlants, width, height, ref y, ref hidden, faint);
            if (hidden > 0)
            {
                faint.Add(PcKit.Label(content, "More", string.Format(PcColumnText.MoreRows, hidden), 20f, Mathf.Min(y, height - 24f), width - 40f, 22f, 14f, t.T3, true));
            }
        }

        private void Block(RectTransform content, string title, string keptName, List<Line> kept, string wildName, List<Line> wildLines,
            float width, float height, ref float y, ref int hidden, List<LocText> faint)
        {
            if (kept.Count + wildLines.Count == 0)
            {
                return;
            }
            PcTheme t = PcKit.T;
            if (y + 34f + 32f + RowH > height - 24f)
            {
                hidden += kept.Count + wildLines.Count;
                return;
            }
            PcKit.Label(content, title, title, 20f, y, width - 40f, 28f, 21f, t.T1, false, true);
            y += 34f;
            Group(content, keptName, kept, true, width, height, ref y, ref hidden, faint);
            Group(content, wildName, wildLines, false, width, height, ref y, ref hidden, faint);
            y += 10f;
        }

        private void Group(RectTransform content, string name, List<Line> lines, bool kept, float width, float height, ref float y, ref int hidden, List<LocText> faint)
        {
            if (lines.Count == 0)
            {
                return;
            }
            PcTheme t = PcKit.T;
            int fit = Mathf.FloorToInt((height - 24f - y - 32f - 8f) / RowH);
            if (fit < 1)
            {
                hidden += lines.Count;
                return;
            }
            int shown = Mathf.Min(fit, lines.Count);
            hidden += lines.Count - shown;
            float w = width - 24f;
            float h = 32f + shown * RowH + 2f;
            RectTransform box = PcKit.Rect(content, name, 12f, y, w, h);
            UiKit.Image(box, PcTheme.A(t.Ink, kept ? 0.05f : 0.02f), PcShapes.Fill(t.RadiusS, 0f));
            if (!kept)
            {
                UiKit.Image(UiKit.Fill(box, "Edge"), PcTheme.A(t.Ink, 0.14f), PcShapes.Outline(t.RadiusS, 0f, 1f));
            }
            UiKit.Image(PcKit.Rect(box, "Bar", 0f, 4f, 3f, h - 8f), kept ? t.Pos : PcTheme.A(t.Ink, 0.28f));
            LocText label = PcKit.Label(box, "Label", name.ToUpperInvariant(), 14f, 7f, w - 80f, 18f, 13.5f, t.T2, true);
            label.characterSpacing = 8f;
            int sum = 0;
            foreach (Line l in lines)
            {
                sum += l.Count;
            }
            faint.Add(PcKit.Label(box, "Sum", sum.ToString(), w - 72f, 7f, 60f, 18f, 14f, t.T3, true, false, TextAlignmentOptions.Right));
            for (int i = 0; i < shown; i++)
            {
                DrawLine(box, lines[i], 32f + i * RowH, w, faint);
            }
            y += h + 8f;
        }

        private void DrawLine(RectTransform box, Line line, float y, float w, List<LocText> faint)
        {
            PcTheme t = PcKit.T;
            RectTransform rt = PcKit.Rect(box, line.Name, 6f, y, w - 12f, 32f);
            Image back = UiKit.Image(rt, Color.clear, PcShapes.Fill(t.RadiusS, 0f), true);
            Tuple<Sprite, Color> icon = Def.GetUISprite(line.Icon);
            if (icon != null && icon.first != null)
            {
                PcKit.Icon(rt, "Icon", icon.first, 4f, 3f, 26f, 26f, icon.second);
            }
            else
            {
                UiKit.Image(PcKit.Rect(rt, "NoIcon", 4f, 3f, 26f, 26f), PcTheme.A(t.Ink, 0.22f), PcShapes.Outline(6f, 0f, 1.5f));
            }
            LocText name = PcKit.Label(rt, "Name", line.Name, 40f, 5f, 160f, 22f, 16f, t.T1, true);
            float nameW = Mathf.Min(160f, PcKit.Width(name, line.Name));
            float countX = w - 12f - 40f;
            LocText note = PcKit.Label(rt, "Note", line.Note, 40f + nameW + 10f, 7f, countX - (40f + nameW + 10f) - 8f, 20f, 13.5f,
                line.NoteBad ? t.DangerText : t.T3, line.NoteBad, false, TextAlignmentOptions.Right);
            if (!line.NoteBad)
            {
                faint.Add(note);
            }
            PcKit.Label(rt, "Count", line.Count.ToString(), countX, 4f, 34f, 24f, 17f, t.T1, true, false, TextAlignmentOptions.Right);
            PcButton press = rt.gameObject.AddComponent<PcButton>();
            press.Back = back;
            press.Plain = true;
            Line target = line;
            press.Clicked = () => Select(target);
            press.Refresh();
        }

        private void Select(Line line)
        {
            int world = ClusterManager.Instance.activeWorldId;
            string key = line.Icon.Name + (line.Critter ? (line.Kind.Tame ? "/t" : "/w") : (line.Farmed ? "/f" : "/p"));
            if (key != lastClicked)
            {
                lastClicked = key;
                clickIndex = 0;
            }
            KSelectable target = null;
            if (line.Critter)
            {
                CritterCensus.Collect(line.Kind, world, brains);
                if (brains.Count > 0)
                {
                    target = brains[clickIndex % brains.Count].GetComponent<KSelectable>();
                }
            }
            else
            {
                PcColumnData.CollectPlants(line.Icon, line.Farmed, world, plants);
                if (plants.Count > 0)
                {
                    target = plants[clickIndex % plants.Count];
                }
            }
            brains.Clear();
            plants.Clear();
            if (target != null)
            {
                SelectTool.Instance.SelectAndFocus(target.transform.position, target);
                clickIndex++;
            }
            else
            {
                clickIndex = 0;
            }
        }

        /// <summary>True when the counts changed since the tab was drawn (it is drawn again).</summary>
        public bool Refresh(int world)
        {
            return Count(world) != drawnSignature;
        }

        public void Forget()
        {
            tame.Clear();
            wild.Clear();
            farmed.Clear();
            wildPlants.Clear();
            countedWorld = -1;
            countedAt = float.MinValue;
        }
    }
}
