using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace GravitasToolkit.Features.DupeLife.Events
{
    /// <summary>
    /// One kanim per cake kind: Klei's <c>cake_kanim</c> build and anims, read from the game while it loads its anims,
    /// with the kind's own 512 x 512 texture embedded in the DLL (<c>Features/DupeLife/art</c>) (Klei's atlas layout, the three tiers and
    /// the <c>ui</c> icon redrawn; for the Mush cake Klei's own texture; on every kind Klei's red "TEMP" label is painted
    /// out of the stand). Registered like a mod kanim (<c>ModUtil.AddKAnimMod</c>) from a postfix
    /// on <c>KAnimGroupFile.MapNamesToAnimFiles</c>: there the game's anims are in the table with their bytes still loaded
    /// (<c>KAnimFile.FinalizeLoading</c> drops them later in <c>Assets.LoadAnims</c>), and mod kanims added then are
    /// parsed with the rest. Without the Frosty Planet Pack there is no <c>cake_kanim</c> and nothing is registered.
    /// </summary>
    internal static class CakeArt
    {
        public static void Install()
        {
            DupeLifeFeature.Patch(AccessTools.Method(typeof(KAnimGroupFile), nameof(KAnimGroupFile.MapNamesToAnimFiles)), "KAnimGroupFile.MapNamesToAnimFiles",
                typeof(CakeArt), postfix: nameof(MapNamesToAnimFiles_Postfix));
        }

        /// <summary>
        /// <c>ImageConversion.LoadImage(Texture2D, byte[])</c> by reflection: binding it at compile time drags in its
        /// <c>ReadOnlySpan</c> overload, whose netstandard 2.1 reference a net48 build cannot take (CS1705).
        /// </summary>
        private static bool LoadPng(Texture2D texture, byte[] png)
        {
            MethodInfo load = typeof(ImageConversion).GetMethod("LoadImage", BindingFlags.Public | BindingFlags.Static, null,
                new[] { typeof(Texture2D), typeof(byte[]) }, null);
            return load != null && (bool)load.Invoke(null, new object[] { texture, png });
        }

        /// <summary>A kind's texture, embedded in the DLL (<c>Features/DupeLife/art</c>), or null.</summary>
        private static byte[] ReadArt(string art)
        {
            using (Stream stream = typeof(CakeArt).Assembly.GetManifestResourceStream(ResourcePrefix + art + ".png"))
            {
                if (stream == null)
                {
                    return null;
                }
                using (MemoryStream copy = new MemoryStream())
                {
                    stream.CopyTo(copy);
                    return copy.ToArray();
                }
            }
        }

        private const string ResourcePrefix = "GravitasToolkit.Features.DupeLife.art.";

        /// <summary>The kanim name of a kind's art.</summary>
        public static string AnimName(string art) => "dupelife_" + art + "_kanim";

        private static void MapNamesToAnimFiles_Postfix(Dictionary<HashedString, KAnimFile> animTable)
        {
            try
            {
                if (animTable == null || !animTable.TryGetValue(new HashedString(PartyCakeConfig.Anim), out KAnimFile klei) || klei == null
                    || klei.animBytes == null || klei.buildBytes == null)
                {
                    return;
                }
                foreach (CakeVariant v in CakeVariants.All)
                {
                    if (v.Art == null)
                    {
                        continue;
                    }
                    byte[] png = ReadArt(v.Art);
                    if (png == null)
                    {
                        Log.Warn("cake art missing: " + v.Art + ".png; the " + v.Id + " cake uses Klei's cake");
                        continue;
                    }
                    Texture2D texture = new Texture2D(2, 2);
                    if (!LoadPng(texture, png))
                    {
                        Log.Warn("cake art unreadable: " + v.Art + ".png");
                        continue;
                    }
                    // A name of its own: KAnimBatch swaps an atlas for a streamed high-resolution texture of the same name.
                    texture.name = "dupelife_" + v.Art;
                    KAnimFile.Mod mod = new KAnimFile.Mod { anim = klei.animBytes, build = klei.buildBytes };
                    mod.textures.Add(texture);
                    ModUtil.AddKAnimMod(AnimName(v.Art), mod);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("CakeArt.Register", e);
            }
        }
    }
}
