// SPDX-License-Identifier: MIT
using Godot;
using Prlx.Simulation;

namespace Prlx.Game;

internal static class PlanetMaps
{
    private static readonly Dictionary<string, ImageTexture> Relief = new();

    internal static ImageTexture? Slopes(string id)
    {
        if (PlanetRelief.For(id) is not { } grid) return null;
        if (Relief.TryGetValue(id, out var texture)) return texture;
        var samples = new byte[PlanetRelief.Width * PlanetRelief.Height * 2];
        static byte Pack(double slope) => (byte)Math.Clamp(Math.Round(slope * 512) + 128, 0, 255);
        int i = 0;
        for (int y = 0; y < PlanetRelief.Height; y++)
            for (int x = 0; x < PlanetRelief.Width; x++)
            {
                var slope = grid.Slope(x, y);
                samples[i++] = Pack(slope.East);
                samples[i++] = Pack(slope.South);
            }
        using var map = Image.CreateFromData(PlanetRelief.Width, PlanetRelief.Height, false, Image.Format.Rg8, samples);
        map.GenerateMipmaps();
        return Relief[id] = ImageTexture.CreateFromImage(map);
    }

    // One entry per mapped body, plus a bounded working set for small objects.
    private static readonly Dictionary<string, (Image Pixels, ImageTexture Texture)> Cache = new();
    private static readonly Queue<string> Generated = new();

    internal static (Image Pixels, ImageTexture Texture) Get(string id)
    {
        if (Cache.TryGetValue(id, out var item)) return item;
        string resource = id switch
        {
            "sat/saturn-I" => "mimas",
            "sat/saturn-II" => "enceladus",
            "sat/saturn-III" => "tethys",
            "sat/saturn-IV" => "dione",
            "sat/saturn-V" => "rhea",
            "sat/saturn-VIII" => "iapetus",
            _ => id
        };
        using var stream = typeof(PlanetMaps).Assembly.GetManifestResourceStream($"planet.{resource}.jpg");
        Image pixels;
        if (stream != null)
        {
            byte[] data = new byte[stream.Length];
            stream.ReadExactly(data);
            pixels = new Image();
            if (pixels.LoadJpgFromBuffer(data) != Error.Ok) throw new InvalidDataException(id);
            var crop = resource switch
            {
                "mimas" => new Rect2I(75, 60, 1164, 582),
                "enceladus" => new Rect2I(34, 32, 1218, 609),
                "dione" => new Rect2I(61, 48, 1188, 594),
                "iapetus" => new Rect2I(49, 42, 1190, 595),
                _ => default
            };
            if (crop.Size.X > 0)
            {
                using var sheet = pixels;
                pixels = sheet.GetRegion(crop);
            }
            if (resource == "vesta")
            {
                // PIA14703 ends at the south pole and lacks the northern cap.
                using var survey = pixels;
                pixels = Generate(id);
                pixels.Resize(1280, 640, Image.Interpolation.Bilinear);
                for (int y = 0; y < 467; y++)
                {
                    float coverage = Mathf.SmoothStep(0, 42, y) * Mathf.SmoothStep(0, 42, 466 - y);
                    float caption = Mathf.SmoothStep(404, 428, y);
                    for (int x = 0; x < 1280; x++)
                    {
                        var measured = survey.GetPixel(x, y);
                        float weight = coverage * (1 - caption * (1 - Mathf.SmoothStep(228, 250, x)));
                        pixels.SetPixel(x, y + 173, pixels.GetPixel(x, y + 173).Lerp(measured, weight));
                    }
                }
            }
            if (resource != id || resource == "vesta") BlendMeridian(pixels);
        }
        else
        {
            if (Generated.Count == 12) Cache.Remove(Generated.Dequeue());
            Generated.Enqueue(id);
            pixels = Generate(id);
        }
        pixels.GenerateMipmaps();
        return Cache[id] = (pixels, ImageTexture.CreateFromImage(pixels));
    }

    // The JPL sheets include a border at the longitude wrap. Interpolate
    // across the border and taper the correction into the adjacent samples.
    private static void BlendMeridian(Image image)
    {
        int last = image.GetWidth() - 1;
        for (int y = 0; y < image.GetHeight(); y++)
        {
            Color middle = image.GetPixel(2, y).Lerp(image.GetPixel(last - 2, y), .5f);
            for (int i = 0; i < 8; i++)
            {
                float weight = Mathf.SmoothStep(1, 8, i);
                image.SetPixel(i, y, middle.Lerp(image.GetPixel(i, y), weight));
                image.SetPixel(last - i, y, middle.Lerp(image.GetPixel(last - i, y), weight));
            }
        }
    }

    private static Image Generate(string id)
    {
        var category = BodyCatalog.Find(id)?.Category ?? (id == World.Phobos ? BodyType.Moon : BodyType.Minor);
        int seed = 17;
        foreach (char c in id) seed = unchecked(seed * 31 + c);
        using var noise = new FastNoiseLite { Seed = seed, Frequency = 1, FractalOctaves = 4 };
        var tint = new Color(World.Sites.FirstOrDefault(b => b.Id == id)?.Tint ?? (category switch
        {
            BodyType.Moon => "b3aca4",
            BodyType.Comet => "675e56",
            BodyType.Dwarf => "c2b49e",
            _ => id == "sun" ? "ffbd64" : "948478"
        }));
        int scale = category == BodyType.Moon ? 9 : category == BodyType.Comet ? 4 : 6;
        var pixels = Image.CreateEmpty(256, 128, false, Image.Format.Rgb8);
        for (int j = 0; j < 128; j++)
        {
            var (z, r) = MathF.SinCos(MathF.PI * (.5f - (j + .5f) / 128));
            for (int i = 0; i < 256; i++)
            {
                var (x, y) = MathF.SinCos(MathF.Tau * ((i + .5f) / 256 - .5f));
                float a = noise.GetNoise3D(x * r * scale, y * r * scale, z * scale);
                float crater = MathF.Max(0, a - .25f);
                pixels.SetPixel(i, j, tint * (.87f + .46f * a - 1.25f * crater));
            }
        }
        return pixels;
    }

    // Shared simulation pole and period for the two bodies with playable surfaces.
    internal static Basis ToLocal(string id, double time)
    {
        double rate = id switch
        {
            World.Moon => 2.6617e-6,
            World.Mars => Atmosphere.RotationRate,
            "earth" => 7.292115e-5,
            "mercury" => 1.24e-6,
            "venus" => -2.99e-7,
            "jupiter" => .00017585,
            "saturn" => .0001638,
            "uranus" => -.0001012,
            "neptune" => .00010834,
            "pluto" => -.00001139,
            _ => .00005
        };
        var pose = Rotation.FromRadians(TransferPlan.Pole * (time * rate)) * Frames.Look(-TransferPlan.Pole, Vec3.Up);
        return SurveyView.Axes(pose.Inverse);
    }
}
