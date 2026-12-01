using System;
using System.Collections.Generic;
using System.IO;
using Database;
using KMod;
using Directory = System.IO.Directory;
using GravitasToolkit.Core;

namespace GravitasToolkit.Features
{
    /// <summary>
    /// Finds the enabled content mods, registers their hairstyles, then their personalities. Runs once, at the end
    /// of Db.Initialize: the game has loaded every enabled mod's anims by then (Assets.LoadAnims, before the Db) and
    /// built the accessory slots, and nothing has read the personality list yet.
    ///
    /// Format (Dupery's, read from its documentation and the published example content mod):
    ///  - <c>personalities.json</c> in the mod's content root marks a content mod. Any file whose name ends with
    ///    "personalities.json", any case, is accepted, an exact name first.
    ///  - Anims are in <c>anim/&lt;any&gt;/&lt;name&gt;/</c> as for any mod; the game loads them as <c>&lt;name&gt;_kanim</c>.
    ///    If <c>anim/dupery_anims</c> exists, only the anims under it are read (Dupery Fixed's rule).
    ///  - Build symbols named <c>hair_&lt;x&gt;</c> are hairstyles and <c>hat_hair_&lt;x&gt;</c> the same hair under a hat.
    ///    The accessory id is the symbol name, as in Dupery, so saves made with Dupery resolve to the same ids.
    /// </summary>
    internal static class HairstyleContentLoader
    {
        internal const string HairPrefix = "hair_";
        internal const string HatHairPrefix = "hat_hair_";
        internal const string HatPrefix = "hat_";

        private const string PersonalitiesFileName = "personalities.json";
        private const string AnimFolder = "anim";
        private const string DuperyOnlyAnimFolder = "dupery_anims";

        /// <summary>A registered personality, whether its JSON lets the Printing Pod offer it, and whether it comes
        /// from this mod's own pack (Extra Duplicants) rather than another mod.</summary>
        private struct Registered
        {
            public Personality Personality;
            public bool Printable;
            public bool BuiltIn;
        }

        private static bool externalLoaded, builtInLoaded;

        private struct SymbolSource
        {
            public string Id;
            public KAnimFile Anim;
            public KAnim.Build.Symbol Symbol;
            public ContentPack Pack;
        }

        private static readonly List<Registered> registered = new List<Registered>();

        /// <summary>Personalities whose hair is named by id. Keyed by reference: Personality has no equality override.</summary>
        private static readonly Dictionary<Personality, HashedString> hairOverrides = new Dictionary<Personality, HashedString>();

        /// <summary>Hairstyles this feature registered, for the log and the tests.</summary>
        internal static readonly List<Accessory> Hairstyles = new List<Accessory>();

        internal static IReadOnlyList<ContentPack> Packs { get; private set; } = Array.Empty<ContentPack>();

        internal static bool IsContentPersonality(Personality personality)
        {
            for (int i = 0; i < registered.Count; i++)
            {
                if (registered[i].Personality == personality)
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>One of this mod's own personalities (Extra Duplicants).</summary>
        internal static bool IsBuiltIn(Personality personality)
        {
            for (int i = 0; i < registered.Count; i++)
            {
                if (registered[i].Personality == personality)
                {
                    return registered[i].BuiltIn;
                }
            }
            return false;
        }

        internal static bool TryGetHairOverride(Personality personality, out HashedString hair)
        {
            if (hairOverrides.Count == 0)
            {
                hair = default;
                return false;
            }
            return hairOverrides.TryGetValue(personality, out hair);
        }

        /// <summary>Offers the other mods' personalities for new Duplicants, or hides them (they stay registered).</summary>
        internal static void SetOffered(bool offered)
        {
            SetOffered(offered, builtIn: false);
        }

        /// <summary>Offers this mod's own personalities (Extra Duplicants), or hides them (they stay registered).</summary>
        internal static void SetBuiltInOffered(bool offered)
        {
            SetOffered(offered, builtIn: true);
        }

        private static void SetOffered(bool offered, bool builtIn)
        {
            foreach (Registered entry in registered)
            {
                if (entry.BuiltIn == builtIn)
                {
                    entry.Personality.Disabled = !(offered && entry.Printable);
                }
            }
        }

        /// <summary>The other enabled mods' content, once per process.</summary>
        internal static void LoadAll()
        {
            if (externalLoaded)
            {
                // Db.Initialize runs once per process; never register twice.
                return;
            }
            externalLoaded = true;
            List<ContentPack> packs = FindPacks();
            Packs = packs;
            Load(packs, builtIn: false);
        }

        /// <summary>
        /// This mod's own pack (Extra Duplicants): its anims under <paramref name="root"/>\anim and the personalities
        /// in <paramref name="file"/>, a name Dupery does not read (it reads any "*personalities.json").
        /// </summary>
        internal static ContentPack LoadBuiltIn(string title, string root, string file)
        {
            if (builtInLoaded)
            {
                return null;
            }
            builtInLoaded = true;
            var pack = new ContentPack(title, null, root, file, true);
            Load(new List<ContentPack> { pack }, builtIn: true);
            return pack;
        }

        private static void Load(List<ContentPack> packs, bool builtIn)
        {
            if (packs.Count == 0)
            {
                return;
            }
            RegisterHairstyles(packs);
            var personalities = new HairstyleContentPersonalities();
            foreach (ContentPack pack in packs)
            {
                foreach (HairstyleContentPersonalities.Result result in personalities.Read(pack))
                {
                    Db.Get().Personalities.Add(result.Personality);
                    AddStrings(result.Personality);
                    registered.Add(new Registered { Personality = result.Personality, Printable = result.Printable, BuiltIn = builtIn });
                    if (result.HairOverride.IsValid)
                    {
                        hairOverrides[result.Personality] = result.HairOverride;
                    }
                    pack.PersonalityCount++;
                }
            }
            foreach (ContentPack pack in packs)
            {
                pack.ReportProblems();
                Log.Info("Duplicant content mod '" + pack.Title + "': " + pack.HairstyleCount + " hairstyle(s), "
                    + pack.PersonalityCount + " personality(ies)");
            }
        }

        /// <summary>
        /// The Duplicant's Bio tab reads the description from the string table by key
        /// (MinionPersonalityPanel: STRINGS.DUPLICANTS.PERSONALITIES.&lt;nameStringKey&gt;.DESC), not from the personality.
        /// </summary>
        private static void AddStrings(Personality personality)
        {
            string key = "STRINGS.DUPLICANTS.PERSONALITIES." + personality.nameStringKey.ToUpperInvariant();
            Strings.Add(key + ".NAME", personality.Name);
            Strings.Add(key + ".DESC", personality.unformattedDescription ?? string.Empty);
        }

        private static List<ContentPack> FindPacks()
        {
            var packs = new List<ContentPack>();
            List<Mod> mods = Global.Instance?.modManager?.mods;
            if (mods == null)
            {
                return packs;
            }
            foreach (Mod mod in mods)
            {
                if (mod == null || !mod.IsEnabledForActiveDlc() || mod.content_source == null)
                {
                    continue;
                }
                string root;
                try
                {
                    root = mod.ContentPath;
                }
                catch (Exception)
                {
                    continue;
                }
                string file = FindPersonalitiesFile(root);
                if (file != null)
                {
                    packs.Add(new ContentPack(mod.title ?? mod.staticID, mod.staticID, root, file,
                        (mod.loaded_content & Content.Animation) != 0));
                }
            }
            return packs;
        }

        private static string FindPersonalitiesFile(string root)
        {
            if (string.IsNullOrEmpty(root) || !Directory.Exists(root))
            {
                return null;
            }
            string exact = Path.Combine(root, PersonalitiesFileName);
            if (File.Exists(exact))
            {
                return exact;
            }
            // No search pattern: on Linux and macOS it would be case-sensitive.
            foreach (string path in Directory.GetFiles(root))
            {
                if (Path.GetFileName(path).EndsWith(PersonalitiesFileName, StringComparison.OrdinalIgnoreCase))
                {
                    return path;
                }
            }
            return null;
        }

        /// <summary>
        /// Hat hair first, then hair, across all packs, so a hairstyle is only added when its hat version exists:
        /// the game draws a hat by looking up "hat_" + the hair's symbol name and does not check the result
        /// (MinionIdentity.OnSpawn, CrewPortrait, FullBodyUIMinionWidget), so a hair without one would crash.
        /// </summary>
        private static void RegisterHairstyles(List<ContentPack> packs)
        {
            var hats = new List<SymbolSource>();
            var hairs = new List<SymbolSource>();
            foreach (ContentPack pack in packs)
            {
                if (!pack.AnimsLoaded)
                {
                    continue;
                }
                foreach (KAnimFile anim in FindAnims(pack))
                {
                    CollectSymbols(pack, anim, hats, hairs);
                }
            }
            AccessorySlots slots = Db.Get().AccessorySlots;
            foreach (SymbolSource hat in hats)
            {
                if (slots.HatHair.Lookup(hat.Id) != null)
                {
                    hat.Pack.Problem("'" + hat.Id + "' already exists, kept the first one");
                    continue;
                }
                AddAccessory(slots.HatHair, hat);
            }
            foreach (SymbolSource hair in hairs)
            {
                if (slots.Hair.Lookup(hair.Id) != null)
                {
                    hair.Pack.Problem("'" + hair.Id + "' already exists, kept the first one");
                    continue;
                }
                if (slots.HatHair.Lookup(HatPrefix + hair.Id) == null)
                {
                    hair.Pack.Problem("'" + hair.Id + "' has no '" + HatPrefix + hair.Id + "' symbol, skipped");
                    continue;
                }
                Hairstyles.Add(AddAccessory(slots.Hair, hair));
                hair.Pack.HairstyleCount++;
            }
        }

        /// <summary>The same steps as the game's AccessorySlot.AddAccessories, plus the database's resource table,
        /// which the game fills once at the end of Db.Initialize and save loading resolves accessories from.</summary>
        private static Accessory AddAccessory(AccessorySlot slot, SymbolSource source)
        {
            Db db = Db.Get();
            var accessory = new Accessory(source.Id, db.Accessories, slot, source.Anim.batchTag, source.Symbol, source.Anim);
            slot.accessories.Add(accessory);
            HashCache.Get().Add(accessory.IdHash.HashValue, accessory.Id);
            db.ResourceTable.Add(accessory);
            return accessory;
        }

        private static List<KAnimFile> FindAnims(ContentPack pack)
        {
            var anims = new List<KAnimFile>();
            string animDir = Path.Combine(pack.Root, AnimFolder);
            if (!Directory.Exists(animDir))
            {
                return anims;
            }
            string only = Path.Combine(animDir, DuperyOnlyAnimFolder);
            string[] groups = Directory.Exists(only) ? new[] { only } : Directory.GetDirectories(animDir);
            foreach (string group in groups)
            {
                foreach (string dir in Directory.GetDirectories(group))
                {
                    // The game's own naming (KMod.Mod.LoadAnimation). The table is shared by all mods, so check
                    // the anim really is a mod anim and not a game one of the same name.
                    string name = Path.GetFileName(dir) + "_kanim";
                    if (Assets.TryGetAnim(name, out KAnimFile anim) && Assets.ModLoadedKAnims.Contains(anim) && !anims.Contains(anim))
                    {
                        anims.Add(anim);
                    }
                }
            }
            return anims;
        }

        private static void CollectSymbols(ContentPack pack, KAnimFile anim, List<SymbolSource> hats, List<SymbolSource> hairs)
        {
            KAnim.Build build = anim.GetData()?.build;
            if (build?.symbols == null)
            {
                pack.Problem("anim '" + anim.name + "' has no build");
                return;
            }
            HashCache names = HashCache.Get();
            foreach (KAnim.Build.Symbol symbol in build.symbols)
            {
                // Lower case: the anim parser stores symbol names in the HashCache, which lower-cases them.
                string id = names.Get(symbol.hash);
                if (string.IsNullOrEmpty(id))
                {
                    continue;
                }
                var source = new SymbolSource { Id = id, Anim = anim, Symbol = symbol, Pack = pack };
                if (id.StartsWith(HatHairPrefix, StringComparison.Ordinal))
                {
                    hats.Add(source);
                }
                else if (id.StartsWith(HairPrefix, StringComparison.Ordinal))
                {
                    hairs.Add(source);
                }
            }
        }
    }

    /// <summary>One enabled content mod.</summary>
    internal sealed class ContentPack
    {
        private const int MaxProblemsListed = 8;

        private List<string> problems;

        public ContentPack(string title, string staticId, string root, string personalitiesFile, bool animsLoaded)
        {
            Title = title;
            StaticId = staticId;
            Root = root;
            PersonalitiesFile = personalitiesFile;
            AnimsLoaded = animsLoaded;
        }

        public string Title { get; }

        public string StaticId { get; }

        public string Root { get; }

        public string PersonalitiesFile { get; }

        public bool AnimsLoaded { get; }

        public int HairstyleCount { get; set; }

        public int PersonalityCount { get; set; }

        public void Problem(string what)
        {
            (problems ?? (problems = new List<string>())).Add(what);
        }

        /// <summary>One warning per content mod, however many entries were wrong.</summary>
        public void ReportProblems()
        {
            if (problems == null)
            {
                return;
            }
            int shown = Math.Min(problems.Count, MaxProblemsListed);
            string list = string.Join("; ", problems.GetRange(0, shown).ToArray());
            if (problems.Count > shown)
            {
                list += "; and " + (problems.Count - shown) + " more";
            }
            Log.Warn("Duplicant content mod '" + Title + "': " + list);
        }
    }
}
