using System.Collections.Generic;
using GravitasToolkit.Features.SteamDeck.Hud;
using UnityEngine;

namespace GravitasToolkit.Features.PcHud
{
    /// <summary>
    /// Resources: the game's own pins (WorldInventory.pinnedResources); the full list is what its All Resources window
    /// lists, under the same categories. Amounts as the pinned panel formats them, and the average change per cycle from
    /// the game's resource tracker (<see cref="PcColumnData.RatePerCycle"/>).
    /// </summary>
    internal sealed class PcResourceList : PcColumnList
    {
        private readonly HashSet<Tag> seen = new HashSet<Tag>();

        protected override string SideCaption => PcColumnText.PerCycle;

        protected override string SideCaptionTip => string.Format(PcColumnText.RateTip, PcColumnData.RateCycles);

        protected override float SideWidth => 76f;

        protected override string LinkText => PcColumnText.ResourcesWindow;

        protected override void OpenLink()
        {
            AllResourcesScreen screen = AllResourcesScreen.Instance;
            if (screen != null)
            {
                screen.Show(!screen.IsScreenActive());
            }
        }

        private static WorldInventory Inventory(int world)
        {
            WorldContainer container = ClusterManager.Instance.GetWorld(world);
            return container != null ? container.worldInventory : null;
        }

        private static readonly TagSet[] categories = { GameTags.MaterialCategories, GameTags.CalorieCategories, GameTags.UnitCategories };

        protected override void All(int world, List<PcListEntry> into)
        {
            seen.Clear();
            foreach (TagSet set in categories)
            {
                foreach (Tag category in set)
                {
                    if (!DiscoveredResources.Instance.TryGetDiscoveredResourcesFromTag(category, out HashSet<Tag> resources))
                    {
                        continue;
                    }
                    string group = category.ProperNameStripLink();
                    foreach (Tag tag in resources)
                    {
                        if (seen.Add(tag))
                        {
                            into.Add(new PcListEntry { Tag = tag, Name = tag.ProperNameStripLink(), Group = group });
                        }
                    }
                }
            }
        }

        protected override int CountAll(int world)
        {
            int n = 0;
            foreach (TagSet set in categories)
            {
                foreach (Tag category in set)
                {
                    if (DiscoveredResources.Instance.TryGetDiscoveredResourcesFromTag(category, out HashSet<Tag> resources))
                    {
                        n += resources.Count;
                    }
                }
            }
            return n;
        }

        protected override void Pinned(int world, List<PcListEntry> into)
        {
            WorldInventory inventory = Inventory(world);
            if (inventory == null)
            {
                return;
            }
            foreach (Tag tag in inventory.pinnedResources)
            {
                into.Add(new PcListEntry { Tag = tag, Name = tag.ProperNameStripLink() });
            }
        }

        protected override bool IsPinned(int world, PcListEntry entry)
        {
            WorldInventory inventory = Inventory(world);
            return inventory != null && inventory.pinnedResources.Contains(entry.Tag);
        }

        protected override void SetPinned(int world, PcListEntry entry, bool pinned)
        {
            WorldInventory inventory = Inventory(world);
            if (inventory == null)
            {
                return;
            }
            inventory.pinnedResources.Remove(entry.Tag);
            if (pinned)
            {
                // As the All Resources window's pin does.
                inventory.pinnedResources.Add(entry.Tag);
                DiscoveredResources.Instance.newDiscoveries.Remove(entry.Tag);
            }
        }

        protected override int Version(int world)
        {
            int n = CountAll(world);
            WorldInventory inventory = Inventory(world);
            if (inventory != null)
            {
                foreach (Tag tag in inventory.pinnedResources)
                {
                    n = n * 31 + tag.GetHashCode();
                }
            }
            return n;
        }

        protected override float Amount(int world, PcListEntry entry)
        {
            WorldInventory inventory = Inventory(world);
            return inventory != null ? inventory.GetAmount(entry.Tag, false) : 0f;
        }

        protected override PcListValues Values(int world, PcListEntry entry)
        {
            PcTheme t = PcKit.T;
            GameObject prefab = Assets.TryGetPrefab(entry.Tag);
            float amount = Amount(world, entry);
            DeckColumn.Amount(entry.Tag, prefab, amount, out string number, out string unit);
            PcListValues v = new PcListValues { Number = number, Unit = unit, Empty = amount <= 0f, SideColour = t.T3 };
            bool known = PcColumnData.RatePerCycle(world, entry.Tag, out float rate);
            if (known && Mathf.Abs(rate) >= 0.005f)
            {
                DeckColumn.Amount(entry.Tag, prefab, Mathf.Abs(rate), out string rn, out string ru);
                v.Side = (rate > 0f ? "▲ +" : "▼ −") + rn + (string.IsNullOrEmpty(ru) ? string.Empty : " " + ru);
                v.SideColour = rate > 0f ? t.Good : t.Bad;
            }
            else
            {
                // The game's trackers start empty at each load: "—" until a cycle of history exists.
                v.Side = known ? PcColumnText.Flat : PcColumnText.NoRate;
            }
            return v;
        }

        protected override KSelectable Target(int world, PcListEntry entry, int index)
        {
            List<Pickupable> list = Inventory(world)?.CreatePickupablesList(entry.Tag);
            return list != null && list.Count > 0 ? list[index % list.Count].GetComponent<KSelectable>() : null;
        }
    }

    /// <summary>
    /// Critters: the kinds on the asteroid (each morph its own, tame and wild apart: <see cref="CritterCensus"/>), with
    /// babies and eggs as a note. The pins are the Critter Inventory feature's own, so a kind pinned here is pinned in the
    /// game's resources panel too; they are read whether that feature is on or not.
    /// </summary>
    internal sealed class PcCritterList : PcColumnList
    {
        private readonly List<Brain> brains = new List<Brain>();

        private static CritterKind Kind(PcListEntry e) => new CritterKind(e.Tag, e.Kept);

        private static bool Present(CritterCount c) => c.Critters > 0 || c.Eggs > 0;

        private static PcListEntry Entry(CritterKind kind) => new PcListEntry
        {
            Tag = kind.Adult,
            Name = kind.Adult.ProperNameStripLink(),
            Group = kind.Tame ? PcColumnText.Tame : PcColumnText.Wild,
            Kept = kind.Tame,
        };

        protected override void All(int world, List<PcListEntry> into)
        {
            CritterCensus.EnsureCounted();
            foreach (KeyValuePair<CritterKind, CritterCount> pair in CritterCensus.Counts)
            {
                if (Present(pair.Value))
                {
                    into.Add(Entry(pair.Key));
                }
            }
        }

        protected override int CountAll(int world)
        {
            CritterCensus.EnsureCounted();
            int n = 0;
            foreach (CritterCount c in CritterCensus.Counts.Values)
            {
                n += Present(c) ? 1 : 0;
            }
            return n;
        }

        protected override void Pinned(int world, List<PcListEntry> into)
        {
            CritterInventoryPins pins = CritterInventoryPins.Instance;
            if (pins == null)
            {
                return;
            }
            foreach (CritterKind kind in pins.ForWorld(world))
            {
                // A kind of a DLC or mod that is gone keeps its pin but has nothing to show.
                if (Assets.TryGetPrefab(kind.Adult) != null)
                {
                    into.Add(Entry(kind));
                }
            }
        }

        protected override bool IsPinned(int world, PcListEntry entry)
        {
            return CritterInventoryPins.Instance != null && CritterInventoryPins.Instance.IsPinned(world, Kind(entry));
        }

        protected override void SetPinned(int world, PcListEntry entry, bool pinned)
        {
            // Added at the first pin: a colony where none was pinned saves nothing.
            SaveGame.Instance.gameObject.AddOrGet<CritterInventoryPins>().SetPinned(world, Kind(entry), pinned);
        }

        protected override int Version(int world)
        {
            CritterCensus.EnsureCounted();
            int n = CritterInventoryPins.Instance != null ? CritterInventoryPins.Instance.Version + 1 : 0;
            foreach (KeyValuePair<CritterKind, CritterCount> pair in CritterCensus.Counts)
            {
                if (Present(pair.Value))
                {
                    n = n * 31 + pair.Key.GetHashCode();
                }
            }
            return n;
        }

        protected override float Amount(int world, PcListEntry entry)
        {
            CritterCount c = CritterCensus.Get(Kind(entry));
            return c != null ? c.Critters : 0f;
        }

        protected override PcListValues Values(int world, PcListEntry entry)
        {
            CritterCensus.EnsureCounted();
            CritterCount c = CritterCensus.Get(Kind(entry));
            string note = string.Empty;
            if (c != null && c.Babies > 0)
            {
                note = c.Babies == 1 ? (string)PcColumnText.OneBaby : string.Format(PcColumnText.Babies, c.Babies);
            }
            if (c != null && c.Eggs > 0)
            {
                string eggs = c.Eggs == 1 ? (string)PcColumnText.OneEgg : string.Format(PcColumnText.Eggs, c.Eggs);
                note = note.Length > 0 ? note + " · " + eggs : eggs;
            }
            int count = c != null ? c.Critters : 0;
            return new PcListValues
            {
                Number = count.ToString(),
                Note = note,
                Empty = count == 0,
                Side = entry.Kept ? PcColumnText.TameTag.ToString() : null,
                SideColour = PcKit.T.Pos,
            };
        }

        protected override KSelectable Target(int world, PcListEntry entry, int index)
        {
            CritterCensus.Collect(Kind(entry), world, brains);
            KSelectable target = brains.Count > 0 ? brains[index % brains.Count].GetComponent<KSelectable>() : null;
            brains.Clear();
            return target;
        }
    }

    /// <summary>Plants: the kinds on the asteroid, farmed (planted by a Duplicant) and wild apart, with how many wilt.</summary>
    internal sealed class PcPlantList : PcColumnList
    {
        private readonly Dictionary<Tag, PcColumnData.PlantCount> farmed = new Dictionary<Tag, PcColumnData.PlantCount>();
        private readonly Dictionary<Tag, PcColumnData.PlantCount> wild = new Dictionary<Tag, PcColumnData.PlantCount>();
        private readonly List<KSelectable> plants = new List<KSelectable>();
        private int countedWorld = -1;
        private float countedAt;

        /// <summary>Counts again at most once a second.</summary>
        private void Count(int world)
        {
            if (world == countedWorld && Time.unscaledTime < countedAt + 0.9f)
            {
                return;
            }
            countedWorld = world;
            countedAt = Time.unscaledTime;
            PcColumnData.Plants(world, farmed, wild);
        }

        private PcColumnData.PlantCount Get(PcListEntry e)
        {
            return (e.Kept ? farmed : wild).TryGetValue(e.Tag, out PcColumnData.PlantCount c) ? c : null;
        }

        private static PcListEntry Entry(Tag tag, bool kept) => new PcListEntry
        {
            Tag = tag,
            Name = tag.ProperNameStripLink(),
            Group = kept ? PcColumnText.Farmed : PcColumnText.Wild,
            Kept = kept,
        };

        protected override void All(int world, List<PcListEntry> into)
        {
            Count(world);
            Add(farmed, true, into);
            Add(wild, false, into);
        }

        private static void Add(Dictionary<Tag, PcColumnData.PlantCount> table, bool kept, List<PcListEntry> into)
        {
            foreach (PcColumnData.PlantCount c in table.Values)
            {
                if (c.Count > 0)
                {
                    into.Add(Entry(c.Prefab, kept));
                }
            }
        }

        protected override int CountAll(int world)
        {
            Count(world);
            return Kinds(farmed) + Kinds(wild);
        }

        private static int Kinds(Dictionary<Tag, PcColumnData.PlantCount> table)
        {
            int n = 0;
            foreach (PcColumnData.PlantCount c in table.Values)
            {
                n += c.Count > 0 ? 1 : 0;
            }
            return n;
        }

        protected override void Pinned(int world, List<PcListEntry> into)
        {
            PcPlantPins pins = PcPlantPins.Instance;
            if (pins == null)
            {
                return;
            }
            pins.ForWorld(world, (tag, kept) =>
            {
                // A kind of a DLC or mod that is gone keeps its pin but has nothing to show.
                if (Assets.TryGetPrefab(tag) != null)
                {
                    into.Add(Entry(tag, kept));
                }
            });
        }

        protected override bool IsPinned(int world, PcListEntry entry)
        {
            return PcPlantPins.Instance != null && PcPlantPins.Instance.IsPinned(world, entry.Tag, entry.Kept);
        }

        protected override void SetPinned(int world, PcListEntry entry, bool pinned)
        {
            // Added at the first pin: a colony where none was pinned saves nothing.
            SaveGame.Instance.gameObject.AddOrGet<PcPlantPins>().SetPinned(world, entry.Tag, entry.Kept, pinned);
        }

        protected override int Version(int world)
        {
            Count(world);
            int n = PcPlantPins.Instance != null ? PcPlantPins.Instance.Version + 1 : 0;
            foreach (PcColumnData.PlantCount c in farmed.Values)
            {
                n = n * 31 + (c.Count > 0 ? c.Prefab.GetHashCode() : 0);
            }
            foreach (PcColumnData.PlantCount c in wild.Values)
            {
                n = n * 31 + (c.Count > 0 ? c.Prefab.GetHashCode() + 1 : 0);
            }
            return n;
        }

        protected override float Amount(int world, PcListEntry entry)
        {
            Count(world);
            return Get(entry)?.Count ?? 0;
        }

        protected override PcListValues Values(int world, PcListEntry entry)
        {
            Count(world);
            PcColumnData.PlantCount c = Get(entry);
            int count = c?.Count ?? 0;
            int wilting = c?.Wilting ?? 0;
            return new PcListValues
            {
                Number = count.ToString(),
                Note = wilting > 0 ? string.Format(PcColumnText.Wilting, wilting) : string.Empty,
                NoteBad = true,
                Empty = count == 0,
                Side = entry.Kept ? PcColumnText.FarmedTag.ToString() : null,
                SideColour = PcKit.T.Pos,
            };
        }

        protected override KSelectable Target(int world, PcListEntry entry, int index)
        {
            PcColumnData.CollectPlants(entry.Tag, entry.Kept, world, plants);
            KSelectable target = plants.Count > 0 ? plants[index % plants.Count] : null;
            plants.Clear();
            return target;
        }
    }
}
