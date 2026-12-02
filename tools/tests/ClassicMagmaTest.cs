// GravitasToolkit ClassicMagma: magma's substance texture is None while the option is on, the game's own while it is off,
// live and whenever the sim element table is sent (colony load); molten metals are left alone.
// Run:  <toolbox>\harness\oniprobe.ps1 test tools\tests\ClassicMagmaTest.cs        ("lab" also carves a magma pool at the camera; "on" leaves the option on)
using System.Collections;
using System.Text;
using static OniTests.TestLab;

namespace OniTests
{
    public static class ClassicMagmaTest
    {
        public static IEnumerator Run(string arg, StringBuilder output)
        {
            Report r = new Report("ClassicMagma", output);
            GravitasToolkit.Core.Feature feature = Kit.Feature("ClassicMagma");
            if (!r.Require(feature != null && !feature.Broken, "feature registered and installed", feature == null ? "not registered" : "broken"))
            {
                r.Summary();
                yield break;
            }
            Substance magma = ElementLoader.FindElementByHash(SimHashes.Magma).substance;
            Substance iron = ElementLoader.FindElementByHash(SimHashes.MoltenIron).substance;
            Substance.SubstanceTexture ironBefore = iron.Texture;
            bool wasOn = GravitasToolkit.Core.Options.Instance.ClassicMagma;

            if ((arg ?? "").StartsWith("lab"))
            {
                Grid.CellToXY(Kit.CameraCell(), out int cx, out int cy);
                int[] deleted = new int[1];
                yield return Carve(cx - 4, cy - 4, 9, 8, new[] { new[] { 1, 1, 7, 6 } }, deleted, backwalls: false);
                for (int y = 1; y <= 4; y++)
                    for (int x = 1; x <= 7; x++)
                        SimMessages.ReplaceAndDisplaceElement(Grid.XYToCell(cx - 4 + x, cy - 4 + y), SimHashes.Magma, CellEventLogger.Instance.SandBoxTool, 1000f, 2400f);
                yield return Kit.RealSeconds(1f);
            }

            SetOpt("ClassicMagma=False", output);
            r.Check(!feature.Active, "off: inactive", "");
            r.Equal(Substance.SubstanceTexture.Magma, magma.Texture, "off: magma keeps the game's texture");

            SetOpt("ClassicMagma=True", output);
            r.Check(feature.Active, "on: active", "");
            r.Equal(Substance.SubstanceTexture.None, magma.Texture, "on live: magma untextured");
            r.Equal(ironBefore, iron.Texture, "on: molten iron keeps its texture");

            magma.texture = Substance.SubstanceTexture.Magma;
            SimMessages.CreateSimElementsTable(ElementLoader.elements);
            r.Equal(Substance.SubstanceTexture.None, magma.Texture, "on: element table sent at load leaves magma untextured");
            yield return Kit.RealSeconds(1f);

            SetOpt("ClassicMagma=False", output);
            r.Equal(Substance.SubstanceTexture.Magma, magma.Texture, "off again live: game texture back");
            SimMessages.CreateSimElementsTable(ElementLoader.elements);
            r.Equal(Substance.SubstanceTexture.Magma, magma.Texture, "off: element table leaves the game texture");

            Kit.Unpause();
            yield return Kit.GameSeconds(5f);
            Kit.Pause();
            r.Check(true, "sim ran 5 game seconds after the table was re-sent", "");

            SetOpt("ClassicMagma=" + (wasOn || (arg ?? "").Contains("on") ? "True" : "False"), output);
            r.Summary();
        }
    }
}
