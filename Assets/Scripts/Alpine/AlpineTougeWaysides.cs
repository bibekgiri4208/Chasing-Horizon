using UnityEngine;

public sealed partial class AlpineEndlessRoad
{
    private sealed partial class HillsideBuilder
    {
        private void Bench(float x, float z, bool back)
        {
            for (int i = -1; i <= 1; i+=2)
            {
                Foot(x+i*.83f,z,.21f,.51f,.48f,Beam);
                if (back) Box(x+i*.83f,.75f,z+.23f,.13f,.92f,.13f,Beam);
            }
            Box(x,.5f,z,2.34f,.12f,.64f,cedar);
            if (back) Box(x,.98f,z+.18f,2.34f,.36f,.12f,Pine);
        }

        private void VillageGreen()
        {
            // Octagonal stone planter at the heart of the walking loop.
            for (int i = 0; i < 8; i++)
            {
                Quaternion q = Quaternion.Euler(0,45*i,0);
                Vector3 p = q*Vector3.forward*1.8f;
                Foot(p.x,p.z,.46f,.46f,.35f,Slate);
                mesh.Box(p+Vector3.up*.31f,q*Vector3.right,q*Vector3.forward,
                    new Vector3(1.56f,.4f,.44f),new Color32(138,132,119,255));
                mesh.Box(p+Vector3.up*.54f,q*Vector3.right,q*Vector3.forward,
                    new Vector3(1.54f,.12f,.52f),Pine);
            }
            Bench(0,3,true);
            Foot(-2.7f,2.7f,.15f,.15f,2.87f,Beam);
            Lantern(-2.7f,2.44f,2.38f);
        }

        private void RidgeTent()
        {
            Foot(0,0,4.08f,3.38f,.12f,Bark);
            Vector3 peak = new Vector3(0,2.62f,-1.75f);
            Vector3 length = Vector3.forward*3.5f;
            for (int side = -1; side <= 1; side+=2)
            {
                Vector3 corner = new Vector3(side*2.1f,.11f,-1.75f);
                Vector3 seam = Vector3.Lerp(peak,corner,.68f);
                // Both slopes face out in the depth, shadow and ink passes too.
                Vector3 flap = corner-Vector3.right*side*1.29f;
                if (side > 0)
                {
                    mesh.Quad(peak,peak+length,seam+length,seam,Pine);
                    mesh.Quad(seam,seam+length,corner+length,corner,roof);
                    mesh.Triangle(peak,corner,flap,Cream);
                }
                else
                {
                    mesh.Quad(peak,seam,seam+length,peak+length,Pine);
                    mesh.Quad(seam,corner,corner+length,seam+length,roof);
                    mesh.Triangle(peak,flap,corner,Cream);
                }
                Box(side*2.07f,.1f,0,.12f,.16f,3.56f,Bark);
                PadBeam(mesh,peak,corner,.06f,Beam);
                float peg = side*2.73f;
                Foot(peg,-2.46f,.08f,.08f,.22f,Beam);
                PadBeam(mesh,new Vector3(peg,.18f,-2.46f),seam,.034f,Cream);
            }
            mesh.Triangle(peak+length,new Vector3(-2.1f,.11f,1.75f),new Vector3(2.1f,.11f,1.75f),Bark);
            PadBeam(mesh,peak-Vector3.forward*.27f,peak+length,.1f,Beam);
            Foot(0,-1.94f,.09f,.09f,2.62f,Beam);
            Lantern(0,2.05f,-2.24f);
        }

        private void Dome()
        {
            float size = site.paint == Paint.Spruce ? 2.17f : 1.75f;
            Vector3 Panel(int sector, int ring)
            {
                if (ring == 4) return Vector3.up*(size*.95f+.09f);
                if (sector == 8) sector = -8;
                float a = sector*Mathf.PI/8, b = ring*Mathf.PI/8;
                return new Vector3(Mathf.Sin(a)*Mathf.Cos(b),.95f*Mathf.Sin(b),
                    -Mathf.Cos(a)*Mathf.Cos(b))*size + Vector3.up*.09f;
            }
            // Sink the canvas hem locally. The arched doorway is inset
            // between the two crossing flexible tent poles.
            for (int i = -8; i < 8; i++)
            {
                Vector3 a = Panel(i,0), b = Panel(i+1,0);
                Vector3 Hem(Vector3 p)
                {
                    Vector3 w = site.centre+site.rotation*p;
                    p.y = Mathf.Min(0,course.TerrainMeshHeight(w.x,w.z)-site.centre.y)-.18f;
                    return p;
                }
                mesh.Quad(a,b,Hem(b),Hem(a),Bark);
                for (int j = 0; j < 3; j++)
                {
                    Color fabric = j == 2 ? Cream : roof;
                    if (i >= -2 && i < 2 && j < 2) fabric = Bark;
                    mesh.Quad(Panel(i,j),Panel(i,j+1),Panel(i+1,j+1),Panel(i+1,j),fabric);
                }
                mesh.Triangle(Panel(i,4),Panel(i+1,3),Panel(i,3),roof);
                if (i == -2 || i == 2 || i == -6 || i == 6)
                    for (int j = 0; j < 4; j++)
                    {
                        Vector3 Pole(int ring) => Panel(i,ring)*1.022f;
                        PadBeam(mesh,Pole(j),Pole(j+1),.075f,Beam);
                    }
            }
            Box(0,size*.95f+.16f,0,.24f,.12f,.24f,Beam);
        }

        private void FireCircle(Transform root)
        {
            Bench(0,2.1f,false);
            for (int i = 0; i < 11; i++)
            {
                Vector3 p = Quaternion.Euler(0,360f*i/11,0)*Vector3.forward*.85f;
                Vector3 w = site.centre+site.rotation*p;
                p.y = course.TerrainMeshHeight(w.x,w.z)-site.centre.y;
                mesh.UsePanelUVs = false;
                mesh.Limestone(p,.33f+.04f*Mathf.Sin(7*i),i,new Color32(129,126,117,96),true);
                mesh.UsePanelUVs = true;
            }
            Foot(0,0,1.13f,1.13f,.11f,Bark);
            for (int i = 0; i < 5; i++)
            {
                Vector3 p = Quaternion.Euler(0,72*i,0)*Vector3.forward*.54f;
                PadBeam(mesh,p+Vector3.up*.11f,Vector3.up*.59f,.17f,Beam);
            }
            course.Campfire(root,Vector3.up*.53f);
            Foot(-2.42f,1.5f,.82f,.55f,.51f,Jade);
            Box(-2.42f,.55f,1.5f,.88f,.13f,.61f,Cream);
        }

        private void DiningFly()
        {
            PicnicTable(0,0);
            Vector3 Edge(int i, float z)
            {
                float x = i*.75f;
                return new Vector3(x,2.36f+.9f*Mathf.Pow(Mathf.Abs(x)/3,2),z);
            }
            for (int i = -4; i < 4; i++)
            {
                mesh.Quad(Edge(i,-2),Edge(i,2),Edge(i+1,2),Edge(i+1,-2),i%2 == 0 ? Cream : Cream*.92f);
                Vector3 a = Edge(i,-2), b = Edge(i+1,-2);
                PadBeam(mesh,a,b,.055f,Beam);
                Vector3 mid = (a+b)*.5f;
                Box(mid.x,mid.y-.1f,-2,.035f,.24f,.035f,Bark);
                Glow(mid.x,mid.y-.26f,-2,.16f,.19f,.16f,Gold);
            }
            for (int side = -1; side <= 1; side+=2)
                for (int end = -1; end <= 1; end+=2)
                    Foot(side*3,end*2,.11f,.11f,3.35f,Beam);
        }

        private void Parking(Transform root)
        {
            // Leave a pair of bays open for the driver, with wheel stops and
            // a timber retaining wall against the high side of the cutting.
            for (int i = 0; i < 6; i++)
            {
                float x = -8+3.2f*i;
                Box(x,LotHeight+.09f,-4.87f,1.84f,.18f,.28f,PaddockSteel);
                if (i == 2 || i == 4 || course.finishDisplayCars == null ||
                    i >= course.finishDisplayCars.Length || !course.finishDisplayCars[i]) continue;
                var car = Instantiate(course.finishDisplayCars[i],root,false);
                var display = car.GetComponent<TougeParkedCar>();
                car.transform.SetLocalPositionAndRotation(new Vector3(x,LotHeight+display.groundOffset,-2.24f),
                    Quaternion.Euler(0,i == 1 ? 180 : 0,0));
                display.ConfigureDisplayRange();
                car.SetActive(true);
            }
            Foot(0,-6.34f,22,.45f,1.27f,Beam);
            for (int i = 0; i < 5; i++)
                Box(0,.15f+.25f*i,-6.09f,22,.24f,.12f,cedar);
            for (int i = -5; i <= 5; i++)
                Foot(i*2.15f,-6.07f,.23f,.25f,1.42f,Slate);
            PadCollider(root,"Turnout retaining wall",new Vector3(0,.65f,-6.2f),new Vector3(22,1.3f,.6f));
            for (int i = 0; i < 8; i++)
            {
                Box(-10.2f+i*1.6f,LotHeight+.075f,3.91f,1.58f,.15f,.18f,PaddockSteel);
                for (int side = -1; side <= 1; side+=2)
                    Box(side*10.91f,LotHeight+.075f,-5.4f+i*1.23f,.18f,.15f,1.21f,PaddockSteel);
            }
            // Enamel P, readable from the preceding left bend.
            Foot(-2,4.38f,.13f,.13f,3.4f,Slate);
            Box(-2,3.14f,4.38f,1.87f,1.92f,.15f,Cream);
            Box(-2,3.14f,4.47f,1.7f,1.75f,.06f,new Color32(45,88,138,255));
            Box(-1.65f,3.14f,4.52f,.21f,1.24f,.05f,Cream);
            Box(-2.32f,3.4f,4.52f,.2f,.72f,.05f,Cream);
            for (int i = 0; i <= 1; i++)
                Box(-1.99f,3.14f+.51f*i,4.52f,.55f,.21f,.05f,Cream);
        }
    }
}
