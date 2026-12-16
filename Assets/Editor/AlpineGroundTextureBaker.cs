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
    public const string AsphaltPath = "Assets/Alpine/Alpine Asphalt Albedo.png";
    private const int Size = 1024;

    [MenuItem("Tools/Chasing Horizon/Create Missing Alpine Ground Textures")]
    public static void Ensure()
    {
        Create(MeadowPath, "d384f7fc24814d20bf184ad564112101", true);
        Create(DirtPath, "d384f7fc24814d20bf184ad564112102", false);
        CreateAsphalt();
        var asphalt=AssetDatabase.LoadAssetAtPath<Material>("Assets/Alpine/Alpine Asphalt.mat");
        var asphaltMap=AssetDatabase.LoadAssetAtPath<Texture2D>(AsphaltPath);
        if(asphalt&&asphaltMap&&asphalt.HasProperty("_AsphaltMap")&&!asphalt.GetTexture("_AsphaltMap"))
        {
            // Asset import can assign a GUID before the PNG writer creates its
            // metadata. Bind the imported object, never assume the proposed GUID.
            asphalt.SetTexture("_AsphaltMap",asphaltMap);
            EditorUtility.SetDirty(asphalt);
            AssetDatabase.SaveAssetIfDirty(asphalt);
        }
    }

    private static void CreateAsphalt()
    {
        if (File.Exists(AsphaltPath)) return; // Never overwrite artist edits.
        var pixels = new Color32[Size * Size];
        for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                float u = (float)x / Size, v = (float)y / Size;
                float wx = (Noise(u,v,13,301)-.5f)*.74f, wy = (Noise(u,v,13,347)-.5f)*.74f;
                float edge = Crack(u*20+wx,v*20+wy,20,353);
                float secondary = Crack(u*46+wx*.55f,v*46+wy*.55f,46,379);
                float aa = 20f/Size*.55f;
                float fissure = 1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.002f,.010f+aa,edge));
                float lip = 1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.014f,.063f+aa,edge));
                float mask = Mathf.SmoothStep(0,1,Mathf.InverseLerp(.48f,.66f,Noise(u,v,5,397)));
                float hairline = (1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.005f,.025f+aa*1.8f,secondary)))*mask;
                float grain = (Noise(u,v,704,419)-.5f)*.13f;
                float weather = (Noise(u,v,3,431)-.5f)*.20f+(Noise(u,v,38,449)-.5f)*.075f;
                byte value = (byte)Mathf.RoundToInt(Mathf.Clamp01((1+weather+grain+lip*.23f-fissure*.27f+hairline*.075f)*.5f)*255);
                pixels[y*Size+x] = new Color32(value,value,value,255);
            }
        var texture = new Texture2D(Size,Size,TextureFormat.RGB24,false,true);
        try
        {
            texture.SetPixels32(pixels); texture.Apply();
            File.WriteAllBytes(AsphaltPath,texture.EncodeToPNG());
        }
        finally { Object.DestroyImmediate(texture); }
        if (!File.Exists(AsphaltPath+".meta"))
            File.WriteAllText(AsphaltPath+".meta","fileFormatVersion: 2\nguid: d384f7fc24814d20bf184ad564112103\n"+
                "TextureImporter:\n  serializedVersion: 13\n  textureType: 0\n  textureShape: 1\n");
        AssetDatabase.ImportAsset(AsphaltPath,ImportAssetOptions.ForceSynchronousImport);
        var importer=(TextureImporter)AssetImporter.GetAtPath(AsphaltPath);
        ConfigureImporter(importer);
        importer.sRGBTexture=false;
        var platform=importer.GetDefaultPlatformTextureSettings();
        platform.format=TextureImporterFormat.R8;
        importer.SetPlatformTextureSettings(platform);
        importer.SaveAndReimport();

        float Crack(float px,float py,int period,int seed)
        {
            int cx=Mathf.FloorToInt(px),cy=Mathf.FloorToInt(py);
            float first=float.MaxValue,second=float.MaxValue;
            for(int dy=-1;dy<=1;dy++)
                for(int dx=-1;dx<=1;dx++)
                {
                    int a=cx+dx,b=cy+dy;
                    float ox=Site(a,b,seed),oy=Site(a,b,seed+17);
                    float distance=(a+ox-px)*(a+ox-px)+(b+oy-py)*(b+oy-py);
                    if(distance<first){second=first;first=distance;}else second=Mathf.Min(second,distance);
                }
            return Mathf.Sqrt(second)-Mathf.Sqrt(first);
            float Site(int a,int b,int salt)
            {
                unchecked
                {
                    uint hash=(uint)(((a%period+period)%period)*374761393^((b%period+period)%period)*668265263^salt*1597334677);
                    hash=(hash^(hash>>13))*1274126177u;
                    return (hash&0xffffff)/16777215f;
                }
            }
        }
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
