using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Database;
using Newtonsoft.Json.Linq;
using PeterHan.PLib.UI;
using UnityEngine;

namespace GravitasToolkit.Features
{
    /// <summary>
    /// Turns a content mod's personalities.json into game Personalities. The file is a JSON object whose keys are
    /// personality ids (the Duplicant's name key, upper-cased) and whose values hold Dupery's fields: Name,
    /// Description ("{0}" is the Duplicant's name), Gender, PersonalityType, StressTrait, JoyTrait, StickerType,
    /// CongenitalTrait, Model, Printable, StartingMinion, and the appearance numbers HeadShape, Mouth, Eyes, Hair,
    /// Body, Neck, Belt, Cuff, Foot, Hand, Pelvis, Leg, ArmSkin, LegSkin, SpeechMouth (numbers or numeric strings).
    /// Hair may also be a hairstyle id such as "hair_cassidy". Field names are matched in any case.
    ///
    /// Every value is checked against what the game has, because the game trusts personalities: an unknown trait
    /// goes through Db.traits.Get (an error log, which the game shows as a crash) and an unknown accessory number
    /// leaves a Duplicant without that part (no hair crashes MinionIdentity.OnSpawn). A bad value is replaced by a
    /// valid default and reported in the content mod's warning; the rest of the entry is kept.
    /// Not supported: Randomize (fields left out get fixed defaults instead of random ones), custom accessories in
    /// slots other than hair (Dupery Fixed allows custom head shapes, eyes, mouths and bodies; those need anims the
    /// game looks up by name elsewhere), and models other than standard and Bionic Duplicants.
    /// </summary>
    internal sealed class HairstyleContentPersonalities
    {
        internal struct Result
        {
            public Personality Personality;
            public bool Printable;
            /// <summary>Valid when the hairstyle is named by id and the personality's number is only a fallback.</summary>
            public HashedString HairOverride;
        }

        private const string DreamIconFolder = "dreamicons";
        private const string DreamIconPrefix = "dreamicon_";
        private const string StringsFolder = "strings";
        private const string StickerBomberTrait = "StickerBomber";
        private const string NoTrait = "None";
        private const string DefaultGender = "NB";
        private const string DefaultSticker = "sticker";
        private const string ModelStandard = "Minion";
        private const string ModelBionic = "BionicMinion";
        /// <summary>Dupery's default for an appearance number left out.</summary>
        private const int DefaultPart = 1;

        private static readonly string[] Genders = { "FEMALE", "MALE", "NB" };

        private readonly AccessorySlots slots;
        private readonly Database.Personalities personalities;
        private readonly ModifierSet.TraitSet traits;
        private readonly KAnim.Build headSwap;

        /// <summary>Values the base game's own personalities use; anything else has no anims behind it.</summary>
        private readonly HashSet<int> speechMouths = new HashSet<int>();
        private readonly List<string> stickerTypes = new List<string>();

        /// <summary>The first base-game personality of each model, for the fields a content mod leaves out.</summary>
        private readonly Personality standardTemplate;
        private readonly Personality bionicTemplate;

        private readonly HashSet<string> seenIds = new HashSet<string>(StringComparer.Ordinal);

        public HairstyleContentPersonalities()
        {
            Db db = Db.Get();
            slots = db.AccessorySlots;
            personalities = db.Personalities;
            traits = db.traits;
            headSwap = Assets.TryGetAnim("head_swap_kanim", out KAnimFile head) ? head.GetData()?.build : null;
            foreach (Personality p in personalities.resources)
            {
                if (p.speech_mouth > 0)
                {
                    speechMouths.Add(p.speech_mouth);
                }
                if (!string.IsNullOrEmpty(p.stickerType) && !stickerTypes.Contains(p.stickerType))
                {
                    stickerTypes.Add(p.stickerType);
                }
                if (standardTemplate == null && p.model == GameTags.Minions.Models.Standard)
                {
                    standardTemplate = p;
                }
                if (bionicTemplate == null && p.model == GameTags.Minions.Models.Bionic)
                {
                    bionicTemplate = p;
                }
            }
        }

        public List<Result> Read(ContentPack pack)
        {
            var results = new List<Result>();
            JObject root;
            try
            {
                root = JObject.Parse(File.ReadAllText(pack.PersonalitiesFile));
            }
            catch (Exception e)
            {
                pack.Problem("cannot read " + Path.GetFileName(pack.PersonalitiesFile) + " (" + e.Message + "), no personalities loaded");
                return results;
            }
            Dictionary<string, string> translations = LoadTranslations(pack);
            Dictionary<string, string> dreamIcons = IndexDreamIcons(pack.Root);
            foreach (JProperty property in root.Properties())
            {
                try
                {
                    if (!(property.Value is JObject entry))
                    {
                        pack.Problem("'" + property.Name + "' is not an object, skipped");
                        continue;
                    }
                    if (TryRead(pack, property.Name, entry, translations, dreamIcons, out Result result))
                    {
                        results.Add(result);
                    }
                }
                catch (Exception e)
                {
                    pack.Problem("'" + property.Name + "' could not be read (" + e.Message + "), skipped");
                }
            }
            return results;
        }

        private bool TryRead(ContentPack pack, string key, JObject entry, Dictionary<string, string> translations,
            Dictionary<string, string> dreamIcons, out Result result)
        {
            result = default;
            string id = key.Trim().ToUpperInvariant();
            if (id.Length == 0)
            {
                pack.Problem("a personality has an empty id, skipped");
                return false;
            }
            if (!seenIds.Add(id) || personalities.TryGet(id) != null)
            {
                pack.Problem("personality '" + id + "' already exists, skipped");
                return false;
            }

            Tag model;
            string requiredDlc = string.Empty;
            Personality template;
            string modelText = Text(entry, "Model");
            if (modelText == null || modelText.Equals(ModelStandard, StringComparison.OrdinalIgnoreCase))
            {
                model = GameTags.Minions.Models.Standard;
                template = standardTemplate;
            }
            else if (modelText.Equals(ModelBionic, StringComparison.OrdinalIgnoreCase))
            {
                if (!DlcManager.IsContentSubscribed(DlcManager.DLC3_ID))
                {
                    // Not an error: the game skips its own Bionic personalities the same way.
                    return false;
                }
                model = GameTags.Minions.Models.Bionic;
                template = bionicTemplate;
                requiredDlc = DlcManager.DLC3_ID;
            }
            else
            {
                pack.Problem("'" + id + "': model '" + modelText + "' is not supported, skipped");
                return false;
            }
            if (template == null)
            {
                return false;
            }

            if (Bool(entry, "Randomize", false))
            {
                pack.Problem("'" + id + "': Randomize is not supported, fields left out use fixed defaults");
            }

            string name = Translated(translations, id + ".NAME") ?? Text(entry, "Name") ?? DefaultName(id);
            string description = Translated(translations, id + ".DESCRIPTION") ?? Text(entry, "Description") ?? string.Empty;

            string gender = (Text(entry, "Gender") ?? DefaultGender).ToUpperInvariant();
            if (Array.IndexOf(Genders, gender) < 0)
            {
                pack.Problem("'" + id + "': unknown Gender '" + gender + "', used " + DefaultGender);
                gender = DefaultGender;
            }
            string personalityType = Text(entry, "PersonalityType") ?? template.personalityType;
            string stress = TraitOr(pack, id, entry, "StressTrait", template.stresstrait);
            string joy = TraitOr(pack, id, entry, "JoyTrait", template.joyTrait);
            string congenital = Text(entry, "CongenitalTrait") ?? NoTrait;
            if (congenital != NoTrait && traits.TryGet(congenital) == null)
            {
                pack.Problem("'" + id + "': unknown CongenitalTrait '" + congenital + "', left out");
                congenital = NoTrait;
            }
            string sticker = string.Empty;
            if (joy == StickerBomberTrait)
            {
                string fallback = stickerTypes.Count > 0 ? stickerTypes[0] : DefaultSticker;
                sticker = Text(entry, "StickerType") ?? fallback;
                int known = stickerTypes.FindIndex(s => s.Equals(sticker, StringComparison.OrdinalIgnoreCase));
                if (known < 0 && stickerTypes.Count > 0)
                {
                    pack.Problem("'" + id + "': unknown StickerType '" + sticker + "', used " + fallback);
                    sticker = fallback;
                }
                else if (known >= 0)
                {
                    sticker = stickerTypes[known];
                }
            }

            int headShape = Part(pack, id, entry, "HeadShape", slots.HeadShape, "headshape_", DefaultPart, template.headShape);
            int mouth = Part(pack, id, entry, "Mouth", slots.Mouth, "mouth_", headShape, template.mouth);
            if (!HasCheek(mouth))
            {
                // MinionIdentity.OnSpawn draws the cheeks from head_swap's "cheek_" symbol of the same number.
                pack.Problem("'" + id + "': mouth " + mouth + " has no matching cheeks, used " + template.mouth);
                mouth = template.mouth;
            }
            int eyes = Part(pack, id, entry, "Eyes", slots.Eyes, "eyes_", DefaultPart, template.eyes);
            int body = Part(pack, id, entry, "Body", slots.Body, "torso_", DefaultPart, template.body);
            int neck = Part(pack, id, entry, "Neck", slots.Neck, "neck_", 0, 0);
            int belt = Part(pack, id, entry, "Belt", slots.Belt, "belt_", 0, 0);
            int cuff = Part(pack, id, entry, "Cuff", slots.Cuff, "cuff_", 0, 0);
            int foot = Part(pack, id, entry, "Foot", slots.Foot, "foot_", 0, 0);
            int hand = Part(pack, id, entry, "Hand", slots.Hand, "hand_paint_", 0, 0);
            int pelvis = Part(pack, id, entry, "Pelvis", slots.Pelvis, "pelvis_", 0, 0);
            int leg = Part(pack, id, entry, "Leg", slots.Leg, "leg_", 0, 0);
            int armSkin = Part(pack, id, entry, "ArmSkin", slots.ArmLowerSkin, "arm_lower_", 0, 0);
            if (armSkin != 0 && slots.ArmUpperSkin.Lookup("arm_upper_" + Number(armSkin)) == null)
            {
                armSkin = 0;
            }
            int legSkin = Part(pack, id, entry, "LegSkin", slots.LegSkin, "leg_skin_", 0, 0);
            int speechMouth = 0;
            if (TryInt(Field(entry, "SpeechMouth"), out int speech) && speech != 0)
            {
                if (speechMouths.Contains(speech))
                {
                    speechMouth = speech;
                }
                else
                {
                    pack.Problem("'" + id + "': SpeechMouth " + speech + " has no talking anims, left out");
                }
            }
            int hair = ReadHair(pack, id, entry, template.hair, out HashedString hairOverride);

            var personality = new Personality(id, name, gender, personalityType, stress, joy, sticker, congenital,
                headShape, mouth, neck, eyes, hair, body, belt, cuff, foot, hand, pelvis, leg, armSkin, legSkin,
                description, Bool(entry, "StartingMinion", true), string.Empty, model, speechMouth)
            {
                requiredDlcId = requiredDlc,
            };
            RegisterDreamIcon(pack, id, dreamIcons);
            result = new Result
            {
                Personality = personality,
                Printable = Bool(entry, "Printable", true),
                HairOverride = hairOverride,
            };
            return true;
        }

        /// <summary>A number, a numeric string, or (for hair only) a hairstyle id with or without "hair_".</summary>
        private int ReadHair(ContentPack pack, string id, JObject entry, int templateHair, out HashedString hairOverride)
        {
            hairOverride = default;
            int fallback = HairExists(BaseHairId(DefaultPart)) ? DefaultPart : templateHair;
            JToken token = Field(entry, "Hair");
            if (token == null || token.Type == JTokenType.Null)
            {
                return fallback;
            }
            if (TryInt(token, out int number))
            {
                if (HairExists(BaseHairId(number)))
                {
                    return number;
                }
                pack.Problem("'" + id + "': hairstyle " + number + " does not exist, used " + fallback);
                return fallback;
            }
            string hairId = token.ToString().Trim().ToLowerInvariant();
            if (!hairId.StartsWith(HairstyleContentLoader.HairPrefix, StringComparison.Ordinal))
            {
                hairId = HairstyleContentLoader.HairPrefix + hairId;
            }
            if (!HairExists(hairId))
            {
                pack.Problem("'" + id + "': hairstyle '" + hairId + "' is not loaded, used " + fallback);
                return fallback;
            }
            // A base hairstyle written as an id ("hair_005") is kept as a plain number.
            if (int.TryParse(hairId.Substring(HairstyleContentLoader.HairPrefix.Length), NumberStyles.None, CultureInfo.InvariantCulture, out number)
                && BaseHairId(number) == hairId)
            {
                return number;
            }
            hairOverride = new HashedString(hairId);
            return fallback;
        }

        private static string BaseHairId(int number) => HairstyleContentLoader.HairPrefix + Number(number);

        private bool HairExists(string hairId)
        {
            return slots.Hair.Lookup(hairId) != null && slots.HatHair.Lookup(HairstyleContentLoader.HatPrefix + hairId) != null;
        }

        private bool HasCheek(int mouth)
        {
            return headSwap == null || headSwap.GetSymbol(new KAnimHashedString("cheek_" + Number(mouth))) != null;
        }

        /// <summary>
        /// An appearance number that must name an existing accessory in the slot (prefix + 3 digits, as
        /// MinionStartingStats.CreateBodyData builds it). Left out: <paramref name="absent"/>. Invalid: reported and
        /// <paramref name="invalid"/>. 0 means "the base part" for the optional slots and is always accepted there.
        /// </summary>
        private int Part(ContentPack pack, string id, JObject entry, string field, AccessorySlot slot, string prefix, int absent, int invalid)
        {
            // Optional slots use 0 for "the base part" (CreateBodyData then builds the plain symbol name).
            bool optional = absent == 0;
            JToken token = Field(entry, field);
            if (token == null || token.Type == JTokenType.Null)
            {
                return Valid(slot, prefix, absent, optional) ? absent : invalid;
            }
            if (!TryInt(token, out int number))
            {
                pack.Problem("'" + id + "': " + field + " '" + token + "' is not a number (custom " + field + " is not supported), used the default");
                return invalid;
            }
            if (Valid(slot, prefix, number, optional))
            {
                return number;
            }
            pack.Problem("'" + id + "': " + field + " " + number + " does not exist, used the default");
            return invalid;
        }

        private static bool Valid(AccessorySlot slot, string prefix, int number, bool optional)
        {
            return number == 0 ? optional : number > 0 && slot.Lookup(prefix + Number(number)) != null;
        }

        private static string Number(int number) => number.ToString("000", CultureInfo.InvariantCulture);

        private string TraitOr(ContentPack pack, string id, JObject entry, string field, string fallback)
        {
            string trait = Text(entry, field);
            if (trait == null)
            {
                return fallback;
            }
            if (traits.TryGet(trait) == null)
            {
                pack.Problem("'" + id + "': unknown " + field + " '" + trait + "', used " + fallback);
                return fallback;
            }
            return trait;
        }

        private static string DefaultName(string id)
        {
            return id.Substring(0, 1) + id.Substring(1).ToLowerInvariant();
        }

        private static JToken Field(JObject entry, string name)
        {
            return entry.GetValue(name, StringComparison.OrdinalIgnoreCase);
        }

        private static string Text(JObject entry, string name)
        {
            JToken token = Field(entry, name);
            if (token == null || token.Type == JTokenType.Null)
            {
                return null;
            }
            string text = token.ToString().Trim();
            return text.Length == 0 ? null : text;
        }

        private static bool Bool(JObject entry, string name, bool absent)
        {
            JToken token = Field(entry, name);
            if (token == null)
            {
                return absent;
            }
            if (token.Type == JTokenType.Boolean)
            {
                return (bool)token;
            }
            return bool.TryParse(token.ToString().Trim(), out bool value) ? value : absent;
        }

        private static bool TryInt(JToken token, out int value)
        {
            value = 0;
            if (token == null)
            {
                return false;
            }
            if (token.Type == JTokenType.Integer)
            {
                value = (int)token;
                return true;
            }
            return token.Type == JTokenType.String
                && int.TryParse(token.ToString().Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out value);
        }

        private static string Translated(Dictionary<string, string> translations, string key)
        {
            return translations != null && translations.TryGetValue(key, out string text) && !string.IsNullOrEmpty(text) ? text : null;
        }

        /// <summary>
        /// The content mod's own .po file for the game's language, keyed "&lt;ID&gt;.NAME" / "&lt;ID&gt;.DESCRIPTION" as in
        /// Dupery's template. The game loads a mod's strings folder too, but only into its own LocString fields, so
        /// these keys would otherwise be ignored.
        /// </summary>
        private static Dictionary<string, string> LoadTranslations(ContentPack pack)
        {
            string code = Localization.GetLocale()?.Code;
            if (string.IsNullOrEmpty(code))
            {
                return null;
            }
            string dir = Path.Combine(pack.Root, StringsFolder);
            if (!Directory.Exists(dir))
            {
                return null;
            }
            string path = Path.Combine(dir, code + ".po");
            if (!File.Exists(path))
            {
                int cut = code.IndexOf('_');
                path = cut > 0 ? Path.Combine(dir, code.Substring(0, cut) + ".po") : null;
            }
            if (path == null || !File.Exists(path))
            {
                return null;
            }
            try
            {
                return Localization.LoadStringsFile(path, isTemplate: false);
            }
            catch (Exception e)
            {
                pack.Problem("cannot read " + Path.GetFileName(path) + " (" + e.Message + ")");
                return null;
            }
        }

        /// <summary>File name (lower case, no extension) to path, for the mod's dreamicons folder.</summary>
        private static Dictionary<string, string> IndexDreamIcons(string root)
        {
            string dir = Path.Combine(root, DreamIconFolder);
            if (!Directory.Exists(dir))
            {
                return null;
            }
            var index = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (string path in Directory.GetFiles(dir))
            {
                if (path.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
                {
                    index[Path.GetFileNameWithoutExtension(path).ToLowerInvariant()] = path;
                }
            }
            return index;
        }

        /// <summary>
        /// Personality.GetMiniIcon looks up the sprite "dreamIcon_" + the id in title case. Dupery Fixed content
        /// mods may ship one as dreamicons/dreamicon_&lt;id&gt;.png; without it the game's "unknown" sprite is used
        /// rather than none, which would draw an empty white box.
        /// </summary>
        private static void RegisterDreamIcon(ContentPack pack, string id, Dictionary<string, string> icons)
        {
            // Same casing as Personality.GetMiniIcon (culture ToLower included).
            string name = "dreamIcon_" + id[0] + id.Substring(1).ToLowerInvariant();
            HashedString key = new HashedString(name);
            if (Assets.Sprites == null || Assets.Sprites.ContainsKey(key))
            {
                return;
            }
            Sprite sprite = null;
            if (icons != null && icons.TryGetValue(DreamIconPrefix + id.ToLowerInvariant(), out string path))
            {
                try
                {
                    sprite = PUIUtils.LoadSpriteFile(path);
                    if (sprite != null)
                    {
                        // Repeating edges bleed a solid bottom row onto the top of the icon; Klei's atlas clamps.
                        sprite.texture.wrapMode = TextureWrapMode.Clamp;
                        sprite.name = name;
                    }
                }
                catch (Exception e)
                {
                    pack.Problem("cannot read " + Path.GetFileName(path) + " (" + e.Message + ")");
                }
            }
            if (sprite == null)
            {
                sprite = Assets.GetSprite("unknown");
            }
            if (sprite != null)
            {
                Assets.Sprites.Add(key, sprite);
            }
        }
    }
}
