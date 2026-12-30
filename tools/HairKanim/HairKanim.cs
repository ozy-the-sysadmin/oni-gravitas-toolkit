// Writes the Extra Duplicants hair kanims (game file format: KGlobalAnimParser "BILD" v10 / "ANIM" v5) from the
// fitted hair parts. Run by hair-kanim.ps1; documentation/extra-duplicants.md describes the art pipeline.
//
// gt_hair      the game's own hair layer: per style hair_gt_<s> and hat_hair_gt_<s>, frames 0 front (the part over
//              the head), 1 back, 2 profile (the whole hairstyle), drawn as part of the Duplicant's own anim. The hat
//              version is pressed in and cut to what fits under a hat (Pinch, HatCut), at half scale; its front holds all the hair under the
//              hat's crown.
// gt_hairlayer our extra layer (Features/ExtraDuplicants/HairLayer.cs), front view only: per style symbol gtl_<s>,
//              frames 0 the part behind the body, 1 what a hat leaves of it below the brim; anims "<s>_front" and "<s>_front_hat", one
//              frame, one element at identity, played on a tracker that follows the Duplicant's snapto_hair.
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

    // manifest: [{ "style": "t02", "color": null | "blue" }, ...]; parts from <src>\layered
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
            Region low = part(s + "_front_low");
            if (low.Image != null && front.Image != null) Seal(low, front);
            Region hatFront = Unscrapped(front, (x, y) => y >= HatTop(HatLine[0], x));
            Region hatOutside = Unscrapped(low, (x, y) => y >= HatTop(HatLine[0], x) && !InCrown(x, y));
            Region hatBack = Unscrapped(back, (x, y) => y >= HatTop(HatLine[1], x));
            Region hatProfile = Unscrapped(profile, (x, y) => y >= HatTop(HatLine[2], x));
            Pinch(0, ref hatFront, ref hatOutside);
            Pinch(1, ref hatBack);
            Pinch(2, ref hatProfile);
            hatFront = Over(hatFront, Masked(hatOutside, (x, y) => InCrown(x, y - CrownOverlap)));
            Region hatLow = Masked(hatOutside, (x, y) => !InCrown(x, y));
            hair.Add(new Symbol { Name = "hat_hair_" + id, Frames = new[] { HatCut(hatFront, 0, blank), HatCut(hatBack, 1, blank), HatCut(hatProfile, 2, blank) } });
            layer.Add(new Symbol { Name = "gtl_" + s, Frames = new[] { low, HatCut(hatLow, 0, blank) } });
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

    // Where hair may show under a hat, per view (front, back, profile): on or below this line, x, y pairs in hair space
    // from left to right. It is the zone that all of the game's closed hats cover, drawn in by 2 units; the game's own hat
    // hair fills the same dome. Past either end, below the hat's brim, hair may widen again, on a slope.
    static readonly double[][] HatLine =
    {
        new double[] { -87, 22, -85, 0, -79, -12, -71, -17, -63, -22, -55, -29, -47, -33, -35, -37, -15, -39, 9, -38, 25, -31, 41, -24, 49, -13, 55, 4, 57, 8 },
        new double[] { -87, 22, -82, 5, -78, -4, -70, -20, -62, -26, -46, -33, -30, -38, -6, -39, 10, -38, 26, -33, 34, -26, 42, -23, 50, -10, 58, 12, 62, 20 },
        new double[] { -92, 20, -90, 8, -83, -6, -75, -11, -67, -24, -59, -29, -43, -34, -27, -38, -3, -39, 21, -35, 37, -25, 45, -17, 53, 0, 56, 10 },
    };
    const double ShoulderSlope = 0.6;

    static double HatTop(double[] line, double x)
    {
        int last = line.Length - 2;
        if (x <= line[0]) return line[1] + 2 + (line[0] - x) * ShoulderSlope;
        if (x >= line[last]) return line[last + 1] + 2 + (x - line[last]) * ShoulderSlope;
        int i = 0;
        while (x > line[i + 2]) i += 2;
        double t = (x - line[i]) / (line[i + 2] - line[i]);
        return line[i + 1] + t * (line[i + 3] - line[i + 1]);
    }

    // A hat presses the hair in: at the brim it is no wider than the hat, and it eases back to its own width below. Only
    // the outer part of each side moves (from PinchFrom of the hat's half width), so the face and a braid's middle stay.
    const double PinchFrom = 0.45, PinchMargin = 3, PinchLook = 45;

    static void Pinch(int view, ref Region a) { Region none = new Region(); Pinch(view, ref a, ref none); }

    static void Pinch(int view, ref Region a, ref Region b)
    {
        double[] line = HatLine[view];
        int last = line.Length - 2;
        double centre = (line[0] + line[last]) / 2, half = (line[last] - line[0]) / 2 - PinchMargin, from = half * PinchFrom;
        var reach = new double[2];
        foreach (Region r in new[] { a, b })
        {
            if (r.Image == null) continue;
            for (int y = 0; y < r.Image.Height; y++)
                for (int x = 0; x < r.Image.Width; x++)
                {
                    if (r.Image.GetPixel(x, y).A < 128) continue;
                    double ux = r.X0 + (x + 0.5) * (r.X1 - r.X0) / r.Image.Width - centre, uy = r.Y0 + (y + 0.5) * (r.Y1 - r.Y0) / r.Image.Height;
                    int side = ux < 0 ? 0 : 1;
                    double brim = line[side == 0 ? 1 : last + 1];
                    if (uy > brim - PinchLook / 2 && uy < brim + PinchLook) reach[side] = Math.Max(reach[side], Math.Abs(ux));
                }
        }
        Func<double, double, double> source = (x, y) =>
        {
            double u = x - centre, d = Math.Abs(u);
            int side = u < 0 ? 0 : 1;
            if (d <= from || reach[side] <= half) return x;
            double tight = (half - from) / (reach[side] - from);
            double t = Math.Max(0, Math.Min(1, (y - line[side == 0 ? 1 : last + 1]) / Math.Max(50, Math.Min(90, 2.5 * (reach[side] - half)))));
            double k = tight + (1 - tight) * t * t * (3 - 2 * t);
            return centre + Math.Sign(u) * (from + (d - from) / k);
        };
        a = Warped(a, source);
        b = Warped(b, source);
    }

    // Without the pieces that the hat's cut would leave loose (a hairpin's beads): they would count as the hair's width.
    static Region Unscrapped(Region r, Func<double, double, bool> below)
    {
        if (r.Image == null) return r;
        Region cut = Masked(r, below);
        var trimmed = new Bitmap(cut.Image);
        DropScraps(trimmed, r.Image);
        var image = new Bitmap(r.Image);
        for (int y = 0; y < image.Height; y++)
            for (int x = 0; x < image.Width; x++)
                if (cut.Image.GetPixel(x, y).A > 0 && trimmed.GetPixel(x, y).A == 0) image.SetPixel(x, y, Color.Transparent);
        return new Region { Image = image, X0 = r.X0, Y0 = r.Y0, X1 = r.X1, Y1 = r.Y1 };
    }

    static Region Warped(Region r, Func<double, double, double> sourceX)
    {
        if (r.Image == null) return r;
        int w = r.Image.Width, h = r.Image.Height;
        double sx = (r.X1 - r.X0) / w, sy = (r.Y1 - r.Y0) / h;
        var image = new Bitmap(w, h, PixelFormat.Format32bppArgb);
        const int sub = 4;
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                double alpha = 0, red = 0, green = 0, blue = 0;
                for (int k = 0; k < sub; k++)
                {
                    double at = (sourceX(r.X0 + (x + (k + 0.5) / sub) * sx, r.Y0 + (y + 0.5) * sy) - r.X0) / sx - 0.5;
                    int u = (int)Math.Floor(at);
                    for (int i = 0; i < 2; i++)
                    {
                        if (u + i < 0 || u + i >= w) continue;
                        Color c = r.Image.GetPixel(u + i, y);
                        double part = c.A * (i == 0 ? 1 - (at - u) : at - u);
                        alpha += part; red += part * c.R; green += part * c.G; blue += part * c.B;
                    }
                }
                if (alpha > 0) image.SetPixel(x, y, Color.FromArgb((int)Math.Round(alpha / sub), (int)(red / alpha), (int)(green / alpha), (int)(blue / alpha)));
            }
        return new Region { Image = image, X0 = r.X0, Y0 = r.Y0, X1 = r.X1, Y1 = r.Y1 };
    }

    // Under a hat, the front view's hair inside the crown (between the ends of HatLine, down to BrimDepth below the line
    // that joins them) is in the game's hat hair symbol, always drawn under the hat; only the hair below the brim is in
    // our layer, which an event popup draws in front of the body. The two overlap a little, so no seam shows.
    const double CrownOverlap = 3, BrimDepth = 10;

    static bool InCrown(double x, double y)
    {
        double[] line = HatLine[0];
        double x0 = line[0], y0 = line[1], x1 = line[line.Length - 2], y1 = line[line.Length - 1];
        return x >= x0 && x <= x1 && y < y0 + (x - x0) / (x1 - x0) * (y1 - y0) + BrimDepth;
    }

    static Region Masked(Region r, Func<double, double, bool> keep)
    {
        if (r.Image == null) return r;
        int w = r.Image.Width, h = r.Image.Height;
        var image = new Bitmap(r.Image);
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
                if (!keep(r.X0 + (x + 0.5) * (r.X1 - r.X0) / w, r.Y0 + (y + 0.5) * (r.Y1 - r.Y0) / h)) image.SetPixel(x, y, Color.Transparent);
        return new Region { Image = image, X0 = r.X0, Y0 = r.Y0, X1 = r.X1, Y1 = r.Y1 };
    }

    // One picture of two, at one pixel per anim unit.
    static Region Over(Region top, Region bottom)
    {
        if (bottom.Image == null) return top;
        if (top.Image == null) return bottom;
        double x0 = Math.Min(top.X0, bottom.X0), y0 = Math.Min(top.Y0, bottom.Y0);
        int w = (int)Math.Ceiling(Math.Max(top.X1, bottom.X1) - x0), h = (int)Math.Ceiling(Math.Max(top.Y1, bottom.Y1) - y0);
        var image = new Bitmap(w, h, PixelFormat.Format32bppArgb);
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                Color t = At(top, x0 + x + 0.5, y0 + y + 0.5), b = At(bottom, x0 + x + 0.5, y0 + y + 0.5);
                double ta = t.A / 255.0, ba = b.A / 255.0 * (1 - ta), a = ta + ba;
                if (a > 0) image.SetPixel(x, y, Color.FromArgb((int)Math.Round(a * 255), (int)((t.R * ta + b.R * ba) / a), (int)((t.G * ta + b.G * ba) / a), (int)((t.B * ta + b.B * ba) / a)));
            }
        return new Region { Image = image, X0 = x0, Y0 = y0, X1 = x0 + w, Y1 = y0 + h };
    }

    static Color At(Region r, double x, double y)
    {
        int u = (int)Math.Floor((x - r.X0) / (r.X1 - r.X0) * r.Image.Width), v = (int)Math.Floor((y - r.Y0) / (r.Y1 - r.Y0) * r.Image.Height);
        return u < 0 || v < 0 || u >= r.Image.Width || v >= r.Image.Height ? Color.Transparent : r.Image.GetPixel(u, v);
    }

    const int CutOutline = 4;         // px: the hair's black contour, drawn again along the cut
    const int CutScrap = 800;         // px: a piece smaller than this that the cut leaves loose goes (a hairpin's beads)
    const int Crumb = 150;            // px: any piece smaller than this goes (the end of that hairpin)

    // The hat version of a picture: cut along HatLine and trimmed.
    static Region HatCut(Region r, int view, Region blank)
    {
        if (r.Image == null) return r;
        int w = r.Image.Width, h = r.Image.Height;
        double sx = (r.X1 - r.X0) / w, sy = (r.Y1 - r.Y0) / h;
        const int sub = 4;
        var keep = new double[w, h];
        var gone = new bool[w, h];
        for (int x = 0; x < w; x++)
            for (int k = 0; k < sub; k++)
            {
                double top = HatTop(HatLine[view], r.X0 + (x + (k + 0.5) / sub) * sx);
                for (int y = 0; y < h; y++)
                    keep[x, y] += Math.Max(0, Math.Min(1, (r.Y0 + (y + 1) * sy - top) / sy)) / sub;
            }
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
                gone[x, y] = keep[x, y] < 0.5 && r.Image.GetPixel(x, y).A >= 128;
        var image = new Bitmap(w, h, PixelFormat.Format32bppArgb);
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                Color c = r.Image.GetPixel(x, y);
                double near = double.MaxValue;
                for (int dy = -CutOutline - 1; dy <= CutOutline + 1; dy++)
                    for (int dx = -CutOutline - 1; dx <= CutOutline + 1; dx++)
                    {
                        int u = x + dx, v = y + dy;
                        if (u >= 0 && v >= 0 && u < w && v < h && gone[u, v]) near = Math.Min(near, Math.Sqrt(dx * dx + dy * dy));
                    }
                double light = Math.Max(0, Math.Min(1, near - CutOutline));
                image.SetPixel(x, y, Color.FromArgb((int)(c.A * keep[x, y]), (int)(c.R * light), (int)(c.G * light), (int)(c.B * light)));
            }
        DropScraps(image, r.Image);
        Rectangle box = Drawn(image);
        if (box.IsEmpty) return blank;
        return new Region
        {
            Image = Bleed(Half(image, box)),
            X0 = r.X0 + box.Left * sx, Y0 = r.Y0 + box.Top * sy, X1 = r.X0 + box.Right * sx, Y1 = r.Y0 + box.Bottom * sy,
        };
    }

    // At half scale, the density of the game's own anims: at full scale the hat pictures would double the atlas.
    static Bitmap Half(Bitmap image, Rectangle box)
    {
        var half = new Bitmap(box.Width / 2, box.Height / 2, PixelFormat.Format32bppArgb);
        for (int y = 0; y < half.Height; y++)
            for (int x = 0; x < half.Width; x++)
            {
                int a = 0, red = 0, green = 0, blue = 0;
                for (int k = 0; k < 4; k++)
                {
                    int u = box.Left + 2 * x + k % 2, v = box.Top + 2 * y + k / 2;
                    if (u >= image.Width || v >= image.Height) continue;
                    Color c = image.GetPixel(u, v);
                    a += c.A; red += c.R * c.A; green += c.G * c.A; blue += c.B * c.A;
                }
                if (a > 0) half.SetPixel(x, y, Color.FromArgb(a / 4, red / a, green / a, blue / a));
            }
        return half;
    }

    // The box of what is drawn, a transparent pixel around it where there is room, its sides even.
    static Rectangle Drawn(Bitmap image)
    {
        int x0 = image.Width, y0 = image.Height, x1 = -1, y1 = -1;
        for (int y = 0; y < image.Height; y++)
            for (int x = 0; x < image.Width; x++)
                if (image.GetPixel(x, y).A > 0) { x0 = Math.Min(x0, x); y0 = Math.Min(y0, y); x1 = Math.Max(x1, x); y1 = Math.Max(y1, y); }
        if (x1 < 0) return Rectangle.Empty;
        x0 = Math.Max(0, x0 - 1); y0 = Math.Max(0, y0 - 1); x1 = Math.Min(image.Width, x1 + 2); y1 = Math.Min(image.Height, y1 + 2);
        return new Rectangle(x0, y0, (x1 - x0 + 1) / 2 * 2, (y1 - y0 + 1) / 2 * 2);
    }

    static void DropScraps(Bitmap image, Bitmap uncut)
    {
        int w = image.Width, h = image.Height;
        var seen = new bool[w, h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                if (seen[x, y] || image.GetPixel(x, y).A == 0) continue;
                var piece = new List<Point> { new Point(x, y) };
                bool loosened = false;
                seen[x, y] = true;
                for (int i = 0; i < piece.Count; i++)
                    for (int dy = -1; dy <= 1; dy++)
                        for (int dx = -1; dx <= 1; dx++)
                        {
                            int u = piece[i].X + dx, v = piece[i].Y + dy;
                            if (u < 0 || v < 0 || u >= w || v >= h || seen[u, v]) continue;
                            if (image.GetPixel(u, v).A == 0)
                            {
                                loosened |= uncut.GetPixel(u, v).A > 0;
                                continue;
                            }
                            seen[u, v] = true;
                            piece.Add(new Point(u, v));
                        }
                if (piece.Count >= (loosened ? CutScrap : Crumb)) continue;
                foreach (Point p in piece) image.SetPixel(p.X, p.Y, Color.Transparent);
            }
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
