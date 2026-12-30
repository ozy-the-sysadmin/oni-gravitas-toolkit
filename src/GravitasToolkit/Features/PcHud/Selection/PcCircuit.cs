using System;
using System.Collections.Generic;
using System.Linq;
using OniKit.Ui;
using UnityEngine;

namespace GravitasToolkit.Features.PcHud
{
    /// <summary>The power circuit of what is selected: how much of it is used, and by what, in a card beside the building's.</summary>
    internal static class PcCircuit
    {
        private const float Near = 0.95f;

        /// <summary>Its card is open; it stays so from one building to the next.</summary>
        public static bool Open;

        private static bool idle;

        private static PcTheme T => PcTheme.Current;

        private static CircuitManager Circuits => global::Game.Instance.circuitManager;

        /// <summary>One kind of building on the circuit.</summary>
        private sealed class Kind
        {
            public string Name;
            public Tuple<Sprite, Color> Picture;
            public readonly List<GameObject> All = new List<GameObject>();
            public Func<GameObject, float> Now;
            public Func<GameObject, float> Full;
            public Func<float, string> Text = watts => GameUtil.GetFormattedWattage(watts);

            public float Sum(Func<GameObject, float> of) => All.Where(one => one != null).Sum(of);

            public int Running => All.Count(one => one != null && Now(one) > 0f);
        }

        public static ushort Of(GameObject target)
        {
            if (target.TryGetComponent(out ICircuitConnected connected))
            {
                return Circuits.GetCircuitID(connected);
            }
            return target.TryGetComponent(out Wire _) ? Circuits.GetCircuitID(Grid.PosToCell(target.transform.GetPosition())) : ushort.MaxValue;
        }

        private static float Used(ushort id) => Mathf.Max(0f, Circuits.GetWattsUsedByCircuit(id));

        /// <summary>"Circuit 16.7 of 50 kW", amber near what the wire carries and red over it.</summary>
        public static string Summary(GameObject target, out Color colour)
        {
            colour = T.T2;
            ushort id = target != null ? Of(target) : ushort.MaxValue;
            if (id == ushort.MaxValue)
            {
                colour = T.Att;
                return PcSelectionText.NoWire;
            }
            colour = Colour(id, T.T2);
            return string.Format(PcSelectionText.CircuitLoad, Plain(id));
        }

        /// <summary>No wire, or more on the wires than they carry, or nearly.</summary>
        public static bool Trouble(GameObject target)
        {
            Summary(target, out Color colour);
            return colour != T.T2;
        }

        private static Color Colour(ushort id, Color fine)
        {
            float used = Used(id), safe = Circuits.GetMaxSafeWattageForCircuit(id);
            return used > safe ? T.Bad : used > safe * Near ? T.Att : fine;
        }

        private static string Plain(ushort id)
        {
            float most = Circuits.GetMaxSafeWattageForCircuit(id);
            if (float.IsInfinity(most) || most <= 0f || most >= float.MaxValue)
            {
                // Inside a rocket's own connection no wire sets a limit.
                return GameUtil.GetFormattedWattage(Used(id));
            }
            string safe = GameUtil.GetFormattedWattage(most);
            return PcDetails.Short(GameUtil.GetFormattedWattage(Used(id)), safe) + " " + string.Format(PcSelectionText.OfFull, safe);
        }

        /// <summary>What a wire carries now, of what it can.</summary>
        public static string Load(GameObject target)
        {
            ushort id = target != null ? Of(target) : ushort.MaxValue;
            return id == ushort.MaxValue ? string.Empty : PcDetails.Part(Used(id), Circuits.GetMaxSafeWattageForCircuit(id), watts => GameUtil.GetFormattedWattage(watts));
        }

        private static List<Kind> Kinds(IEnumerable<KMonoBehaviour> all, Func<GameObject, float> now, Func<GameObject, float> full)
        {
            Dictionary<Tag, Kind> kinds = new Dictionary<Tag, Kind>();
            foreach (KMonoBehaviour one in all)
            {
                if (one == null)
                {
                    continue;
                }
                Tag tag = one.PrefabID();
                if (!kinds.TryGetValue(tag, out Kind kind))
                {
                    kinds.Add(tag, kind = new Kind { Name = UiText.Plain(one.TryGetComponent(out Building building) ? building.Def.Name : one.GetProperName()), Picture = Def.GetUISprite(one.gameObject), Now = now, Full = full });
                }
                kind.All.Add(one.gameObject);
            }
            return kinds.Values.ToList();
        }

        private static List<Kind> Sources(ushort id)
        {
            List<Kind> sources = Kinds(Circuits.GetGeneratorsOnCircuit(id).Where(one => one != null && !one.TryGetComponent(out Battery _)), one => PcDetails.Watt(one.GetComponent<Generator>()), one => one.GetComponent<Generator>().WattageRating);
            sources.AddRange(Kinds(Circuits.circuitInfo[id].outputTransformers.Where(one => one != null), one => PcDetails.Watt(one.GetComponent<Generator>()), one => one.GetComponent<Generator>().WattageRating));
            List<Kind> stores = Kinds(Circuits.GetBatteriesOnCircuit(id), one => one.GetComponent<Battery>().JoulesAvailable, one => one.GetComponent<Battery>().Capacity);
            stores.ForEach(one => one.Text = joules => GameUtil.GetFormattedJoules(joules));
            return sources.OrderByDescending(one => one.Sum(one.Now)).Concat(stores.OrderByDescending(one => one.Sum(one.Full))).ToList();
        }

        private static List<Kind> Users(ushort id)
        {
            return Kinds(Circuits.GetConsumersOnCircuit(id).Concat(Circuits.GetTransformersOnCircuit(id)).OfType<KMonoBehaviour>(), one => one.GetComponent<IEnergyConsumer>().WattsUsed, Needs);
        }

        /// <summary>A transformer takes what it can pass on.</summary>
        private static float Needs(GameObject one)
        {
            return one.TryGetComponent(out PowerTransformer transformer) ? transformer.WattageRating : one.GetComponent<IEnergyConsumer>().WattsNeededWhenActive;
        }

        /// <summary>A number that changes when a building comes, goes, starts or stops.</summary>
        public static int Shape(GameObject target)
        {
            ushort id = Of(target);
            if (!Open || id == ushort.MaxValue)
            {
                return Trouble(target) ? 1 : 0;
            }
            int n = idle ? 1 : 2;
            foreach (Kind kind in Sources(id))
            {
                n = n * 31 + kind.Name.GetHashCode() + kind.All.Count;
            }
            // Order free: which use most changes all the time.
            foreach (Kind kind in Users(id))
            {
                n += kind.Name.GetHashCode() * (kind.All.Count * 2 + (kind.Running > 0 ? 1 : 0));
            }
            return n;
        }

        public static void DrawHead(RectTransform card, PcPage head, GameObject target, float width, System.Action redraw)
        {
            ushort id = Of(target);
            LocText title = PcKit.Label(card, "Name", string.Empty, PcPage.Side, 14f, width - 80f, 40f, 28f, T.T0, false, true);
            PcKit.SetFitted(title, PcSelectionText.Circuit, width - 80f, 28f, 22f, 40f);
            PcButton close = PcKit.Button(card, "Close", width - 46f, 14f, 32f, 32f, PcGlyphs.Cross, 17f, null, PcSelectionText.Close, () =>
            {
                Open = false;
                redraw();
            });
            close.IconTint = T.T2;
            close.Refresh();
            UnityEngine.UI.Image dot = PcKit.Icon(card, "StateDot", PcGlyphs.Dot, PcPage.Side, 62f, 10f, 10f);
            LocText label = PcKit.Label(card, "StateText", string.Empty, PcPage.Side + 17f, 56f, width - 60f, 22f, 16f, T.T2, true);
            head.Every(() =>
            {
                ushort now = target != null ? Of(target) : ushort.MaxValue;
                if (now != ushort.MaxValue)
                {
                    dot.color = label.color = Colour(now, T.Good);
                    UiKit.SetText(label, Plain(now));
                }
            });
            head.Space(90f);
        }

        public static void Draw(PcPage page, GameObject target, System.Action redraw)
        {
            ushort id = Of(target);
            page.Section(null);
            Func<float> all = () => target == null || Of(target) == ushort.MaxValue ? 0f : Mathf.Max(0f, Circuits.GetWattsNeededWhenActive(Of(target)));
            Func<bool> over = () => target != null && Of(target) != ushort.MaxValue && all() > Circuits.GetMaxSafeWattageForCircuit(Of(target));
            page.Thing(Assets.GetSprite("overlay_power"), T.T0, PcSelectionText.IfAllRuns, () => over() ? (string)PcSelectionText.TooMuch : string.Empty, () => GameUtil.GetFormattedWattage(all()), () => T.T2, () => over() ? T.Att : T.T0);

            List<Kind> sources = Sources(id);
            if (sources.Count > 0)
            {
                page.Section(PcSelectionText.GivesPower);
                sources.ForEach(kind => DrawKind(page, kind, kind.All[0].TryGetComponent(out Battery _) && !kind.All[0].TryGetComponent(out PowerTransformer _)));
            }
            List<Kind> users = Users(id);
            if (users.Count == 0)
            {
                return;
            }
            page.Section(PcSelectionText.UsesPower);
            foreach (Kind kind in users.Where(one => one.Running > 0).OrderByDescending(one => one.Sum(one.Now)))
            {
                DrawKind(page, kind, false);
            }
            List<Kind> off = users.Where(one => one.Running == 0).OrderByDescending(one => one.Sum(one.Full)).ToList();
            if (off.Count == 0)
            {
                return;
            }
            int count = off.Sum(one => one.All.Count);
            page.Thing(null, null, PcSelectionText.NotRunning, () => count == 1 ? (string)PcSelectionText.OneBuilding : string.Format(PcSelectionText.Buildings, count), null, null, null, () =>
            {
                idle = !idle;
                redraw();
            }, true, true);
            if (idle)
            {
                off.ForEach(kind => DrawKind(page, kind, true));
            }
        }

        private static void DrawKind(PcPage page, Kind kind, bool counted)
        {
            int count = kind.All.Count, next = 0;
            Func<string> small = count == 1 ? null : counted ? () => string.Format(PcSelectionText.Buildings, count)
                : (Func<string>)(() => kind.Running == count ? string.Format(PcSelectionText.RunningAll, count) : string.Format(PcSelectionText.RunningOf, kind.Running, count));
            page.Thing(kind.Picture?.first, kind.Picture?.second, kind.Name, small, () => PcDetails.Part(kind.Sum(kind.Now), kind.Sum(kind.Full), kind.Text), null, null, () =>
            {
                GameObject one = kind.All[next++ % count];
                if (one != null)
                {
                    SelectTool.Instance.SelectAndFocus(one.transform.GetPosition(), one.GetComponent<KSelectable>());
                }
            }, false, true);
        }
    }
}
