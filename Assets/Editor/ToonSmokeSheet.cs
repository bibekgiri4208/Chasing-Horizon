using System.IO;
using UnityEditor;
using UnityEngine;

// Original billboard art: eight poses of four different puffs, baked once for both cars.
public static class ToonSmokeSheet
{
    const int Tile = 128, Columns = 8, Rows = 4;
    const string Path = "Assets/Effects/Toon Smoke Cells.png";
    struct Lobe { public float x,y,r,z; }

    [MenuItem("Tools/Chasing Horizon/Bake Toon Smoke Sheet")]
    public static void Bake()
    {
        var pixels = new Color32[Tile*Columns*Tile*Rows];
        Color32 shadow=new Color32(156,169,181,255), body=new Color32(206,214,216,255);
        Color32 light=new Color32(237,239,232,255), rim=new Color32(137,151,164,255);
        for(int row=0;row<Rows;row++) for(int pose=0;pose<Columns;pose++)
        {
            float t=pose/(Columns-1f);
            var lobes=new Lobe[7+row%2];
            for(int j=0;j<lobes.Length;j++)
            {
                float a=j*Mathf.PI*2/lobes.Length + row*.69f + t*(.28f+.09f*Mathf.Sin(j+row));
                float spread=.17f+.13f*t+.14f*t*t*t;
                lobes[j]=new Lobe {x=Mathf.Cos(a)*spread*1.12f+.029f*Mathf.Sin(3*j+row),
                    y=Mathf.Sin(a)*spread*.8f+t*.032f*Mathf.Sin(j+row),
                    r=(.37f+.08f*Mathf.Sin(1.7f*j+row))*(1f-.49f*t*t),
                    z=.038f*Mathf.Sin(2.1f*j+row)};
            }
            for(int y=0;y<Tile;y++)for(int x=0;x<Tile;x++)
            {
                float u=(x+.5f)/Tile*2-1,v=(y+.5f)/Tile*2-1;
                float radius=.47f*(1-t*t);
                float edge=Mathf.Sqrt(u*u+v*v)-radius,front=-2,lighting=0;
                void Sample(float dx,float dy,float r,float z)
                {
                    float rr=dx*dx+dy*dy;
                    edge=Mathf.Min(edge,Mathf.Sqrt(rr)-r);
                    if(rr>=r*r)return;
                    float dome=Mathf.Sqrt(r*r-rr);
                    if(z+dome<=front)return;
                    front=z+dome;
                    lighting=(-.40f*dx+.70f*dy+.52f*dome)/r;
                }
                Sample(u,v,radius,-.16f);
                foreach(var l in lobes)Sample(u-l.x,v-l.y,l.r,l.z);
                Color32 c=lighting>.61f?light:lighting>.06f?body:shadow;
                if(edge>-.015f && lighting<.34f)c=rim;
                c.a=(byte)Mathf.RoundToInt(255*Mathf.Clamp01(.5f-edge*Tile*.5f));
                pixels[(row*Tile+y)*(Tile*Columns)+pose*Tile+x]=c;
            }
        }
        var image=new Texture2D(Tile*Columns,Tile*Rows,TextureFormat.RGBA32,false);
        image.SetPixels32(pixels);image.Apply();
        File.WriteAllBytes(Path,image.EncodeToPNG());Object.DestroyImmediate(image);
        AssetDatabase.ImportAsset(Path);
        var im=(TextureImporter)AssetImporter.GetAtPath(Path);
        im.alphaIsTransparency=true;im.wrapMode=TextureWrapMode.Clamp;
        im.mipmapEnabled=true;im.filterMode=FilterMode.Trilinear;
        im.textureCompression=TextureImporterCompression.Uncompressed;im.SaveAndReimport();
        var material=AssetDatabase.LoadAssetAtPath<Material>("Assets/Effects/Tire Smoke.mat");
        material.SetTexture("_BaseMap",AssetDatabase.LoadAssetAtPath<Texture2D>(Path));
        EditorUtility.SetDirty(material);AssetDatabase.SaveAssets();
    }
}
