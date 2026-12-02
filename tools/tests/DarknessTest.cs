// Darkness: a black layer over the world, darker where less light falls.
// arg: steps separated by ';' (default "off;on;cells;overlay;strength;dupes;offagain")
//   off       option off: no texture is built
//   on        option on: the feature is active and its texture covers the grid (shot)
//   cells     an unlit visible cell is dark at the set strength, a cell in full light is clear
//   overlay   in an overlay the layer is not drawn (the texture stops updating; shot)
//   strength  strength 0 skips drawing; 100 makes an unlit cell black (shot)
//   dupes     a Duplicant lights the cells around its head in the darkness only (Grid.LightCount unchanged); 0 % range
//             turns that off, 200 % reaches further (shot)
//   offagain  option off stops the frame callback
using System.Collections;
using System.Text;
using GravitasToolkit.Core;
using HarmonyLib;
using UnityEngine;

namespace OniTests
{
    public static class DarknessTest
    {
        static Feature F => Kit.Feature("Darkness");
        static Texture2D Tex => Traverse.Create(F).Field("texture").GetValue<Texture2D>();

        static byte Alpha(int cell) => Tex.GetRawTextureData<byte>()[cell];

        static void Poke(int cell)
        {
            var pixels = Tex.GetRawTextureData<byte>();
            pixels[cell] = 1;
        }

        /// <summary>A visible cell whose lux satisfies the test, or -1.</summary>
        static int FindCell(System.Func<int, bool> want)
        {
            GridArea area = GridVisibleArea.GetVisibleArea();
            for (int y = area.Min.y + 3; y < area.Max.y - 3; y++)
                for (int x = area.Min.x + 3; x < area.Max.x - 3; x++)
                {
                    int cell = Grid.XYToCell(x, y);
                    if (Grid.IsValidCell(cell) && want(cell)) return cell;
                }
            return -1;
        }

        public static IEnumerator Run(string arg, StringBuilder o)
        {
            Report r = new Report("Darkness", o);
            Options opts = Options.Instance;
            bool was = opts.Darkness;
            int wasStrength = opts.DarknessStrength;
            int wasRange = opts.DarknessDupeLightRange;
            try
            {
                foreach (string step in (string.IsNullOrEmpty(arg) ? "off;on;cells;overlay;strength;dupes;offagain" : arg).Split(';'))
                {
                    switch (step)
                    {
                        case "off":
                            TestLab.SetOpt("Darkness=False", o);
                            yield return Kit.Frames(5);
                            r.Check(!F.Active, "inactive when off");
                            r.Check(Tex == null, "no texture when never on");
                            break;
                        case "on":
                            TestLab.SetOpt("DarknessStrength=70", o);
                            TestLab.SetOpt("DarknessDupeLightRange=0", o);
                            TestLab.SetOpt("Darkness=True", o);
                            yield return Kit.Frames(5);
                            r.Check(F.Active, "active");
                            r.Check(Tex != null, "texture built");
                            if (Tex != null) r.Equal(Grid.WidthInCells + "x" + Grid.HeightInCells, Tex.width + "x" + Tex.height, "covers the grid");
                            break;
                        case "cells":
                        {
                            int dark = FindCell(c => Grid.LightIntensity[c] == 0);
                            int lit = FindCell(c => Grid.LightIntensity[c] >= 1000);
                            r.Info("dark cell " + dark + ", lit cell " + lit);
                            r.Check(dark >= 0, "an unlit cell on screen");
                            if (dark >= 0) r.Equal(Mathf.RoundToInt(255f * 0.7f), (int)Alpha(dark), "unlit cell at 70 %");
                            if (lit >= 0) r.Equal(0, (int)Alpha(lit), "fully lit cell clear");
                            else r.Info("no fully lit cell on screen");
                            int partial = FindCell(c => Grid.LightIntensity[c] > 0 && Grid.LightIntensity[c] < 1000);
                            if (partial >= 0)
                            {
                                int lux = Grid.LightIntensity[partial];
                                int want = Mathf.RoundToInt(255f * 0.7f * (1f - Mathf.Sqrt(lux / 1000f)));
                                r.Check(Mathf.Abs(want - Alpha(partial)) <= 2, "partly lit cell in between", lux + " lux: " + Alpha(partial) + " vs " + want);
                            }
                            break;
                        }
                        case "overlay":
                        {
                            OverlayScreen.Instance.ToggleOverlay(OverlayModes.Power.ID);
                            yield return Kit.Frames(5);
                            int dark = FindCell(c => Grid.LightIntensity[c] == 0);
                            Poke(dark);
                            yield return Kit.Frames(3);
                            r.Equal(1, (int)Alpha(dark), "not updated in an overlay");
                            OverlayScreen.Instance.ToggleOverlay(OverlayModes.None.ID);
                            yield return Kit.Frames(3);
                            r.Equal(Mathf.RoundToInt(255f * 0.7f), (int)Alpha(dark), "updated again without overlay");
                            break;
                        }
                        case "strength":
                        {
                            int dark = FindCell(c => Grid.LightIntensity[c] == 0);
                            TestLab.SetOpt("DarknessStrength=100", o);
                            yield return Kit.Frames(3);
                            r.Equal(255, (int)Alpha(dark), "100 % is black");
                            TestLab.SetOpt("DarknessStrength=0", o);
                            Poke(dark);
                            yield return Kit.Frames(3);
                            r.Equal(1, (int)Alpha(dark), "0 % draws nothing");
                            TestLab.SetOpt("DarknessStrength=70", o);
                            yield return Kit.Frames(3);
                            break;
                        }
                        case "dupes":
                        {
                            MinionIdentity dupe = Components.LiveMinionIdentities.Items[0];
                            int head = Grid.CellAbove(Grid.PosToCell(dupe));
                            Grid.CellToXY(head, out int hx, out int hy);
                            int far = Grid.XYToCell(hx + 8, hy);
                            int[] before = (int[])Grid.LightCount.Clone();
                            yield return Kit.Frames(2);
                            byte headOff = Alpha(head);
                            TestLab.SetOpt("DarknessDupeLightRange=100", o);
                            yield return Kit.Frames(3);
                            byte headOn = Alpha(head);
                            r.Info("head cell " + head + " lux " + Grid.LightIntensity[head] + ": alpha " + headOff + " -> " + headOn);
                            if (Grid.LightIntensity[head] < 1000) r.Check(headOn < headOff, "Duplicant lights its head cell");
                            bool farOpen = !Grid.Solid[Grid.XYToCell(hx + 1, hy)];
                            byte farAt100 = Alpha(far);
                            TestLab.SetOpt("DarknessDupeLightRange=200", o);
                            yield return Kit.Frames(3);
                            r.Info("8 cells right: alpha " + farAt100 + " at 100 %, " + Alpha(far) + " at 200 %, open beside " + farOpen);
                            r.Check(Alpha(far) <= farAt100, "200 % reaches at least as far");
                            int changed = 0;
                            for (int i = 0; i < before.Length; i++) if (before[i] != Grid.LightCount[i]) changed++;
                            r.Equal(0, changed, "game light grid untouched");
                            TestLab.SetOpt("DarknessDupeLightRange=0", o);
                            yield return Kit.Frames(3);
                            r.Equal((int)headOff, (int)Alpha(head), "0 % range: no Duplicant light");
                            TestLab.SetOpt("DarknessDupeLightRange=100", o);
                            yield return Kit.Frames(3);
                            break;
                        }
                        case "offagain":
                        {
                            TestLab.SetOpt("Darkness=False", o);
                            yield return Kit.Frames(3);
                            r.Check(!F.Active, "inactive again");
                            int dark = FindCell(c => Grid.LightIntensity[c] == 0);
                            Poke(dark);
                            yield return Kit.Frames(3);
                            r.Equal(1, (int)Alpha(dark), "no updates when off");
                            break;
                        }
                    }
                }
            }
            finally
            {
                TestLab.SetOpt("Darkness=" + was, o);
                TestLab.SetOpt("DarknessStrength=" + wasStrength, o);
                TestLab.SetOpt("DarknessDupeLightRange=" + wasRange, o);
            }
            r.Summary();
        }
    }
}
