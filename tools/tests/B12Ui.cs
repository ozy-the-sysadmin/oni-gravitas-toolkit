// Batch 12: asteroid names on screens, freshness slider in a Pantry. Steps (';'-separated):
//   ren:screens:<name>   gives the asteroid with the most Duplicants a custom name, opens Schedule then Skills and looks for the
//                        name in their texts (Schedule rows' world label, Skills world divider), closes them
//   ren:clear            gives every asteroid its game name back
//   ren:hover            moves the virtual mouse over a Duplicant on that asteroid and prints the hover card lines naming it
//   fridge:pantry        selects a fridge inside a Pantry (MoreRooms) and lists its side screens (WasteNot freshness slider)
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using GravitasToolkit.Features;
using UnityEngine;

namespace OniTests
{
    public static class B12Ui
    {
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
                    case "fridge:pantry": e = FridgeInPantry(o, r); break;
                    default: r.Check(false, "known step " + step); break;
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
