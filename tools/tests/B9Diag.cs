using System.Linq;
using System.Text;
using UnityEngine;
namespace ToolkitTests
{
    public static class B9Diag
    {
        public static string Run(string arg)
        {
            var sb = new StringBuilder();
            foreach (var rob in Components.LiveMinionIdentities.Items.Take(0)) { }
            foreach (RemoteWorkerSM r in Object.FindObjectsOfType<RemoteWorkerSM>())
            {
                var nav = r.GetComponent<Navigator>();
                var dock = r.HomeDepot;
                sb.Append(r.name).Append(" cell ").Append(Grid.PosToCell(r)).Append(" state ").Append(r.smi.GetCurrentState()?.name).Append(" spawned ").Append(r.isSpawned).Append(" nav ").Append(r.GetComponent<Navigator>().isSpawned).Append(" running ").Append(r.smi.IsRunning()).Append(" active ").Append(r.gameObject.activeInHierarchy).Append(" world ").Append(r.GetMyWorldId()).Append(" newWorker ").Append(r.playNewWorker).Append(" home ").Append(r.HomeDepot == null ? "null" : r.HomeDepot.name).Append(" docked ").Append(r.Docked).Append(" avail ").Append(r.Available).Append(" ctl ").Append(r.ActivelyControlled).Append(" working ").Append(r.ActivelyWorking)
                  .Append(" chore ").Append(r.GetComponent<ChoreDriver>().GetCurrentChore()?.choreType.Id).Append(" J ").Append(r.GetComponent<RemoteWorkerCapacitor>().Charge).Append(" canReachDock ").Append(dock == null ? "-" : nav.CanReach(dock.GetComponent<IApproachable>()).ToString())
                  .Append(" dockTerm ").Append(dock?.terminal == null ? "-" : dock.terminal.name).Append(" wstate ").Append(r.GetComponent<WorkerBase>().GetState()).Append(" anim ").Append(r.GetComponent<KBatchedAnimController>().CurrentAnim?.name).Append(" stopped ").Append(r.GetComponent<KBatchedAnimController>().IsStopped()).Append(" worker workable ").Append(r.GetComponent<WorkerBase>().GetWorkable()?.name).Append(" status [").Append(string.Join("|", Kit.StatusItems(r.gameObject))).Append("]\n");
            }
            foreach (Harvestable h in Object.FindObjectsOfType<Harvestable>()) { if (h.worker == null || h.worker.GetComponent<RemoteWorkerSM>() == null) continue; sb.Append("harvest ").Append(h.name).Append(" remaining ").Append(h.WorkTimeRemaining).Append(" workTime ").Append(h.GetWorkTime()).Append(" eff ").Append(h.GetEfficiencyMultiplier(h.worker)).Append(" canHarvest ").Append(h.CanBeHarvested).Append("\n"); }
            return sb.ToString();
        }
    }
}




