using System;
using System.Collections.Generic;
using System.Linq;
using OniKit.Ui;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GravitasToolkit.Features.PcHud
{
    /// <summary>
    /// A building site: how far it is, each material with what was brought and what is in stock, then what the building needs
    /// and does. The site's own properties and germs are a placeholder of the game's, so they are left out.
    /// </summary>
    internal static class PcSite
    {
        /// <summary>Statuses that say what the state under the name and the materials say.</summary>
        private static readonly HashSet<string> ownStates = new HashSet<string> { "UnderConstruction", "UnderConstructionNoWorker", "WaitingForMaterials", "MaterialsUnavailable", "ConstructableDigUnreachable", "RequiresSkillPerk" };

        private static PcTheme T => PcTheme.Current;

        public static bool Serves(GameObject target) => target.TryGetComponent(out Constructable _);

        public static bool Tells(StatusItem item) => ownStates.Contains(item.Id);

        /// <summary>The game's words for a problem, or ours where a site's do not say what is wrong.</summary>
        public static string Problem(GameObject target, StatusItemGroup.Entry entry)
        {
            return entry.item.Id == "ConstructionUnreachable" ? (string)PcSelectionText.NobodyReaches : UiText.Plain(entry.GetName());
        }

        public static string State(GameObject target, out Color colour)
        {
            Constructable site = target.GetComponent<Constructable>();
            colour = T.T2;
            if (site.worker != null)
            {
                colour = T.Good;
                return string.Format(PcSelectionText.BeingBuilt, GameUtil.GetFormattedPercent(Mathf.Floor(Mathf.Max(0f, site.GetPercentComplete()) * 100f)));
            }
            if (site.fetchList != null)
            {
                return PcSelectionText.WaitingMaterials;
            }
            return site.buildChore != null ? PcSelectionText.WaitingWorker : PcSelectionText.ClearingPlace;
        }

        private struct Need
        {
            public Tag Tag;
            public float Amount;
        }

        private static List<Need> Needs(Constructable site)
        {
            return site.Recipe.GetAllIngredients(site.SelectedElementsTags).Select(one => new Need { Tag = one.tag, Amount = one.amount }).ToList();
        }

        /// <summary>Tiles to dig and plants to uproot before it can be built.</summary>
        private static int ToClear(Constructable site)
        {
            if (site == null || site.IsReplacementTile)
            {
                return 0;
            }
            int n = site.pendingUproots.Count;
            site.building.RunOnArea(cell => n += site.IsCellDigRequired(cell) ? 1 : 0);
            return n;
        }

        private static float Share(Constructable site) => site == null ? 0f : Mathf.Clamp01(site.GetPercentComplete());

        /// <param name="others">Draws what the game's Status panel has beyond this.</param>
        public static void Draw(PcPage page, GameObject target, System.Action others)
        {
            Constructable site = target.GetComponent<Constructable>();
            Sheet(page, site);
            foreach (Need need in Needs(site))
            {
                Material(page, site, need.Tag, need.Amount);
            }
            Facts(page, site);
            others();
        }

        private static LocText Live(PcPage page, Transform parent, Func<string> text, float x, float y, float w, float h, float size, Func<Color> colour, bool bold, TextAlignmentOptions align)
        {
            LocText label = PcKit.Label(parent, "Live", string.Empty, x, y, w, h, size, T.T0, bold, false, align);
            label.overflowMode = TextOverflowModes.Ellipsis;
            string shown = null;
            page.Every(() =>
            {
                string now = text();
                if (now != shown)
                {
                    shown = now;
                    UiKit.SetText(label, now);
                }
                label.color = colour();
            });
            return label;
        }

        /// <summary>The building as a plan, which takes its colours from the bottom up as it is built.</summary>
        private static void Sheet(PcPage page, Constructable site)
        {
            page.Space(14f);
            BuildingDef def = site.building.Def;
            const float h = 150f;
            RectTransform sheet = PcPlan.Sheet(page, h);
            Tuple<Sprite, Color> art = Def.GetUISprite(site.gameObject);
            const float size = 124f;
            PcKit.Icon(sheet, "Plan", art.first, (page.Inner - size) / 2f, (h - size) / 2f, size, size, new Color(0.62f, 0.85f, 1f, 0.7f));
            RectTransform clip = PcKit.Rect(sheet, "Clip", (page.Inner - size) / 2f, (h - size) / 2f, size, size);
            clip.gameObject.AddComponent<RectMask2D>();
            Image full = PcKit.Icon(clip, "Full", art.first, 0f, 0f, size, size, art.second);
            page.Every(() =>
            {
                float s = Share(site);
                clip.sizeDelta = new Vector2(size, size * s);
                clip.anchoredPosition = new Vector2((page.Inner - size) / 2f, -((h - size) / 2f + size * (1f - s)));
                // Its pivot is its middle; it stays where the plan is.
                full.rectTransform.anchoredPosition = new Vector2(size / 2f, size * (0.5f - s));
            });
            PcKit.Label(sheet, "Size", def.WidthInCells + " × " + def.HeightInCells, 10f, h - 28f, 100f, 22f, 15f, PcPlan.Line, true);
            Live(page, sheet, () => ToClear(site) > 0 ? string.Format(PcSelectionText.TilesToClear, ToClear(site)) : GameUtil.GetFormattedPercent(Mathf.Floor(Share(site) * 100f)),
                page.Inner - 170f, h - 28f, 160f, 22f, 15f, () => PcPlan.Line, true, TextAlignmentOptions.Right);
            page.Space(h + 10f);
        }

        // ---- What it will be ----

        private static void Facts(PcPage page, Constructable site)
        {
            SimpleInfoScreen info = PcGamePanel.Panel<SimpleInfoScreen>(PcGamePanel.Info);
            HashSet<string> none = new HashSet<string>(), written = new HashSet<string>();
            PcDetails.Ports(site.building.Def.BuildingComplete, none);
            foreach (CollapsibleDetailContentPanel section in new[] { info.requirementsPanel, info.effectsPanel })
            {
                List<LocText> lines = PcDetails.Lines(section, none, written);
                if (lines.Count > 0)
                {
                    page.Section(section == info.requirementsPanel ? PcSelectionText.WillNeed : PcSelectionText.WillGive);
                    PcPlan.Tiles(page, lines.Select(PcPlan.TileOf).ToList());
                }
            }
        }

        /// <summary>The game's text about the building.</summary>
        public static void DrawAbout(PcPage page)
        {
            SimpleInfoScreen info = PcGamePanel.Panel<SimpleInfoScreen>(PcGamePanel.Info);
            string[] about = info.infoPanel.gameObject.activeSelf
                ? info.infoPanel.Content.GetComponentsInChildren<LocText>(false).Where(text => text.GetComponentInParent<KButton>() == null && !InRooms(text.transform, info.infoPanel.Content))
                    .SelectMany(text => UiText.Plain(text.text).Split('\n')).Select(line => line.Trim()).Where(line => line.Length > 0).ToArray()
                : Array.Empty<string>();
            if (about.Length > 0)
            {
                page.Section(PcSelectionText.About);
                foreach (string line in about)
                {
                    page.Paragraph(line, T.T2, 15f);
                }
            }
        }

        /// <summary>The room categories, which the card writes as a line of its own.</summary>
        private static bool InRooms(Transform text, Transform content)
        {
            Transform rooms = content.Find("RoomClass");
            return rooms != null && text.IsChildOf(rooms);
        }

        private static void Material(PcPage page, Constructable site, Tag tag, float amount)
        {
            Tuple<Sprite, Color> picture = Def.GetUISprite(tag);
            Color colour = T.T2;
            string all = GameUtil.GetFormattedByTag(tag, amount);
            page.Thing(picture?.first, picture?.second, UiText.Plain(tag.ProperName()), () => Stand(site, tag, amount, out colour), () =>
            {
                float brought = site != null ? site.storage.GetAmountAvailable(tag) : 0f;
                return UiText.Plain(brought <= 0f || Enough(brought, amount) ? all : string.Format(PcSelectionText.OfTotal, GameUtil.GetFormattedByTag(tag, brought), all));
            }, () => colour, tip: GameUtil.GetMaterialTooltips(tag));
        }

        private static bool Enough(float brought, float amount) => brought >= amount - 0.01f;

        /// <summary>"Delivered", with its germs if it has some, or how much of it is in stock.</summary>
        private static string Stand(Constructable site, Tag tag, float amount, out Color colour)
        {
            colour = T.T2;
            if (site == null)
            {
                return string.Empty;
            }
            if (Enough(site.storage.GetAmountAvailable(tag), amount))
            {
                foreach (GameObject piece in site.storage.items)
                {
                    if (piece != null && piece.HasTag(tag) && piece.TryGetComponent(out PrimaryElement element) && element.DiseaseCount > 0)
                    {
                        colour = T.Att;
                        return string.Format(PcSelectionText.Subtitle, PcSelectionText.Delivered, string.Format(PcSelectionText.GermsOf, UiText.Plain(GameUtil.GetFormattedDiseaseName(element.DiseaseIdx)), element.DiseaseCount.ToString("N0")));
                    }
                }
                colour = T.Good;
                return PcSelectionText.Delivered;
            }
            WorldContainer world = site.GetMyWorld();
            float stock = world != null ? world.worldInventory.GetTotalAmount(tag, true) : 0f;
            if (stock <= 0f)
            {
                colour = T.Bad;
                return PcSelectionText.NoneHere;
            }
            return string.Format(PcSelectionText.HaveInStock, GameUtil.GetFormattedByTag(tag, stock));
        }
    }
}
