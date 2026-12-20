// Writes the Extra Duplicants hair kanims (game file format: KGlobalAnimParser "BILD" v10 / "ANIM" v5) from the
// fitted hair parts. Run by hair-kanim.ps1; documentation/extra-duplicants.md describes the art pipeline.
//
// gt_hair      the game's own hair layer: per style hair_gt_<s> and hat_hair_gt_<s>, frames 0 front (the part over
//              the head), 1 back, 2 profile (the whole hairstyle), drawn as part of the Duplicant's own anim.
// gt_hairlayer our extra layer (Features/ExtraDuplicants/HairLayer.cs), front view only: per style symbol gtl_<s>,
//              frame 0 the part behind the body; anim "<s>_front", one frame, one element at identity, played on a
//              tracker that follows the Duplicant's snapto_hair. A style marked "hatHidesLow" (its behind-body part is
//              all above the head, a bun) also gets frame 1 blank and anim "<s>_front_hat", played under a hat.
// Boxes are in anim units around the hair pivot (y down), the same space as the parts' boxes.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;

public static class HairKanim
{
    sealed class Region
    {
        public Bitmap Image;       // null = blank
        public double X0, Y0, X1, Y1;
        public int Ax, Ay;         // atlas position
    }

    sealed class Symbol
    {
        public string Name;
        public Region[] Frames;
    }

    static int Hash(string s)
    {
        uint n = 0;
        foreach (char c in s) n = char.ToLowerInvariant(c) + (n << 6) + (n << 16) - n;
        return (int)n;
    }

    static double[] Nums(object o) { return ((object[])o).Select(v => Convert.ToDouble(v, CultureInfo.InvariantCulture)).ToArray(); }

    static Bitmap Load(string path) { using (var b = new Bitmap(path)) return new Bitmap(b); }

    // manifest: [{ "style": "t02", "color": null | "blue", "hatHidesLow": true }, ...]; parts from <src>\layered
    // (parts.json + PNGs), colour variants from <src>\colors\<key>__<color>.png (same boxes).
    public static string Build(string src, string manifestPath, string outAnimDir)
    {
        var js = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
        var manifest = (object[])js.DeserializeObject(File.ReadAllText(manifestPath));
        var parts = (Dictionary<string, object>)js.DeserializeObject(File.ReadAllText(Path.Combine(src, "layered", "parts.json")));
        var blank = new Region { X0 = -0.5, Y0 = -0.5, X1 = 0.5, Y1 = 0.5 };
        var hair = new List<Symbol>();
        var layer = new List<Symbol>();
        var styles = new List<string>();
        var report = new StringBuilder();
        foreach (Dictionary<string, object> entry in manifest)
        {
            string s = (string)entry["style"];
            string color = entry.ContainsKey("color") ? entry["color"] as string : null;
            Func<string, Region> part = key =>
            {
                object box;
                if (!parts.TryGetValue(key, out box)) return blank;
                string file = color != null ? Path.Combine(src, "colors", key + "__" + color + ".png") : Path.Combine(src, "layered", key + ".png");
                if (!File.Exists(file)) throw new Exception("missing " + file);
                double[] b = Nums(box);
                return new Region { Image = Bleed(Load(file)), X0 = b[0], Y0 = b[1], X1 = b[2], Y1 = b[3] };
            };
            string id = "gt_" + s;
            Region front = part(s + "_front"), back = part(s + "_back"), profile = part(s + "_profile");
            hair.Add(new Symbol { Name = "hair_" + id, Frames = new[] { front, back, profile } });
            hair.Add(new Symbol { Name = "hat_hair_" + id, Frames = new[] { front, back, profile } });
            bool hatHidesLow = entry.ContainsKey("hatHidesLow") && (bool)entry["hatHidesLow"];
            Region low = part(s + "_front_low");
            if (low.Image != null && front.Image != null) Seal(low, front);
            layer.Add(new Symbol { Name = "gtl_" + s, Frames = hatHidesLow ? new[] { low, blank } : new[] { low } });
            styles.Add(s);
        }
        report.AppendLine(Write(Path.Combine(outAnimDir, "gt_hair"), "gt_hair", hair, null, blank));
        report.AppendLine(Write(Path.Combine(outAnimDir, "gt_hairlayer"), "gt_hairlayer", layer, styles, blank));
        return report.ToString();
    }

    // Transparent pixels keep the colour of the nearest drawn ones (BleedReach px): the game samples the atlas between
    // texels, and black ones there darkened every edge, a dark line along the cut between the two front parts.
    const int BleedReach = 4;

    static Bitmap Bleed(Bitmap image)
    {
        int w = image.Width, h = image.Height;
        var px = new Color[w, h];
        var known = new bool[w, h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++) { px[x, y] = image.GetPixel(x, y); known[x, y] = px[x, y].A > 0; }
        for (int pass = 0; pass < BleedReach; pass++)
        {
            var next = (bool[,])known.Clone();
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    if (known[x, y]) continue;
                    int r = 0, g = 0, b = 0, n = 0;
                    for (int dy = -1; dy <= 1; dy++)
                        for (int dx = -1; dx <= 1; dx++)
                        {
                            int u = x + dx, v = y + dy;
                            if (u < 0 || v < 0 || u >= w || v >= h || !known[u, v]) continue;
                            r += px[u, v].R; g += px[u, v].G; b += px[u, v].B; n++;
                        }
                    if (n == 0) continue;
                    px[x, y] = Color.FromArgb(0, r / n, g / n, b / n);
                    next[x, y] = true;
                }
            known = next;
        }
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++) image.SetPixel(x, y, px[x, y]);
        return image;
    }

    // The two front parts meet along a cut where both fade out, so drawn one over the other they let the background
    // through as a thin line. The behind-body part is drawn behind the head and the front part, so it is made opaque
    // wherever the front part has any colour within SealReach px of its own solid pixels: the cut is filled, nothing
    // else shows.
    const int SealReach = 3;

    static void Seal(Region low, Region front)
    {
        Bitmap lo = low.Image, fr = front.Image;
        int w = lo.Width, h = lo.Height;
        double lsx = (low.X1 - low.X0) / w, lsy = (low.Y1 - low.Y0) / h;
        double fsx = (front.X1 - front.X0) / fr.Width, fsy = (front.Y1 - front.Y0) / fr.Height;
        var solid = new bool[w, h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
                solid[x, y] = lo.GetPixel(x, y).A >= 128;
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int fx = (int)Math.Floor((low.X0 + (x + 0.5) * lsx - front.X0) / fsx);
                int fy = (int)Math.Floor((low.Y0 + (y + 0.5) * lsy - front.Y0) / fsy);
                if (fx < 0 || fy < 0 || fx >= fr.Width || fy >= fr.Height) continue;
                Color f = fr.GetPixel(fx, fy);
                if (f.A == 0 || !Near(solid, x, y)) continue;
                Color l = lo.GetPixel(x, y);
                Color c = l.A >= 128 ? l : f;
                lo.SetPixel(x, y, Color.FromArgb(255, c.R, c.G, c.B));
            }
    }

    static bool Near(bool[,] solid, int x, int y)
    {
        for (int dy = -SealReach; dy <= SealReach; dy++)
            for (int dx = -SealReach; dx <= SealReach; dx++)
            {
                int u = x + dx, v = y + dy;
                if (u >= 0 && v >= 0 && u < solid.GetLength(0) && v < solid.GetLength(1) && solid[u, v]) return true;
            }
        return false;
    }

    // Packs the distinct images (shelves, 2 px apart), writes <name>_0.png, <name>_build.bytes, <name>_anim.bytes.
    static string Write(string dir, string name, List<Symbol> symbols, List<string> animStyles, Region blank)
    {
        Directory.CreateDirectory(dir);
        var regions = symbols.SelectMany(s => s.Frames).Distinct().ToList();
        if (!regions.Contains(blank)) regions.Add(blank);
        const int padding = 2;
        int width = 1024;
        while (true)
        {
            int x = padding, y = padding, row = 0; bool fits = true;
            foreach (var r in regions.OrderByDescending(r => r.Image == null ? 2 : r.Image.Height))
            {
                int w = r.Image == null ? 2 : r.Image.Width, h = r.Image == null ? 2 : r.Image.Height;
                if (x + w + padding > width) { x = padding; y += row + padding; row = 0; }
                if (w + 2 * padding > width) { fits = false; break; }
                r.Ax = x; r.Ay = y; x += w + padding; row = Math.Max(row, h);
            }
            int height = 1; while (height < y + row + padding) height *= 2;
            if (fits && height <= width * 2) { return Emit(dir, name, symbols, animStyles, regions, width, height); }
            width *= 2;
            if (width > 8192) throw new Exception("atlas too large");
        }
    }

    static string Emit(string dir, string name, List<Symbol> symbols, List<string> animStyles, List<Region> regions, int W, int H)
    {
        using (var atlas = new Bitmap(W, H, PixelFormat.Format32bppArgb))
        {
            // Pixel by pixel: DrawImage drops the colour of transparent pixels (Bleed).
            var pixels = new int[W * H];
            foreach (var r in regions)
                if (r.Image != null)
                    for (int y = 0; y < r.Image.Height; y++)
                        for (int x = 0; x < r.Image.Width; x++)
                            pixels[(r.Ay + y) * W + r.Ax + x] = r.Image.GetPixel(x, y).ToArgb();
            BitmapData data = atlas.LockBits(new Rectangle(0, 0, W, H), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
            for (int y = 0; y < H; y++) System.Runtime.InteropServices.Marshal.Copy(pixels, y * W, data.Scan0 + y * data.Stride, W);
            atlas.UnlockBits(data);
            atlas.Save(Path.Combine(dir, name + "_0.png"), ImageFormat.Png);
        }
        var names = new List<string>();
        using (var f = new BinaryWriter(File.Create(Path.Combine(dir, name + "_build.bytes"))))
        {
            f.Write(Encoding.ASCII.GetBytes("BILD"));
            f.Write(10);
            f.Write(symbols.Count);
            f.Write(symbols.Sum(s => s.Frames.Length));
            KString(f, name);
            foreach (var s in symbols)
            {
                f.Write(Hash(s.Name)); names.Add(s.Name);
                f.Write(0);   // path
                f.Write(0);   // colour channel
                f.Write(0);   // flags
                f.Write(s.Frames.Length);
                for (int i = 0; i < s.Frames.Length; i++)
                {
                    Region r = s.Frames[i];
                    int pw = r.Image == null ? 2 : r.Image.Width, ph = r.Image == null ? 2 : r.Image.Height;
                    f.Write(i); f.Write(1); f.Write(0);
                    f.Write((float)((r.X0 + r.X1) / 2)); f.Write((float)((r.Y0 + r.Y1) / 2));
                    f.Write((float)(r.X1 - r.X0)); f.Write((float)(r.Y1 - r.Y0));
                    f.Write((float)r.Ax / W); f.Write((float)r.Ay / H);
                    f.Write((float)(r.Ax + pw) / W); f.Write((float)(r.Ay + ph) / H);
                }
            }
            HashTable(f, names);
        }
        var animNames = new List<string>();
        using (var f = new BinaryWriter(File.Create(Path.Combine(dir, name + "_anim.bytes"))))
        {
            f.Write(Encoding.ASCII.GetBytes("ANIM"));
            f.Write(5u); f.Write(0); f.Write(0);
            var anims = new List<Tuple<string, Symbol, int>>();
            if (animStyles != null)
                for (int k = 0; k < animStyles.Count; k++)
                {
                    anims.Add(Tuple.Create(animStyles[k] + "_front", symbols[k], 0));
                    if (symbols[k].Frames.Length > 1)
                        anims.Add(Tuple.Create(animStyles[k] + "_front_hat", symbols[k], 1));
                }
            f.Write(anims.Count);
            foreach (var a in anims)
            {
                KString(f, a.Item1); animNames.Add(a.Item1);
                f.Write(0);        // root symbol
                f.Write(30f);      // fps
                f.Write(1);        // frames
                Region r = a.Item2.Frames[a.Item3];
                f.Write((float)((r.X0 + r.X1) / 2)); f.Write((float)((r.Y0 + r.Y1) / 2));
                f.Write((float)(r.X1 - r.X0)); f.Write((float)(r.Y1 - r.Y0));
                f.Write(1);        // elements
                f.Write(Hash(a.Item2.Name)); f.Write(a.Item3); f.Write(0); f.Write(0);
                f.Write(1f); f.Write(1f); f.Write(1f); f.Write(1f);           // alpha, r, g, b
                f.Write(1f); f.Write(0f); f.Write(0f); f.Write(1f); f.Write(0f); f.Write(0f);   // m00 m10 m01 m11 m02 m12
                f.Write(0f);       // z
            }
            f.Write(1);            // max visible symbol frames
            HashTable(f, animNames.Concat(symbols.Select(s => s.Name)).ToList());
        }
        return string.Format(CultureInfo.InvariantCulture, "{0}: {1} symbols, {2} images, atlas {3}x{4}", name, symbols.Count, regions.Count, W, H);
    }

    static void KString(BinaryWriter f, string s)
    {
        byte[] b = Encoding.UTF8.GetBytes(s);
        f.Write(b.Length); f.Write(b);
    }

    static void HashTable(BinaryWriter f, List<string> names)
    {
        var distinct = names.Distinct().ToList();
        f.Write(distinct.Count);
        foreach (string n in distinct) { f.Write(Hash(n)); KString(f, n); }
    }
}
