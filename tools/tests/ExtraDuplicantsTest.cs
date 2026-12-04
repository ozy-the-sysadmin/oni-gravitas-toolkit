// GravitasToolkit ExtraDuplicants: 32 new personalities with new hairstyles and a second hair layer.
// Run(arg) steps, ';'-separated:
//   check          (default) feature state; every personality is registered, offered while the option is on, builds
//                  body data with its own hair, hat hair and face; the hair layer anim has its 96 anims.
//   spawn=<from>-<to>  prints the personalities with these indexes (0-based, file order) as Duplicants near the
//                  camera, one row per personality in three poses (front idle, ladder climb = back, ladder dig =
//                  profile), with the game paused; checks each has a hair layer showing the right part.
//   save=<name>    saves the colony as <test saves>\<name>.sav (the save bracket writes base-game stand-ins);
//   verify         after a load: every Duplicant with one of these personalities wears its own hair and has the layer;
//   nolayer, refresh  diagnosis: remove the layers / re-apply the symbol overrides of these Duplicants;
//   uidupes        the main menu's Duplicants (UIDupeRandomizer) never pick these personalities; other picks still can.
//   pod=<from>-<to>  opens the Printing Pod screen and shows these personalities on its Duplicant cards; checks each
//                  card has the second hair layer as a UI anim beside the body, drawn behind it (front view).
//   clear          removes the Duplicants with these personalities.
// Save safety: spawn and save=X, start with -Save X.sav (verify), then with -Save X.sav -WithoutMod (expect 0 errors).
// Run:  <toolbox>\harness\oniprobe.ps1 test tools\tests\ExtraDuplicantsTest.cs -Arg "check;spawn=0-7"
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using GravitasToolkit.Features;
using UnityEngine;

namespace OniTests
{
    public static class ExtraDuplicantsTest
    {
        private static readonly List<GameObject> spawned = new List<GameObject>();
        private static readonly string[] Poses = { "idle_default", "ladder_ladder_0_1_loop", "ladder_dig_loop" };

        public static IEnumerator Run(string arg, StringBuilder output)
        {
            Report r = new Report("ExtraDuplicants", output);
            GravitasToolkit.Core.Feature feature = Kit.Feature("ExtraDuplicants");
            if (!r.Require(feature != null && !feature.Broken, "feature registered and not broken",
                feature == null ? "not registered" : "broken=" + feature.Broken))
            {
                output.AppendLine(r.Summary());
                yield break;
            }
            r.Info("wanted=" + feature.Wanted + " active=" + feature.Active);
            List<Personality> ours = Ours();
            foreach (string raw in (string.IsNullOrEmpty(arg) ? "check" : arg).Split(';'))
            {
                string step = raw.Trim();
                if (step == "check")
                {
                    Check(r, feature, ours);
                }
                else if (step.StartsWith("pod="))
                {
                    string[] range = step.Substring(4).Split('-');
                    IEnumerator e = Pod(r, ours, int.Parse(range[0]), int.Parse(range[1]));
                    while (e.MoveNext())
                    {
                        yield return e.Current;
                    }
                }
                else if (step == "uidupes")
                {
                    UiDupes(r, ours);
                }
                else if (step.StartsWith("spawn="))
                {
                    string[] range = step.Substring(6).Split('-');
                    int from = int.Parse(range[0]), to = int.Parse(range[1]);
                    IEnumerator e = Spawn(r, ours, from, Mathf.Min(to, ours.Count - 1));
                    while (e.MoveNext())
                    {
                        yield return e.Current;
                    }
                }
                else if (step.StartsWith("save="))
                {
                    string path = Kit.SaveDir + step.Substring(5) + ".sav";
                    SaveLoader.Instance.Save(path, false, false);
                    r.Check(System.IO.File.Exists(path), "saved " + path);
                }
                else if (step == "verify")
                {
                    // After a load: every Duplicant with one of these personalities wears its own hair and has the layer.
                    var byId = ours.ToDictionary(p => p.IdHash, p => p);
                    int n = 0;
                    foreach (MinionIdentity m in Kit.Dupes())
                    {
                        if (!byId.TryGetValue(m.personalityResourceId, out Personality p))
                        {
                            continue;
                        }
                        n++;
                        Accessory hair = m.GetComponent<Accessorizer>().GetAccessory(Db.Get().AccessorySlots.Hair);
                        string want = HashCache.Get().Get(MinionStartingStats.CreateBodyData(p).hair);
                        r.Check(hair != null && hair.Id == want, m.name + " wears " + want, hair?.Id);
                        r.Check(m.GetComponent<HairLayer>() != null && m.transform.Find("gt_hairlayer") != null, m.name + " has the hair layer");
                    }
                    r.Check(n > 0, "Duplicants with the new personalities in the loaded colony", n.ToString());
                }
                else if (step == "nolayer")
                {
                    // Diagnosis: remove the second hair layer from every new Duplicant (paused game stays paused).
                    var ids = new HashSet<HashedString>(ours.Select(p => p.IdHash));
                    foreach (MinionIdentity m in Kit.Dupes().Where(d => ids.Contains(d.personalityResourceId)))
                    {
                        var kbac = m.GetComponent<KBatchedAnimController>();
                        r.Info(m.name + ": anim=" + kbac.CurrentAnim?.name + " visible=" + kbac.IsVisible() + " enabled=" + kbac.enabled
                            + " batch=" + (kbac.GetBatch() != null) + " frame=" + kbac.GetCurrentFrameIndex());
                        Object.Destroy(m.GetComponent<HairLayer>());
                    }
                }
                else if (step == "refresh")
                {
                    // Diagnosis: re-apply the symbol overrides and mark the anim dirty (paused).
                    var ids = new HashSet<HashedString>(ours.Select(p => p.IdHash));
                    foreach (MinionIdentity m in Kit.Dupes().Where(d => ids.Contains(d.personalityResourceId)))
                    {
                        m.GetComponent<SymbolOverrideController>().ApplyOverrides();
                        m.GetComponent<KBatchedAnimController>().SetDirty();
                    }
                    for (int w = 0; w < 5; w++)
                    {
                        yield return null;
                    }
                    r.Info("refreshed");
                }
                else if (step == "clear")
                {
                    var ids = new HashSet<HashedString>(ours.Select(p => p.IdHash));
                    int n = 0;
                    foreach (MinionIdentity m in Kit.Dupes())
                    {
                        if (ids.Contains(m.personalityResourceId))
                        {
                            Util.KDestroyGameObject(m.gameObject);
                            n++;
                        }
                    }
                    r.Info("removed " + n + " Duplicant(s)");
                }
            }
            output.AppendLine(r.Summary());
        }

        private static List<Personality> Ours()
        {
            var list = new List<Personality>();
            foreach (Personality p in Db.Get().Personalities.resources)
            {
                if (HairstyleContentLoader.TryGetHairOverride(p, out HashedString hair)
                    && HashCache.Get().Get(hair).StartsWith(HairLayer.HairPrefix))
                {
                    list.Add(p);
                }
            }
            return list;
        }

        private static IEnumerator Pod(Report r, List<Personality> ours, int from, int to)
        {
            if (!r.Require(Components.Telepads.Count > 0, "a Printing Pod"))
            {
                yield break;
            }
            ImmigrantScreen.InitializeImmigrantScreen(Components.Telepads[0]);
            yield return Kit.Frames(15);
            List<CharacterContainer> cards = CharacterContainer.containers == null ? new List<CharacterContainer>()
                : CharacterContainer.containers.Where(c => c != null && c.isActiveAndEnabled).ToList();
            if (!r.Require(cards.Count > 0, "Duplicant cards on the pod screen", cards.Count.ToString()))
            {
                yield break;
            }
            int n = Mathf.Min(cards.Count, to - from + 1);
            for (int i = 0; i < n; i++)
            {
                cards[i].SetMinion(new MinionStartingStats(ours[from + i]));
            }
            yield return Kit.Frames(30);
            for (int i = 0; i < n; i++)
            {
                HairLayer hl = cards[i].GetComponentInChildren<HairLayer>();
                string who = ours[from + i].Id;
                if (!r.Check(hl != null, who + ": card body has the hair layer"))
                {
                    continue;
                }
                Transform layer = hl.transform.parent.Find("gt_hairlayer");
                KBatchedAnimController anim = layer != null ? layer.GetComponent<KBatchedAnimController>() : null;
                r.Check(anim != null && anim.materialType == KAnimBatchGroup.MaterialType.UI, who + ": layer is a UI anim beside the body");
                r.Check(anim != null && anim.enabled && anim.CurrentAnim != null, who + ": layer shows", anim?.CurrentAnim?.name);
                r.Check(layer != null && layer.GetSiblingIndex() == hl.transform.GetSiblingIndex() - 1, who + ": layer behind the body (front view)",
                    layer == null ? "" : layer.GetSiblingIndex() + " vs " + hl.transform.GetSiblingIndex());
            }
        }

        private static void UiDupes(Report r, List<Personality> ours)
        {
            var flag = HarmonyLib.AccessTools.Field(typeof(ExtraDuplicants), "pickingForUi");
            var personalities = Db.Get().Personalities;
            int plain = 0, ui = 0;
            for (int i = 0; i < 400; i++)
            {
                if (ours.Contains(personalities.GetRandom(true, false)))
                {
                    plain++;
                }
            }
            flag.SetValue(null, true);
            try
            {
                for (int i = 0; i < 400; i++)
                {
                    if (ours.Contains(personalities.GetRandom(true, false)))
                    {
                        ui++;
                    }
                }
            }
            finally
            {
                flag.SetValue(null, false);
            }
            r.Check(plain > 0, "other picks still choose these personalities", plain + "/400");
            r.Equal(0, ui, "main-menu picks of these personalities");
            var go = new GameObject("gt_test_uidupes");
            go.SetActive(false);
            try
            {
                var rnd = go.AddComponent<UIDupeRandomizer>();
                rnd.anims = new[] { new UIDupeRandomizer.AnimChoice { minions = new List<KBatchedAnimController>() } };
                HarmonyLib.AccessTools.Method(typeof(UIDupeRandomizer), "GetNewBody").Invoke(rnd, new object[] { 0 });
                r.Check(!(bool)flag.GetValue(null), "flag cleared after GetNewBody");
            }
            finally
            {
                Object.Destroy(go);
            }
        }

        private static void Check(Report r, GravitasToolkit.Core.Feature feature, List<Personality> ours)
        {
            r.Equal(32, ours.Count, "personalities registered");
            Database.AccessorySlots slots = Db.Get().AccessorySlots;
            foreach (Personality p in ours)
            {
                KCompBuilder.BodyData body = MinionStartingStats.CreateBodyData(p);
                string hair = HashCache.Get().Get(body.hair);
                r.Check(slots.Hair.Lookup(body.hair) != null && slots.HatHair.Lookup("hat_" + hair) != null,
                    p.Id + " has its hair and hat hair", hair);
                r.Check(slots.HeadShape.Lookup(body.headShape) != null && slots.Eyes.Lookup(body.eyes) != null
                    && slots.Mouth.Lookup(body.mouth) != null, p.Id + " has head, eyes and mouth");
                // Klei's split: female eyes are 2 and 4, male eyes 1, 3, 5 and 6.
                bool femaleEyes = p.eyes == 2 || p.eyes == 4;
                if (p.genderStringKey == "FEMALE" || p.genderStringKey == "MALE")
                {
                    r.Check(femaleEyes == (p.genderStringKey == "FEMALE"), p.Id + " has eyes of its gender", p.genderStringKey + " eyes " + p.eyes);
                }
                r.Check(p.Disabled == !feature.Active, p.Id + " offered while the option is on", "disabled=" + p.Disabled);
            }
            r.Info(string.Join(", ", ours.Select(p => p.Name + " (" + p.genderStringKey + ", " + p.personalityType + ")")));
            bool anim = Assets.TryGetAnim("gt_hairlayer_kanim", out KAnimFile layer);
            r.Check(anim, "gt_hairlayer_kanim loaded");
            if (anim)
            {
                r.Equal(96, layer.GetData().animCount, "hair layer anims");
            }
        }

        private static IEnumerator Spawn(Report r, List<Personality> ours, int from, int to)
        {
            if (!SpeedControlScreen.Instance.IsPaused)
            {
                SpeedControlScreen.Instance.Pause(false);
            }
            // One row on the floor of the camera's room: each personality in three poses side by side.
            Vector3 origin = Grid.CellToPosCBC(Kit.CameraCell(), Grid.SceneLayer.Move);
            var made = new List<KeyValuePair<GameObject, int>>();
            int count = (to - from + 1) * 3;
            for (int i = from; i <= to; i++)
            {
                for (int pose = 0; pose < 3; pose++)
                {
                    int k = (i - from) * 3 + pose;
                    Vector3 at = origin + new Vector3((k - (count - 1) / 2f) * 1.25f, 0, 0);
                    GameObject go = new MinionStartingStats(ours[i]).Deliver(at);
                    spawned.Add(go);
                    made.Add(new KeyValuePair<GameObject, int>(go, pose));
                }
            }
            // Let them arrive (the printing animation), then pose them with the game paused.
            SpeedControlScreen.Instance.Unpause(false);
            float until = Time.realtimeSinceStartup + 6f;
            while (Time.realtimeSinceStartup < until)
            {
                yield return null;
            }
            SpeedControlScreen.Instance.Pause(false);
            foreach (var m in made)
            {
                m.Key.transform.SetPosition(origin + new Vector3((made.IndexOf(m) - (count - 1) / 2f) * 1.25f, 0, 0));
                var anim = m.Key.GetComponent<KBatchedAnimController>();
                anim.Play(Poses[m.Value], KAnim.PlayMode.Loop);
            }
            for (int w = 0; w < 10; w++)
            {
                yield return null;
            }
            foreach (var m in made)
            {
                HairLayer layer = m.Key.GetComponent<HairLayer>();
                Transform child = m.Key.transform.Find("gt_hairlayer");
                var fx = child?.GetComponent<KBatchedAnimController>();
                r.Check(layer != null && fx != null && fx.enabled, m.Key.name + " " + Poses[m.Value] + " has its hair layer",
                    fx == null ? "none" : "anim=" + fx.CurrentAnim?.name);
            }
            r.Info("spawned " + made.Count + " Duplicants near cell " + Kit.CameraCell());
        }
    }
}
