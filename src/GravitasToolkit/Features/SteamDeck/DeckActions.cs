using System.Collections.Generic;
using System.Linq;
using GravitasToolkit.Core;
using UnityEngine;

namespace GravitasToolkit.Features.SteamDeck
{
    /// <summary>
    /// R5 with something selected: its Actions. The first ring holds Settings (when it has a side screen, as the D-pad),
    /// Priority (L1 / R1 change it at once), the buttons the game's user menu gives it, in the game's order (Rename for a
    /// Duplicant), Next (the next building of its type on this asteroid) and More: Rename, Random name, Codex, the rare
    /// user-menu buttons (autorepair, disinfect...) and Pin. On a bare cell, a ring of its own: the element's Codex entry
    /// and Pin. Each button is the game's own: picking one calls its onClick. A release in the centre keeps the wheel open.
    /// The cursor stays free: the left stick moves it and the wheel follows what is under it (the right stick, the D-pad
    /// and touch aim); the wheel sits on the side of the screen away from the cursor.
    /// </summary>
    internal sealed class ActionsWheel : WheelMode
    {
        private const float Radius = 140f;
        private const int Slots = 8;
        private const string More = "more";
        private const string PriorityId = "priority";
        private const string PinId = "pin";

        private readonly GameObject target;
        private readonly int cell;
        /// <summary>The side of the screen the wheel sits on: -1 left, 1 right.</summary>
        private readonly float side;
        private int followedCell;
        private Vector3 followedPoint;
        private readonly List<KIconButtonMenu.ButtonInfo> common = new List<KIconButtonMenu.ButtonInfo>();
        private readonly List<KIconButtonMenu.ButtonInfo> rare = new List<KIconButtonMenu.ButtonInfo>();

        /// <summary>The buildings "Next" has shown since the selection last changed some other way.</summary>
        private static readonly HashSet<GameObject> visited = new HashSet<GameObject>();
        private static GameObject lastNext;

        /// <summary>The Actions of <paramref name="target"/>, or of the cell <paramref name="cell"/> when it is null.</summary>
        public ActionsWheel(global::Action opener, bool tapped, GameObject target, int cell, float side = 0f)
            : base(opener, "Actions", tapped)
        {
            this.target = target;
            this.cell = cell;
            followedCell = DeckPlacing.CursorCell();
            followedPoint = KInputManager.GetMousePos();
            // The details panel takes the right: the wheel goes left unless the cursor is there.
            this.side = side != 0f ? side : CursorX() < -View.HalfStage.x * 0.2f ? 1f : -1f;
            if (target != null)
            {
                Buttons(target);
            }
            GoTo(target == null ? 1 : 0, -1);
        }

        /// <summary>The Actions of what is selected, or null.</summary>
        public static ActionsWheel ForSelection(global::Action opener, bool tapped)
        {
            KSelectable selected = SelectTool.Instance != null ? SelectTool.Instance.selected : null;
            if (selected == null)
            {
                return null;
            }
            if (selected.GetComponent<CellSelectionObject>() != null)
            {
                return new ActionsWheel(opener, tapped, null, Grid.PosToCell(selected.transform.GetPosition()));
            }
            return new ActionsWheel(opener, tapped, selected.gameObject, Grid.InvalidCell);
        }

        /// <summary>
        /// The Actions of what is under the cursor: the object (selected first), else the visible cell's ring; null over
        /// nothing or while a building is in hand.
        /// </summary>
        public static ActionsWheel UnderCursor(global::Action opener, bool tapped, float side = 0f)
        {
            KSelectable hover = SelectTool.Instance != null ? SelectTool.Instance.hover : null;
            if (hover != null && hover.GetComponent<CellSelectionObject>() == null && !DeckPlacing.InHand)
            {
                SelectTool.Instance.Select(hover, true);
                return new ActionsWheel(opener, tapped, hover.gameObject, Grid.InvalidCell, side);
            }
            int cell = DeckPlacing.CursorCell();
            return Grid.IsValidCell(cell) && Grid.IsVisible(cell) ? new ActionsWheel(opener, tapped, null, cell, side) : null;
        }

        protected override bool HasCentre => false;

        protected override bool CentreReleaseKeepsOpen => true;

        internal override bool FreeCursor => true;

        /// <summary>The cursor's x in stage units from the screen's centre.</summary>
        private float CursorX()
        {
            return View.StagePoint(KInputManager.GetMousePos()).x;
        }

        /// <summary>
        /// The cursor moved to another cell: the Actions of what is there now (the opener's hold carries over). Only the
        /// cursor's own movement counts: Next moves the camera under a still cursor.
        /// </summary>
        protected override void Follow()
        {
            Vector3 point = KInputManager.GetMousePos();
            if ((point - followedPoint).sqrMagnitude < 1f)
            {
                return;
            }
            followedPoint = point;
            int now = DeckPlacing.CursorCell();
            if (now == followedCell || !Grid.IsValidCell(now))
            {
                return;
            }
            followedCell = now;
            KSelectable hover = SelectTool.Instance != null ? SelectTool.Instance.hover : null;
            GameObject under = hover != null && hover.GetComponent<CellSelectionObject>() == null ? hover.gameObject : null;
            if (under != null && under == target)
            {
                return;
            }
            // The wheel moves to the other side when the cursor comes under it.
            float x = CursorX();
            float flip = Mathf.Abs(x - View.DiscCentreX) < View.DiscRadius + 24f ? -side : side;
            ActionsWheel next = UnderCursor(Opener, Tapped, flip);
            if (next != null)
            {
                DeckInput.Open(next);
            }
        }

        /// <summary>The user menu's buttons for <paramref name="go"/>, sorted as the game sorts them, split common / rare.</summary>
        private void Buttons(GameObject go)
        {
            UserMenu menu = Game.Instance.userMenu;
            menu.buttons.Clear();
            menu.sliders.Clear();
            go.Trigger((int)GameHashes.RefreshUserMenu);
            List<KeyValuePair<KIconButtonMenu.ButtonInfo, float>> sorted = menu.buttons.OrderBy(b => b.Value).ToList();
            menu.buttons.Clear();
            menu.sliders.Clear();
            foreach (KeyValuePair<KIconButtonMenu.ButtonInfo, float> pair in sorted)
            {
                (Rare(pair.Value) ? rare : common).Add(pair.Key);
            }
        }

        /// <summary>Autorepair, disinfect and rocket restrictions: rarely used, kept in More (by the game's sort orders).</summary>
        private static bool Rare(float order)
        {
            return Mathf.Approximately(order, UserMenu.AUTOREPAIR_PRIORITY) || order >= UserMenu.AUTODISINFECT_PRIORITY;
        }

        private bool IsDuplicant => target != null && target.GetComponent<MinionIdentity>() != null;

        protected override void Fill(int level, int hot)
        {
            List<WheelItem> items = level == 0 ? FirstRing() : MoreRing();
            Show(items, Radius, hot);
            View.Place(new Vector2(side * View.HalfStage.x, 0f));
        }

        private List<WheelItem> FirstRing()
        {
            List<WheelItem> items = new List<WheelItem>();
            if (HasSettings())
            {
                items.Add(new WheelItem
                {
                    Icon = Assets.GetSprite("icon_gear"),
                    Name = DeckText.SETTINGS,
                    Sub = DeckText.DPAD_ALSO,
                    Choose = DeckFocus.Enter,
                });
            }
            Prioritizable prioritizable = target.GetComponent<Prioritizable>();
            if (prioritizable != null && prioritizable.IsPrioritizable())
            {
                items.Add(new WheelItem
                {
                    Icon = Assets.GetSprite("icon_errand_operate") ?? Assets.GetSprite("icon_gear"),
                    Name = PriorityText(prioritizable),
                    Label = DeckText.PRIORITY_SLOT,
                    Id = PriorityId,
                    Choose = () => { },
                });
            }
            List<WheelItem> buttons = new List<WheelItem>();
            foreach (KIconButtonMenu.ButtonInfo button in common)
            {
                buttons.Add(ButtonItem(button));
            }
            if (IsDuplicant && Renameable())
            {
                buttons.Add(RenameItem());
            }
            WheelItem next = NextItem();
            int room = Slots - items.Count - 1 - (next != null ? 1 : 0);
            overflow.Clear();
            while (buttons.Count > room && buttons.Count > 0)
            {
                overflow.Insert(0, buttons[buttons.Count - 1]);
                buttons.RemoveAt(buttons.Count - 1);
            }
            items.AddRange(buttons);
            if (next != null)
            {
                items.Add(next);
            }
            List<WheelItem> more = MoreRing();
            if (more.Count > 0)
            {
                items.Add(new WheelItem
                {
                    Icon = UiGlyphs.More,
                    Name = DeckText.MORE,
                    Sub = MoreSummary(more),
                    Id = More,
                });
            }
            return items;
        }

        /// <summary>User-menu buttons that did not fit the first ring; they lead More.</summary>
        private readonly List<WheelItem> overflow = new List<WheelItem>();

        private static string MoreSummary(List<WheelItem> more)
        {
            string text = more[0].Label ?? more[0].Name;
            if (more.Count > 1)
            {
                text += " · " + (more[1].Label ?? more[1].Name);
            }
            if (more.Count > 2)
            {
                text += " · +" + (more.Count - 2);
            }
            return text;
        }

        private List<WheelItem> MoreRing()
        {
            List<WheelItem> items = new List<WheelItem>();
            if (target == null)
            {
                Element element = Grid.IsValidCell(cell) ? Grid.Element[cell] : null;
                if (element != null)
                {
                    items.Add(new WheelItem
                    {
                        Icon = Assets.GetSprite("OverviewUI_database_icon"),
                        Name = string.Format(DeckText.CODEX_ENTRY, UiText.Plain(element.name)),
                        Label = DeckText.CODEX,
                        Choose = () => ManagementMenu.Instance.OpenCodexToEntry(CodexCache.FormatLinkID(element.id.ToString())),
                    });
                    AddPin(items, element.tag, UiText.Plain(element.name));
                }
                return items;
            }
            items.AddRange(overflow);
            if (!IsDuplicant && Renameable())
            {
                items.Add(RenameItem());
            }
            MinionIdentity minion = target.GetComponent<MinionIdentity>();
            if (minion != null)
            {
                items.Add(new WheelItem
                {
                    Icon = UiGlyphs.Roll,
                    Name = DeckText.RANDOM_NAME,
                    Sub = DeckText.NO_KEYBOARD,
                    Choose = () => DetailsScreen.Instance.OnNameChanged(GameUtil.GenerateRandomDuplicantName()),
                });
            }
            DetailsScreen details = DetailsScreen.Instance;
            if (details != null && details.CodexEntryButton != null && details.CodexEntryButton.gameObject.activeInHierarchy)
            {
                items.Add(new WheelItem
                {
                    Icon = Assets.GetSprite("OverviewUI_database_icon"),
                    Name = string.Format(DeckText.CODEX_ENTRY, UiText.Plain(target.GetProperName())),
                    Label = DeckText.CODEX,
                    Locked = !details.CodexEntryButton.isInteractable,
                    Choose = details.CodexEntryButton_OnClick,
                });
            }
            foreach (KIconButtonMenu.ButtonInfo button in rare)
            {
                items.Add(ButtonItem(button));
            }
            if (details != null && details.PinResourceButton != null && details.PinResourceButton.gameObject.activeInHierarchy
                && details.PinResourceButton_TryGetResourceTagAndProperName(out Tag tag, out string name))
            {
                AddPin(items, tag, name);
            }
            return items;
        }

        private static void AddPin(List<WheelItem> items, Tag tag, string name)
        {
            if (DiscoveredResources.Instance == null || !DiscoveredResources.Instance.IsDiscovered(tag))
            {
                return;
            }
            bool pinned = Pinned(tag);
            items.Add(new WheelItem
            {
                Icon = Assets.GetSprite("icon_pin") ?? Assets.GetSprite("pin"),
                Name = string.Format(pinned ? DeckText.PINNED_UNPIN : DeckText.PIN_ON, UiText.Plain(name)),
                Label = pinned ? DeckText.PINNED_TICK : DeckText.PIN,
                Id = PinId,
                Choose = () => TogglePin(tag),
            });
        }

        private static WorldInventory Inventory => ClusterManager.Instance != null && ClusterManager.Instance.activeWorld != null ? ClusterManager.Instance.activeWorld.worldInventory : null;

        private static bool Pinned(Tag tag)
        {
            WorldInventory inventory = Inventory;
            return inventory != null && inventory.pinnedResources.Contains(tag);
        }

        private static void TogglePin(Tag tag)
        {
            WorldInventory inventory = Inventory;
            if (inventory != null && !inventory.pinnedResources.Remove(tag))
            {
                inventory.pinnedResources.Add(tag);
            }
        }

        private WheelItem ButtonItem(KIconButtonMenu.ButtonInfo button)
        {
            string text = UiText.Plain(button.text);
            return new WheelItem
            {
                Icon = Assets.GetSprite(button.iconName),
                Name = text,
                Locked = !button.isInteractable,
                Choose = button.onClick,
            };
        }

        private static bool Renameable()
        {
            DetailsScreen details = DetailsScreen.Instance;
            return details != null && details.TabTitle != null && details.TabTitle.editNameButton != null
                && details.TabTitle.editNameButton.gameObject.activeSelf;
        }

        private WheelItem RenameItem()
        {
            return new WheelItem
            {
                Icon = Assets.GetSprite("icon_pencil_c") ?? Assets.GetSprite("icon_pencil"),
                Name = DeckText.RENAME,
                Sub = DeckText.STEAM_KEYBOARD,
                Choose = Rename,
            };
        }

        private void Rename()
        {
            string current = UiText.Plain(target.GetProperName());
            if (!DeckKeyboard.Ask(DeckText.RENAME, current, name => DetailsScreen.Instance?.OnNameChanged(name)))
            {
                // No Steam keyboard: the game's own name field.
                DetailsScreen.Instance.TabTitle.editNameButton.SignalClick(KKeyCode.Mouse0);
            }
        }

        private static bool HasSettings()
        {
            DetailsScreen details = DetailsScreen.Instance;
            return details != null && details.sideScreen != null && details.sideScreen.activeInHierarchy;
        }

        // ---- Next ----

        private WheelItem NextItem()
        {
            if (target.GetComponent<BuildingComplete>() == null)
            {
                return null;
            }
            if (lastNext != target)
            {
                visited.Clear();
            }
            int count = Others(out GameObject next);
            if (count == 0)
            {
                return null;
            }
            string type = UiText.Plain(target.GetComponent<Building>().Def.Name);
            WorldContainer world = target.GetMyWorld();
            return new WheelItem
            {
                Icon = Assets.GetSprite("arrow_forward") ?? Assets.GetSprite("iconRight"),
                Name = string.Format(DeckText.NEXT_OF, type),
                Label = DeckText.NEXT,
                Sub = string.Format(DeckText.COUNT_ON, count + 1, world != null ? UiText.Plain(world.GetProperName()) : string.Empty),
                Choose = () => GoNext(next),
            };
        }

        /// <summary>How many other buildings of the type are on the asteroid, and the nearest one Next has not shown yet.</summary>
        private int Others(out GameObject next)
        {
            next = null;
            Tag type = target.PrefabID();
            int world = target.GetMyWorldId();
            Vector3 from = target.transform.GetPosition();
            float best = float.MaxValue;
            GameObject anyBest = null;
            float any = float.MaxValue;
            int count = 0;
            foreach (BuildingComplete building in Components.BuildingCompletes.Items)
            {
                if (building == null || building.gameObject == target || building.PrefabID() != type || building.GetMyWorldId() != world)
                {
                    continue;
                }
                count++;
                float distance = (building.transform.GetPosition() - from).sqrMagnitude;
                if (distance < any)
                {
                    any = distance;
                    anyBest = building.gameObject;
                }
                if (!visited.Contains(building.gameObject) && distance < best)
                {
                    best = distance;
                    next = building.gameObject;
                }
            }
            if (next == null)
            {
                // All shown: start the round again from the nearest.
                visited.Clear();
                next = anyBest;
            }
            return count;
        }

        private void GoNext(GameObject next)
        {
            if (next == null)
            {
                return;
            }
            visited.Add(target);
            visited.Add(next);
            lastNext = next;
            KSelectable selectable = next.GetComponent<KSelectable>();
            SelectTool.Instance.SelectAndFocus(next.transform.GetPosition(), selectable);
        }

        // ---- Priority ----

        private static int PriorityValue(Prioritizable prioritizable)
        {
            PrioritySetting setting = prioritizable.GetMasterPriority();
            return setting.priority_class == PriorityScreen.PriorityClass.topPriority ? 10 : Mathf.Clamp(setting.priority_value, 1, 9);
        }

        private static string PriorityText(Prioritizable prioritizable)
        {
            int value = PriorityValue(prioritizable);
            return value == 10 ? (string)DeckText.TOP_PRIORITY : string.Format(DeckText.PRIORITY, value);
        }

        protected override void Alt(bool up)
        {
            WheelItem aimed = View.HotItem;
            Prioritizable prioritizable = target != null ? target.GetComponent<Prioritizable>() : null;
            if (aimed == null || !PriorityId.Equals(aimed.Id) || prioritizable == null)
            {
                return;
            }
            int value = PriorityValue(prioritizable) + (up ? 1 : -1);
            if (value < 1 || value > 10)
            {
                AtEnd();
                return;
            }
            prioritizable.SetMasterPriority(value == 10 ? new PrioritySetting(PriorityScreen.PriorityClass.topPriority, 1)
                : new PrioritySetting(PriorityScreen.PriorityClass.basic, value));
            DeckWheels.PlaySound("HUD_Click");
            if (value == 1 || value == 10)
            {
                AtEnd();
            }
            aimed.Name = PriorityText(prioritizable);
            View.Refresh();
        }

        // ---- Rings ----

        protected override bool Enter(WheelItem item)
        {
            if (More.Equals(item.Id))
            {
                GoTo(1, -1);
                return true;
            }
            if (PinId.Equals(item.Id))
            {
                // A toggle: the ring stays and says the new state.
                item.Choose();
                Fill(Level, View.Hot);
                return true;
            }
            return false;
        }

        protected override bool StepBack()
        {
            if (Level == 1 && target != null)
            {
                GoTo(0, -1);
                return true;
            }
            return false;
        }

        protected override void OnY(WheelItem aimed)
        {
        }

        protected override WheelHub Hub(WheelItem aimed)
        {
            string crumb = Level == 1 && target != null ? string.Format(DeckText.CRUMB, (string)DeckText.ACTIONS, (string)DeckText.MORE) : (string)DeckText.ACTIONS;
            if (aimed != null)
            {
                WheelHub hub = new WheelHub { Crumb = crumb, Icon = aimed.Icon, Big = aimed.Name, Sub = aimed.Sub };
                if (PriorityId.Equals(aimed.Id))
                {
                    hub.SubKeys = new[] { global::Action.ZoomOut, global::Action.ZoomIn };
                }
                else if (aimed.Name == (string)DeckText.SETTINGS)
                {
                    hub.SubKeys = new[] { global::Action.ManageSkills };
                }
                return hub;
            }
            if (target == null)
            {
                Element element = Grid.IsValidCell(cell) ? Grid.Element[cell] : null;
                return new WheelHub
                {
                    Crumb = crumb,
                    Icon = element != null ? Def.GetUISprite(element).first : null,
                    Big = element != null ? UiText.Plain(element.name) : string.Empty,
                    Sub = element != null ? string.Format(DeckText.MASS_TEMPERATURE, GameUtil.GetFormattedMass(Grid.Mass[cell]), GameUtil.GetFormattedTemperature(Grid.Temperature[cell])) : null,
                };
            }
            return new WheelHub
            {
                Crumb = crumb,
                Icon = Def.GetUISprite(target).first,
                Big = UiText.Plain(target.GetProperName()),
            };
        }
    }
}
