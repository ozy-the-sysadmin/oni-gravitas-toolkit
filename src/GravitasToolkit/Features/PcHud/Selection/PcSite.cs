using System;
using System.Collections.Generic;
using System.Linq;
using OniKit.Ui;
using UnityEngine;

namespace GravitasToolkit.Features.PcHud
{
    /// <summary>
    /// A building site: how far it is, each material with what was brought and what is in stock, then what the building needs
    /// and does. The site's own properties and germs are a placeholder of the game's, so they are left out.
    /// </summary>
    internal static class PcSite
    {
        /// <summary>Statuses that say what the state under the name and the materials say.</summary>
        private static readonly HashSet<string> ownStates = new HashSet<string> { "UnderConstruction", "UnderConstructionNoWorker", "WaitingForMaterials" };

        private static PcTheme T => PcTheme.Current;

        public static bool Serves(GameObject target) => target.TryGetComponent(out Constructable _);

        public static bool Tells(StatusItem item) => ownStates.Contains(item.Id);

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

        /// <param name="others">Draws what the game's Status panel has beyond this.</param>
        public static void Draw(PcPage page, GameObject target, System.Action others)
        {
            Constructable site = target.GetComponent<Constructable>();
            page.Section(PcSelectionText.Materials);
            foreach (Recipe.Ingredient need in site.Recipe.GetAllIngredients(site.SelectedElementsTags))
            {
                Material(page, site, need.tag, need.amount);
            }
            SimpleInfoScreen info = PcGamePanel.Panel<SimpleInfoScreen>(PcGamePanel.Info);
            HashSet<string> none = new HashSet<string>(), written = new HashSet<string>();
            foreach (CollapsibleDetailContentPanel section in new[] { info.requirementsPanel, info.effectsPanel })
            {
                List<LocText> lines = PcDetails.Lines(section, none, written);
                if (lines.Count > 0)
                {
                    page.Section(section.HeaderLabel.text);
                    lines.ForEach(line => PcDetails.Line(page, line));
                }
            }
            string[] about = info.infoPanel.gameObject.activeSelf
                ? info.infoPanel.Content.GetComponentsInChildren<LocText>(false).Where(text => text.GetComponentInParent<KButton>() == null && !InRooms(text.transform, info.infoPanel.Content))
                    .SelectMany(text => UiText.Plain(text.text).Split('\n')).Select(line => line.Trim()).Where(line => line.Length > 0).ToArray()
                : Array.Empty<string>();
            if (about.Length > 0)
            {
                page.Section(PcSelectionText.About);
                foreach (string line in about)
                {
                    page.Paragraph(line);
                }
            }
            others();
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
