using UnityEngine;
using static UnityEngine.Vector3;

namespace ChasingHorizon.Drag
{
    // Author the strip in metres, in small cullable batches. Rebuild the same
    // meshes in Scene view and in the player without serializing vertex blobs.
    [ExecuteAlways, RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public sealed class DragStripMesh : MonoBehaviour
    {
        public enum Part { Asphalt, Paint, Hardware, Stands, Fences, Meadow, Trees, Hills, Lenses, Billboard }
        public Part part;
        public int section;
        public const float Lane = 3.75f;
        public const int End = DragDrive.Finish + 400;
        // Six independently culled batches include the 40 m staging apron.
        private const int Span = (End + 40) / 6;
        private static readonly Color White = new Color32(246, 239, 216, 255);
        private static readonly Color Red = new Color32(215, 46, 53, 255);
        private static readonly Color Ink = new Color32(34, 43, 50, 255);
        private static readonly Color Steel = new Color32(78, 96, 108, 255);
        private static readonly Color Concrete = new Color32(188, 188, 176, 255);
        private static readonly Color Gold = new Color32(255, 198, 47, 255);
        private Mesh generated;
        private AlpineMesh mesh;
        private System.Random rng;
        private float Rand(float a, float b) => Mathf.Lerp(a, b, (float)rng.NextDouble());

        private void OnEnable()
        {
            mesh = new AlpineMesh();
            rng = new System.Random(402 + section);
            switch (part)
            {
                case Part.Asphalt: Asphalt(); break;
                case Part.Paint: Paint(); break;
                case Part.Hardware: Hardware(); break;
                case Part.Stands: Stands(); break;
                case Part.Fences: Fences(); break;
                case Part.Meadow: Flat(0, -140, End + 500, 1300, -.035f, new Color(.66f, .75f, .39f)); break;
                case Part.Trees: Trees(); break;
                case Part.Hills: Hills(); break;
                case Part.Lenses: Lenses(); break;
                case Part.Billboard: Billboard(); break;
            }
            generated = mesh.ToMesh(name);
            generated.hideFlags = HideFlags.DontSave;
            GetComponent<MeshFilter>().sharedMesh = generated;
            mesh = null;
            rng = null;
        }

        private void OnDisable()
        {
            if (!generated) return;
            if (Application.isPlaying) Destroy(generated);
            else DestroyImmediate(generated);
        }

        private void Box(float x, float y, float z, float w, float h, float d, Color color) =>
            mesh.Box(new Vector3(x, y, z), right, forward, new Vector3(w, h, d), color);

        private void Flat(float x, float a, float b, float width, float height, Color color)
        {
            float l = x - width / 2, r = x + width / 2;
            mesh.Quad(new(l, height, a), new(l, height, b), new(r, height, b), new(r, height, a), color);
        }

        private void Asphalt()
        {
            var road = new Color(.34f, .345f, .36f);
            for (int z = -40; z < End; z += 10) Flat(0, z, z + 10, 16, 0, road);
            // Tapered, broken strips of rubber with darker grooves at the beams.
            foreach (float x in new[] { -Lane, Lane })
            for (int side = -1; side <= 1; side += 2)
            for (int i = -18; i <= 18; i++)
            {
                float mid = x + side * .8f + i * .032f;
                float length = Rand(12, 37) - Mathf.Abs(i) * .48f;
                float value = Rand(.105f, .185f) + Mathf.Abs(i) * .008f;
                var dark = new Color(value, value, value * 1.02f);
                float start = Rand(-11, -5);
                Flat(mid, start, length * .42f, .032f, .003f, dark);
                float bend = Rand(-.09f, .09f);
                mesh.SmoothTriangle(new(mid - .016f, .003f, length * .42f), new(mid + bend, .003f, length),
                    new(mid + .016f, .003f, length * .42f), up, up, up, dark, road, dark);
            }
        }

        private void Paint()
        {
            for (int s = -1; s <= 1; s += 2)
            {
                Flat(s * 7.2f, -40, End, .15f, .009f, White);
                Flat(s * .16f, 13, End, .12f, .009f, White);
                Flat(s * 7.58f, -40, 18, .61f, .007f, Red);
                Flat(s * 6.9f, -40, 14, .44f, .007f, Red);
                Flat(s * 6.63f, -40, 14, .09f, .009f, White);
                for (int z = 25; z < DragDrive.Finish; z += 25)
                    Flat(s * 7.55f, z, z + 1, .47f, .01f, z % 100 == 0 ? Gold : White);
                for (int z = DragDrive.Finish + 45; z < End - 25; z += 32)
                for (int k = 0; k < 3; k++)
                    Flat(s * Lane, z + k * 2, z + k * 2 + .4f, 5.7f, .012f, White);
            }
            Flat(0, -40, 13, 2.24f, .006f, White);
            Flat(0, -40, 13, 1.98f, .009f, Red);
            foreach (float z in new[] { 0, DragDrive.Finish })
            {
                Flat(0, z - .08f, z + .08f, 15, .016f, White);
                for (int row = 0; row < 4; row++)
                for (int i = 0; i < 40; i++)
                {
                    float a = z + .08f + row * .375f;
                    Flat((i - 19.5f) * .375f, a, a + .375f, .375f, .015f,
                        (i + row) % 2 == 0 ? White : z == 0 ? Red : Ink);
                }
            }
        }

        private void Hardware()
        {
            int begin = section * Span - 40;
            int end = begin + Span;
            for (int s = -1; s <= 1; s += 2)
            {
                for (int z = begin; z < end; z += 2)
                {
                    Color c = z % 4 == 0 ? Red : White;
                    Box(s * 7.86f, .36f, z + 1, .33f, .72f, 1.99f, c);
                    Box(s * 7.82f, .12f, z + 1, .5f, .24f, 1.99f, c);
                    Box(s * 7.81f, .49f, z + 1, .31f, .11f, 1.99f, c);
                    Box(s * 7.84f, .74f, z + 1, .39f, .08f, 1.99f, c);
                }
                for (int z = begin + 8; z < end; z += 24)
                {
                    Box(9.1f * s, 3.8f, z, .13f, 7.6f, .13f, Ink);
                    Box(9.1f * s, .48f, z, .28f, 1, .28f, Steel);
                    Box(8.48f * s, 7.59f, z, 1.4f, .105f, .12f, Ink);
                    Box(7.8f * s, 7.54f, z, .86f, .17f, .46f, Steel);
                    Box(7.8f * s, 7.44f, z, .74f, .055f, .4f, White);
                }
            }
            if (section == 0)
            {
                for (int z = -17; z < 10; z += 3)
                {
                    Box(0, .16f, z, .79f, .32f, 2.98f, Concrete);
                    Box(0, .52f, z, .49f, .56f, 2.98f, White);
                }
                Box(0, 1.25f, 4, .15f, 1.1f, .15f, Ink);
                Box(0, 2.45f, 4, .97f, 2.13f, .24f, Ink);
                Box(0, 3.72f, 4, 1.28f, .44f, .21f, Ink);
                for (int row = 0; row < 7; row++)
                for (int s = -1; s <= 1; s += 2)
                    Box(.265f * s, LampHeight(row) + (row < 2 ? .084f : .17f), 3.78f,
                        row < 2 ? .24f : .39f, .048f, .25f, Steel);
            }
            for (int z = 100; z < DragDrive.Finish; z += 100)
            {
                if (z < begin || z >= end) continue;
                Box(-9.35f, .85f, z + .13f, .14f, 1.75f, .16f, Ink);
                Box(-9.35f, 1.66f, z + .075f, 3.05f, 1.17f, .11f, Ink);
                Box(-9.35f, 1.66f, z + .015f, 2.94f, 1.06f, .015f, White);
            }
            const int finish = DragDrive.Finish;
            if (begin <= finish && finish < end)
            {
                for (int s = -1; s <= 1; s += 2)
                {
                    Box(8.6f * s, 3.7f, finish, .53f, 7.5f, .87f, Ink);
                    Box(8.6f * s, 1.8f, finish, .57f, 3.6f, .93f, Red);
                    for (int i = 0; i < 7; i++)
                    for (int j = 0; j < 4; j++)
                        Box(s * (5.1f + .47f * i), 6.42f + .47f * j, finish - .46f, .47f, .47f, .06f,
                            (i + j) % 2 == 0 ? White : Ink);
                }
                Box(0, 7.13f, finish, 18.2f, 2.27f, .82f, Ink);
                Box(0, 5.94f, finish, 18.3f, .19f, .91f, Red);
            }
        }

        private static float LampHeight(int index) => index < 2 ? 3.82f - index * .2f : 3.28f - (index - 2) * .41f;

        private void Lenses()
        {
            float radius = section < 2 ? .086f : .164f;
            for (int s = -1; s <= 1; s += 2)
            {
                var centre = new Vector3(s * .265f, LampHeight(section), 3.86f);
                Vector3 Edge(int i) => centre + Quaternion.AngleAxis(i * 22.5f, back) * right * radius;
                for (int i = 0; i < 16; i++) mesh.Triangle(centre, Edge(i), Edge(i + 1), Color.white);
            }
        }

        private void Stands()
        {
            // Open, stepped grandstands with blue / warm-white seats and aisles.
            for (int bay = 0; bay < 3; bay++)
            {
                float z = 11 + bay * 24;
                for (int tier = 0; tier < 8; tier++)
                {
                    float x = -12.8f - tier * .87f, top = .61f + tier * .51f;
                    Box(x, top * .5f, z, .87f, top, 22, Concrete);
                    Box(x + .434f, top - .13f, z, .04f, .12f, 22, Steel);
                    for (int chair = 0; chair < 30; chair++)
                    {
                        float p = z - 10.1f + .65f * chair + (chair < 15 ? 0 : 1.25f);
                        Color c = (chair + tier / 2) % 7 < 3 ? new Color(.18f, .46f, .72f) : White;
                        Box(x, top + .2f, p, .45f, .22f, .54f, c);
                        Box(x - .22f, top + .45f, p, .1f, .51f, .54f, c);
                    }
                }
                Box(-19.5f, 5.14f, z, .1f, .1f, 22, Ink);
                for (int k = -11; k <= 11; k += 2) Box(-19.5f, 2.57f, z + k, .1f, 5.14f, .1f, Steel);
            }
            foreach (float z in new[] { 8, 76, DragDrive.Finish - 5 })
            {
                float x = z == 76 ? -11.1f : 11.7f;
                for (int s = -1; s <= 1; s += 2)
                for (int t = -1; t <= 1; t += 2)
                    Box(x + s, 2.5f, z + t, .16f, 5, .16f, Ink);
                Box(x, 2.05f, z, 2.5f, 1.7f, 2.5f, White);
                Box(x, 3.01f, z, 2.58f, .24f, 2.58f, Red);
                Box(x, 3.65f, z, 2.13f, 1.05f, 2.13f, new Color(.19f, .34f, .42f));
                Box(x, 4.3f, z, 3.33f, .28f, 3.33f, Ink);
                Box(x, 4.48f, z, 3.27f, .1f, 3.27f, White);
            }
        }

        private void Fences()
        {
            foreach (int s in new[] { -1, 1 })
            {
                int a = section == 0 ? -20 : DragDrive.Finish - 32;
                int b = section == 0 ? (s < 0 ? 92 : 36) : DragDrive.Finish + 28;
                float x = 10 * s;
                Box(x, .21f, (a + b) / 2, .26f, .45f, b - a, Concrete);
                for (int z = a; z <= b; z += 4) Box(x, 1.58f, z, .09f, 3.21f, .09f, Ink);
                for (int h = 0; h <= 14; h++)
                    Box(x, .42f + h * .19f, (a + b) / 2, .028f, h == 14 ? .067f : .013f, b - a, Steel);
                for (float z = a; z < b; z += .25f) Box(x, 1.75f, z, .011f, 2.66f, .014f, Steel);
            }
        }

        private void Billboard()
        {
            Color face = section % 3 == 0 ? Gold : section % 3 == 1 ? Red : Ink;
            Box(0, 0, 0, 15.5f, 5, .42f, Ink);
            Box(0, 0, -.24f, 15.12f, 4.62f, .1f, face);
            for (int i = -1; i <= 1; i += 2)
            {
                Box(5 * i, -5, .45f, .39f, 10, .45f, Steel);
                Box(7.49f * i, 0, -.3f, .16f, 4.6f, .06f, White);
            }
            for (int i = -6; i <= 6; i += 3)
            {
                Box(i, 2.6f, -.37f, .09f, .08f, 1.24f, Steel);
                Box(i, 2.57f, -.97f, .59f, .17f, .32f, Ink);
            }
        }

        private void Trees()
        {
            for (int i = 0; i < 165; i++)
            {
                int s = i % 2 == 0 ? -1 : 1;
                float z = section * Span + Rand(-40, Span - 40);
                float edge = z < 94 || Mathf.Abs(z - DragDrive.Finish) < 45 || i % 4 == 0 ? 33 : 15;
                foreach (float sign in SignPositions)
                    if (Mathf.Abs(z - sign) < 12) edge = 33;
                Vector3 p = new(s * Rand(edge, 156), -.06f, z);
                float h = Rand(4, 13);
                Color green = Color.Lerp(new Color(.22f, .4f, .19f), new Color(.57f, .68f, .26f), Rand(0, 1));
                if (i % 5 == 0) mesh.Pine(p, h, h * .2f, i, green);
                else
                {
                    Box(p.x, h * .29f, p.z, h * .049f, h * .61f, h * .049f, new Color(.31f, .23f, .18f));
                    mesh.Bush(p + up * h * .62f, .54f * h, i, green);
                }
            }
            // A sparse fringe, with small clusters rather than a uniform wall.
            for (int i = 0; i < 160; i++)
            {
                var p = new Vector3((i % 2 == 0 ? -1 : 1) * Rand(8.3f, 14), -.04f, section * Span + Rand(-40, Span - 40));
                for (int k = 0; k < 6; k++)
                    mesh.GrassClump(p + new Vector3(Rand(-.18f,.18f), 0, Rand(-.38f,.38f)),
                        Rand(.15f, .48f), k, new Color(.65f,.72f,.29f));
            }
        }

        private static readonly float[] SignPositions = { 128, 197, 288, 440, 585, 735, 865 };

        private void Hills()
        {
            for (int i = 0; i < 100; i++)
            {
                Vector3 p = i < 80 ? new((i % 2 == 0 ? -1 : 1) * Rand(220, 410), -4, Rand(-140, End + 210)) :
                    new(Rand(-300, 300), -4, Rand(End + 180, End + 350));
                float h = Rand(34, 116);
                Color tint = Color.Lerp(new Color(.49f, .61f, .37f), new Color(.38f, .52f, .56f), h / 120);
                Vector3 summit = p + up * h;
                Vector3 Ring(int j, float scale) => p + Quaternion.AngleAxis(j * 30, up) * forward * (147 * scale);
                for (int j = 0; j < 12; j++)
                {
                    Vector3 a = Ring(j, .48f) + up * h * .73f, b = Ring(j + 1, .48f) + up * h * .73f;
                    mesh.Triangle(summit, a, b, tint);
                    mesh.Quad(a, Ring(j, 1), Ring(j + 1, 1), b, tint * .9f);
                }
            }
        }
    }
}
