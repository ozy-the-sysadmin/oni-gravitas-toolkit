using System;
using System.Collections.Generic;
using System.Linq;
using OniKit.Ui;
using STRINGS;
using UnityEngine;

namespace GravitasToolkit.Features.PcHud
{
    /// <summary>
    /// What a Duplicant wears and uses (OwnablesSidescreen) and a bionic's boosters (BionicSideScreen): one row a place
    /// with what is in it; a click opens the list to choose from right under it, in place of the game's second panel.
    /// </summary>
    internal static class PcOwnables
    {
        /// <summary>The place whose list is open.</summary>
        private static AssignableSlotInstance open;

        private static PcTheme T => PcTheme.Current;

        public static void Reset() => open = null;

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
                        page.Thing(null, null, slot.Name, null, () => PcPicksText.CannotHave, null, () => T.T3, dim: true,
                            tip: string.Format(UI.UISIDESCREENS.OWNABLESSIDESCREEN.TOOLTIPS.NO_APPLICABLE, slot.Name));
                        continue;
                    }
                    Assignable has = In(place);
                    string name = has != null ? UiText.Plain(has.GetProperName()) : PcPicksText.Nothing;
                    DrawPlace(page, place, has != null ? Def.GetUISprite(has.gameObject).first : null, slot.Name, name, has == null, has != null ? About(has) : null, redraw);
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
                n = (n * 31 + (slot.IsLocked ? 1 : slot.HasUpgradeInstalled ? 2 : 3)) * 31 + ShapeOf(slot.GetAssignableSlotInstance());
            }
            return n;
        }

        public static bool Draw(PcPage page, BionicSideScreen screen, System.Action redraw)
        {
            if (screen.upgradeMonitor == null)
            {
                return false;
            }
            List<BionicUpgradesMonitor.UpgradeComponentSlot> slots = screen.upgradeMonitor.upgradeComponentSlots.ToList();
            int locked = slots.Count(slot => slot.IsLocked), inside = slots.Count(slot => !slot.IsLocked && slot.HasUpgradeInstalled);
            page.Section(screen.GetTitle(), () => string.Format(PcSelectionText.OfTotal, inside, slots.Count - locked));
            List<AssignableSlotInstance> empty = new List<AssignableSlotInstance>();
            foreach (BionicUpgradesMonitor.UpgradeComponentSlot slot in slots.Where(slot => !slot.IsLocked))
            {
                AssignableSlotInstance place = slot.GetAssignableSlotInstance();
                BionicUpgradeComponent booster = slot.HasUpgradeInstalled ? slot.installedUpgradeComponent : slot.HasUpgradeComponentAssigned && !place.IsUnassigning() ? slot.assignedUpgradeComponent : null;
                if (booster == null)
                {
                    empty.Add(place);
                    continue;
                }
                string tip = slot.HasUpgradeInstalled ? string.Format(BionicSideScreenUpgradeSlot.TEXT_TOOLTIP_INSTALLED, BionicUpgradeComponentConfig.GenerateTooltipForBooster(booster))
                    : string.Format(BionicSideScreenUpgradeSlot.TEXT_TOOLTIP_ASSIGNED, booster.GetProperName());
                DrawPlace(page, place, Def.GetUISprite(booster.gameObject).first, UiText.Plain(booster.GetProperName()), slot.HasUpgradeInstalled ? string.Empty : PcPicksText.ToInstall, true, tip, redraw);
            }
            if (empty.Count > 0)
            {
                // One row stands for them all; it fills the first, or the one whose list is open.
                AssignableSlotInstance first = empty.Contains(open) ? open : empty[0];
                DrawPlace(page, first, null, PcPicksText.EmptySlots, empty.Count.ToString(), true, null, redraw);
            }
            if (locked > 0)
            {
                page.Thing(null, null, PcPicksText.LockedSlots, null, () => locked.ToString(), null, () => T.T3, dim: true, tip: BionicSideScreenUpgradeSlot.TEXT_TOOLTIP_BLOCKED);
            }
            return true;
        }

        // ---- A place and its list ----

        private static Assignable In(AssignableSlotInstance place) => place.IsAssigned() && !place.IsUnassigning() ? place.assignable : null;

        private static int ShapeOf(AssignableSlotInstance place)
        {
            Assignable has = place != null ? In(place) : null;
            int n = has != null ? has.GetInstanceID() : 1;
            if (place != null && place == open)
            {
                foreach (Assignable item in Choices(place))
                {
                    n = (n * 31 + item.GetInstanceID()) * 31 + (item.assignee?.GetHashCode() ?? 0);
                }
            }
            return n;
        }

        private static void DrawPlace(PcPage page, AssignableSlotInstance place, Sprite icon, string name, string value, bool faint, string tip, System.Action redraw)
        {
            bool on = place == open;
            float top = page.Y;
            RectTransform box = on ? PcPlanter.Box(page) : null;
            RectTransform row = page.Thing(icon, null, name, null, () => value, null, () => faint ? T.T2 : T.T0, () => Open(on ? null : place, redraw), opens: true, tip: tip);
            PcPickList.Turn(row, on);
            if (on)
            {
                DrawChoices(page, place, redraw);
                page.Space(4f);
                box.sizeDelta = new Vector2(box.sizeDelta.x, page.Y - top);
                page.Space(6f);
            }
        }

        private static void Open(AssignableSlotInstance place, System.Action redraw)
        {
            open = place;
            PcSettings.ClearSearch();
            redraw();
        }

        private static void DrawChoices(PcPage page, AssignableSlotInstance place, System.Action redraw)
        {
            Assignable has = In(place);
            List<PcPickList.Item> items = new List<PcPickList.Item>();
            // What lies about in several identical pieces is one row, which gives the first of them.
            foreach (IGrouping<object, Assignable> same in Choices(place).OrderBy(item => item == has ? 0 : item.IsAssigned() ? 2 : 1).ThenBy(item => UiText.Plain(item.GetProperName()), StringComparer.CurrentCulture)
                .GroupBy(item => (item is Equippable || item is BionicUpgradeComponent) && !item.IsAssigned() ? (object)(item.PrefabID(), item.GetProperName()) : item))
            {
                Assignable item = same.First();
                int count = same.Count();
                items.Add(new PcPickList.Item
                {
                    Picture = Def.GetUISprite(item.gameObject),
                    Name = UiText.Plain(item.GetProperName()),
                    Small = count > 1 ? "×" + count : item != has && item.IsAssigned() ? UiText.Plain(item.assignee.GetProperName()) : null,
                    On = item == has,
                    Tip = item.customAssignmentUITooltipFunc != null ? item.customAssignmentUITooltipFunc(place.assignables) : About(item),
                    Click = () => Give(place, item, redraw),
                    Where = Holder(item),
                });
            }
            if (items.Count == 0)
            {
                page.Paragraph(PcPicksText.NoneFree, T.T2);
                return;
            }
            PcPickList.Item none = new PcPickList.Item { Name = PcPicksText.Nothing, On = has == null, Click = () => Give(place, null, redraw) };
            PcPickList.Draw(page, new List<PcPickList.Item> { none }, new List<PcPickList.Group> { new PcPickList.Group { Items = items } }, PcPicksText.FindItem, redraw);
        }

        /// <summary>The game's description of an item, else its name.</summary>
        private static string About(Assignable item)
        {
            return item.TryGetComponent(out InfoDescription info) && !string.IsNullOrEmpty(info.description) ? info.description : item.GetProperName();
        }

        /// <summary>Who wears it, else the thing itself.</summary>
        private static GameObject Holder(Assignable item)
        {
            return item.HasTag(GameTags.Equipped) && item.assignee != null ? Body(item.assignee) : item.gameObject;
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
            Open(null, redraw);
        }
    }
}
