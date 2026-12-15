using System;
using UnityEngine;

namespace GravitasToolkit.Features.DupeLife.Ui
{
    /// <summary>
    /// A details-panel tab for Duplicants: redrawn when a Duplicant is selected and then once a second while the tab is
    /// open, like the game's Bio tab.
    /// </summary>
    internal abstract class DupeTab : DetailScreenTab
    {
        private const float RedrawSeconds = 1f;

        private SchedulerHandle redrawHandle;
        private Action<object> scheduledRedraw;

        public override bool IsValidForTarget(GameObject target) => LifeOptions.LifeTab && target != null && target.GetComponent<MinionIdentity>() != null;

        public override void SetTarget(GameObject target)
        {
            base.SetTarget(target);
            Redraw();
        }

        protected override void OnSpawn()
        {
            base.OnSpawn();
            scheduledRedraw = _ =>
            {
                Redraw();
                ScheduleRedraw();
            };
            ScheduleRedraw();
        }

        protected override void OnCleanUp()
        {
            redrawHandle.ClearScheduler();
            base.OnCleanUp();
        }

        private void ScheduleRedraw() => redrawHandle = UIScheduler.Instance.Schedule(GetType().Name, RedrawSeconds, scheduledRedraw);

        private void Redraw()
        {
            try
            {
                if (gameObject.activeSelf && selectedTarget != null && selectedTarget.TryGetComponent(out MinionIdentity minion))
                {
                    Fill(minion);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce(GetType().Name, e);
            }
        }

        protected abstract void Fill(MinionIdentity minion);
    }
}
