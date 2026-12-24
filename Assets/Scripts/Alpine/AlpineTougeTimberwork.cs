using UnityEngine;

public sealed partial class AlpineEndlessRoad
{
    // Local -Z faces the entrance. All joinery, glass and yard furniture at a stop
    // share one vertex-painted mesh and one distance-faded panel ink treatment.
    private sealed partial class HillsideBuilder
    {
        private static readonly Color Beam = new Color32(104, 77, 61, 255);
        private static readonly Color Bark = new Color32(60, 53, 53, 255);
        private static readonly Color Pine = new Color32(205, 163, 111, 255);
        private static readonly Color Cream = new Color32(231, 216, 178, 255);
        private static readonly Color Brick = new Color32(161, 78, 58, 255);
        private static readonly Color Jade = new Color32(68, 103, 91, 255);
        private static readonly Color Slate = new Color32(75, 89, 103, 255);
        private static readonly Color Leaf = new Color32(92, 148, 53, 255);
        private static readonly Color Gold = new Color32(255, 167, 36, 255);
        private readonly AlpineEndlessRoad course;
        private readonly AlpineMesh mesh;
        private readonly Site site;
        private readonly bool distant;
        private readonly Color cedar, roof, accent;

        public HillsideBuilder(AlpineEndlessRoad course, AlpineMesh mesh, Site site, bool distant = false)
        {
            this.course = course;
            this.mesh = mesh;
            this.site = site;
            this.distant = distant;
            (roof, accent, cedar) = site.paint switch
            {
                Paint.Rowan => (Brick, Jade, new Color(.72f,.53f,.36f)),
                Paint.Spruce => (Jade, Brick, new Color(.79f,.65f,.47f)),
                Paint.Honey => (new Color(.69f,.44f,.25f), Slate, new Color(.63f,.45f,.32f)),
                _ => (Slate, Pine, new Color(.61f,.43f,.32f))
            };
        }

        private void Box(float x, float y, float z, float w, float h, float d, Color color) =>
            PadBox(mesh, new Vector3(x,y,z), new Vector3(w,h,d), color);

        // A level centre does not guarantee support on the downhill edge of
        // a 4 m terrain triangle. Extend each footing independently into the
        // lowest ground along its perimeter, keeping the joinery above level.
        private void Foot(float x, float z, float width, float depth, float top, Color color)
        {
            float bottom = FootBottom(x,z,width,depth,top);
            Box(x,(top+bottom)*.5f,z,width,top-bottom,depth,color);
        }

        private float FootBottom(float x, float z, float width, float depth, float top)
        {
            Vector3 World(float u, float v) => site.centre + site.rotation *
                new Vector3(x + u*width, 0, z + v*depth);
            float bottom = top;
            void Sample(Vector3 p) => bottom = Mathf.Min(bottom, course.TerrainMeshHeight(p.x,p.z)-site.centre.y);
            for (int side = -1; side <= 1; side+=2)
            {
                int nx = Mathf.CeilToInt(width/.35f), nz = Mathf.CeilToInt(depth/.35f);
                for (int i = 0; i <= nx; i++) Sample(World((float)i/nx-.5f,side*.5f));
                for (int i = 1; i < nz; i++) Sample(World(side*.5f,(float)i/nz-.5f));
            }
            bottom -= .14f;
#if UNITY_EDITOR
            for (int i = -1; !distant && i <= 1; i++)
                for (int j = -1; j <= 1; j++)
                    if (i != 0 || j != 0)
                        course.HillsideFootings.Add(World(i*.5f,j*.5f)+Vector3.up*bottom);
#endif
            return bottom;
        }

        // The parking shader reserves alpha zero for self-lit paint. Only the
        // inset panes and lantern cores use it; their frames receive real shade.
        private void Glow(float x, float y, float z, float w, float h, float d, Color color)
        {
            color.a = 0;
            mesh.UsePanelUVs = false;
            Box(x,y,z,w,h,d,color);
            mesh.UsePanelUVs = true;
        }

        public Vector3 Cabin(Transform root)
        {
            bool lodge = site.style == Clearing.Lodge, tea = site.style == Clearing.TeaHouse;
            float half = lodge ? 3.85f : tea ? 3.5f : 2.95f;
            float wall = lodge ? 5.4f : 3.55f;
            float rise = tea ? 1.65f : lodge ? 2.1f : site.paint == Paint.Blueberry ? 2.25f : 3.3f;
            float peak = wall + rise;
            const float depth = 2.7f;
            if (!distant) PadCollider(root, "Cabin walls", new Vector3(0,wall*.5f,0), new Vector3(half*2,wall,depth*2));
            Foot(0,0,half*2+.06f,5.46f,.47f,new Color32(121,108,100,255));
            Box(0,.49f,0,half*2+.22f,.22f,5.59f,Beam);
            int courses = distant ? 1 : lodge ? 18 : 11;
            for (int i = 0; i < courses; i++)
            {
                float h = (wall-.6f)/courses;
                Color tone = cedar * (.97f + .065f*Mathf.Sin(i*4.1f));
                // Baked recess under the eaves and along the stone course.
                if (!distant && (i == courses-1 || i == 0)) tone *= .78f;
                // Continuous siding, without coincident internal caps at every board.
                float y = .6f+i*h;
                Vector3 a = new Vector3(-half,y,-depth), b = new Vector3(half,y,-depth);
                Vector3 run = Vector3.forward*(depth*2), up = Vector3.up*h;
                mesh.Quad(a,a+up,b+up,b,tone);
                mesh.Quad(b,b+up,b+run+up,b+run,tone);
                mesh.Quad(b+run,b+run+up,a+run+up,a+run,tone);
                mesh.Quad(a+run,a+run+up,a+up,a,tone);
            }
            for (int side = -1; side <= 1; side += 2)
            {
                float x = half*side, z = depth*side;
                Box(x,wall*.5f+.12f,-depth,.24f,wall-.64f,.24f,Beam);
                Box(x,wall*.5f+.12f,depth,.24f,wall-.64f,.24f,Beam);
                Box(0,wall-.14f,z,half*2,.24f,.27f,Beam);
                // The front and rear gable also need outward faces in the
                // culled depth-normal and shadow passes.
                mesh.Triangle(new Vector3(0,peak,z),new Vector3(-x,wall,z),new Vector3(x,wall,z),cedar*.91f);
                for (int k = -2; !distant && k <= 2; k++)
                {
                    float length = rise * (1-Mathf.Abs(k)*.33f);
                    Box(half*k*.33f,wall+length*.5f,z+side*.05f,.14f,length,.13f,Beam);
                }
                Window(new Vector3(half*.57f*side,2,-depth),Vector3.back,true);
                Window(new Vector3(half*.57f*side,2,depth),Vector3.forward,false);
                for (int k = -1; k <= 1; k+=2)
                    Window(new Vector3(x,2,k*1.32f), Vector3.right*side,false);
                if (lodge)
                {
                    Window(new Vector3(half*.57f*side,4.27f,-depth),Vector3.back,false);
                    Window(new Vector3(x,4.27f,0),Vector3.right*side,true);
                    Window(new Vector3(half*.57f*side,4.27f,depth),Vector3.forward,false);
                }
                RoofPlane(side, half, wall, peak, tea);
            }
            Box(0,peak+.09f,tea ? -.72f : -.16f,.33f,.26f,tea ? 8.2f : 7.1f,roof*.78f);
            if (!tea) Window(new Vector3(0,wall+rise*.35f,-depth-.12f),Vector3.back,false,.77f);
            Door(.57f,-depth);
            Foot(0,-3.39f,half*2,1.39f,.4f,Beam);
            Box(0,.43f,-3.39f,half*2+.25f,.19f,1.45f,cedar);
            Box(0,.54f,-3.39f,half*2+.36f,.1f,1.55f,Pine);
            for (int i = 0; i < 3; i++)
                Foot(0,-4.27f-i*.31f,1.78f,.32f,.43f-i*.16f,cedar);
            if (lodge)
            {
                Box(0,3.17f,-3.37f,half*2+.32f,.23f,1.62f,Beam);
                Door(3.27f,-depth);
                for (int k = -10; k <= 10; k+=distant ? 5 : 1)
                    Box(k*.36f,3.7f,-4.07f,.12f,.92f,.13f,cedar);
                Box(0,4.16f,-4.07f,half*2,.13f,.19f,Pine);
            }
            else if (tea)
            {
                Box(0,3.23f,-4.64f,half*2+.5f,.2f,.2f,Beam);
                for (int side = -1; side <= 1; side+=2)
                    Box(side*(half-.29f),3.13f,-4.27f,.16f,.23f,.83f,Beam);
                if (distant) Box(0,3.03f,-4.68f,half*2,.4f,.08f,accent);
                else Valance(half,-4.68f,3.03f);
            }
            else
            {
                // Half-pitch porch canopy tucked under the tall front gable.
                mesh.Quad(new Vector3(-half,3.48f,-2.72f),new Vector3(half,3.48f,-2.72f),
                          new Vector3(half,2.99f,-4.3f),new Vector3(-half,2.99f,-4.3f),roof);
                Box(0,2.96f,-4.3f,half*2+.12f,.16f,.18f,roof*.8f);
            }
            for (int side = -1; side <= 1; side += 2)
            {
                float x = (half-.29f)*side;
                Box(x,1.74f,-3.95f,.18f,2.6f,.2f,Beam);
                if (distant) continue;
                PadBeam(mesh,new Vector3(x,2.27f,-3.95f),new Vector3(x-side*.61f,2.96f,-3.95f),.14f,Beam);
                if (lodge)
                {
                    Box(x,4.16f,-3.4f,.15f,.13f,1.32f,Pine);
                    for (int k = 0; k < 4; k++) Box(x,3.7f,-3.95f+.34f*k,.11f,.92f,.11f,cedar);
                }
                if (!tea)
                {
                    Box((x+side)*.5f,1.27f,-3.96f,Mathf.Abs(x)-.9f,.13f,.16f,Pine);
                    for (int i = 0; i < 5; i++)
                        Box(Mathf.Lerp(side,x,i*.2f),.91f,-3.96f,.1f,.71f,.1f,Beam);
                }
            }
            Box(0,2.98f,-3.95f,half*2,.18f,.19f,Beam);
            if (!distant) Lantern(.83f,2.39f,-3.02f);
            int yard = site.paint == Paint.Honey || site.paint == Paint.Spruce ? 1 : -1;
            if (!distant && tea)
            {
                PicnicTable(half+1.36f,-1.35f);
                // Hanging tea-cup sign instead of a residential mailbox.
                Box(-half-.53f,2.8f,-3.95f,1.72f,.12f,.12f,Beam);
                Box(-half-.83f,2.19f,-3.95f,1.02f,1.13f,.13f,accent);
                Box(-half-.88f,2.16f,-4.03f,.46f,.39f,.06f,Cream);
                Box(-half-.59f,2.19f,-4.03f,.18f,.21f,.04f,Cream);
                Box(-half-.84f,1.9f,-4.03f,.69f,.06f,.04f,Cream);
            }
            else if (!distant)
            {
                if (lodge || site.paint == Paint.Rowan) WoodStack(half+.64f,-.1f);
                if (site.paint == Paint.Spruce) Mailbox(yard*1.48f,-5.05f);
                if (!lodge) Fence(yard*2.16f,-4.85f,2,yard*1.36f);
            }
            float chimney = half * (site.paint == Paint.Spruce ? -.52f : .52f);
            float bottom = wall + rise*.28f, top = peak+.87f;
            Box(chimney,(bottom+top)*.5f,.8f,.72f,top-bottom,.77f,new Color32(147,92,78,255));
            Box(chimney,top-.31f,.8f,.8f,.13f,.85f,Brick);
            Box(chimney,top,.8f,.98f,.19f,1.02f,Bark);
            Box(chimney,top+.18f,.8f,.56f,.24f,.56f,Beam);
            return new Vector3(chimney,top+.28f,.8f);
        }

        private void RoofPlane(int side, float half, float wall, float peak, bool tea)
        {
            float eave = half+.68f, low = peak-(peak-wall)*eave/half;
            const float back = 3.32f;
            float front = tea ? -4.72f : -3.64f;
            var a = new Vector3(0,peak,front);
            var b = new Vector3(side*eave,low,front);
            var run = Vector3.forward*(back-front);
            // Standing seams break the large planes when seen from higher bends.
            if (side > 0) mesh.Quad(a,a+run,b+run,b,roof);
            else mesh.Quad(a,b,b+run,a+run,roof);
            Vector3 under = Vector3.down*.16f;
            if (side > 0) mesh.Quad(a+under,b+under,b+run+under,a+run+under,Beam);
            else mesh.Quad(a+under,a+run+under,b+run+under,b+under,Beam);
            for (int i = 1; !distant && i < 10; i++)
            {
                Vector3 step = run*(i*.1f);
                PadBeam(mesh,a+step,b+step,.054f,roof*.82f);
            }
            PadBeam(mesh,b,b+run,.24f,roof*.75f);
            PadBeam(mesh,a,b,.26f,roof);
            PadBeam(mesh,a+run,b+run,.26f,roof);
            PadBeam(mesh,a-Vector3.up*.21f,b-Vector3.up*.21f,.15f,Cream);
        }

        private void Window(Vector3 p, Vector3 face, bool boxes, float scale = 1)
        {
            Vector3 across = Vector3.Cross(face,Vector3.up);
            Vector3 Point(float x, float y, float z) => p + (across*x+Vector3.up*y+face*z)*scale;
            void Panel(float x, float y, float z, float w, float h, float d, Color c) =>
                mesh.Box(Point(x,y,z),across,-face,new Vector3(w,h,d)*scale,c);
            if (distant)
            {
                Vector3 a = Point(-.58f,-.56f,.19f), b = Point(.58f,.56f,.19f);
                mesh.UsePanelUVs = false;
                mesh.Quad(a,Point(.58f,-.56f,.19f),b,Point(-.58f,.56f,.19f),
                    face == Vector3.back || boxes ? new Color32(244,193,121,0) : Slate);
                mesh.UsePanelUVs = true;
                return;
            }
            Panel(0,0,.055f,1.34f,1.32f,.16f,Bark);
            Panel(0,0,.14f,1.21f,1.18f,.06f,Cream);
            Vector3 pane = Point(0,0,.18f);
            if (face == Vector3.back || boxes)
                Glow(pane.x,pane.y,pane.z,(face.x == 0 ? 1.03f : .04f)*scale,1.02f*scale,
                    (face.x == 0 ? .04f : 1.03f)*scale,new Color32(244,193,121,255));
            else
            {
                Panel(0,0,.18f,1.03f,1.02f,.04f,Slate);
                Panel(0,.3f,.2f,1.03f,.4f,.02f,new Color32(146,173,176,255));
            }
            Panel(0,0,.22f,.07f,1.09f,.06f,Beam);
            Panel(0,.08f,.22f,1.07f,.066f,.06f,Beam);
            Panel(0,-.67f,.15f,1.5f,.12f,.36f,Pine);
            if (!boxes) return;
            for (int side = -1; side <= 1; side += 2)
            {
                Panel(side*.86f,0,.075f,.33f,1.23f,.1f,accent);
                for (int k = -1; k <= 1; k+=2)
                    Panel(side*.86f,k*.4f,.13f,.3f,.08f,.06f,Bark);
            }
            Panel(0,-.85f,.26f,1.54f,.31f,.39f,Brick);
            for (int i = -3; i <= 3; i++)
            {
                Bud(Point(i*.19f,-.62f,.34f),.21f,Leaf);
                Bud(Point(i*.19f,-.48f+.075f*Mathf.Sin(i*2),.45f),.12f,i%2 == 0 ? Gold : Cream);
            }
        }

        private void Bud(Vector3 p, float size, Color c)
        {
            Vector3 a = Vector3.right*size;
            for (int i = 0; i < 5; i++)
            {
                Vector3 b = Quaternion.Euler(0,72*(i+1),0)*Vector3.right*size;
                mesh.Triangle(p+Vector3.up*size,p+a,p+b,c);
                mesh.Triangle(p-Vector3.up*size,p+b,p+a,c*.87f);
                a = b;
            }
        }

        private void Door(float baseY, float z)
        {
            Box(0,baseY+1.08f,z-.08f,1.38f,2.19f,.21f,Bark);
            Box(0,baseY+1.02f,z-.2f,1.12f,2.06f,.08f,accent);
            Box(0,baseY+1.49f,z-.25f,.77f,.77f,.06f,Pine);
            Glow(0,baseY+1.49f,z-.29f,.61f,.6f,.04f,Gold);
            Box(.4f,baseY+.88f,z-.29f,.11f,.11f,.14f,Gold);
        }

        private void Lantern(float x, float y, float z)
        {
            Box(x,y+.34f,z+.13f,.09f,.09f,.42f,Bark);
            Box(x,y+.21f,z,.12f,.22f,.12f,Bark);
            Glow(x,y-.1f,z,.3f,.46f,.3f,Gold);
            Box(x,y+.14f,z,.4f,.1f,.4f,Bark);
            Box(x,y-.34f,z,.34f,.08f,.34f,Bark);
        }

        private void Mailbox(float x, float z)
        {
            Foot(x,z,.14f,.15f,1.25f,Beam);
            Box(x,1.19f,z,.55f,.39f,.39f,Brick);
            Box(x,1.4f,z,.65f,.1f,.5f,Brick*.83f);
            Box(x,1.23f,z-.2f,.36f,.065f,.025f,Bark);
            Box(x+.31f,1.43f,z,.06f,.47f,.06f,Bark);
            Box(x+.31f,1.65f,z-.09f,.08f,.18f,.24f,Gold);
        }

        private void Fence(float x, float z, int count, float spacing)
        {
            for (int i = 0; i <= count; i++)
            {
                float p = x+i*spacing;
                Foot(p,z,.16f,.16f,1.14f,Beam);
                Box(p,1.14f,z,.21f,.08f,.21f,Pine);
                if (i == count) continue;
                Box(p+spacing*.5f,.42f,z-.09f,Mathf.Abs(spacing),.15f,.09f,cedar);
                Box(p+spacing*.5f,.9f,z-.09f,Mathf.Abs(spacing),.15f,.09f,cedar);
            }
        }

        private void WoodStack(float x, float z)
        {
            Foot(x,z,1,2.64f,.2f,Beam);
            for (int row = 0; row < 4; row++)
                for (int i = 0; i < 8-row; i++)
                {
                    float t = z+(i+.5f*row-3.5f)*.31f;
                    float y = .34f+row*.27f;
                    float length = .81f+.08f*Mathf.Sin(i+row);
                    Vector3 end = new Vector3(x+length*.5f,y,t);
                    Vector3 a = Vector3.forward*.18f, log = Vector3.left*length;
                    for (int k = 1; k <= 6; k++)
                    {
                        Vector3 b = Quaternion.Euler(k*60,0,0)*Vector3.forward*.18f;
                        mesh.Quad(end+a,end+a+log,end+b+log,end+b,Bark);
                        mesh.Triangle(end,end+a,end+b,Pine);
                        mesh.Triangle(end+log,end+b+log,end+a+log,Bark);
                        a = b;
                    }
                }
        }

        private void PicnicTable(float x, float z)
        {
            Box(x,.83f,z,2.15f,.13f,.87f,cedar);
            for (int side = -1; side <= 1; side+=2)
            {
                Box(x,.48f,z+side*.81f,2.15f,.12f,.37f,Pine);
                float leg = x+side*.76f;
                Box(leg,.39f,z,.12f,.12f,1.91f,Beam);
                for (int k = -1; k <= 1; k+=2)
                {
                    Foot(leg,z+k*.67f,.24f,.28f,.13f,Beam);
                    PadBeam(mesh,new Vector3(leg,.08f,z+k*.67f),new Vector3(leg,.8f,z-k*.36f),.15f,Beam);
                }
            }
        }

        private void Valance(float width, float z, float y)
        {
            float stripe = width*2/13;
            for (int i = -6; i <= 6; i++)
            {
                Color c = i%2 == 0 ? accent : Cream;
                float x = i*stripe;
                Box(x,y,z,stripe,.35f,.08f,c);
                mesh.Triangle(new Vector3(x,y-.31f,z-.04f),new Vector3(x-stripe*.5f,y-.175f,z-.04f),
                    new Vector3(x+stripe*.5f,y-.175f,z-.04f),c);
            }
        }

        public void Wayside(Transform root)
        {
            switch (site.style)
            {
                case Clearing.Green: VillageGreen(); break;
                case Clearing.RidgeTent: RidgeTent(); break;
                case Clearing.FireCircle: FireCircle(root); break;
                case Clearing.Fly: DiningFly(); break;
                case Clearing.Parking: Parking(root); break;
                case Clearing.Tower: Watchtower(root); break;
                case Clearing.Deck: LakeDeck(root); break;
                case Clearing.Solar: SolarFarm(root); break;
                case Clearing.Billboard: Sponsor(root); break;
                case Clearing.Pokhara: Pokhara(); break;
            }
        }
    }
}
