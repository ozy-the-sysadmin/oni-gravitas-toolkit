// Batch 12 (2026-11-19): carry-over checks. Steps (';'-separated):
//   ren:screens:<name>   gives the asteroid with the most Duplicants a custom name, opens Schedule then Skills and looks for the
//                        name in their texts (Schedule rows' world label, Skills world divider), closes them
//   ren:clear            gives every asteroid its game name back
//   ren:hover            moves the virtual mouse over a Duplicant on that asteroid and prints the hover card lines naming it
//   room:<prefab>        rooms containing a building of that prefab: room type per instance (first 10)
//   rooms                count of rooms by type
//   fridge:pantry        selects a fridge inside a Pantry (MoreRooms) and lists its side screens (WasteNot freshness slider)
//   codex                opens the Database for the first time: no exception, every entry and sub-entry named, a list
//                        button per entry, the Service Bay (MoreRooms) under a named Bionic room category; closes it
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Text;
using GravitasToolkit.Features;
using UnityEngine;

namespace OniTests
{
    public static class B12Ui
    {
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        public static IEnumerator Run(string arg, StringBuilder o)
        {
            Report r = new Report("B12Ui " + arg, o);
            foreach (string raw in arg.Split(';'))
            {
                string step = raw.Trim();
                if (step.Length == 0) continue;
                o.Append("> ").Append(step).Append('\n');
                string[] p = step.Split(':');
                IEnumerator e = null;
                switch (p[0] + (p.Length > 1 ? ":" + p[1] : ""))
                {
                    case "ren:screens": e = RenScreens(p[2], o, r); break;
                    case "ren:clear":
                        foreach (WorldContainer w in ClusterManager.Instance.WorldContainers)
                        {
                            AsteroidNameHolder h = w.GetComponent<AsteroidNameHolder>();
                            if (h != null && !string.IsNullOrEmpty(h.customName)) { h.SetCustomName(""); o.Append("  cleared world ").Append(w.id).Append('\n'); }
                        }
                        break;
                    case "ren:hover": e = RenHover(o, r); break;
                    case "rooms": Rooms(o); break;
                    case "pip:post":
                    {
                        // The feature's own Post for real plants of the colony (any plant; this colony has no Mealwood).
                        PipPlantNotice f = Kit.Feature("PipPlantNotice") as PipPlantNotice;
                        var plants = Components.Uprootables.Items.Where(u => u != null && u.HasTag(GameTags.Plant)).Select(u => u.gameObject)
                            .OrderBy(g => g.GetMyWorldId() == ClusterManager.Instance.activeWorldId ? 1 : 0).Take(int.Parse(p[2])).ToList();
                        if (!r.Require(f != null && plants.Count == int.Parse(p[2]), "plants to post about")) break;
                        foreach (GameObject g in plants) { f.Post(g); o.Append("  posted ").Append(g.GetProperName()).Append(" cell ").Append(Kit.Cell(g)).Append(" world ").Append(g.GetMyWorldId()).Append('\n'); }
                        yield return Kit.Frames(3);
                        break;
                    }
                    case "fridge:pantry": e = FridgeInPantry(o, r); break;
                    case "codex": e = Codex(o, r); break;
                    default:
                        if (p[0] == "room") RoomsWith(p[1], o);
                        else r.Check(false, "known step " + step);
                        break;
                }
                if (e != null) yield return e;
            }
            r.Summary();
        }

        private static WorldContainer HomeWorld()
        {
            return Components.LiveMinionIdentities.Items.Where(m => m != null).GroupBy(m => m.GetMyWorldId())
                .OrderByDescending(g => g.Count()).Select(g => ClusterManager.Instance.GetWorld(g.Key)).FirstOrDefault(w => w != null && w.GetComponent<AsteroidNameHolder>() != null);
        }

        private static IEnumerator RenScreens(string name, StringBuilder o, Report r)
        {
            WorldContainer w = HomeWorld();
            if (!r.Require(w != null, "an asteroid with Duplicants and a name holder")) yield break;
            w.GetComponent<AsteroidNameHolder>().SetCustomName(name);
            o.Append("  world ").Append(w.id).Append(" named \"").Append(w.GetComponent<ClusterGridEntity>().Name).Append("\"\n");
            if (ClusterManager.Instance.activeWorldId != w.id) ClusterManager.Instance.SetActiveWorld(w.id);
            yield return Kit.Frames(5);
            ManagementMenu.Instance.CloseAll();
            yield return Kit.Frames(3);
            r.Check(ManagementMenu.Instance.OpenSchedule(), "Schedule screen opened");
            yield return Kit.RealSeconds(1f);
            var sched = ManagementMenu.Instance.ScreenInfoMatch[ManagementMenu.Instance.scheduleInfo].screen;
            List<string> texts = Kit.Texts(sched.gameObject);
            int hits = texts.Count(t => t.Contains(name));
            o.Append("  Schedule texts containing the name: ").Append(hits).Append(" of ").Append(texts.Count).Append('\n');
            r.Check(hits > 0, "Schedule rows show the custom asteroid name");
            ManagementMenu.Instance.CloseAll();
            yield return Kit.Frames(3);
            r.Check(ManagementMenu.Instance.OpenSkillsScreen(), "Skills screen opened");
            yield return Kit.RealSeconds(1f);
            texts = Kit.Texts(ManagementMenu.Instance.skillsScreen.gameObject);
            hits = texts.Count(t => t.Contains(name));
            o.Append("  Skills texts containing the name: ").Append(hits).Append(" of ").Append(texts.Count).Append('\n');
            r.Check(hits > 0, "Skills screen shows the custom asteroid name");
            ManagementMenu.Instance.CloseAll();
            yield return Kit.Frames(3);
        }

        private static IEnumerator RenHover(StringBuilder o, Report r)
        {
            WorldContainer w = HomeWorld();
            if (!r.Require(w != null, "home asteroid")) yield break;
            string name = w.GetComponent<ClusterGridEntity>().Name;
            MinionIdentity m = Components.LiveMinionIdentities.Items.FirstOrDefault(x => x != null && x.GetMyWorldId() == w.id);
            if (!r.Require(m != null, "a Duplicant there")) yield break;
            Kit.Focus(m.gameObject, 10f);
            yield return Kit.Frames(10);
            string card = null;
            yield return Kit.HoverAt(m.transform.position + new Vector3(0, 0.5f, 0));
            card = Kit.HoverText();
            o.Append("  hover card: ").Append((card ?? "").Replace("\n", " / ")).Append('\n');
            r.Check(card != null && card.Contains(name), "hover card names the asteroid with its custom name", "name=" + name);
            OniProbe.VirtualInput.ReleaseMouse();
        }

        private static void Rooms(StringBuilder o)
        {
            var byType = new Dictionary<string, int>();
            foreach (Room room in Game.Instance.roomProber.rooms)
            {
                string id = room.roomType != null ? room.roomType.Id : "?";
                byType.TryGetValue(id, out int n);
                byType[id] = n + 1;
            }
            foreach (var kv in byType.OrderBy(x => x.Key)) o.Append("  ROOM ").Append(kv.Key).Append('=').Append(kv.Value).Append('\n');
        }

        private static void RoomsWith(string prefab, StringBuilder o)
        {
            int n = 0;
            foreach (GameObject go in Kit.Find(prefab))
            {
                Room room = Game.Instance.roomProber.GetRoomOfGameObject(go);
                o.Append("  ").Append(prefab).Append(" cell ").Append(Kit.Cell(go)).Append(" room=").Append(room?.roomType?.Id ?? "-").Append('\n');
                if (++n >= 10) break;
            }
        }

        // The room list's category entry takes its name from the RoomTypeCategory; an empty one makes CategorizeEntries throw.
        private static IEnumerator Codex(StringBuilder o, Report r)
        {
            Exception thrown = null;
            try { ManagementMenu.Instance.ToggleCodex(); } catch (Exception ex) { thrown = ex; }
            yield return Kit.Frames(5);
            r.Check(thrown == null, "Database opens without exception " + thrown);
            int unnamed = 0;
            foreach (KeyValuePair<string, CodexEntry> kv in CodexCache.entries)
            {
                if (string.IsNullOrEmpty(kv.Value.name)) { unnamed++; o.Append("  unnamed entry ").Append(kv.Key).Append('\n'); }
                foreach (SubEntry s in kv.Value.subEntries)
                    if (string.IsNullOrEmpty(s.name)) { unnamed++; o.Append("  unnamed sub-entry ").Append(s.id).Append(" in ").Append(kv.Key).Append('\n'); }
            }
            r.Equal(0, unnamed, "every Database entry and sub-entry named");
            int buttons = ((IDictionary)typeof(CodexScreen).GetField("entryButtons", BindingFlags.NonPublic | BindingFlags.Instance)
                .GetValue(ManagementMenu.Instance.codexScreen)).Count;
            r.Equal(CodexCache.entries.Count, buttons, "a list button per Database entry");
            if (MoreRooms.ServiceBay != null && Game.IsDlcActiveForCurrentSave(DlcManager.DLC3_ID))
            {
                r.Check(CodexCache.entries.TryGetValue("ROOMSBIONIC", out CodexEntry bionic) && !string.IsNullOrEmpty(bionic.name)
                    && bionic.subEntries.Any(s => s.id == MoreRooms.ServiceBay.Id), "Service Bay listed under a named Bionic category");
            }
            else o.Append("  no Service Bay in this game: Bionic category not checked\n");
            ManagementMenu.Instance.CloseAll();
            yield return Kit.Frames(2);
        }

        private static IEnumerator FridgeInPantry(StringBuilder o, Report r)
        {
            GameObject fridge = null;
            foreach (string id in new[] { "Refrigerator" })
                foreach (GameObject go in Kit.Find(id))
                {
                    Room room = Game.Instance.roomProber.GetRoomOfGameObject(go);
                    if (room != null && room.roomType != null && room.roomType.Id.IndexOf("Pantry", StringComparison.OrdinalIgnoreCase) >= 0) { fridge = go; break; }
                }
            if (!r.Require(fridge != null, "a fridge inside a Pantry")) yield break;
            Kit.Focus(fridge, 10f);
            Kit.Select(fridge);
            yield return Kit.Frames(10);
            foreach (SideScreenContent s in Kit.SideScreens()) o.Append("  side screen ").Append(s.GetType().Name).Append(" \"").Append(s.GetTitle()).Append("\"\n");
            o.Append("  fridge cell ").Append(Kit.Cell(fridge)).Append('\n');
        }
    }
}
