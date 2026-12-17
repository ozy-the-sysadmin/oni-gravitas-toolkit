using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;
using Klei.CustomSettings;
using Newtonsoft.Json;
using GravitasToolkit.Core;

namespace GravitasToolkit.Features.NewColony
{
    /// <summary>
    /// The settings code: "GT1z." + base64url(deflate(JSON)) of the setup's choices only (seed-derived values
    /// are rebuilt by Refresh; settings only where they differ from the game's defaults). "GT1j." is the same
    /// without compression, used if deflate is not available. Also reads the game's own settings coordinate.
    /// </summary>
    internal static class ColonyCode
    {
        private const int Version = 1;
        private const string Prefix = "GT";

        private sealed class Dto
        {
            public int v;
            public string c;
            public int s;
            public int r;
            public List<AsteroidDto> a;
            public List<PoiDto> i;
            public List<int> x;
            public Dictionary<string, string> g;
            public Dictionary<string, string> m;
            public List<string> y;
            public bool rg;
            public bool rd;
            /// <summary>The Space sheet: star, eclipses, flares, hazard start, hazard cycle (absent: no star).</summary>
            public int[] sp;
            /// <summary>Sky variety with a star (absent: Vanilla).</summary>
            public int sv;
            /// <summary>Wormhole pairs with a star (absent: none).</summary>
            public int? wh;
        }

        private sealed class AsteroidDto
        {
            public string w;
            public int o;
            public bool st;
            public int[] h;
            /// <summary>The hex in h is where the asteroid lies, not a pin (it is outside its own rings).</summary>
            public bool n;
            public int z;
            public List<string> t;
            public List<string> se;
            public string su;
            public string ra;
            public string nl;
            public Dictionary<string, int> ga;
            public Dictionary<string, int> go;
            public int? gr;
            public List<string> l;
            public int? fl;
        }

        private sealed class PoiDto
        {
            public string t;
            public int o;
            public int[] h;
            /// <summary>The hex in h is where the point of interest lies, not a pin.</summary>
            public bool n;
            public float? c;
            public float? f;
        }

        private static readonly JsonSerializerSettings Settings = new JsonSerializerSettings
        {
            NullValueHandling = NullValueHandling.Ignore,
            DefaultValueHandling = DefaultValueHandling.Ignore,
        };

        public static string ToCode(ColonySetup setup)
        {
            Dto dto = new Dto { v = Version, c = setup.ClusterId, s = setup.Seed, rg = setup.RemoveGeothermal, rd = setup.RemoveDemolior };
            ProcGen.ClusterLayout layout = ColonyCatalog.Layout(setup.ClusterId);
            if (layout == null || setup.Radius != layout.numRings)
            {
                dto.r = setup.Radius;
            }
            bool ownComposition = layout != null && setup.Asteroids.Count == layout.worldPlacements.Count;
            dto.a = new List<AsteroidDto>();
            for (int k = 0; k < setup.Asteroids.Count; k++)
            {
                AsteroidSetup asteroid = setup.Asteroids[k];
                ownComposition &= asteroid.Source == k && !asteroid.WorldChosen;
                AsteroidDto a = new AsteroidDto
                {
                    w = asteroid.WorldChosen || asteroid.Source < 0 ? asteroid.World : null,
                    o = asteroid.Source,
                    st = asteroid.IsStart,
                    h = asteroid.Pinned || asteroid.OutsideOwnRings ? new[] { asteroid.Hex.R, asteroid.Hex.Q } : null,
                    n = !asteroid.Pinned && asteroid.OutsideOwnRings,
                    z = asteroid.SizePercent == 100 ? 0 : asteroid.SizePercent,
                    t = asteroid.TraitsChosen ? asteroid.Traits : null,
                    se = asteroid.Seasons,
                    su = asteroid.Sunlight,
                    ra = asteroid.Radiation,
                    nl = asteroid.NorthernLights,
                    ga = asteroid.Geysers.Added.Count > 0 ? asteroid.Geysers.Added : null,
                    go = asteroid.Geysers.Own.Count > 0 ? asteroid.Geysers.Own : null,
                    gr = asteroid.Geysers.Random,
                    l = asteroid.Landmarks,
                    fl = setup.Space.HasStar ? asteroid.Flares : null,
                };
                dto.a.Add(a);
            }
            if (ownComposition && dto.a.TrueForAll(a => a.h == null && a.z == 0 && a.t == null && a.se == null && a.su == null && a.ra == null
                && a.nl == null && a.ga == null && a.go == null && a.gr == null && a.l == null && a.fl == null))
            {
                dto.a = null;
            }
            foreach (PoiSetup poi in setup.Pois)
            {
                if (poi.Source >= 0 && !poi.Pinned && !poi.TypeChosen && poi.CapacityKg == null && poi.RefillCycles == null)
                {
                    continue;
                }
                dto.i = dto.i ?? new List<PoiDto>();
                dto.i.Add(new PoiDto
                {
                    t = poi.Source < 0 || poi.TypeChosen ? poi.Type : null,
                    o = poi.Source,
                    // Always the hex: one the seed does not place (added, or no longer seeded) lies only where it was.
                    h = new[] { poi.Hex.R, poi.Hex.Q },
                    n = !poi.Pinned,
                    c = poi.CapacityKg,
                    f = poi.RefillCycles,
                });
            }
            if (setup.RemovedPois.Count > 0)
            {
                dto.x = new List<int>(setup.RemovedPois);
                dto.x.Sort();
            }
            if (setup.Space.HasStar)
            {
                SpaceSetup sp = setup.Space;
                dto.sp = new[] { (int)sp.Star, sp.Eclipses, sp.Flares, sp.HazardStart, sp.HazardCycle };
                dto.sv = sp.SkyVariety;
            }
            if (setup.Space.HasStar)
            {
                dto.wh = setup.Space.Wormholes;
            }
            dto.g = Differences(setup.GameSettings, CustomGameSettings.Instance?.QualitySettings);
            dto.m = Differences(setup.Mixing, CustomGameSettings.Instance?.MixingSettings);
            dto.y = new List<string>(setup.Stories);
            dto.y.Sort(StringComparer.Ordinal);
            string json = JsonConvert.SerializeObject(dto, Settings);
            byte[] bytes = Encoding.UTF8.GetBytes(json);
            try
            {
                return Prefix + Version + "z." + Base64Url(Deflate(bytes));
            }
            catch (Exception e)
            {
                Log.WarnOnce("NewColony.Deflate", e);
                return Prefix + Version + "j." + Base64Url(bytes);
            }
        }

        private static Dictionary<string, string> Differences(Dictionary<string, string> values, Dictionary<string, SettingConfig> configs)
        {
            Dictionary<string, string> result = null;
            foreach (KeyValuePair<string, string> entry in values)
            {
                SettingConfig config = null;
                configs?.TryGetValue(entry.Key, out config);
                if (config != null && config.GetDefaultLevelId() == entry.Value)
                {
                    continue;
                }
                result = result ?? new Dictionary<string, string>();
                result[entry.Key] = entry.Value;
            }
            return result;
        }

        public static bool TryParse(string text, out ColonySetup setup, out string error)
        {
            setup = null;
            error = null;
            text = text?.Trim();
            if (string.IsNullOrEmpty(text))
            {
                error = ColonyText.CodeEmpty;
                return false;
            }
            if (!text.StartsWith(Prefix, StringComparison.Ordinal))
            {
                return TryParseGameCoordinate(text, out setup, out error);
            }
            try
            {
                int dot = text.IndexOf('.');
                if (dot < 4)
                {
                    error = ColonyText.CodeInvalid;
                    return false;
                }
                char kind = text[dot - 1];
                if (!int.TryParse(text.Substring(Prefix.Length, dot - 1 - Prefix.Length), out int version))
                {
                    error = ColonyText.CodeInvalid;
                    return false;
                }
                if (version > Version)
                {
                    error = string.Format(ColonyText.CodeVersionFormat, version);
                    return false;
                }
                byte[] bytes = FromBase64Url(text.Substring(dot + 1));
                if (kind == 'z')
                {
                    bytes = Inflate(bytes);
                }
                else if (kind != 'j')
                {
                    error = ColonyText.CodeInvalid;
                    return false;
                }
                Dto dto = JsonConvert.DeserializeObject<Dto>(Encoding.UTF8.GetString(bytes), Settings);
                if (dto == null)
                {
                    error = ColonyText.CodeInvalid;
                    return false;
                }
                return FromDto(dto, out setup, out error);
            }
            catch (Exception e)
            {
                Log.Info("NewColony: settings code not read: " + e.Message);
                error = ColonyText.CodeInvalid;
                return false;
            }
        }

        private static ColonySetup Defaults(string clusterId, int seed)
        {
            ColonySetup template = new ColonySetup();
            CustomGameSettings settings = CustomGameSettings.Instance;
            if (settings != null)
            {
                foreach (KeyValuePair<string, SettingConfig> entry in settings.QualitySettings)
                {
                    if (entry.Key != CustomGameSettingConfigs.ClusterLayout.id && entry.Key != CustomGameSettingConfigs.WorldgenSeed.id)
                    {
                        template.GameSettings[entry.Key] = entry.Value.GetDefaultLevelId();
                    }
                }
                foreach (KeyValuePair<string, SettingConfig> entry in settings.MixingSettings)
                {
                    template.Mixing[entry.Key] = entry.Value.GetDefaultLevelId();
                }
            }
            template.ClusterId = clusterId;
            template.Seed = seed;
            return template;
        }

        private static bool FromDto(Dto dto, out ColonySetup setup, out string error)
        {
            setup = null;
            error = null;
            if (ColonyCatalog.Layout(dto.c) == null)
            {
                error = string.Format(ColonyText.CodeClusterFormat, dto.c);
                return false;
            }
            ColonySetup template = Defaults(dto.c, dto.s);
            if (dto.g != null)
            {
                foreach (KeyValuePair<string, string> entry in dto.g)
                {
                    template.GameSettings[entry.Key] = entry.Value;
                }
            }
            if (dto.m != null)
            {
                Dictionary<string, SettingConfig> known = CustomGameSettings.Instance?.MixingSettings;
                foreach (KeyValuePair<string, string> entry in dto.m)
                {
                    // A remix of a mod (or option) that is not on here is left out: this game cannot generate it.
                    if (known == null || known.ContainsKey(entry.Key))
                    {
                        template.Mixing[entry.Key] = entry.Value;
                    }
                }
            }
            if (dto.y != null)
            {
                template.Stories.UnionWith(dto.y);
            }
            if (dto.sp != null && dto.sp.Length >= 5 && dto.sp[0] > 0 && dto.sp[0] <= (int)StarClass.Blue)
            {
                template.Space = new SpaceSetup
                {
                    Star = (StarClass)dto.sp[0],
                    Eclipses = Math.Max(0, Math.Min(3, dto.sp[1])),
                    Flares = Math.Max(0, Math.Min(3, dto.sp[2])),
                    HazardStart = Math.Max(0, Math.Min(2, dto.sp[3])),
                    HazardCycle = Math.Max(1, dto.sp[4]),
                    SkyVariety = Math.Max(0, Math.Min(2, dto.sv)),
                    Wormholes = Math.Max(0, Math.Min(2, dto.wh ?? 0)),
                };
            }
            setup = ColonyReader.Create(dto.c, dto.s, template);
            setup.RemoveGeothermal = dto.rg;
            setup.RemoveDemolior = dto.rd;
            // Absent: the cluster's own radius, even where the star's minimum (applied by Create) is larger.
            setup.Radius = dto.r > 0 ? dto.r : Math.Max(1, ColonyCatalog.Layout(dto.c).numRings);
            if (dto.a != null)
            {
                List<string> slotWorlds = new List<string>();
                foreach (AsteroidSetup own in setup.Asteroids)
                {
                    slotWorlds.Add(own.World);
                }
                setup.Asteroids.Clear();
                foreach (AsteroidDto a in dto.a)
                {
                    AsteroidSetup asteroid = new AsteroidSetup
                    {
                        Source = a.o,
                        World = a.w ?? (a.o >= 0 && a.o < slotWorlds.Count ? slotWorlds[a.o] : null),
                        WorldChosen = a.w != null,
                        IsStart = a.st,
                        Pinned = a.h != null && a.h.Length == 2 && !a.n,
                        SizePercent = a.z > 0 ? a.z : 100,
                        TraitsChosen = a.t != null,
                        Traits = a.t ?? new List<string>(),
                        Seasons = a.se,
                        Sunlight = a.su,
                        Radiation = a.ra,
                        NorthernLights = a.nl,
                        Landmarks = a.l,
                        Flares = a.fl,
                    };
                    if (a.h != null && a.h.Length == 2)
                    {
                        asteroid.Hex = new HexPos(a.h[0], a.h[1]);
                    }
                    asteroid.Geysers.Added = a.ga ?? new Dictionary<string, int>();
                    asteroid.Geysers.Own = a.go ?? new Dictionary<string, int>();
                    asteroid.Geysers.Random = a.gr;
                    if (asteroid.World != null)
                    {
                        setup.Asteroids.Add(asteroid);
                    }
                }
            }
            if (dto.x != null)
            {
                setup.RemovedPois.UnionWith(dto.x);
            }
            // Seeded points of interest edited in the code are matched below by source: the map the seed gives must be
            // the code's (radius, star, sky variety, asteroids, removals) before they are.
            ColonyReader.Refresh(setup);
            List<PoiSetup> unplaced = new List<PoiSetup>();
            if (dto.i != null)
            {
                foreach (PoiDto p in dto.i)
                {
                    bool hasHex = p.h != null && p.h.Length == 2;
                    PoiSetup poi = new PoiSetup
                    {
                        Source = p.o,
                        Type = p.t,
                        TypeChosen = p.t != null,
                        Pinned = hasHex && !p.n,
                        CapacityKg = p.c,
                        RefillCycles = p.f,
                    };
                    if (hasHex)
                    {
                        poi.Hex = new HexPos(p.h[0], p.h[1]);
                    }
                    int existing = poi.Source >= 0 ? setup.Pois.FindIndex(q => q.Source == poi.Source) : -1;
                    if (existing >= 0)
                    {
                        if (poi.Type == null)
                        {
                            poi.Type = setup.Pois[existing].Type;
                        }
                        setup.Pois[existing] = poi;
                    }
                    else if (poi.Type != null)
                    {
                        poi.Source = -1;
                        setup.Pois.Add(poi);
                        if (!hasHex)
                        {
                            unplaced.Add(poi);
                        }
                    }
                }
            }
            ColonyReader.Refresh(setup);
            if (unplaced.Count > 0)
            {
                Scatter(setup, unplaced);
                ColonyReader.Refresh(setup);
            }
            return true;
        }

        /// <summary>
        /// Codes written before every added point of interest carried its hex: those without one go on free hexes drawn
        /// from the seed (else they would all pile up around the centre).
        /// </summary>
        private static void Scatter(ColonySetup setup, List<PoiSetup> pois)
        {
            HashSet<HexPos> taken = ColonyReader.Taken(setup, -1, -1);
            foreach (PoiSetup poi in pois)
            {
                taken.Remove(poi.Hex);
            }
            List<HexPos> free = new List<HexPos>();
            int reach = setup.Radius - 1;
            for (int r = -reach; r <= reach; r++)
            {
                for (int q = -reach; q <= reach; q++)
                {
                    HexPos hex = new HexPos(r, q);
                    if (ColonyStarmap.OnMap(hex, setup.Radius) && !taken.Contains(hex))
                    {
                        free.Add(hex);
                    }
                }
            }
            System.Random random = new System.Random(unchecked(setup.Seed * 31 + 7));
            foreach (PoiSetup poi in pois)
            {
                if (free.Count == 0)
                {
                    return;
                }
                int at = random.Next(free.Count);
                poi.Hex = free[at];
                free[at] = free[free.Count - 1];
                free.RemoveAt(free.Count - 1);
            }
        }

        /// <summary>The game's own "PREFIX-seed-settings-stories-mixing" coordinate, decoded with the game's functions on a scratch copy of its settings.</summary>
        private static bool TryParseGameCoordinate(string text, out ColonySetup setup, out string error)
        {
            setup = null;
            error = ColonyText.CodeInvalid;
            CustomGameSettings settings = CustomGameSettings.Instance;
            string[] parts = CustomGameSettings.ParseSettingCoordinate(text);
            if (settings == null || parts.Length < 4 || parts.Length > 6 || !int.TryParse(parts[2], out int seed))
            {
                return false;
            }
            ProcGen.ClusterLayout layout = null;
            foreach (ProcGen.ClusterLayout candidate in ColonyCatalog.AvailableLayouts())
            {
                if (candidate.coordinatePrefix == parts[1])
                {
                    layout = candidate;
                }
            }
            if (layout == null)
            {
                error = string.Format(ColonyText.CodeClusterFormat, parts[1]);
                return false;
            }
            Dictionary<string, string> quality = new Dictionary<string, string>(settings.CurrentQualityLevelsBySetting);
            Dictionary<string, string> stories = new Dictionary<string, string>(settings.currentStoryLevelsBySetting);
            Dictionary<string, string> mixing = new Dictionary<string, string>(settings.CurrentMixingLevelsBySetting);
            CustomGameSettings.CustomGameMode mode = settings.customGameMode;
            ColonySetup template = Defaults(layout.filePath, seed);
            try
            {
                settings.ParseAndApplySettingsCode(parts[3]);
                settings.ParseAndApplyStoryTraitSettingsCode(parts.Length >= 5 ? parts[4] : "0");
                settings.ParseAndApplyMixingSettingsCode(parts.Length >= 6 ? parts[5] : "0");
                foreach (string id in new List<string>(template.GameSettings.Keys))
                {
                    if (settings.CurrentQualityLevelsBySetting.TryGetValue(id, out string level))
                    {
                        template.GameSettings[id] = level;
                    }
                }
                foreach (string id in new List<string>(template.Mixing.Keys))
                {
                    if (settings.CurrentMixingLevelsBySetting.TryGetValue(id, out string level))
                    {
                        template.Mixing[id] = level;
                    }
                }
                foreach (KeyValuePair<string, string> story in settings.currentStoryLevelsBySetting)
                {
                    if (story.Value == CustomGameSettings.STORY_GUARANTEED_LEVEL)
                    {
                        template.Stories.Add(story.Key);
                    }
                }
            }
            finally
            {
                Restore(settings.CurrentQualityLevelsBySetting, quality);
                Restore(settings.currentStoryLevelsBySetting, stories);
                Restore(settings.CurrentMixingLevelsBySetting, mixing);
                settings.customGameMode = mode;
            }
            setup = ColonyReader.Create(layout.filePath, seed, template);
            error = null;
            return true;
        }

        private static void Restore(Dictionary<string, string> target, Dictionary<string, string> saved)
        {
            target.Clear();
            foreach (KeyValuePair<string, string> entry in saved)
            {
                target[entry.Key] = entry.Value;
            }
        }

        private static byte[] Deflate(byte[] data)
        {
            using (MemoryStream output = new MemoryStream())
            {
                using (DeflateStream deflate = new DeflateStream(output, CompressionMode.Compress))
                {
                    deflate.Write(data, 0, data.Length);
                }
                return output.ToArray();
            }
        }

        private static byte[] Inflate(byte[] data)
        {
            using (MemoryStream input = new MemoryStream(data))
            using (DeflateStream inflate = new DeflateStream(input, CompressionMode.Decompress))
            using (MemoryStream output = new MemoryStream())
            {
                inflate.CopyTo(output);
                return output.ToArray();
            }
        }

        private static string Base64Url(byte[] data)
        {
            return Convert.ToBase64String(data).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        }

        private static byte[] FromBase64Url(string text)
        {
            string base64 = text.Replace('-', '+').Replace('_', '/');
            switch (base64.Length % 4)
            {
                case 2:
                    base64 += "==";
                    break;
                case 3:
                    base64 += "=";
                    break;
            }
            return Convert.FromBase64String(base64);
        }
    }
}
