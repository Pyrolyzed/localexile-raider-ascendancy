// Raider Ascendancy: the passive tree's Raider background and the ascendancy's illustration (Illustration.cs) as 3.24
// drew them.
//
// 3.25 repainted parts of the Raider's background for the Warden (the glowing sword, the belt of flasks, the armour)
// and 3.29's client has only that version. Path of Building keeps GGG's 3.24 tree export, whose ascendancy backgrounds
// sheet holds the 3.24 Raider at 498 pixels; the game's texture is 1300. So this tool takes the game's own 3.29 texture
// from the user's client, finds where the two pictures differ, and paints the 3.24 picture (scaled up) only there: what
// 3.25 did not change stays at full resolution. With -Client324 <a 3.24 client folder or Content.ggpk> it takes the
// 3.24 textures themselves instead (background, ascendancy illustration, class select picture).
//
// Output: the .dds/.dds.header pairs (BC7, full mip chain, as the stock textures) under the mod's client-assets folder,
// which Waypoint installs into Client/Mods/raiderascendancy/files/. Game art: never commit or publish the output.
//
//   RaiderArt --client <LocalExile>\Client --out <mods\raiderascendancy\client-assets> [--cache <folder>] [--client324 <path>]
using System.Security.Cryptography;
using LocalExile.Client.AssetPipeline.Dat64;
using LocalExile.Client.AssetPipeline.Dds;

const string Background = "Art/Textures/Interface/2D/2DArt/UIImages/InGame/Classes/Dex/Raider/PassiveSkillScreenBackground.dds";
string[] FromClient324 = [Background, "Art/2DArt/BaseClassIllustrations/RaiderAscendency.dds",
    "Art/Textures/Interface/2D/2DArt/UIImages/InGame/ArchetypeSelect/Dex/Raider.dds"];
// Path of Building's copy of the 3.24 tree export (src/TreeData/3_24), and where the Raider is on its sheet.
const string SheetUrl = "https://raw.githubusercontent.com/PathOfBuildingCommunity/PathOfBuilding/dev/src/TreeData/3_24/ascendancy-background-3.png";
const string SheetSha256 = "3d9aeda3c2f2a3cd159fa162f6a5b4f8154dea798492489d4d6281cc1163c418";
const int SheetX = 498, SheetY = 1124, SheetSize = 498;

var options = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
for (int i = 0; i + 1 < args.Length; i += 2) options[args[i].TrimStart('-')] = args[i + 1];
if (!options.TryGetValue("client", out var client) || !options.TryGetValue("out", out var output))
{
    Console.Error.WriteLine("usage: RaiderArt --client <LocalExile>\\Client --out <payload folder> [--cache <folder>] [--client324 <path>]");
    return 2;
}

if (options.TryGetValue("client324", out var old))
{
    using var archive = GameArchiveReader.Open(old);
    foreach (string path in FromClient324)
    {
        if (!archive.TryReadFile(path, out var bytes)) { Console.WriteLine($"not in the 3.24 client: {path}"); continue; }
        Write(path, PureImageCodec.DecodeDds(bytes));
    }
    return 0;
}

using (var game = GameArchiveReader.Open(client))
{
    var stock = PureImageCodec.DecodeDds(game.ReadFile(Background));
    var old324 = Crop(PureImageCodec.DecodePng(await Sheet()), SheetX, SheetY, SheetSize, SheetSize);
    Write(Background, Composite(stock, old324, out double changed));
    Console.WriteLine($"background: {changed:P1} of the picture painted from 3.24");
    // The illustration beside the Ranger's start: see Illustration.cs.
    var illustration = Illustration.Restore(PureImageCodec.DecodeDds(game.ReadFile(Illustration.Path)),
        PureImageCodec.DecodeDds(game.ReadFile(Illustration.ClassSelect)), Console.WriteLine);
    if (illustration is not null) Write(Illustration.Path, illustration);
}
return 0;

void Write(string path, RgbaImage image)
{
    var dds = DdsTextureConverter.ConvertFromRgba(image, PoeDdsFormat.Bc7);
    string file = Path.Combine([output, .. path.ToLowerInvariant().Split('/')]);
    DdsTextureConverter.WritePair(file, dds);
    Console.WriteLine($"wrote {file} ({image.Width}x{image.Height}, {dds.MipCount} mips)");
}

async Task<byte[]> Sheet()
{
    string cache = options.TryGetValue("cache", out var c) ? c : Path.Combine(AppContext.BaseDirectory, "cache");
    string file = Path.Combine(cache, "ascendancy-background-3.png");
    if (!File.Exists(file) || Hash(File.ReadAllBytes(file)) != SheetSha256)
    {
        Console.WriteLine($"downloading {SheetUrl}");
        using var http = new HttpClient();
        byte[] downloaded = await http.GetByteArrayAsync(SheetUrl);
        if (Hash(downloaded) != SheetSha256) throw new InvalidDataException("Path of Building's 3.24 ascendancy sheet is not the expected file.");
        Directory.CreateDirectory(cache);
        File.WriteAllBytes(file, downloaded);
    }
    return File.ReadAllBytes(file);
}

static string Hash(byte[] bytes) => Convert.ToHexStringLower(SHA256.HashData(bytes));

static RgbaImage Crop(RgbaImage image, int x0, int y0, int w, int h)
{
    var pixels = new byte[w * h * 4];
    for (int y = 0; y < h; y++) Array.Copy(image.Pixels, ((y0 + y) * image.Width + x0) * 4, pixels, y * w * 4, w * 4);
    return new RgbaImage(w, h, pixels);
}

// The 3.29 texture, with the 3.24 picture (scaled to it) painted where the two differ at the 3.24 picture's size. The
// difference is the largest colour channel's, eased in between 12 and 36 (block compression alone stays under that),
// grown by 4 pixels and softened, so the painted parts blend in. Alpha (the round frame) stays the texture's.
static RgbaImage Composite(RgbaImage stock, RgbaImage old, out double changed)
{
    int n = old.Width;
    var small = stock.ResizePremultipliedArea(n, n);
    var mask = new float[n * n];
    for (int i = 0; i < n * n; i++)
    {
        int d = 0;
        for (int c = 0; c < 3; c++) d = Math.Max(d, Math.Abs(small.Pixels[i * 4 + c] - old.Pixels[i * 4 + c]));
        float t = Math.Clamp((d - 12) / 24f, 0, 1);
        mask[i] = t * t * (3 - 2 * t);
    }
    mask = Blur(Grow(mask, n, 4), n, 3);
    changed = mask.Average();

    var large = old.ResizeBilinear(stock.Width, stock.Height);
    var result = (byte[])stock.Pixels.Clone();
    float scale = (float)n / stock.Width;
    for (int y = 0; y < stock.Height; y++)
        for (int x = 0; x < stock.Width; x++)
        {
            float m = Sample(mask, n, (x + 0.5f) * scale - 0.5f, (y + 0.5f) * scale - 0.5f);
            if (m <= 0) continue;
            int i = (y * stock.Width + x) * 4;
            for (int c = 0; c < 3; c++) result[i + c] = (byte)Math.Round(stock.Pixels[i + c] * (1 - m) + large.Pixels[i + c] * m);
        }
    return new RgbaImage(stock.Width, stock.Height, result);
}

static float[] Grow(float[] mask, int n, int radius)
{
    var result = new float[mask.Length];
    for (int y = 0; y < n; y++)
        for (int x = 0; x < n; x++)
        {
            float m = 0;
            for (int dy = -radius; dy <= radius; dy++)
                for (int dx = -radius; dx <= radius; dx++)
                {
                    int sx = x + dx, sy = y + dy;
                    if (sx >= 0 && sy >= 0 && sx < n && sy < n) m = Math.Max(m, mask[sy * n + sx]);
                }
            result[y * n + x] = m;
        }
    return result;
}

static float[] Blur(float[] mask, int n, int radius)
{
    var result = new float[mask.Length];
    for (int y = 0; y < n; y++)
        for (int x = 0; x < n; x++)
        {
            float sum = 0; int count = 0;
            for (int dy = -radius; dy <= radius; dy++)
                for (int dx = -radius; dx <= radius; dx++)
                {
                    int sx = x + dx, sy = y + dy;
                    if (sx >= 0 && sy >= 0 && sx < n && sy < n) { sum += mask[sy * n + sx]; count++; }
                }
            result[y * n + x] = sum / count;
        }
    return result;
}

static float Sample(float[] mask, int n, float x, float y)
{
    x = Math.Clamp(x, 0, n - 1); y = Math.Clamp(y, 0, n - 1);
    int x0 = (int)x, y0 = (int)y, x1 = Math.Min(x0 + 1, n - 1), y1 = Math.Min(y0 + 1, n - 1);
    float fx = x - x0, fy = y - y0;
    return (mask[y0 * n + x0] * (1 - fx) + mask[y0 * n + x1] * fx) * (1 - fy) + (mask[y1 * n + x0] * (1 - fx) + mask[y1 * n + x1] * fx) * fy;
}
