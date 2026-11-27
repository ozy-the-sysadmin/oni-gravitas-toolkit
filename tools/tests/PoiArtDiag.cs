// New colony: which starmap objects have no picture of their own (they show the window's fallback), and what their
// cluster-map anims hold. No arg. Diagnostic only (2026-11-22).
using System.Collections.Generic;
using System.Linq;
using System.Text;
using GravitasToolkit.Core.Ui;
using GravitasToolkit.Features.NewColony;
using GravitasToolkit.Features.NewColony.Ui;
using UnityEngine;

namespace ToolkitTests
{
    public static class PoiArtDiag
    {
        public static string Run(string arg)
        {
            StringBuilder o = new StringBuilder();
            Sprite fallback = UiArt.Named("icon_asteroid_type");
            if (arg == "aquatic")
            {
                // Works with New colony off too (no service needed).
                Sprite s = NcArt.MapObject("HarvestableSpacePOI_DLC5AquaticMixingField");
                o.Append("aquatic mix sprite=").Append(s == null ? "null" : s.name).Append('\n');
                bool own = s != null && s != UiArt.Named("unknown") && s != fallback;
                return o.Append(own ? "RESULT PASS 1/1" : "RESULT FAIL 1/1 failed").ToString();
            }
            ColonySetup setup = NewColonyFeature.Service.CreateFromCurrentSettings();
            foreach (PoiTypeInfo t in NewColonyFeature.Service.PoiTypes(setup))
            {
                GameObject go = Assets.TryGetPrefab(t.Id);
                HarvestablePOIClusterGridEntity h = go != null ? go.GetComponent<HarvestablePOIClusterGridEntity>() : null;
                Sprite s = NcArt.MapObject(t.Id);
                o.Append(t.Id).Append(" anim=").Append(h != null ? h.m_Anim : "-").Append(" sprite=").Append(s == null ? "null" : s.name)
                    .Append(s == fallback ? " FALLBACK" : "").Append(t.BecomesArtifact != null ? " becomes " + t.BecomesArtifact : "").Append('\n');
            }
            foreach (string anim in new[] { "harvestable_space_poi_kanim", "gravitas_space_poi_kanim" })
            {
                KAnimFile file = Assets.TryGetAnim(anim, out KAnimFile f) ? f : null;
                KAnimFileData data = file != null ? file.GetData() : null;
                List<string> names = new List<string>();
                for (int i = 0; data != null && i < data.animCount; i++)
                {
                    names.Add(data.GetAnim(i).name);
                }
                o.Append(anim).Append(": ").Append(string.Join(",", names.ToArray())).Append('\n');
                if (data == null)
                {
                    continue;
                }
                KAnim.Anim mix = data.GetAnim("aquatic_mix");
                if (mix != null)
                {
                    o.Append("aquatic_mix root=").Append(HashCache.Get().Get(mix.rootSymbol)).Append(" found=").Append(data.build.GetSymbol(new KAnimHashedString(mix.rootSymbol.HashValue)) != null)
                        .Append(" frames=").Append(mix.numFrames).Append('\n');
                }
                List<string> symbols = new List<string>();
                foreach (KAnim.Build.Symbol sym in data.build.symbols)
                {
                    symbols.Add(HashCache.Get().Get(sym.hash) ?? sym.hash.HashValue.ToString());
                }
                o.Append("symbols: ").Append(string.Join(",", symbols.ToArray())).Append('\n');
            }
            return o.Append("RESULT PASS 1/1").ToString();
        }
    }
}
