// DupeGeneration (batch 4). arg: ';'-separated steps
//   blocker            the Customize blocker's image state
//   cards              each start/pod card: name, model, interests, traits, stress, joy, attributes, edited
//   minions            the live Duplicants of the colony: same fields (to compare with the cards after embark)
//   click:<x>:<y>      EventSystem raycast at that screen point (top-left origin): what would receive the click
using System.Collections;
using System.Linq;
using System.Text;
using Klei.AI;
using UnityEngine;
using UnityEngine.EventSystems;

namespace ToolkitTests
{
    public static class DupeGenTest
    {
        public static IEnumerator Run(string arg, StringBuilder o)
        {
            foreach (string raw in arg.Split(';'))
            {
                string step = raw.Trim();
                if (step.Length == 0) continue;
                o.Append("> ").Append(step).Append('\n');
                string[] p = step.Split(':');
                switch (p[0])
                {
                    case "blocker":
                    {
                        var go = GameObject.Find("GravitasToolkitDupeCustomizeBlocker");
                        if (go == null) { o.Append("  none\n"); break; }
                        var img = go.GetComponent<UnityEngine.UI.Image>();
                        var cr = go.GetComponent<CanvasRenderer>();
                        o.Append("  active=").Append(go.activeInHierarchy).Append(" colour=").Append(img.color).Append(" crAlpha=").Append(cr.GetAlpha())
                            .Append(" enabled=").Append(img.enabled).Append(" sibling=").Append(go.transform.GetSiblingIndex()).Append('/').Append(go.transform.parent.childCount)
                            .Append(" layer=").Append(go.layer).Append(" scale=").Append(go.transform.localScale).Append('\n');
                        var cg = go.GetComponentsInParent<CanvasGroup>();
                        foreach (var g in cg) o.Append("  parent CanvasGroup ").Append(g.name).Append(" alpha=").Append(g.alpha).Append('\n');
                        break;
                    }
                    case "cards":
                        foreach (var c in CharacterContainer.containers)
                        {
                            if (c == null || c.stats == null) continue;
                            Describe(o, c.stats.Name, c.stats.personality.model.Name, c.stats.skillAptitudes.Keys.Select(g => g.Id),
                                c.stats.Traits.Where(t => t != null).Select(t => t.Id), c.stats.stressTrait?.Id, c.stats.joyTrait?.Id,
                                c.stats.StartingLevels.Where(kv => kv.Value != 0).Select(kv => kv.Key + "=" + kv.Value));
                            o.Append("    edited=").Append(GravitasToolkit.Features.DupeGeneration.DupeCustomiser.IsEdited(c.stats)).Append(" active=").Append(c.isActiveAndEnabled).Append('\n');
                        }
                        break;
                    case "minions":
                        foreach (var m in Components.LiveMinionIdentities.Items)
                        {
                            var traits = m.GetComponent<Traits>();
                            var resume = m.GetComponent<MinionResume>();
                            var levels = m.GetComponent<AttributeLevels>();
                            var ids = traits.TraitList.Select(t => t.Id).ToList();
                            var lv = TUNING.DUPLICANTSTATS.ALL_ATTRIBUTES.Select(id => id + "=" + levels.GetLevel(Db.Get().Attributes.Get(id))).Where(s => !s.EndsWith("=0"));
                            Describe(o, m.GetProperName(), m.model.Name, resume.AptitudeBySkillGroup.Where(kv => kv.Value > 0).Select(kv => kv.Key.ToString()),
                                ids, "-", "-", lv);
                        }
                        break;
                    case "click":
                    {
                        var ev = new PointerEventData(Es()) { position = new Vector2(float.Parse(p[1]), Screen.height - float.Parse(p[2])) };
                        var hits = new System.Collections.Generic.List<RaycastResult>();
                        Es().RaycastAll(ev, hits);
                        foreach (var h in hits.Take(4)) o.Append("  hit ").Append(ToolkitProbe.Ui.Path(h.gameObject.transform)).Append('\n');
                        break;
                    }
                    case "pod":
                        ImmigrantScreen.InitializeImmigrantScreen(Components.Telepads[0]);
                        yield return Kit.Frames(10);
                        goto case "podcards";
                    case "podcards":
                    {
                        var s = ImmigrantScreen.instance;
                        o.Append("  screen active=").Append(s != null && s.isActiveAndEnabled).Append(" selectable=").Append(s.selectableCount)
                            .Append(" selected=").Append(s.selectedDeliverables == null ? -1 : s.selectedDeliverables.Count)
                            .Append(" rowScale=").Append(s.containerParent.transform.localScale.x).Append('\n');
                        int i = 0;
                        foreach (var c in s.containers)
                        {
                            var mb = (MonoBehaviour)c;
                            var rt = mb.GetComponent<RectTransform>();
                            Vector3[] k = new Vector3[4];
                            rt.GetWorldCorners(k);
                            string what = c is CharacterContainer cc ? "Dupe " + cc.stats?.Name + " reroll=" + (cc.reshuffleButton != null && cc.reshuffleButton.gameObject.activeInHierarchy)
                                    + " customize=" + (mb.transform.Find("Details/Scroll/Content/GravitasToolkitDupeCustomize") is Transform t && t.gameObject.activeInHierarchy)
                                    + " traits=" + string.Join(",", cc.stats.Traits.Where(x => x != null).Select(x => x.Id).ToArray())
                                    + " selected=" + s.IsSelected(cc.stats)
                                : c is CarePackageContainer cp ? "Package " + cp.carePackageInstanceData?.info?.id + " x" + cp.carePackageInstanceData?.info?.quantity
                                    + " reroll=" + (cp.reshuffleButton != null && cp.reshuffleButton.gameObject.activeInHierarchy) + " selected=" + s.IsSelected(cp.carePackageInstanceData)
                                : c.ToString();
                            o.Append("  [").Append(i++).Append("] ").Append(what).Append(" x=").Append((int)k[0].x).Append("..").Append((int)k[2].x)
                                .Append(" y(top)=").Append(Screen.height - (int)k[2].y).Append("..").Append(Screen.height - (int)k[0].y).Append('\n');
                        }
                        break;
                    }
                    default:
                        o.Append("  unknown\n");
                        break;
                }
                yield return null;
            }
            o.Append("RESULT PASS 1/1\n");
        }

        private static UnityEngine.EventSystems.EventSystem Es() => (UnityEngine.EventSystems.EventSystem)typeof(UnityEngine.EventSystems.EventSystem).GetProperty("current").GetValue(null, null);

        private static void Describe(StringBuilder o, string name, string model, System.Collections.Generic.IEnumerable<string> interests,
            System.Collections.Generic.IEnumerable<string> traits, string stress, string joy, System.Collections.Generic.IEnumerable<string> levels)
        {
            o.Append("  ").Append(name).Append(" [").Append(model).Append("] interests=").Append(string.Join(",", interests.OrderBy(s => s).ToArray()))
                .Append(" traits=").Append(string.Join(",", traits.OrderBy(s => s).ToArray())).Append(" stress=").Append(stress).Append(" joy=").Append(joy)
                .Append("\n    levels=").Append(string.Join(",", levels.OrderBy(s => s).ToArray())).Append('\n');
        }
    }
}


