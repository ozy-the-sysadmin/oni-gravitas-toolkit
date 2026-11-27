using System;
using System.Collections.Generic;
using PeterHan.PLib.UI;
using GravitasToolkit.Core;
using GravitasToolkit.Core.Ui;
using UnityEngine;

namespace GravitasToolkit.Features.Blueprints.Ui
{
    /// <summary>
    /// The Blueprints windows' own glyphs, drawn through <see cref="UiGlyphs"/>: new folder, import, sort, close, grip,
    /// check, undo, swap, warning, question and the Details card's facts. The game's own sprites are preferred wherever
    /// one exists (<see cref="BpIcons"/>).
    /// </summary>
    internal static class BpGlyphs
    {
        private static Sprite Make(string name, Action<UiGlyphs.Painter> paint) => UiGlyphs.Make("Bp" + name, paint);

        public static Sprite NewFolder => Make("NewFolder", p =>
        {
            p.Poly(1.3f, 1.5f, 3.5f, 5.5f, 3.5f, 7f, 5f, 14.5f, 5f, 14.5f, 13.5f, 1.5f, 13.5f, 1.5f, 3.5f);
            p.Line(8f, 7f, 8f, 12f, 1.4f);
            p.Line(5.5f, 9.5f, 10.5f, 9.5f, 1.4f);
        });

        public static Sprite Folder => Make("Folder", p =>
        {
            p.Poly(1.3f, 1.5f, 3.5f, 5.5f, 3.5f, 7f, 5f, 14.5f, 5f, 14.5f, 13.5f, 1.5f, 13.5f, 1.5f, 3.5f);
            p.Box(1.5f, 6.5f, 14.5f, 13.5f);
        });

        public static Sprite Import => Make("Import", p =>
        {
            p.Line(8f, 1.5f, 8f, 9.5f, 1.4f);
            p.Poly(1.4f, 5f, 6.5f, 8f, 9.5f, 11f, 6.5f);
            p.Poly(1.3f, 2f, 10.5f, 2f, 14f, 14f, 14f, 14f, 10.5f);
        });

        public static Sprite Sort => Make("Sort", p =>
        {
            p.Line(2f, 3.5f, 14f, 3.5f, 1.4f);
            p.Line(2f, 8f, 10f, 8f, 1.4f);
            p.Line(2f, 12.5f, 6f, 12.5f, 1.4f);
        });

        public static Sprite Close => Make("Close", p =>
        {
            p.Line(3.5f, 3.5f, 12.5f, 12.5f, 2f);
            p.Line(12.5f, 3.5f, 3.5f, 12.5f, 2f);
        });

        public static Sprite Grip => Make("Grip", p =>
        {
            p.Line(15f, 7f, 7f, 15f, 1.2f);
            p.Line(15f, 10.5f, 10.5f, 15f, 1.2f);
            p.Line(15f, 14f, 14f, 15f, 1.2f);
        });

        public static Sprite Check => Make("Check", p => p.Poly(2f, 3f, 8.5f, 6.5f, 12f, 13f, 4f));

        public static Sprite Undo => Make("Undo", p =>
        {
            p.Poly(1.5f, 4f, 5f, 10f, 5f, 12.5f, 6f, 13.5f, 8.5f, 12.5f, 11f, 10f, 12f, 6f, 12f);
            p.Poly(1.5f, 6.5f, 2.5f, 4f, 5f, 6.5f, 7.5f);
        });

        public static Sprite Swap => Make("Swap", p =>
        {
            p.Line(2f, 5f, 13f, 5f, 1.3f);
            p.Poly(1.3f, 10.5f, 2.5f, 13f, 5f, 10.5f, 7.5f);
            p.Line(14f, 11f, 3f, 11f, 1.3f);
            p.Poly(1.3f, 5.5f, 8.5f, 3f, 11f, 5.5f, 13.5f);
        });

        public static Sprite Warning => Make("Warning", p =>
        {
            p.Triangle(8f, 1f, 15.5f, 14.5f, 0.5f, 14.5f);
        });

        public static Sprite Question => Make("Question", p =>
        {
            p.Poly(1.8f, 5f, 5.5f, 5.5f, 3.5f, 8f, 2.5f, 10.5f, 3.5f, 11f, 5.5f, 10f, 7.5f, 8f, 8.5f, 8f, 10.5f);
            p.Disc(8f, 13.5f, 1.2f);
        });

        // Fact glyphs of the Details card.
        public static Sprite FactSize => Make("FactSize", p => p.Poly(1.6f, 2.5f, 2.5f, 13.5f, 2.5f, 13.5f, 13.5f, 2.5f, 13.5f, 2.5f, 2.5f));

        public static Sprite FactParts => Make("FactParts", p =>
        {
            p.Box(1.5f, 1.5f, 7f, 7f);
            p.Box(9f, 1.5f, 14.5f, 7f);
            p.Box(1.5f, 9f, 7f, 14.5f);
            p.Box(9f, 9f, 14.5f, 14.5f);
        });

        public static Sprite FactWho => Make("FactWho", p =>
        {
            p.Disc(8f, 4.8f, 3.2f);
            p.Disc(8f, 16f, 6.5f);
        });

        public static Sprite FactAsteroid => Make("FactAsteroid", p =>
        {
            p.Ring(8f, 8f, 6f, 1.6f);
            p.Disc(6f, 6.5f, 1.3f);
            p.Disc(10f, 10f, 1.1f);
        });

        public static Sprite FactWhen => Make("FactWhen", p =>
        {
            p.Ring(8f, 8f, 6f, 1.6f);
            p.Poly(1.6f, 8f, 4.5f, 8f, 8f, 10.5f, 9.8f);
        });
    }

    /// <summary>
    /// The game's own sprites by name, each with a fallback chain ending in one of our glyphs, so a missing name never
    /// leaves a hole. Names that did not resolve are logged once in one line (<see cref="ReportMissing"/>).
    /// </summary>
    internal static class BpIcons
    {
        private static readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>();
        private static readonly HashSet<string> missing = new HashSet<string>();
        private static readonly HashSet<string> reported = new HashSet<string>();

        public static Sprite Blueprint => Game("icon_display_screen_blueprint|SupplyClosetIcons_Blueprint|SupplyClosetIcon_Blueprints", BpGlyphs.FactSize);

        public static Sprite Folder => Game("icon_folder", BpGlyphs.Folder);

        public static Sprite ZoomIn => Game("zoom_in", UiGlyphs.Search);

        public static Sprite ZoomOut => Game("zoom_out", UiGlyphs.Search);

        public static Sprite Lock => Game("lock", BpGlyphs.Warning);

        /// <summary>A sprite from Assets.Sprites (or a loaded sprite asset of that name); the first that resolves.</summary>
        public static Sprite Game(string names, Sprite fallback)
        {
            if (cache.TryGetValue(names, out Sprite cached) && cached != null)
            {
                return cached;
            }
            Sprite found = null;
            foreach (string raw in names.Split('|'))
            {
                string name = raw.Trim();
                try
                {
                    found = Assets.GetSprite(name);
                    if (found == null)
                    {
                        found = PUITuning.Images.GetSpriteByName(name);
                    }
                }
                catch (Exception)
                {
                    found = null;
                }
                if (found != null)
                {
                    break;
                }
                missing.Add(name);
            }
            found = found ?? fallback;
            cache[names] = found;
            return found;
        }

        /// <summary>A building's build-menu icon (Def.GetUISprite), or null when it has none.</summary>
        public static Sprite Building(BuildingDef def, out Color tint)
        {
            tint = Color.white;
            if (def == null)
            {
                return null;
            }
            try
            {
                Sprite sprite = def.GetUISprite();
                if (sprite != null && sprite != Assets.GetSprite("unknown"))
                {
                    return sprite;
                }
            }
            catch (Exception)
            {
                // Some mod buildings throw from their anim lookup: show no icon.
            }
            return null;
        }

        /// <summary>The icon of a layer: the overlay sprite named by the layer, or a building icon (Tiles, Background).</summary>
        public static Sprite Layer(BlueprintLayer layer)
        {
            string key = "layer:" + (int)layer;
            if (cache.TryGetValue(key, out Sprite cached) && cached != null)
            {
                return cached;
            }
            Sprite sprite = null;
            string spriteName = BlueprintLayers.IconSprite(layer);
            if (spriteName != null)
            {
                sprite = Game(spriteName, null);
            }
            if (sprite == null)
            {
                string building = BlueprintLayers.IconBuilding(layer);
                if (building != null)
                {
                    sprite = Building(BlueprintGame.Def(building), out Color _);
                }
            }
            sprite = sprite ?? UiGlyphs.Square;
            cache[key] = sprite;
            return sprite;
        }

        public static void ReportMissing()
        {
            List<string> fresh = null;
            foreach (string name in missing)
            {
                if (reported.Add(name))
                {
                    (fresh ?? (fresh = new List<string>())).Add(name);
                }
            }
            missing.Clear();
            if (fresh != null)
            {
                Log.Warn("Blueprints: sprites not found, a fallback was used: " + string.Join(", ", fresh.ToArray()));
            }
        }
    }
}
