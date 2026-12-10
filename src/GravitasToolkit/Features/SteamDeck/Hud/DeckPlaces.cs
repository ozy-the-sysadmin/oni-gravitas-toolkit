using System.Collections;
using System.Collections.Generic;
using System.IO;
using GravitasToolkit.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GravitasToolkit.Features.SteamDeck.Hud
{
    /// <summary>
    /// The places overview (L3), in the manner of a desktop's task view: over the dimmed world, a grid of the places the
    /// player keeps, the Printing Pod of the asteroid in view first, then the game's ten camera bookmarks (every asteroid),
    /// then a + tile while a bookmark is free. Each bookmark shows a picture of the world there (taken without the
    /// interface when it is stored, kept per colony in the mod's config folder), its number, the room at its centre and
    /// its asteroid. The stick or the D-pad moves the frame, A goes there, Y stores the current view (on a bookmark it
    /// replaces it), X removes the framed one, B or L3 closes. A finger taps a tile to go, its X badge to remove, the
    /// veil to close.
    /// </summary>
    internal sealed class DeckPlaces : IDeckMode
    {
        private const int Bookmarks = 10;
        private const int Columns = 4;
        private const float TileWidth = 262f;
        private const float PictureHeight = 164f;
        private const float LabelHeight = 30f;
        private const float GapX = 26f;
        private const float GapY = 22f;
        private const float GridTop = 96f;
        private const float FocusScale = 1.06f;
        private const int PictureWidthPx = 320;
        private const int PictureHeightPx = 200;
        private const float StickStep = 0.6f;
        private const float RepeatFirst = 0.3f;
        private const float RepeatNext = 0.14f;

        private static DeckPlaces open;
        /// <summary>Pictures already read, by file path (forgotten when the colony is left).</summary>
        private static readonly Dictionary<string, Texture2D> pictures = new Dictionary<string, Texture2D>();

        private sealed class Place
        {
            public int Slot = -1;
            public bool Pod, Add;
            public int World;
            public Vector3 Pos;
            public float Ortho;
            public Sprite Icon;
            public string Name, Where;
        }

        private readonly RectTransform layer;
        private readonly RectTransform grid;
        private readonly LocText subtitle;
        private readonly List<Place> places = new List<Place>();
        private readonly List<RectTransform> tiles = new List<RectTransform>();
        private int focus;
        private Vector2Int stickDir;
        private float nextStep;

        public static bool IsOpen => open != null && DeckInput.Mode == open;

        public static void Toggle()
        {
            if (IsOpen)
            {
                DeckInput.Open(null);
            }
            else if (DeckHud.Shown && !ModalScreens.AnyShown() && SaveGame.Instance != null)
            {
                DeckInput.Open(new DeckPlaces());
            }
        }

        public static void Forget()
        {
            open = null;
            foreach (Texture2D texture in pictures.Values)
            {
                if (texture != null)
                {
                    Object.Destroy(texture);
                }
            }
            pictures.Clear();
        }

        private DeckPlaces()
        {
            open = this;
            layer = UiKit.Fill(DeckHud.Root, "Places");
            Image veil = UiKit.Image(layer, new Color(14f / 255f, 16f / 255f, 24f / 255f, 0.82f), null, true);
            Tap(veil.rectTransform, () => DeckInput.Open(null));
            RectTransform head = Centred(layer, "Title", 26f, 600f, 34f);
            DeckLook.Text(head, DeckText.PLACES, true, 26, Color.white, true, TextAlignmentOptions.Center);
            subtitle = DeckLook.Text(Centred(layer, "World", 60f, 600f, 20f), string.Empty, false, 14, DeckLook.Grey, false, TextAlignmentOptions.Center);
            grid = Centred(layer, "Grid", GridTop, Columns * TileWidth + (Columns - 1) * GapX, 3 * (PictureHeight + LabelHeight + GapY));
            BuildHints();
            Rebuild(1);
        }

        private static RectTransform Centred(RectTransform parent, string name, float top, float w, float h)
        {
            RectTransform rt = UiKit.Rect(parent, name);
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = new Vector2(0f, -top);
            rt.sizeDelta = new Vector2(w, h);
            return rt;
        }

        private void BuildHints()
        {
            RectTransform hints = UiKit.Rect(layer, "Hints");
            hints.anchorMin = hints.anchorMax = hints.pivot = new Vector2(0.5f, 0f);
            hints.anchoredPosition = new Vector2(0f, 22f);
            hints.sizeDelta = new Vector2(760f, 28f);
            (global::Action, string)[] items =
            {
                (global::Action.MouseLeft, DeckText.PLACES_GO),
                (global::Action.BuildingCancel, DeckText.PLACES_STORE),
                (global::Action.Dig, DeckText.PLACES_REMOVE),
                (global::Action.MouseRight, DeckText.CLOSE),
            };
            float x = 0f;
            foreach ((global::Action action, string text) in items)
            {
                DeckLook.Badge(hints, action, x + 14f, 14f);
                LocText label = DeckLook.Text(DeckLook.Box(hints, "Hint", x + 32f, 2f, 160f, 24f), text, false, 15, DeckLook.Soft);
                x += 32f + label.preferredWidth + 30f;
            }
            float width = x - 30f;
            foreach (RectTransform child in hints)
            {
                child.anchoredPosition += new Vector2((hints.sizeDelta.x - width) / 2f, 0f);
            }
        }

        // ---- The places ----

        private static UserNavigation Navigation => SaveGame.Instance != null ? SaveGame.Instance.GetComponent<UserNavigation>() : null;

        private void Collect()
        {
            places.Clear();
            int active = ClusterManager.Instance.activeWorldId;
            foreach (Telepad pad in Components.Telepads.Items)
            {
                if (pad != null && pad.gameObject.GetMyWorldId() == active)
                {
                    places.Add(new Place
                    {
                        Pod = true,
                        World = active,
                        Pos = pad.transform.GetPosition(),
                        Icon = Def.GetUISprite(pad.gameObject)?.first,
                        Name = UiText.Plain(pad.GetProperName()),
                        Where = WorldName(active),
                    });
                    break;
                }
            }
            UserNavigation navigation = Navigation;
            bool free = false;
            for (int slot = 0; navigation != null && slot < Bookmarks && slot < navigation.hotkeyNavPoints.Count; slot++)
            {
                UserNavigation.NavPoint point = navigation.hotkeyNavPoints[slot];
                int cell = point.IsValid() ? Grid.PosToCell(point.pos) : Grid.InvalidCell;
                if (!Grid.IsValidCell(cell))
                {
                    free = true;
                    continue;
                }
                int world = Grid.WorldIdx[cell];
                places.Add(new Place
                {
                    Slot = slot,
                    World = world,
                    Pos = point.pos,
                    Ortho = point.orthoSize,
                    Name = RoomName(cell),
                    Where = WorldName(world),
                });
            }
            if (free)
            {
                places.Add(new Place { Add = true });
            }
            subtitle.text = WorldName(active);
        }

        private static string WorldName(int id)
        {
            WorldContainer world = ClusterManager.Instance.GetWorld(id);
            return world != null ? UiText.Plain(world.GetProperName()) : string.Empty;
        }

        /// <summary>The room at the centre of a place (the game's room types), or null outside any room.</summary>
        private static string RoomName(int cell)
        {
            CavityInfo cavity = Game.Instance != null && Game.Instance.roomProber != null ? Game.Instance.roomProber.GetCavityForCell(cell) : null;
            RoomType type = cavity?.room?.roomType;
            return type != null && type != Db.Get().RoomTypes.Neutral ? UiText.Plain(type.Name) : null;
        }

        private void Rebuild(int keep)
        {
            Collect();
            foreach (RectTransform tile in tiles)
            {
                Object.Destroy(tile.gameObject);
            }
            tiles.Clear();
            for (int i = 0; i < places.Count; i++)
            {
                tiles.Add(BuildTile(places[i], i));
            }
            focus = Mathf.Clamp(keep, 0, places.Count - 1);
            ShowFocus();
        }

        private RectTransform BuildTile(Place place, int index)
        {
            float x = index % Columns * (TileWidth + GapX), y = index / Columns * (PictureHeight + LabelHeight + GapY);
            RectTransform tile = DeckLook.Box(grid, "Place" + index, x, y, TileWidth, PictureHeight + LabelHeight);
            tile.pivot = new Vector2(0.5f, 0.5f);
            tile.anchoredPosition += new Vector2(TileWidth / 2f, -(PictureHeight + LabelHeight) / 2f);
            RectTransform picture = DeckLook.Box(tile, "Picture", 0f, 0f, TileWidth, PictureHeight);
            DeckLook.Plate(picture, place.Add ? new Color(1f, 1f, 1f, 0.05f) : DeckLook.PanelBack, true);
            Texture2D shot = place.Slot >= 0 ? Picture(place.Slot, place.Pos) : null;
            if (shot != null)
            {
                RawImage raw = UiKit.Rect(picture, "Shot").gameObject.AddComponent<RawImage>();
                UiKit.Stretch(raw.rectTransform);
                raw.texture = shot;
                raw.raycastTarget = false;
            }
            else if (place.Add)
            {
                DeckLook.Text(UiKit.Fill(picture, "Plus"), "+", true, 54, DeckLook.Grey, true, TextAlignmentOptions.Center);
            }
            else
            {
                Sprite icon = place.Icon ?? WorldIcon(place.World);
                if (icon != null)
                {
                    Image image = UiKit.Image(DeckLook.Box(picture, "Icon", TileWidth / 2f - 32f, PictureHeight / 2f - 40f, 64f, 64f), Color.white, icon);
                    image.preserveAspect = true;
                }
                if (!place.Pod)
                {
                    DeckLook.Text(DeckLook.Box(picture, "Old", 8f, PictureHeight - 26f, TileWidth - 16f, 20f), DeckText.PLACES_NO_PICTURE, false, 11,
                        DeckLook.Grey, false, TextAlignmentOptions.Center);
                }
            }
            Image frame = UiKit.Image(UiKit.Fill(picture, "Frame"), DeckLook.Grey4, UiGlyphs.Outline);
            frame.type = Image.Type.Sliced;
            frame.raycastTarget = false;
            // The label under the picture: the number on its plate, the room, the asteroid.
            float lx = 0f;
            if (place.Slot >= 0 || place.Pod)
            {
                RectTransform number = DeckLook.Box(tile, "Number", 0f, PictureHeight + 6f, 22f, 22f);
                DeckLook.Plate(number, DeckLook.BadgeFill);
                DeckLook.Text(UiKit.Fill(number, "Text"), place.Pod ? "⌂" : ((place.Slot + 1) % 10).ToString(), true, 13, Color.white, true,
                    TextAlignmentOptions.Center);
                lx = 30f;
            }
            string name = place.Add ? DeckText.PLACES_STORE : place.Name;
            if (name != null)
            {
                LocText text = DeckLook.Text(DeckLook.Box(tile, "Name", lx, PictureHeight + 5f, TileWidth - lx, 24f), name, false, 15, DeckLook.Soft);
                text.overflowMode = TextOverflowModes.Ellipsis;
                lx += Mathf.Min(text.preferredWidth, TileWidth - lx) + 6f;
            }
            if (!place.Add && lx < TileWidth - 20f)
            {
                LocText where = DeckLook.Text(DeckLook.Box(tile, "Where", lx, PictureHeight + 5f, TileWidth - lx, 24f),
                    (place.Name != null ? "· " : string.Empty) + place.Where, false, 15, DeckLook.Grey);
                where.overflowMode = TextOverflowModes.Ellipsis;
            }
            int at = index;
            Tap(picture, () =>
            {
                focus = at;
                ShowFocus();
                Go();
            });
            if (place.Slot >= 0)
            {
                GlyphBadge remove = DeckLook.Badge(tile, global::Action.Dig, TileWidth - 2f, 2f);
                remove.name = "Remove";
                Tap((RectTransform)remove.transform, () =>
                {
                    focus = at;
                    Remove();
                });
            }
            return tile;
        }

        private static Sprite WorldIcon(int id)
        {
            WorldContainer world = ClusterManager.Instance.GetWorld(id);
            ClusterGridEntity entity = world != null ? world.GetComponent<ClusterGridEntity>() : null;
            return entity != null ? entity.GetUISprite() : null;
        }

        private void ShowFocus()
        {
            for (int i = 0; i < tiles.Count; i++)
            {
                bool on = i == focus;
                RectTransform tile = tiles[i];
                tile.localScale = Vector3.one * (on ? FocusScale : 1f);
                if (on)
                {
                    tile.SetAsLastSibling();
                }
                Image frame = tile.Find("Picture/Frame").GetComponent<Image>();
                frame.color = on ? DeckLook.Magenta : DeckLook.Grey4;
                frame.rectTransform.offsetMin = on ? new Vector2(-3f, -3f) : Vector2.zero;
                frame.rectTransform.offsetMax = on ? new Vector2(3f, 3f) : Vector2.zero;
                Transform number = tile.Find("Number");
                if (number != null)
                {
                    number.GetComponent<Image>().color = on ? DeckLook.Magenta : DeckLook.BadgeFill;
                }
                Transform remove = tile.Find("Remove");
                if (remove != null)
                {
                    remove.gameObject.SetActive(on);
                }
            }
        }

        private void Step(int dx, int dy)
        {
            if (places.Count == 0)
            {
                return;
            }
            int to = focus + dx + dy * Columns;
            if (dx != 0 && to / Columns != focus / Columns || to < 0 || to >= places.Count)
            {
                if (dy > 0 && focus / Columns < (places.Count - 1) / Columns)
                {
                    to = places.Count - 1;
                }
                else
                {
                    DeckHaptics.Firm();
                    return;
                }
            }
            focus = to;
            DeckHaptics.Tick();
            ShowFocus();
        }

        // ---- Acting ----

        private void Go()
        {
            Place place = places.Count > 0 ? places[focus] : null;
            if (place == null)
            {
                return;
            }
            if (place.Add)
            {
                Store();
                return;
            }
            DeckInput.Open(null);
            DeckColonyPanel.Look(place.World, place.Pos, place.Ortho);
        }

        private void Store()
        {
            Place place = places.Count > 0 ? places[focus] : null;
            UserNavigation navigation = Navigation;
            if (place == null || navigation == null || place.Pod)
            {
                Refuse();
                return;
            }
            int slot = place.Slot;
            for (int i = 0; slot < 0 && i < Bookmarks && i < navigation.hotkeyNavPoints.Count; i++)
            {
                if (!navigation.hotkeyNavPoints[i].IsValid())
                {
                    slot = i;
                }
            }
            if (slot < 0)
            {
                Refuse();
                return;
            }
            Camera camera = CameraController.Instance.baseCamera;
            Vector3 pos = camera.transform.GetPosition();
            navigation.SetHotkeyNavPoint(global::Action.SetUserNav1 + slot, pos, camera.orthographicSize);
            DeckHaptics.Tick();
            Ticker.Run(TakePicture(slot, pos));
        }

        private void Remove()
        {
            Place place = places.Count > 0 ? places[focus] : null;
            UserNavigation navigation = Navigation;
            if (place == null || place.Slot < 0 || navigation == null)
            {
                Refuse();
                return;
            }
            navigation.hotkeyNavPoints[place.Slot] = UserNavigation.NavPoint.Invalid;
            DeletePictures(place.Slot);
            DeckHaptics.Tick();
            Rebuild(focus);
        }

        private static void Refuse()
        {
            DeckWheels.PlaySound("Negative");
            DeckHaptics.Firm();
        }

        // ---- Pictures ----

        /// <summary>The colony's folder of pictures: one per colony, by the game's colony id.</summary>
        private static string Folder()
        {
            string colony = SaveLoader.Instance != null ? SaveLoader.Instance.GameInfo.colonyGuid.ToString() : "unknown";
            return Path.Combine(KMod.Manager.GetDirectory(), "config", "GravitasToolkit", "places", colony);
        }

        /// <summary>A bookmark's picture file: the slot and the spot, so a bookmark moved elsewhere shows no stale picture.</summary>
        private static string PicturePath(int slot, Vector3 pos) =>
            Path.Combine(Folder(), $"{slot}_{Mathf.RoundToInt(pos.x)}_{Mathf.RoundToInt(pos.y)}{Extension}");

        /// <summary>
        /// The tile's pixels, raw RGB at the picture's size, gzipped: the game's image encoder (ImageConversion) cannot be
        /// referenced from this build.
        /// </summary>
        private const string Extension = ".rgb.gz";

        private static Texture2D Picture(int slot, Vector3 pos)
        {
            string path = PicturePath(slot, pos);
            if (pictures.TryGetValue(path, out Texture2D texture))
            {
                return texture;
            }
            texture = null;
            try
            {
                if (File.Exists(path))
                {
                    byte[] raw = new byte[PictureWidthPx * PictureHeightPx * 3];
                    int read = 0;
                    using (FileStream file = File.OpenRead(path))
                    using (System.IO.Compression.GZipStream zip = new System.IO.Compression.GZipStream(file, System.IO.Compression.CompressionMode.Decompress))
                    {
                        for (int n; read < raw.Length && (n = zip.Read(raw, read, raw.Length - read)) > 0;)
                        {
                            read += n;
                        }
                    }
                    if (read == raw.Length)
                    {
                        texture = new Texture2D(PictureWidthPx, PictureHeightPx, TextureFormat.RGB24, false);
                        texture.LoadRawTextureData(raw);
                        texture.Apply(false);
                    }
                }
            }
            catch (System.Exception e)
            {
                Log.WarnOnce("SteamDeck.PlacePicture", e);
            }
            pictures[path] = texture;
            return texture;
        }

        private static void DeletePictures(int slot)
        {
            try
            {
                string folder = Folder();
                if (!Directory.Exists(folder))
                {
                    return;
                }
                foreach (string file in Directory.GetFiles(folder, slot + "_*" + Extension))
                {
                    if (pictures.TryGetValue(file, out Texture2D texture) && texture != null)
                    {
                        Object.Destroy(texture);
                    }
                    pictures.Remove(file);
                    File.Delete(file);
                }
            }
            catch (System.Exception e)
            {
                Log.WarnOnce("SteamDeck.PlacePictureDelete", e);
            }
        }

        /// <summary>
        /// The world without the interface, as the game's screenshot mode draws it, for one frame: read at the end of that
        /// frame and shrunk to a tile's size.
        /// </summary>
        private IEnumerator TakePicture(int slot, Vector3 pos)
        {
            GameScreenManager screens = GameScreenManager.Instance;
            CanvasGroup[] groups =
            {
                screens.ssHoverTextCanvas.GetComponent<CanvasGroup>(), screens.ssCameraCanvas.GetComponent<CanvasGroup>(),
                screens.ssOverlayCanvas.GetComponent<CanvasGroup>(), screens.worldSpaceCanvas.GetComponent<CanvasGroup>(),
            };
            float[] alphas = new float[groups.Length];
            for (int i = 0; i < groups.Length; i++)
            {
                alphas[i] = groups[i] != null ? groups[i].alpha : 1f;
                if (groups[i] != null)
                {
                    groups[i].alpha = 0f;
                }
            }
            yield return new WaitForEndOfFrame();
            Texture2D whole = null, small = null;
            RenderTexture shrink = null;
            try
            {
                whole = new Texture2D(Screen.width, Screen.height, TextureFormat.RGB24, false);
                whole.ReadPixels(new Rect(0, 0, Screen.width, Screen.height), 0, 0, false);
                whole.Apply(false);
                shrink = RenderTexture.GetTemporary(PictureWidthPx, PictureHeightPx);
                Graphics.Blit(whole, shrink);
                RenderTexture before = RenderTexture.active;
                RenderTexture.active = shrink;
                small = new Texture2D(PictureWidthPx, PictureHeightPx, TextureFormat.RGB24, false);
                small.ReadPixels(new Rect(0, 0, PictureWidthPx, PictureHeightPx), 0, 0, false);
                small.Apply(false);
                RenderTexture.active = before;
                DeletePictures(slot);
                string path = PicturePath(slot, pos);
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                using (FileStream file = File.Create(path))
                using (System.IO.Compression.GZipStream zip = new System.IO.Compression.GZipStream(file, System.IO.Compression.CompressionMode.Compress))
                {
                    byte[] raw = small.GetRawTextureData();
                    zip.Write(raw, 0, raw.Length);
                }
                pictures[path] = small;
                small = null;
            }
            catch (System.Exception e)
            {
                Log.WarnOnce("SteamDeck.PlacePictureTake", e);
            }
            finally
            {
                for (int i = 0; i < groups.Length; i++)
                {
                    if (groups[i] != null)
                    {
                        groups[i].alpha = alphas[i];
                    }
                }
                if (shrink != null)
                {
                    RenderTexture.ReleaseTemporary(shrink);
                }
                if (whole != null)
                {
                    Object.Destroy(whole);
                }
                if (small != null)
                {
                    Object.Destroy(small);
                }
            }
            if (open == this && IsOpen)
            {
                Rebuild(PlaceIndex(slot));
            }
        }

        private int PlaceIndex(int slot)
        {
            Collect();
            int index = places.FindIndex(p => p.Slot == slot);
            return index >= 0 ? index : focus;
        }

        private static void Tap(RectTransform rt, System.Action click)
        {
            if (rt.GetComponent<Graphic>() == null)
            {
                UiKit.Image(rt, new Color(0f, 0f, 0f, 0f), null, true);
            }
            else
            {
                rt.GetComponent<Graphic>().raycastTarget = true;
            }
            Button button = rt.gameObject.AddComponent<Button>();
            button.transition = Selectable.Transition.None;
            button.navigation = new UnityEngine.UI.Navigation { mode = UnityEngine.UI.Navigation.Mode.None };
            button.onClick.AddListener(() =>
            {
                try
                {
                    click();
                }
                catch (System.Exception e)
                {
                    Log.WarnOnce("SteamDeck.PlacesTap", e);
                }
            });
        }

        // ---- IDeckMode ----

        public bool OnButton(global::Action action, bool down)
        {
            switch (action)
            {
                case global::Action.ManageSkills:
                case global::Action.ManageStarmap:
                case global::Action.ManagePriorities:
                case global::Action.ManageResearch:
                    if (down)
                    {
                        Step(action == global::Action.ManageResearch ? 1 : action == global::Action.ManagePriorities ? -1 : 0,
                            action == global::Action.ManageStarmap ? 1 : action == global::Action.ManageSkills ? -1 : 0);
                    }
                    return true;
                case global::Action.MouseLeft:
                    if (down)
                    {
                        Go();
                    }
                    return true;
                case global::Action.BuildingCancel:
                    if (down)
                    {
                        Store();
                    }
                    return true;
                case global::Action.Dig:
                    if (down)
                    {
                        Remove();
                    }
                    return true;
                case global::Action.MouseRight:
                    if (down)
                    {
                        DeckInput.Open(null);
                    }
                    return true;
                default:
                    return false;
            }
        }

        public bool HoldsCursor => true;

        public void Tick(Vector2 stick)
        {
            Vector2Int dir = Vector2Int.zero;
            if (stick.magnitude >= StickStep)
            {
                dir = Mathf.Abs(stick.x) >= Mathf.Abs(stick.y) ? new Vector2Int(stick.x > 0f ? 1 : -1, 0) : new Vector2Int(0, stick.y > 0f ? -1 : 1);
            }
            float now = Time.unscaledTime;
            if (dir == Vector2Int.zero)
            {
                stickDir = dir;
                return;
            }
            if (dir != stickDir)
            {
                stickDir = dir;
                nextStep = now + RepeatFirst;
                Step(dir.x, dir.y);
            }
            else if (now >= nextStep)
            {
                nextStep = now + RepeatNext;
                Step(dir.x, dir.y);
            }
        }

        public void Close()
        {
            Object.Destroy(layer.gameObject);
            if (open == this)
            {
                open = null;
            }
        }
    }
}
