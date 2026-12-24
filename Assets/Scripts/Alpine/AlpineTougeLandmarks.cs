using System.Collections;
using UnityEngine;

public sealed partial class AlpineEndlessRoad
{
    private IEnumerator FlowerField(Transform root, Paint palette)
    {
        // Broken drifts of poppies and daisies up high, curved rows of purple
        // and gold near the valley. Every stem starts on the rendered triangle.
        bool upper = palette == Paint.Rowan;
        var plants = RentMesh();
        try
        {
            for (int i = -24; i <= 24; i++)
            {
                for (int j = -26; j <= 26; j++)
                {
                    uint hash = ForestHash(i,j,seed+(upper ? 347 : 813));
                    float x = (i+(hash&255)/255f)*.46f;
                    float z = (j+((hash>>8)&255)/255f)*.5f;
                    float wave = x+1.6f*Mathf.Sin(z*.28f);
                    if (x*x*.008f+z*z*.006f > .81f+.28f*((hash>>16)&255)/255f ||
                        Mathf.Abs(wave) < .58f || (!upper && Mathf.Repeat(wave,3.6f)<.55f)) continue;
                    Vector3 p = root.TransformPoint(new Vector3(x,0,z));
                    Nearest(p,out float clearance,out _,false);
                    if (clearance < roadHalfWidth+VergeWidth+.6f) continue;
                    p.y = TerrainMeshHeight(p.x,p.z)-.035f;
                    p = root.InverseTransformPoint(p);
                    float patch = upper ? Mathf.PerlinNoise(x*.22f+17,z*.18f+59) : Mathf.Repeat(wave/10.8f,1);
                    Color petals = patch < .34f ? new Color32(255,180,37,255) : patch < .49f ?
                        new Color32(255,249,209,255) : upper ? new Color32(247,77,66,255) : new Color32(169,115,239,255);
                    float h = .43f+(hash>>24)*.0012f;
                    float a = (hash%628)*.01f;
                    Vector3 right = new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
                    Vector3 across = Vector3.Cross(right,Vector3.up);
                    Vector3 head = p+Vector3.up*h+right*.09f;
                    Color leaf = new Color(.36f,.57f,.18f);
                    plants.Quad(p-across*.036f,head-across*.018f,head+across*.018f,p+across*.036f,leaf);
                    plants.Quad(p+across*.036f,head+across*.018f,head-across*.018f,p-across*.036f,leaf);
                    plants.Triangle(p-right*.06f,p+across*.26f+Vector3.up*h*.7f,p+right*.06f,leaf);
                    for (int k = 0; k < 5; k++)
                    {
                        float t = k*1.256637f;
                        Vector3 radial = right*Mathf.Cos(t)+across*Mathf.Sin(t);
                        Vector3 edge = head+radial*.139f+Vector3.up*(.047f+.045f*Mathf.Cos(t));
                        Vector3 side = Vector3.Cross(Vector3.up,radial)*.082f;
                        plants.Triangle(head,edge-side,edge+side,petals);
                    }
                }
                if ((i&3)==0) yield return null;
            }
            foreach (var step in Steps(plants.BakeSteps("Meadow blooms",root,GrassMaterial,false,false,
                maximumUploadVertices:16380))) yield return step;
        }
        finally { ReturnMesh(plants); }
    }

    private sealed partial class HillsideBuilder
    {
        private float Ground(float x, float z)
        {
            var world = site.centre+site.rotation*new Vector3(x,0,z);
            return course.TerrainMeshHeight(world.x,world.z)-site.centre.y;
        }

        private void SolarFarm(Transform root)
        {
            // One mesh for all eight banks. Size the buried part of each leg
            // for the lowest sampled pad, rather than flattening the hillside.
            var centres = new Vector3[8];
            float bottom = 0;
            for (int row = 0; row < 4; row++)
                for (int bank = -1; bank <= 1; bank+=2)
                {
                    float x = bank*6.18f, z = (row-1.5f)*4.7f;
                    float y = Ground(x,z)+1.74f;
                    centres[row*2+(bank+1)/2] = new Vector3(x,y,z);
                    for (int u = -4; u <= 4; u+=4)
                        bottom = Mathf.Min(bottom,FootBottom(x+u,z,.23f,.29f,y-.06f)-y);
                }
            for (int u = -4; u <= 4; u+=4)
            {
                Box(u,(bottom-.06f)*.5f,0,.23f,-.06f-bottom,.29f,PaddockSteel);
                PadBeam(mesh,new Vector3(u,-.74f,0),new Vector3(u,.58f,1.12f),.12f,Slate);
            }
            Box(0,-.19f,0,10,.18f,.24f,PaddockNavy);
            Vector3 slope = new Vector3(0,.86f,1.34f), r = Vector3.right*.98f;
            mesh.UsePanelUVs = false;
            for (int cell = -2; cell <= 2; cell++)
            {
                Vector3 c = Vector3.right*(cell*2);
                mesh.Quad(c-r-slope,c-r+slope,c+r+slope,c+r-slope,new Color32(53,91,149,240));
                mesh.SetLastQuadUV(-Vector2.one,Vector2.one);
            }
            mesh.UsePanelUVs = true;
            for (int side = -1; side <= 1; side+=2)
                Box(0,side*.86f,side*1.34f,10.1f,.11f,.105f,PaddockSteel);
            mesh.PreparePropInk();
            Mesh rack = mesh.ToMesh("Solar rack");
            foreach (var centre in centres)
                course.InkHillside(course.HillsideInstance(root,"Solar rack",rack,centre));
            mesh.Reuse(default);
            mesh.UsePanelUVs = true;
            float baseY = Ground(0,1);
            Foot(0,1,1.75f,1.23f,baseY+.26f,Slate);
            Box(0,baseY+1.16f,1,1.49f,1.88f,1.02f,Cream);
            Box(0,baseY+2.13f,1,1.69f,.14f,1.19f,Slate);
            for (int i = 0; i < 4; i++) Box(0,baseY+.66f+i*.13f,.48f,1,.066f,.08f,Slate);
            Box(0,baseY+1.6f,.46f,.45f,.39f,.09f,Gold);
        }

        private void Sponsor(Transform root)
        {
            float y = Mathf.Max(Ground(-2.5f,0),Ground(2.5f,0))+3.08f;
            for (int side = -1; side <= 1; side+=2)
            {
                float x = side*2.5f;
                Foot(x,0,.29f,.32f,y+1.1f,PaddockSteel);
                Foot(x,1.5f,.32f,.32f,Ground(x,1.5f)+.27f,Slate);
                PadBeam(mesh,new Vector3(x,Ground(x,1.5f)+.18f,1.5f),new Vector3(x,y,.1f),.16f,Slate);
            }
            bool tyre = site.paint == Paint.Rowan, tea = site.paint == Paint.Honey;
            Color paper = tyre ? PaddockRed : tea ? Jade : new Color32(39,98,173,255);
            Color trim = tyre ? Gold : tea ? Cream : new Color32(97,222,232,255);
            Fascia(mesh,new Vector3(0,y,-.19f),8.64f,2.9f,.31f,.12f,PaddockInk);
            Fascia(mesh,new Vector3(0,y,-.37f),8.42f,2.7f,.12f,.09f,paper);
            Box(.99f,y-.32f,-.456f,5.3f,.06f,.055f,trim);
            course.PaddockLabel(root,tyre ? "APEX" : tea ? "KIRI" : "VOLT",new Vector3(.94f,y+.39f,-.49f),
                new Vector2(5.6f,1.46f),13);
            course.PaddockLabel(root,tyre ? "PERFORMANCE TIRES" : tea ? "MOUNTAIN TEA" : "SOLAR ENERGY",
                new Vector3(.94f,y-.76f,-.49f),new Vector2(5.6f,.61f),4.6f);
            if (tyre)
                for (int i = 0; i < 3; i++)
                {
                    Vector3 a = new Vector3(-3.87f+i*.56f,y-.89f,-.47f);
                    Vector3 b = a+new Vector3(.68f,1.78f,0);
                    mesh.Quad(a,b,b+Vector3.right*.39f,a+Vector3.right*.39f,i == 2 ? PaddockPaper : trim);
                }
            else if (tea)
            {
                Vector3 p = new Vector3(-2.78f,y+.26f,-.47f);
                for (int i = 0; i < 16; i++)
                {
                    Vector3 Ray(int k) => Quaternion.Euler(0,0,-22.5f*k)*Vector3.up*.78f;
                    mesh.Triangle(p,p+Ray(i),p+Ray(i+1),Gold);
                }
                Vector3 origin = new Vector3(-2.78f,y-.83f,-.51f);
                mesh.Triangle(origin+Vector3.up*1.31f,origin+Vector3.right*1.07f,origin-Vector3.right*1.07f,Cream);
            }
            else
            {
                Vector3 Bolt(float x, float h) => new Vector3(-2.79f+x,y+h,-.47f);
                Vector3 tip = Bolt(-.1f,-.12f), elbow = Bolt(.65f,1.03f);
                mesh.Quad(Bolt(-.82f,-.12f),Bolt(-.08f,1.03f),elbow,tip,trim);
                mesh.Quad(tip,Vector3.Lerp(tip,elbow,.27f),Bolt(.84f,.19f),Bolt(-.56f,-1.08f),PaddockPaper);
            }
        }
    }
}
