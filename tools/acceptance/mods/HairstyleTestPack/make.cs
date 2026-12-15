#:property TargetFramework=net10.0
// Writes the hairstyle of the acceptance runs' Duplicant content mod into its installed copy (run by the harness at
// each @with-mod:HairstyleTestPack launch: dotnet run --file make.cs -- <installed copy> <game folder>). Nothing drawn,
// nothing taken from the game: one plain-coloured square, and the game's anim format around it (KGlobalAnimParser,
// build.bytes version 10, anim.bytes version 5) with the two symbols a hairstyle needs, hair_acceptance and
// hat_hair_acceptance (the same hair under a hat).
using System.IO.Compression;
using System.Text;

if (args.Length < 1)
{
    Console.Error.WriteLine("usage: dotnet run --file make.cs -- <mod folder> [<game folder>]");
    return 2;
}
const string Name = "acceptance_hair";
string[] symbols = ["hair_acceptance", "hat_hair_acceptance"];
const int Size = 64;
string dir = Path.Combine(args[0], "anim", "assets", Name);
Directory.CreateDirectory(dir);
File.WriteAllBytes(Path.Combine(dir, Name + "_0.png"), Png(Size, Size, 0x6b, 0x3f, 0x2a));
File.WriteAllBytes(Path.Combine(dir, Name + "_build.bytes"), Build());
File.WriteAllBytes(Path.Combine(dir, Name + "_anim.bytes"), Anim());
Console.WriteLine($"wrote {dir}");
return 0;

byte[] Build()
{
    using MemoryStream m = new();
    using BinaryWriter w = new(m);
    w.Write("BILD"u8);
    w.Write(10);
    w.Write(symbols.Length);
    w.Write(symbols.Length);   // frames in all
    KleiString(w, Name);
    foreach (string s in symbols)
    {
        w.Write(Hash(s));
        w.Write(Hash(s));      // path
        w.Write(0);            // colour channel
        w.Write(0);            // flags
        w.Write(1);            // frames
        w.Write(0);            // source frame
        w.Write(1);            // duration
        w.Write(0);            // image
        foreach (float f in new float[] { 0, 0, Size, Size, 0, 0, 1, 1 })   // pivot x, y, width, height; texture x1, y1, x2, y2
        {
            w.Write(f);
        }
    }
    HashTable(w, symbols);
    return m.ToArray();
}

byte[] Anim()
{
    using MemoryStream m = new();
    using BinaryWriter w = new(m);
    w.Write("ANIM"u8);
    w.Write(5u);
    w.Write(1);                // elements in all
    w.Write(1);                // frames in all
    w.Write(1);                // anims
    KleiString(w, "idle");
    w.Write(Hash("idle"));     // root symbol
    w.Write(30f);              // frame rate
    w.Write(1);                // frames
    foreach (float f in new float[] { 0, 0, Size, Size })
    {
        w.Write(f);
    }
    w.Write(1);                // elements
    w.Write(Hash(symbols[0]));
    w.Write(0);                // symbol frame
    w.Write(Hash(symbols[0])); // folder
    w.Write(0);                // flags
    foreach (float f in new float[] { 1, 1, 1, 1, 1, 0, 0, 1, 0, 0, 0 })   // alpha, red, green, blue; matrix a, b, c, d, tx, ty; z
    {
        w.Write(f);
    }
    w.Write(1);                // most symbols visible in a frame
    HashTable(w, ["idle", .. symbols]);
    return m.ToArray();
}

static void KleiString(BinaryWriter w, string s)
{
    byte[] b = Encoding.UTF8.GetBytes(s);
    w.Write(b.Length);
    w.Write(b);
}

static void HashTable(BinaryWriter w, string[] names)
{
    w.Write(names.Length);
    foreach (string n in names)
    {
        w.Write(Hash(n));
        KleiString(w, n);
    }
}

// The game's Hash.SDBMLower, which names symbols and anims (KAnimHashedString).
static int Hash(string s)
{
    uint h = 0;
    foreach (char c in s)
    {
        h = char.ToLowerInvariant(c) + (h << 6) + (h << 16) - h;
    }
    return (int)h;
}

static byte[] Png(int width, int height, byte r, byte g, byte b)
{
    byte[] raw = new byte[height * (1 + width * 4)];
    for (int y = 0; y < height; y++)
    {
        int row = y * (1 + width * 4);
        for (int x = 0; x < width; x++)
        {
            int p = row + 1 + x * 4;
            (raw[p], raw[p + 1], raw[p + 2], raw[p + 3]) = (r, g, b, (byte)255);
        }
    }
    using MemoryStream z = new();
    using (ZLibStream zs = new(z, CompressionLevel.Optimal, leaveOpen: true))
    {
        zs.Write(raw);
    }
    using MemoryStream png = new();
    png.Write([0x89, 0x50, 0x4e, 0x47, 0x0d, 0x0a, 0x1a, 0x0a]);
    byte[] header = new byte[13];
    BigEndian(header, 0, (uint)width);
    BigEndian(header, 4, (uint)height);
    (header[8], header[9]) = (8, 6);   // 8 bits, RGBA
    Chunk(png, "IHDR", header);
    Chunk(png, "IDAT", z.ToArray());
    Chunk(png, "IEND", []);
    return png.ToArray();
}

static void Chunk(Stream s, string type, byte[] data)
{
    byte[] len = new byte[4];
    BigEndian(len, 0, (uint)data.Length);
    s.Write(len);
    byte[] body = [.. Encoding.ASCII.GetBytes(type), .. data];
    s.Write(body);
    byte[] crc = new byte[4];
    BigEndian(crc, 0, Crc32(body));
    s.Write(crc);
}

static void BigEndian(byte[] b, int at, uint v)
{
    (b[at], b[at + 1], b[at + 2], b[at + 3]) = ((byte)(v >> 24), (byte)(v >> 16), (byte)(v >> 8), (byte)v);
}

static uint Crc32(byte[] data)
{
    uint c = 0xffffffff;
    foreach (byte d in data)
    {
        c ^= d;
        for (int k = 0; k < 8; k++)
        {
            c = (c & 1) != 0 ? 0xedb88320 ^ (c >> 1) : c >> 1;
        }
    }
    return ~c;
}
