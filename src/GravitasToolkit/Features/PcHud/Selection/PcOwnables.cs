using System;
using System.Collections.Generic;
using System.Linq;
using OniKit.Ui;
using STRINGS;
using UnityEngine;

namespace GravitasToolkit.Features.PcHud
{
    /// <summary>
    /// What a Duplicant wears and uses (OwnablesSidescreen) and a bionic's boosters (BionicSideScreen): what is in
    /// each place, a click opens what else could be there beside the card. Several of a kind are one line, for boosters with their count.
    /// </summary>
    internal static class PcOwnables
    {
        private static PcTheme T => PcTheme.Current;

        // ---- Equipment and amenities ----

        public static int Shape(OwnablesSidescreen screen)
        {
            if (screen.lastTarget == null || screen.categories == null)
            {
                return 0;
            }
            int n = 1;
            foreach (OwnablesSidescreen.Category category in screen.categories)
            {
                Assignables owner = category.getAssignablesFn(screen.lastTarget);
                foreach (AssignableSlot slot in category.data.slots)
                {
                    n = n * 31 + ShapeOf(owner.GetSlot(slot));
                }
            }
            return n;
        }

        public static bool Draw(PcPage page, OwnablesSidescreen screen, System.Action redraw)
        {
            if (screen.lastTarget == null || screen.categories == null)
            {
                return false;
            }
            foreach (OwnablesSidescreen.Category category in screen.categories)
            {
                Assignables owner = category.getAssignablesFn(screen.lastTarget);
                IAssignableIdentity who = owner.GetComponent<IAssignableIdentity>();
                page.Section(category.data.name);
                foreach (AssignableSlot slot in category.data.slots)
                {
                    AssignableSlotInstance place = owner.GetSlot(slot);
                    if (place == null || !category.data.IsSlotApplicable(who, slot))
                    {
                        Tile(page.Thing(null, null, slot.Name, () => PcPicksText.CannotHave, null, () => T.T3, dim: true, picture: Picture,
                            tip: string.Format(UI.UISIDESCREENS.OWNABLESSIDESCREEN.TOOLTIPS.NO_APPLICABLE, slot.Name)), false);
                        continue;
                    }
                    DrawPlace(page, place, slot.Name, redraw);
                }
            }
            return true;
        }

        // ---- Boosters ----

        public static int Shape(BionicSideScreen screen)
        {
            if (screen.upgradeMonitor == null)
            {
                return 0;
            }
            int n = 1;
            foreach (BionicUpgradesMonitor.UpgradeComponentSlot slot in screen.upgradeMonitor.upgradeComponentSlots)
            {
                Assignable has = In(slot.GetAssignableSlotInstance());
                n = (n * 31 + (slot.IsLocked ? 1 : slot.HasUpgradeInstalled ? 2 : 3)) * 31 + (has != null ? has.GetInstanceID() : 1);
            }
            if (PcSideCard.IsOpen(BoosterKey))
            {
                foreach (Assignable item in Free(screen.upgradeMonitor))
                {
                    n = n * 31 + item.GetInstanceID();
                }
            }
            return n;
        }

        public static bool Draw(PcPage page, BionicSideScreen screen, System.Action redraw)
        {
            if (screen.upgradeMonitor == null)
            {
                return false;
            }
            BionicUpgradesMonitor.Instance bionic = screen.upgradeMonitor;
            List<BionicUpgradesMonitor.UpgradeComponentSlot> slots = Slots(bionic);
            Func<string> used = () => string.Format(PcSelectionText.OfTotal, slots.Count(slot => In(slot.GetAssignableSlotInstance()) != null), slots.Count);
            page.Section(screen.GetTitle(), used);
            System.Action toggle = () => PcSideCard.Toggle(BoosterKey, redraw);
            foreach (IGrouping<Tag, BionicUpgradesMonitor.UpgradeComponentSlot> kind in slots.Where(slot => In(slot.GetAssignableSlotInstance()) != null)
                .GroupBy(slot => In(slot.GetAssignableSlotInstance()).PrefabID()).OrderBy(same => NameOf(In(same.First().GetAssignableSlotInstance())), StringComparer.CurrentCulture))
            {
                Assignable booster = In(kind.First().GetAssignableSlotInstance());
                int count = kind.Count(), awaited = kind.Count(slot => !slot.HasUpgradeInstalled || !slot.AssignedUpgradeMatchesInstalledUpgrade);
                string number = "×" + count;
                page.Thing(Def.GetUISprite(booster.gameObject).first, null, NameOf(booster), awaited > 0 ? () => PcPicksText.ToInstall : (Func<string>)null, count > 1 ? () => number : (Func<string>)null,
                    click: toggle, line: true, tip: BionicUpgradeComponentConfig.GenerateTooltipForBooster((BionicUpgradeComponent)booster));
            }
            int locked = bionic.upgradeComponentSlots.Count(slot => slot.IsLocked);
            if (locked > 0)
            {
                page.Thing(null, null, PcPicksText.LockedSlots, null, () => locked.ToString(), null, () => T.T3, dim: true, line: true, bare: true, tip: BionicSideScreenUpgradeSlot.TEXT_TOOLTIP_BLOCKED);
            }
            page.Space(6f);
            page.Button(PcPicksText.ChangeBoosters, null, true, toggle);
            PcSideCard.Offer(BoosterKey, UiText.Plain(screen.GetTitle()), used, side => DrawBoosters(side, bionic, redraw));
            return true;
        }

        private const string BoosterKey = "boosters";

        private static List<BionicUpgradesMonitor.UpgradeComponentSlot> Slots(BionicUpgradesMonitor.Instance bionic) => bionic.upgradeComponentSlots.Where(slot => !slot.IsLocked).ToList();

        /// <summary>The boosters nobody has, that this bionic could be given.</summary>
        private static List<Assignable> Free(BionicUpgradesMonitor.Instance bionic)
        {
            BionicUpgradesMonitor.UpgradeComponentSlot any = bionic.upgradeComponentSlots.FirstOrDefault(slot => !slot.IsLocked);
            return any == null ? new List<Assignable>() : Choices(any.GetAssignableSlotInstance()).Where(item => !item.IsAssigned()).ToList();
        }

        /// <summary>Every kind there is with how many this bionic has; one more takes the next empty slot.</summary>
        private static void DrawBoosters(PcPage page, BionicUpgradesMonitor.Instance bionic, System.Action redraw)
        {
            List<BionicUpgradesMonitor.UpgradeComponentSlot> slots = Slots(bionic);
            List<Assignable> free = Free(bionic), own = slots.Select(slot => In(slot.GetAssignableSlotInstance())).Where(item => item != null).ToList();
            BionicUpgradesMonitor.UpgradeComponentSlot empty = slots.Find(slot => In(slot.GetAssignableSlotInstance()) == null);
            List<IGrouping<Tag, Assignable>> kinds = own.Concat(free).GroupBy(item => item.PrefabID()).OrderBy(kind => NameOf(kind.First()), StringComparer.CurrentCulture).ToList();
            page.Space(8f);
            string search = kinds.Count > PcPickList.Few ? PcSettings.DrawSearch(page, PcPicksText.FindBooster, 0f, redraw) : string.Empty;
            if (kinds.Count == 0)
            {
                page.Paragraph(PcPicksText.NoneFree, T.T2);
            }
            foreach (IGrouping<Tag, Assignable> kind in kinds.Where(kind => search.Length == 0 || PcPickList.Has(NameOf(kind.First()), search)))
            {
                Assignable next = free.Find(item => item.PrefabID() == kind.Key), one = kind.First();
                int has = own.Count(item => item.PrefabID() == kind.Key);
                string left = string.Format(PcPicksText.FreeCount, free.Count(item => item.PrefabID() == kind.Key));
                RectTransform row = page.Thing(Def.GetUISprite(one.gameObject).first, null, NameOf(one), () => left, null, dim: has == 0 && next == null, tip: BionicUpgradeComponentConfig.GenerateTooltipForBooster((BionicUpgradeComponent)one));
                const float size = 34f, number = 32f;
                float x = row.sizeDelta.x - 8f - 2f * size - number, y = (row.sizeDelta.y - size) / 2f;
                RectTransform name = (RectTransform)row.Find("Name");
                name.sizeDelta = new Vector2(x - name.anchoredPosition.x - 8f, name.sizeDelta.y);
                Step(row, "Less", UiGlyphs.Minus, x, y, size, has == 0 ? (System.Action)null : () =>
                {
                    // One still to be installed goes first.
                    slots.Where(slot => In(slot.GetAssignableSlotInstance())?.PrefabID() == kind.Key).OrderBy(slot => slot.HasUpgradeInstalled && slot.AssignedUpgradeMatchesInstalledUpgrade).First().GetAssignableSlotInstance().Unassign();
                    redraw();
                });
                PcKit.Label(row, "Count", has.ToString(), x + size, 0f, number, row.sizeDelta.y, 17f, has > 0 ? T.T0 : T.T3, true, false, TMPro.TextAlignmentOptions.Center);
                Step(row, "More", UiGlyphs.Plus, x + size + number, y, size, next == null || empty == null ? (System.Action)null : () => Give(empty.GetAssignableSlotInstance(), next, redraw));
            }
        }

        private static void Step(RectTransform row, string name, Sprite icon, float x, float y, float size, System.Action click)
        {
            PcButton button = PcKit.Button(row, name, x, y, size, size, icon, 16f, null, null, click);
            button.RestColour = PcTheme.A(T.Ink, click != null ? 0.055f : 0.02f);
            button.HoverColour = PcTheme.A(T.Ink, click != null ? 0.14f : 0.02f);
            button.IconTint = click != null ? T.T1 : PcTheme.A(T.T3, 0.5f);
            button.Refresh();
        }

        // ---- A place and its list ----

        private static Assignable In(AssignableSlotInstance place) => place.IsAssigned() && !place.IsUnassigning() ? place.assignable : null;

        private static int ShapeOf(AssignableSlotInstance place)
        {
            Assignable has = place != null ? In(place) : null;
            int n = has != null ? has.GetInstanceID() : 1;
            if (place != null && PcSideCard.IsOpen(place.ID))
            {
                foreach (Assignable item in Choices(place))
                {
                    n = (n * 31 + item.GetInstanceID()) * 31 + (item.assignee?.GetHashCode() ?? 0);
                }
            }
            return n;
        }

        private const float Picture = 40f;

        private static string NameOf(Assignable item) => UiText.Plain(item.GetProperName());

        /// <summary>What is in a place, with the name of the place under it; it opens the list beside the card.</summary>
        private static void DrawPlace(PcPage page, AssignableSlotInstance place, string name, System.Action redraw)
        {
            Assignable has = In(place);
            Tile(page.Thing(has != null ? Def.GetUISprite(has.gameObject).first : null, null, has != null ? NameOf(has) : PcPicksText.Nothing, () => name, null, dim: has == null, opens: true, picture: Picture,
                tip: has != null ? About(has) : null, click: () => PcSideCard.Toggle(place.ID, redraw)), PcSideCard.IsOpen(place.ID));
            PcSideCard.Offer(place.ID, name, () => has != null ? NameOf(has) : (string)PcPicksText.Nothing, side => DrawChoices(side, place, redraw));
        }

        /// <summary>A tile behind the picture, there too when the place is empty; <paramref name="on"/>: its list is open.</summary>
        private static void Tile(RectTransform row, bool on)
        {
            RectTransform tile = PcKit.Rect(row, "Tile", 8f, (row.sizeDelta.y - 44f) / 2f, 44f, 44f);
            tile.SetAsFirstSibling();
            UiKit.Image(tile, PcTheme.A(T.Ink, 0.06f), PcShapes.Fill(T.RadiusS, 0f));
            if (on && row.TryGetComponent(out PcButton button))
            {
                button.RestColour = button.HoverColour = PcTheme.A(T.Ink, 0.09f);
                button.Refresh();
            }
        }

        private static void DrawChoices(PcPage page, AssignableSlotInstance place, System.Action redraw)
        {
            Assignable has = In(place);
            page.Space(8f);
            List<PcPickList.Item> items = new List<PcPickList.Item>();
            // Beds and the like are told apart by where they stand; of clothes and suits any one does.
            foreach (IGrouping<object, Assignable> same in Choices(place).OrderBy(item => item != has && item.IsAssigned()).ThenBy(NameOf, StringComparer.CurrentCulture).ThenBy(item => item != has)
                .GroupBy(item => item is Equippable ? (object)(item.PrefabID(), item.GetProperName()) : item))
            {
                Assignable item = same.First();
                int count = same.Count();
                items.Add(new PcPickList.Item
                {
                    Picture = Def.GetUISprite(item.gameObject),
                    Name = NameOf(item),
                    Small = item != has && item.IsAssigned() ? NameOf(item.assignee) : null,
                    Value = count > 1 ? () => "×" + count : (Func<string>)null,
                    On = item == has,
                    Tip = item.customAssignmentUITooltipFunc != null ? item.customAssignmentUITooltipFunc(place.assignables) : About(item),
                    Click = () => Give(place, item == has ? null : item, redraw),
                    Where = item is Equippable ? null : item.gameObject,
                });
            }
            if (items.Count == 0)
            {
                page.Paragraph(PcPicksText.NoneFree, T.T2);
                return;
            }
            PcPickList.Draw(page, new List<PcPickList.Group> { new PcPickList.Group { Items = items } }, PcPicksText.FindItem, redraw);
        }

        private static string NameOf(IAssignableIdentity who) => UiText.Plain(who.GetProperName());

        /// <summary>The game's description of an item, else its name.</summary>
        private static string About(Assignable item)
        {
            return item.TryGetComponent(out InfoDescription info) && !string.IsNullOrEmpty(info.description) ? info.description : item.GetProperName();
        }

        private static GameObject Body(IAssignableIdentity who) => who.GetOwners()[0].GetComponent<MinionAssignablesProxy>().GetTargetGameObject();

        /// <summary>What can go into a place, by the rules of the game's second panel (OwnablesSecondSideScreen).</summary>
        private static IEnumerable<Assignable> Choices(AssignableSlotInstance place)
        {
            IAssignableIdentity who = place.assignables.GetComponent<IAssignableIdentity>();
            int world = Body(who).GetMyWorldId();
            bool ofOthers = !(place is EquipmentSlotInstance) && !place.ID.Contains("BionicUpgrade");
            foreach (Assignable item in Components.AssignableItems.Items)
            {
                if (item.slotID != place.slot.Id || !item.CanAssignTo(who))
                {
                    continue;
                }
                if (item is Equippable worn && (worn.isEquipped ? Body(worn.assignee) : worn.gameObject).GetMyWorldId() != world)
                {
                    continue;
                }
                if (ofOthers || item.assignee == null || item == place.assignable && item.assignee.GetSoleOwner() == who.GetSoleOwner())
                {
                    yield return item;
                }
            }
        }

        /// <summary>As the game's second panel: taken from whoever has it, then given; null empties the place.</summary>
        private static void Give(AssignableSlotInstance place, Assignable item, System.Action redraw)
        {
            if (item == null)
            {
                place.Unassign();
            }
            else if (item != In(place))
            {
                if (item.IsAssigned())
                {
                    item.Unassign();
                }
                item.Assign(place.assignables.GetComponent<IAssignableIdentity>(), place);
            }
            redraw();
        }
    }
}
