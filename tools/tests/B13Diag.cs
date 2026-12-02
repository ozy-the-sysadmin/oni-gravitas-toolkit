// Batch 13: small diagnostics. arg: "mgo" (outside wheel of the B11 lab: operational flags, circuit, chore).
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;

namespace OniTests
{
    public static class B13Diag
    {
        public static string Run(string arg)
        {
            var o = new StringBuilder();
            if (arg == "robot")
            {
                foreach (var rw in Object.FindObjectsOfType<RemoteWorker>())
                {
                    var c = rw.GetComponent<KBatchedAnimController>();
                    KAnim.Anim a = c.GetCurrentAnim();
                    o.Append("robot at ").Append(Grid.PosToCell(rw)).Append(" state=").Append(rw.GetState()).Append(" workable=").Append(rw.GetWorkable()?.GetType().Name)
                     .Append(" anim=").Append(a?.name).Append(" file=").Append(a?.animFile?.name).Append(" frame=").Append(c.GetCurrentFrameIndex()).Append(" mode=").Append(c.mode).Append(" synchronize=").Append(rw.GetWorkable()?.synchronizeAnims).Append('\n');
                }
                o.Append("workLoopState=").Append(GravitasToolkit.Features.RemoteWork.workLoopState).Append('\n');
                return o.ToString() + "RESULT PASS 1/1";
            }
            if (arg == "anims")
            {
                foreach (string fn in new[] { "anim_construction_default_kanim", "anim_interacts_planttender_kanim", "anim_use_machine_kanim" })
                {
                    KAnimFile f = Assets.GetAnim(fn);
                    KAnimFileData d = f?.GetData();
                    o.Append(fn).Append(": file=").Append(f != null).Append(" data=").Append(d != null).Append(" batchTag=").Append(d?.animBatchTag).Append(" group=").Append(d != null && KAnimBatchManager.Instance().GetBatchGroupData(d.animBatchTag) != null).Append(" anims=");
                    if (d != null) for (int i = 0; i < d.animCount; i++) o.Append(d.GetAnim(i).name).Append(',');
                    o.Append('\n');
                }
                GameObject robot = Assets.GetPrefab(new Tag("RemoteWorker"));
                var c = robot?.GetComponent<KBatchedAnimController>();
                o.Append("RemoteWorker prefab files: ").Append(c == null ? "-" : string.Join(",", c.AnimFiles.Select(x => x == null ? "null" : x.name).ToArray())).Append('\n');
                foreach (var rw in Object.FindObjectsOfType<RemoteWorker>().Take(2))
                {
                    var rc = rw.GetComponent<KBatchedAnimController>();
                    o.Append("live robot files: ").Append(string.Join(",", rc.AnimFiles.Select(x => x == null ? "null" : x.name).ToArray())).Append(" batchGroup=").Append(rc.batchGroupID).Append('\n');
                }
                o.Append("workLoopState=").Append(GravitasToolkit.Features.RemoteWork.workLoopState).Append('\n');
                // Which Duplicant files hold working_loop?
                foreach (KAnimFile f in Assets.Anims)
                {
                    KAnimFileData d = f?.GetData();
                    if (d == null || KAnimBatchManager.Instance().GetBatchGroupData(d.animBatchTag) == null) continue;
                    if (d.GetAnim("working_loop") != null && (f.name.StartsWith("anim_") )) o.Append("has working_loop: ").Append(f.name).Append(' ');
                }
                return o.ToString() + "\nRESULT PASS 1/1";
            }
            string objFile = Path.Combine(Kit.StateDir, "b11obj.txt");
            var ids = File.ReadAllLines(objFile).Select(l => l.Split('=')).Where(t => t.Length == 2).ToDictionary(t => t[0], t => int.Parse(t[1]));
            GameObject Get(string k) => ids.TryGetValue(k, out int id) ? KPrefabIDTracker.Get().GetInstance(id)?.gameObject : null;
            foreach (string k in new[] { "MG1", "MG2" })
            {
                GameObject g = Get(k);
                if (g == null) continue;
                var man = g.GetComponent<ManualGenerator>();
                Room room = Game.Instance.roomProber.GetRoomOfGameObject(g);
                o.Append(k).Append(" room=").Append(room?.roomType?.Id).Append(" boosted=").Append(GravitasToolkit.Features.GymSchedule.GymGenerator.Boosted.Contains(man))
                 .Append(" bonusOn=").Append(g.GetComponent<GravitasToolkit.Features.GymSchedule.GymGenerator>()?.bonusOn).Append(" status=").Append(string.Join("|", Kit.StatusItems(g))).Append('\n');
            }
            o.Append("Boosted total=").Append(GravitasToolkit.Features.GymSchedule.GymGenerator.Boosted.Count).Append('\n');
            foreach (string k in new[] { "MGO", "MG1" })
            {
                GameObject g = Get(k);
                if (g == null) { o.Append(k).Append(" missing\n"); continue; }
                var op = g.GetComponent<Operational>();
                var gen = g.GetComponent<Generator>();
                var man = g.GetComponent<ManualGenerator>();
                var cm = Game.Instance.circuitManager;
                ushort cid = cm.GetCircuitID(gen);
                o.Append(k).Append(" operational=").Append(op.IsOperational).Append(" missing=[").Append(string.Join(",", op.Flags.Where(kv => !kv.Value).Select(kv => kv.Key.Name))).Append("] circuit=").Append(cid)
                 .Append(" batteries=").Append(cid != ushort.MaxValue && cm.HasBatteries(cid)).Append(" minPct=").Append(cid != ushort.MaxValue ? cm.GetMinBatteryPercentFullOnCircuit(cid) : -1)
                 .Append(" refill=").Append(man.batteryRefillPercent).Append(" chore=").Append(man.chore != null).Append(" state=").Append(man.smi.GetCurrentState()?.name)
                 .Append(" outCell=").Append(g.GetComponent<Building>().GetPowerOutputCell()).Append(" wireAtOut=").Append(Grid.Objects[g.GetComponent<Building>().GetPowerOutputCell(), (int)ObjectLayer.Wire] != null).Append('\n');
            }
            GameObject b = Get("BATO");
            if (b != null) o.Append("BATO cell=").Append(Grid.PosToCell(b)).Append(" inCell=").Append(b.GetComponent<Building>().GetPowerInputCell()).Append(" wire=").Append(Grid.Objects[b.GetComponent<Building>().GetPowerInputCell(), (int)ObjectLayer.Wire] != null).Append(" J=").Append(b.GetComponent<Battery>().JoulesAvailable).Append('\n');
            return o.ToString() + "RESULT PASS 1/1";
        }
    }
}
