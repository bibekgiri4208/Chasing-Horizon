using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

// Tileable painted albedo assets, not a flat tint or per-frame texture synthesis.
public static class AlpineGroundTextureBaker
{
    public const string MeadowPath = "Assets/Alpine/Alpine Meadow Albedo.png";
    public const string DirtPath = "Assets/Alpine/Alpine Verge Dirt.png";
    private const int Size = 1024;

    [MenuItem("Tools/Chasing Horizon/Create Missing Alpine Ground Textures")]
    public static void Ensure()
    {
        Create(MeadowPath, "d384f7fc24814d20bf184ad564112101", true);
        Create(DirtPath, "d384f7fc24814d20bf184ad564112102", false);
    }

    private static void Create(string path, string guid, bool meadow)
    {
        // An artist can replace/tune either PNG without a scene refresh erasing it.
        if (File.Exists(path))
        {
            // Repair incompatible old importer state without touching the PNG.
            var existing = AssetImporter.GetAtPath(path) as TextureImporter;
            if (!existing)
            {
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
                existing = AssetImporter.GetAtPath(path) as TextureImporter;
            }
            if (existing && existing.textureShape != TextureImporterShape.Texture2D) ConfigureImporter(existing);
            return;
        }
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        var pixels = new Color32[Size * Size];
        for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                float u = (float)x / Size, v = (float)y / Size;
                float broad = Noise(u, v, 4, 17) * .48f + Noise(u, v, 8, 39) * .32f + Noise(u, v, 16, 71) * .20f;
                float fine = Noise(u, v, 64, 83) * .65f + Noise(u, v, 128, 107) * .35f;
                float dry = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.48f, .78f, Noise(u, v, 8, 153)));
                Color color;
                if (meadow)
                {
                    color = Color.Lerp(new Color(.27f,.39f,.20f), new Color(.61f,.67f,.37f),
                        Mathf.Clamp01((broad - .2f) * 1.65f));
                    color = Color.Lerp(color, new Color(.64f,.62f,.39f), dry * .33f);
                    color *= .88f + fine * .24f;
                }
                else
                {
                    color = Color.Lerp(new Color(.49f,.47f,.39f), new Color(.74f,.71f,.59f), broad);
                    color *= .89f + fine * .22f;
                }
                color.a = .18f + Noise(u, v, 32, 199) * .64f;
                pixels[y * Size + x] = color;
            }

        var random = new System.Random(meadow ? 41027 : 91081);
        float Next() => (float)random.NextDouble();
        // Wrapped, tapered brush strokes are visible grass fibres / dry blades.
        // Dirt uses shorter, wider strokes for granular grit and little pebbles.
        for (int i = 0; i < (meadow ? 34000 : 23000); i++)
        {
            float x = Next() * Size, y = Next() * Size;
            float angle = meadow ? -.65f + Next() * 1.30f : Next() * Mathf.PI * 2;
            float length = meadow ? 3 + Next() * 15 : 1 + Next() * 3.5f;
            float width = meadow ? .5f + Next() * .9f : .6f + Next() * 1.5f;
            Color ink = meadow
                ? Color.Lerp(new Color(.25f,.37f,.18f), new Color(.79f,.79f,.48f), Next())
                : Color.Lerp(new Color(.37f,.36f,.31f), new Color(.85f,.81f,.67f), Next());
            Stroke(pixels, x, y, Mathf.Sin(angle) * length, Mathf.Cos(angle) * length,
                width, ink, meadow ? .18f + Next() * .32f : .20f + Next() * .34f);
        }
        var texture = new Texture2D(Size, Size, TextureFormat.RGBA32, false);
        try
        {
            texture.SetPixels32(pixels); texture.Apply();
            File.WriteAllBytes(path, texture.EncodeToPNG());
        }
        finally { Object.DestroyImmediate(texture); }
        if (!File.Exists(path + ".meta"))
            File.WriteAllText(path + ".meta", "fileFormatVersion: 2\nguid: " + guid +
                "\nTextureImporter:\n  serializedVersion: 13\n  textureType: 0\n  textureShape: 1\n");
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        ConfigureImporter(importer);
    }

    private static void ConfigureImporter(TextureImporter importer)
    {
        importer.textureType = TextureImporterType.Default;
        importer.textureShape = TextureImporterShape.Texture2D;
        importer.sRGBTexture = true;
        importer.mipmapEnabled = true;
        importer.wrapMode = TextureWrapMode.Repeat;
        importer.filterMode = FilterMode.Trilinear;
        importer.anisoLevel = 8;
        importer.alphaIsTransparency = false;
        importer.alphaSource = TextureImporterAlphaSource.FromInput;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.maxTextureSize = Size;
        var platform = importer.GetDefaultPlatformTextureSettings();
        platform.maxTextureSize = Size;
        platform.format = TextureImporterFormat.RGBA32;
        platform.textureCompression = TextureImporterCompression.Uncompressed;
        importer.SetPlatformTextureSettings(platform);
        importer.SaveAndReimport();
    }

    private static void Stroke(Color32[] pixels, float x, float y, float dx, float dy,
        float width, Color ink, float opacity)
    {
        float lengthSquared = dx * dx + dy * dy;
        int minX = Mathf.FloorToInt(Mathf.Min(x, x + dx) - width - 1);
        int maxX = Mathf.CeilToInt(Mathf.Max(x, x + dx) + width + 1);
        int minY = Mathf.FloorToInt(Mathf.Min(y, y + dy) - width - 1);
        int maxY = Mathf.CeilToInt(Mathf.Max(y, y + dy) + width + 1);
        for (int py = minY; py <= maxY; py++)
            for (int px = minX; px <= maxX; px++)
            {
                float t = Mathf.Clamp01(((px - x) * dx + (py - y) * dy) / lengthSquared);
                float distance = new Vector2(px - x - dx * t, py - y - dy * t).magnitude;
                float coverage = Mathf.Clamp01((width * (1 - t * .70f) + .6f - distance) * 1.3f) * opacity;
                int index = ((py % Size + Size) % Size) * Size + (px % Size + Size) % Size;
                Color previous = pixels[index];
                Color result = Color.Lerp(previous, ink, coverage);
                result.a = previous.a;
                pixels[index] = result;
            }
    }

    private static float Noise(float u, float v, int period, int seed)
    {
        float x = u * period, y = v * period;
        int ix = Mathf.FloorToInt(x), iy = Mathf.FloorToInt(y);
        float fx = x - ix, fy = y - iy;
        fx = fx * fx * (3 - 2 * fx); fy = fy * fy * (3 - 2 * fy);
        return Mathf.Lerp(Mathf.Lerp(Hash(ix, iy), Hash(ix + 1, iy), fx),
            Mathf.Lerp(Hash(ix, iy + 1), Hash(ix + 1, iy + 1), fx), fy);

        float Hash(int a, int b)
        {
            unchecked
            {
                uint hash = (uint)(((a % period + period) % period) * 374761393 ^
                    ((b % period + period) % period) * 668265263 ^ seed * 1597334677);
                hash = (hash ^ (hash >> 13)) * 1274126177u;
                return (hash & 0x00ffffff) / 16777215f;
            }
        }
    }
}
