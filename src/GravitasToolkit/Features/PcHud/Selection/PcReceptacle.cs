using System;
using System.Collections.Generic;
using System.Linq;
using Klei.AI;
using OniKit.Ui;
using UnityEngine;

namespace GravitasToolkit.Features.PcHud
{
    /// <summary>
    /// What goes into an incubator, onto a pedestal or a shelf, into a critter cargo bay (ReceptacleSideScreen and all of its kind
    /// but the farms, which <see cref="PcPlanter"/> has): the list of what fits, one click orders it; then what is awaited
    /// or inside. The game's own panel stays the one that decides and orders.
    /// </summary>
    internal static class PcReceptacle
    {
        private static PcTheme T => PcTheme.Current;

        public static int Shape(ReceptacleSideScreen screen)
        {
            SingleEntityReceptacle place = screen.targetReceptacle;
            if (place == null || screen.depositObjectMap == null)
            {
                return 0;
            }
            if (place.Occupant != null)
            {
                return place.Occupant.GetInstanceID();
            }
            int n = 1;
            if (place.GetActiveRequest != null)
            {
                return n + place.requestedEntityTag.GetHash() * 2 + (screen.GetAvailableAmount(place.requestedEntityTag) > 0f ? 1 : 0);
            }
            foreach (ReceptacleToggle toggle in screen.entityToggles)
            {
                n = n * 31 + (!toggle.gameObject.activeSelf ? 0 : screen.depositObjectMap[toggle].lastAmount > 0f ? 2 : 1);
            }
            return n;
        }

        public static bool Draw(PcPage page, ReceptacleSideScreen screen, System.Action redraw)
        {
            SingleEntityReceptacle place = screen.targetReceptacle;
            if (place == null || screen.depositObjectMap == null)
            {
                return false;
            }
            // The occupant may have changed without a word to the game's panel (an egg that hatched).
            screen.UpdateState(null);
            page.Section(screen.GetTitle());
            if (place.Occupant != null)
            {
                DrawOne(page, screen, place.Occupant.PrefabID(), place.Occupant, State(screen, place), redraw);
            }
            else if (place.GetActiveRequest != null)
            {
                bool any = screen.GetAvailableAmount(place.requestedEntityTag) > 0f;
                DrawOne(page, screen, place.requestedEntityTag, null, any ? PcSelectionText.WaitingDelivery : PcPicksText.WaitingNone, redraw);
            }
            else
            {
                DrawList(page, screen, place, redraw);
            }
            if (screen is IncubatorSideScreen incubator)
            {
                page.Space(6f);
                page.Section(null);
                // Its handler writes the setting; the look of the game's own box is of no use here.
                page.Switch(PcPicksText.SameEggAgain, () => place != null && place.autoReplaceEntity, _ => incubator.continuousToggle.onClick());
            }
            return true;
        }

        private static string State(ReceptacleSideScreen screen, SingleEntityReceptacle place)
        {
            return screen is IncubatorSideScreen ? place.Occupant.HasTag(GameTags.Egg) ? PcPicksText.Incubating : PcPicksText.Hatched
                : screen is SpecialCargoBayClusterSideScreen || place is ArtifactModule ? PcPicksText.Inside : PcPicksText.OnDisplay;
        }

        /// <summary>What is inside, or waited for, with the game's words on it and its button (remove, cancel).</summary>
        private static void DrawOne(PcPage page, ReceptacleSideScreen screen, Tag kind, GameObject inside, string state, System.Action redraw)
        {
            string name = UiText.Plain(inside != null ? inside.GetProperName() : screen.GetEntityName(kind));
            AmountInstance hatching = inside != null && screen is IncubatorSideScreen && inside.HasTag(GameTags.Egg) ? Db.Get().Amounts.Incubation.Lookup(inside) : null;
            Func<string> value = hatching == null ? (Func<string>)null : () => inside != null ? GameUtil.GetFormattedPercent(hatching.value / hatching.GetMax() * 100f) : string.Empty;
            RectTransform row = page.Thing(screen.GetEntityIcon(kind), null, name, () => state, value, picture: 40f);
            if (hatching != null)
            {
                row.gameObject.AddOrGet<ToolTip>().OnToolTip = () => inside != null ? hatching.GetTooltip() : string.Empty;
            }
            screen.SetResultDescriptions(inside != null ? inside : Assets.GetPrefab(kind));
            string words = screen.descriptionLabel.text;
            if (!string.IsNullOrEmpty(words))
            {
                page.Space(6f);
                page.Paragraph(UiText.Plain(words).Trim(), T.T2, 15f);
            }
            page.Space(8f);
            page.Button(PcPlanter.ButtonText(screen), null, screen.requestSelectedEntityBtn.isInteractable, () =>
            {
                screen.requestSelectedEntityBtn.SignalClick(KKeyCode.Mouse0);
                redraw();
            });
        }

        private static void DrawList(PcPage page, ReceptacleSideScreen screen, SingleEntityReceptacle place, System.Action redraw)
        {
            List<PcPickList.Group> groups = new List<PcPickList.Group>();
            foreach (Tag tag in place.possibleDepositObjectTags)
            {
                Transform holder = screen.contentContainers[tag].transform;
                List<PcPickList.Item> items = screen.entityToggles.Where(toggle => toggle.gameObject.activeSelf && toggle.transform.IsChildOf(holder)).Select(toggle => Entry(screen, toggle, redraw)).ToList();
                if (items.Count > 0)
                {
                    groups.Add(new PcPickList.Group { Name = UiText.Plain(tag.ProperName()), Items = items });
                }
            }
            if (groups.Count == 0)
            {
                page.Paragraph(PcPicksText.NothingFits, T.T2);
                return;
            }
            PcPickList.Draw(page, null, groups, screen is IncubatorSideScreen ? PcPicksText.FindEgg : screen is SpecialCargoBayClusterSideScreen ? PcPicksText.FindCritter : PcPicksText.FindItem, redraw, false);
        }

        private static PcPickList.Item Entry(ReceptacleSideScreen screen, ReceptacleToggle toggle, System.Action redraw)
        {
            ReceptacleSideScreen.SelectableEntity entity = screen.depositObjectMap[toggle];
            return new PcPickList.Item
            {
                Picture = new Tuple<Sprite, Color>(toggle.image.sprite, Color.white),
                Name = UiText.Plain(screen.GetEntityName(entity.tag)),
                Value = () => Mathf.Max(0f, entity.lastAmount).ToString("0"),
                Missing = entity.lastAmount <= 0f,
                Tip = screen.GetEntityTooltip(entity.tag),
                // An egg or a critter can be ordered before there is one.
                Click = !screen.CanDepositEntity(entity, true) ? (System.Action)null : () =>
                {
                    screen.ToggleClicked(toggle);
                    screen.requestSelectedEntityBtn.SignalClick(KKeyCode.Mouse0);
                    redraw();
                },
            };
        }
    }
}
