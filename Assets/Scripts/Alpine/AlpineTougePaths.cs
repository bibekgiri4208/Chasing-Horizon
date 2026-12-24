using System.Collections;
using UnityEngine;

public sealed partial class AlpineEndlessRoad
{
    private void PlantDistrict(Transform parent, District area)
    {
        // Frame the openings with the same maples as the road. Keep the
        // courtyard, the mouth of the turnout and the lake sightline open.
        void Tree(float x, float z, float h) =>
            PlaceTougeMaple(parent, new Vector3(x,TerrainMeshHeight(x,z),z),h);
        var beds = RentMesh();
        var flowers = RentMesh();
        void Garden(float x, float z, float size)
        {
            // Plant irregular clusters around the foundations. Let the lower
            // lobes overlap the lawn and seat every flower on its own triangle.
            Vector3 Ground(float u, float v) => new Vector3(u,TerrainMeshHeight(u,v),v);
            float angle = (ForestHash((int)x,(int)z,seed)%628)*.01f;
            beds.Bush(Ground(x,z)-Vector3.up*(size*.1f),size,angle,new Color(.44f,.56f,.28f));
            for (int i = 0; i < 16; i++)
            {
                float a = angle+i*2.4f;
                float radius = size*(.72f+.43f*Mathf.Sin(i*4));
                Vector3 p = Ground(x+Mathf.Cos(a)*radius,z+Mathf.Sin(a)*radius)-Vector3.up*.025f;
                float h = .39f+.11f*Mathf.Sin(i);
                flowers.GrassClump(p,h,a,new Color(.49f,.65f,.29f));
                TougeWildflower(flowers,p,h,a,i%3 == 0);
            }
        }
        try
        {
            switch (area)
            {
                case District.PineCamp:
                    Tree(90,182,8); Tree(93,175,6); Tree(87,164,9);
                    Tree(82,190,5); Tree(78,161,5);
                    Garden(82,167,.94f); Garden(82,168,.65f); Garden(85,176,.85f);
                    Garden(74,182,.8f); Garden(74.8f,182.4f,.53f);
                    break;
                case District.CedarHollow:
                    Tree(-81,104,7.8f); Tree(-81,88,6.6f); Tree(-91,109,6);
                    Tree(-72,119,5.4f); Tree(-80,127,8); Tree(-68,86,5);
                    Garden(-69,93,1.2f); Garden(-68.2f,94,.8f); Garden(-67.3f,98,.85f);
                    Garden(-78.5f,95,1.1f); Garden(-89,92.6f,1); Garden(-80,107,.8f);
                    Garden(-96,108,.92f); Garden(-80,118,1.2f); Garden(-78.7f,118,.7f);
                    Garden(-70,124,1.25f); Garden(-69,123.4f,.83f);
                    break;
                case District.PassParking:
                    Tree(-87,229,8); Tree(-84,220,6); Tree(-78,212,7); Tree(-70,210,5);
                    Garden(-76,237,1.05f); Garden(-74.7f,236,.9f); Garden(-70,211,.8f);
                    break;
                case District.LakeLookout:
                    Tree(-78,381,9); Tree(-86,387,6); Tree(-76,403,5.5f);
                    Garden(-74,386,1.2f); Garden(-73,385.6f,.79f); Garden(-77,396,1.1f);
                    Garden(-68,401,.8f); Garden(-61,404,1);
                    break;
            }
            beds.Bake("Garden shrubs",parent,FoliageMaterial,false,false);
            var blooms = flowers.Bake("Wildflower beds",parent,GrassMaterial,false,false);
            if (blooms) CullDistantGrass(blooms.transform);
        }
        finally { ReturnMesh(flowers); ReturnMesh(beds); }

    }

    private void GroundPatch(AlpineMesh ground, Transform frame, Vector3 min, Vector3 max)
    {
        Vector3 Grid(int x, int z) => frame.InverseTransformPoint(new Vector3(x*GroundGrid,GridHeight(x,z),z*GroundGrid));
        for (int x = Mathf.FloorToInt(min.x/GroundGrid); x*GroundGrid < max.x; x++)
            for (int z = Mathf.FloorToInt(min.z/GroundGrid); z*GroundGrid < max.z; z++)
                ground.Quad(Grid(x,z),Grid(x,z+1),Grid(x+1,z+1),Grid(x+1,z),Color.white);
    }

    // Clip walking trails to the actual terrain triangles. The meadow shader
    // uses zero coverage for the worn dirt seen at the road shoulders.
    private void BuildPaths(Transform parent, District area)
    {
        var ground = RentMesh();
        var dirt = RentMesh();
        try
        {
            void Trail(float width, params (float x, float z)[] points)
            {
                Vector3 At(int i) => new Vector3(points[i].x,0,points[i].z);
                Vector3 left = default, right = default;
                for (int i = 0; i < points.Length; i++)
                {
                    Vector3 dir = At(Mathf.Min(i+1,points.Length-1))-At(Mathf.Max(i-1,0));
                    Vector3 across = Vector3.Cross(Vector3.up,dir.normalized)*(width*.5f+.28f);
                    Vector3 a = At(i)-across, b = At(i)+across;
                    if (i > 0)
                    {
                        int begin = ground.VertexCount;
                        Vector3 min = Vector3.Min(Vector3.Min(left,right),Vector3.Min(a,b));
                        Vector3 max = Vector3.Max(Vector3.Max(left,right),Vector3.Max(a,b));
                        GroundPatch(ground,parent,min,max);
                        // A grass-to-gravel shoulder on either side, feathered
                        // along the same cross-sections as the central tread.
                        void Strip(float from, float to, float fadeFrom, float fadeTo)
                        {
                            Vector3 l = Vector3.Lerp(left,right,from), r = Vector3.Lerp(left,right,to);
                            Vector3 u = Vector3.Lerp(a,b,from), v = Vector3.Lerp(a,b,to);
                            dirt.OverlayTriangle(ground,begin,ground.VertexCount,l,u,v,Color.clear,.016f,
                                new Vector3(fadeFrom,fadeFrom,fadeTo));
                            dirt.OverlayTriangle(ground,begin,ground.VertexCount,l,v,r,Color.clear,.016f,
                                new Vector3(fadeFrom,fadeTo,fadeTo));
                        }
                        Strip(0,.24f,1,0);
                        Strip(.24f,.76f,0,0);
                        Strip(.76f,1,0,1);
                    }
                    left = a; right = b;
                }
            }
            switch (area)
            {
                case District.PineCamp:
                    Trail(1.55f,(71,174),(75,174),(79,174),(82,176),(82,182));
                    Trail(1.2f,(79,174),(81,173),(84,172));
                    Trail(1.2f,(75,174),(76,171),(77,169));
                    Trail(1.1f,(75,174),(76,178),(78,181),(78,184));
                    break;
                case District.CedarHollow:
                    Trail(2.8f,(-63.5f,106),(-71,105),(-78,101),(-82,100),(-88,101),(-95,102));
                    Trail(1.7f,(-87.5f,91),(-85,96),(-82,100));
                    Trail(1.6f,(-70.1f,95.9f),(-70,99),(-73,104));
                    Trail(2,(-87,101),(-86,106),(-82,110),(-81.6f,114));
                    Trail(1.8f,(-82,110),(-76,113),(-68,117),(-65,122),(-64.7f,126));
                    break;
                case District.LakeLookout:
                    Trail(2,(-63.5f,384),(-69,386),(-72,389),(-71,395),(-66,400),(-64,403));
                    break;
            }
            dirt.Bake("Worn footpaths",parent,MeadowMaterial,false,false);
        }
        finally { ReturnMesh(dirt); ReturnMesh(ground); }
    }

    private const float LotHeight = .025f;
    private const float TurnoutBegin = 738, TurnoutEnd = 747;

    private IEnumerator PassAsphaltSteps(Transform root)
    {
        var floor = RentMesh();
        var paint = RentMesh();
        try
        {
            Vector3 P(float x, float z) => new Vector3(x,LotHeight,z);
            floor.Quad(P(-11,-6),P(-11,4),P(11,4),P(11,-6),Color.gray);
            // Match the road's actual tessellated edge. Every vertex from
            // the lane to the wheel stops lies on the same horizontal plane.
            const int subdivisions = AlpineRoadPath.SurfaceSubdivisions;
            Vector3 corner = P(2,4), previous = P(11,4);
            for (int i = 0; i+1 < path.Samples.Count; i++)
            {
                if (path.Samples[i+1].distance < TurnoutBegin) continue;
                if (path.Samples[i].distance > TurnoutEnd) break;
                for (int j = 0; j < subdivisions; j++)
                {
                    var s = path.SmoothSample(i,(float)j/subdivisions);
                    if (s.distance < TurnoutBegin || s.distance > TurnoutEnd) continue;
                    Vector3 edge = root.InverseTransformPoint(s.position-s.Right*roadHalfWidth);
                    edge.y = LotHeight;
                    floor.Triangle(corner,edge,previous,Color.gray);
                    previous = edge;
                }
            }
            for (int i = 0; i <= 6; i++)
            {
                float x = -9.6f + i*3.2f;
                Vector3 lift = Vector3.up*.004f;
                paint.Quad(P(x-.06f,-5)+lift,P(x-.06f,.4f)+lift,P(x+.06f,.4f)+lift,P(x+.06f,-5)+lift,PaddockPaper);
                paint.Quad(P(x-.36f,.4f)+lift,P(x-.36f,.52f)+lift,P(x+.36f,.52f)+lift,P(x+.36f,.4f)+lift,PaddockPaper);
            }
            foreach (var step in Steps(floor.BakeSteps("Pass turnout asphalt",root,asphaltMaterial,true,false,
                tireSurface:TireEffectSurface.Kind.Road))) yield return step;
            paint.Bake("Six parking bays",root,paintMaterial,false,false);
            foreach (var step in Steps(RegisterSurfaceContactSteps(root.gameObject))) yield return step;
        }
        finally { ReturnMesh(paint); ReturnMesh(floor); }
    }
}
