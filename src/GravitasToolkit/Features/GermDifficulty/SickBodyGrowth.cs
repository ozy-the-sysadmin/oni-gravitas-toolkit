using System;
using Klei.AI;
using UnityEngine;

namespace GravitasToolkit.Features
{
    /// <summary>
    /// While a Duplicant is sick, their body grows the sickness's germ, up to <see cref="GermRules.SickBodyGermsPerKg"/>
    /// per kg of body at the colony's Germs level (nothing at Default). Added at database init to every sickness caught
    /// by eating whose germ has an exposure entry (base game: Food Poisoning): germs on a body reach others only through
    /// the game's own exchanges (a third per finished job, 5 % per item picked up), and only food makes anyone sick from
    /// them. A body below 1,000 of the germ is seeded to 1,000 (Klei's cough amount), then the count doubles every 300 s
    /// (Klei's Slimelung-in-Polluted-Oxygen value). A body holding another germ type is left alone (mixing rule untouched).
    /// Nothing is saved: the game restarts a sickness's components when it loads.
    /// </summary>
    internal sealed class SickBodyGrowth : Sickness.SicknessComponent
    {
        private const int Seed = 1000;
        private const float DoublingSeconds = 300f;

        private readonly string germId;

        public SickBodyGrowth(string germId)
        {
            this.germId = germId;
        }

        public override object OnInfect(GameObject go, SicknessInstance diseaseInstance)
        {
            StatesInstance smi = new StatesInstance(diseaseInstance, germId);
            smi.StartSM();
            return smi;
        }

        public override void OnCure(GameObject go, object instance_data)
        {
            ((StatesInstance)instance_data)?.StopSM("Cured");
        }

        public sealed class StatesInstance : GameStateMachine<States, StatesInstance, SicknessInstance, object>.GameInstance
        {
            private readonly string germId;
            private PrimaryElement body;

            public StatesInstance(SicknessInstance master, string germId)
                : base(master)
            {
                this.germId = germId;
            }

            public void Grow(float dt)
            {
                float perKg = GermRules.SickBodyGermsPerKg[(int)GermDifficulty.Level];
                if (perKg <= 0f)
                {
                    return;
                }
                try
                {
                    if (body == null)
                    {
                        body = master.gameObject.GetComponent<PrimaryElement>();
                    }
                    byte idx = Db.Get().Diseases.GetIndex(germId);
                    if (body == null || idx == byte.MaxValue || (body.DiseaseIdx != byte.MaxValue && body.DiseaseIdx != idx))
                    {
                        return;
                    }
                    int count = body.DiseaseIdx == idx ? body.DiseaseCount : 0;
                    int cap = (int)(perKg * body.Mass);
                    if (count >= cap)
                    {
                        return;
                    }
                    int add = count < Seed ? Seed - count : (int)(count * (Mathf.Pow(2f, dt / DoublingSeconds) - 1f));
                    add = Math.Min(add, cap - count);
                    if (add > 0)
                    {
                        body.AddDisease(idx, add, "GermDifficulty.SickBody");
                    }
                }
                catch (Exception e)
                {
                    GravitasToolkit.Core.Log.WarnOnce("GermDifficulty.SickBody", e);
                }
            }
        }

        public sealed class States : GameStateMachine<States, StatesInstance, SicknessInstance>
        {
#pragma warning disable CS0649 // Filled in by the state machine when it is initialised.
            public State growing;
#pragma warning restore CS0649

            public override void InitializeStates(out BaseState default_state)
            {
                default_state = growing;
                growing.Update("GrowGerms", (smi, dt) => smi.Grow(dt), UpdateRate.SIM_4000ms);
            }
        }
    }
}
