using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

public sealed class ShrineMenuScenery
{
    private const string ScenePath = "Assets/Scenes/Main menu.unity";
    private const string Folder = "Assets/UI/MainMenu/Shrine";
    private const string Countryside = "Assets/UI/MainMenu/Countryside/";
    private const string GroupName = "Shrine overlook";

    private readonly Transform landscape;
    private readonly Transform group;
    private readonly Camera camera;
    private readonly Material paint;

    [MenuItem("Tools/Chasing Horizon/Build Shrine Menu Scenery")]
    public static void Build()
    {
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            return;
        var scene = SceneManager.GetActiveScene();
        if (scene.path != ScenePath)
            scene = EditorSceneManager.OpenScene(ScenePath);

        var menu = Object.FindAnyObjectByType<MainMenuController>();
        var landscape = GameObject.Find("Countryside - Blossom Bend");
        if (!menu || !landscape)
            throw new InvalidOperationException("The main menu and its countryside must be built first.");
        if (!AssetDatabase.IsValidFolder(Folder))
            AssetDatabase.CreateFolder("Assets/UI/MainMenu", "Shrine");

        var camera = menu.menuCamera;
        float previousAspect = camera.aspect;
        Vector3 previousPosition = camera.transform.position;
        Quaternion previousRotation = camera.transform.rotation;
        camera.aspect = 1672f / 941f;
        menu.FrameShowcase();
        try
        {
            var scenery = new ShrineMenuScenery(landscape.transform, camera);
            scenery.LightAndSky();
            scenery.BuildMountain();
            scenery.PlaceGates(scene);
            scenery.BuildFence();
            var hall = scenery.BuildSanctuary();
            scenery.BuildLanterns(hall);
            scenery.LightStreetLamps(scene);
            SakuraTreeModels.Install(landscape.transform);
            scenery.ScatterPetals();
        }
        finally
        {
            camera.aspect = previousAspect;
            camera.transform.SetPositionAndRotation(previousPosition, previousRotation);
        }
        AssetDatabase.SaveAssets();
        if (!EditorSceneManager.SaveScene(scene))
            throw new InvalidOperationException("Could not save the shrine scenery to " + ScenePath);
    }

    private ShrineMenuScenery(Transform landscape, Camera camera)
    {
        this.landscape = landscape;
        this.camera = camera;
        var previous = landscape.Find(GroupName);
        if (previous) Object.DestroyImmediate(previous.gameObject);
        group = new GameObject(GroupName).transform;
        group.SetParent(landscape, false);
        paint = Load<Material>(Countryside + "Landscape brushwork.mat");
    }

    private void LightAndSky()
    {
        RenderSettings.skybox = Load<Material>(Countryside + "Orchard sky.mat");
        camera.clearFlags = CameraClearFlags.Skybox;
        RenderSettings.fogDensity = .014f;
        RenderSettings.fogColor = Tint(0x9fb9ce);
        RenderSettings.ambientSkyColor = Tint(0xb9c9ef);
        RenderSettings.ambientEquatorColor = Tint(0x9f9ab2);
        RenderSettings.ambientGroundColor = Tint(0x807284);
        var sun = RenderSettings.sun;
        sun.transform.rotation = Quaternion.LookRotation(landscape.TransformDirection(new Vector3(.54f, -.79f, .68f)));
        sun.color = Tint(0xfff0e7);
        sun.intensity = 1.84f;
        sun.shadowStrength = .67f;
        landscape.Find("Curved tarmac").GetComponent<MeshRenderer>().sharedMaterial =
            Load<Material>(Countryside + "Sun-worn asphalt.mat");
    }

    // Indicate the summit, snow fingers and ridgelines with separate paint facets.
    // Depth staggers the vertices so the silhouette has parallax with camera sway.
    private void BuildMountain()
    {
        foreach (Transform child in landscape)
            if (child.name.StartsWith("Blue foothills", StringComparison.Ordinal))
                child.localScale = new Vector3(1f, .64f, 1f);

        var mesh = new PaintedMesh();
        Vector3 ridge = AtScreen(.716f, .272f, 54f);
        Vector3[] shoulder =
        {
            AtScreen(.618f,.396f,48), AtScreen(.650f,.350f,49), AtScreen(.676f,.321f,50),
            AtScreen(.697f,.301f,51), AtScreen(.711f,.294f,52), AtScreen(.727f,.298f,52),
            AtScreen(.748f,.328f,51), AtScreen(.771f,.351f,50), AtScreen(.803f,.380f,49),
            AtScreen(.837f,.420f,48)
        };
        Vector3[] foot =
        {
            AtScreen(.519f,.484f,43), AtScreen(.566f,.473f,44), AtScreen(.612f,.470f,45),
            AtScreen(.649f,.465f,46), AtScreen(.686f,.475f,46), AtScreen(.733f,.468f,46),
            AtScreen(.776f,.464f,45), AtScreen(.829f,.471f,44), AtScreen(.874f,.482f,43),
            AtScreen(.922f,.492f,42)
        };
        int[] dark = { 0x747fbb, 0x7184bb, 0x879cc9, 0x879bc4, 0x778cc0, 0x566eaa, 0x637bb6, 0x5871a8, 0x7285b5 };
        float[] snow = { 0f, .68f, .90f, 1f, .94f, 1.24f, .87f, .65f, .41f, 0f };
        int[] ice = { 0xc6d9eb, 0xe1e9eb, 0xf9f4e8, 0xf5f5ee, 0xc7d8e9, 0xd8e6ee, 0xb8cfe4, 0xbfd1e3, 0xc0cde1 };
        for (int i = 0; i < shoulder.Length - 1; i++)
        {
            Color rock = Tint(dark[i]).linear;
            mesh.Triangle(ridge, shoulder[i], shoulder[i + 1], rock);
            mesh.Triangle(shoulder[i], foot[i], shoulder[i + 1], rock * .91f);
            mesh.Triangle(shoulder[i + 1], foot[i], foot[i + 1], Color.Lerp(rock, Tint(0x8399c6).linear, .45f));
            if (snow[i] == 0f && snow[i + 1] == 0f) continue;
            Vector3 Toward(Vector3 v, float distance) =>
                Vector3.LerpUnclamped(ridge, v, distance) - landscape.InverseTransformDirection(camera.transform.forward) * .14f;
            var peak = Toward(ridge, 0f);
            var a = Toward(shoulder[i], snow[i]);
            var b = Toward(shoulder[i + 1], snow[i + 1]);
            var notch = Toward(Vector3.Lerp(shoulder[i], shoulder[i + 1], .55f),
                Mathf.Max(snow[i], snow[i + 1]) * .59f);
            Color snowColor = Tint(ice[i]).linear * 1.32f;
            mesh.Triangle(peak, a, notch, snowColor);
            mesh.Triangle(peak, notch, b, snowColor * .94f);
        }
        Place("Snow-capped mountain", mesh.Save("Mountain ridges"), Vector3.zero);
    }

    private void PlaceGates(Scene scene)
    {
        GameObject GetGate(string name) => scene.GetRootGameObjects().Single(root => root.name == name);
        var arch = GetGate("Arch");
        arch.SetActive(false);
        PrefabUtility.RecordPrefabInstancePropertyModifications(arch);

        var torii = GetGate("ShrineGateFenceTogether").transform;
        MoveLandmark(torii, .19f, 11.6f, Quaternion.Euler(0f, 143f, 0f), 3.97f, 1.32f, "CombinedGate");
        var timber = PaintedProp("Kurenai timber", "Vermilion shrine timber", 0xe5474d);
        var rope = PaintedProp("Gold shimenawa", "Shrine rope ochre", 0xe6b977);
        rope.SetFloat("_OutlineWidth", .001f);
        foreach (var renderer in torii.GetComponentsInChildren<MeshRenderer>())
        {
            var materials = renderer.sharedMaterials;
            for (int i = 0; i < materials.Length; i++)
            {
                if (materials[i].name is "Vermilion shrine timber" or "Kurenai timber") materials[i] = timber;
                if (renderer.name == "Rope") materials[i] = rope;
            }
            renderer.sharedMaterials = materials;
            PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
        }

        var entrance = scene.GetRootGameObjects().FirstOrDefault(root => root.name == "super gate");
        if (entrance)
            MoveLandmark(entrance.transform, 10.5f, 17.7f, Quaternion.Euler(-90f, 198f, 0f), 2.78f);
    }

    private static Material PaintedProp(string name, string source, int pigment)
    {
        var material = CopyMaterial(name, Load<Material>($"{Countryside}Faceted/{source}.mat"));
        material.SetColor("_BaseColor", Tint(pigment));
        return material;
    }

    private void MoveLandmark(Transform landmark, float x, float z, Quaternion rotation, float height,
        float width = 1f, string part = null)
    {
        landmark.gameObject.SetActive(true);
        landmark.SetPositionAndRotation(landscape.TransformPoint(new Vector3(x, 0, z)), landscape.rotation * rotation);
        var renderers = landmark.GetComponentsInChildren<MeshRenderer>();
        var silhouette = part == null ? renderers : renderers.Where(r => r.name == part).ToArray();
        landmark.localScale = Vector3.Scale(PrefabUtility.GetCorrespondingObjectFromSource(landmark).localScale,
            new Vector3(width, 1f, 1f));
        Bounds bounds = LocalBounds(silhouette);
        landmark.localScale *= height / bounds.size.y;
        bounds = LocalBounds(silhouette);
        landmark.position += landscape.TransformVector(new Vector3(x - bounds.center.x,
            CountrysideMenuBuilder.Meadow(x, z) - bounds.min.y, z - bounds.center.z));
        PrefabUtility.RecordPrefabInstancePropertyModifications(landmark.gameObject);
        PrefabUtility.RecordPrefabInstancePropertyModifications(landmark);
    }

    private Bounds LocalBounds(IEnumerable<MeshRenderer> renderers)
    {
        var bounds = new Bounds();
        bool initialized = false;
        foreach (var renderer in renderers)
        {
            Bounds local = renderer.GetComponent<MeshFilter>().sharedMesh.bounds;
            for (int i = 0; i < 8; i++)
            {
                var sign = new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1);
                Vector3 point = landscape.InverseTransformPoint(renderer.transform.TransformPoint(
                    local.center + Vector3.Scale(local.extents, sign)));
                if (initialized) bounds.Encapsulate(point);
                else { bounds = new Bounds(point, Vector3.zero); initialized = true; }
            }
        }
        return bounds;
    }

    private void LightStreetLamps(Scene scene)
    {
        const string pack = "Assets/Nature Pack/Art/";
        var original = Load<Material>(pack + "Materials/Street_lamp.mat");
        var stone = CopyMaterial("Street lamp toon", paint);
        stone.shader = Shader.Find("Chasing Horizon/Matte Facets");
        stone.SetTexture("_BaseMap", original.GetTexture("_Base_color"));
        stone.SetColor("_BaseColor", Tint(0xf2eae1));
        stone.SetColor("_FillLight", new Color(.46f, .43f, .39f, 1f));
        stone.SetTexture("_EmissionMap", original.GetTexture("_Emissive"));
        stone.SetFloat("_ShrineGlow", 1f);
        stone.SetColor("_EmissionColor", new Color(1.86f, 1.02f, .29f, 1f));
        stone.EnableKeyword("_SHRINE_GLOW");

        var lamps = scene.GetRootGameObjects();
        var first = lamps.Single(go => go.name == "Street_Lamp");
        var second = lamps.Single(go => go.name == "Street_Lamp (1)");
        var third = (GameObject)PrefabUtility.InstantiatePrefab(Load<GameObject>(pack + "Prefabs/Street_Lamp.prefab"), group);
        third.name = "Street lamp - left verge";

        void PlaceLamp(GameObject lamp, float viewX, float depth, float height, float yaw)
        {
            Vector3 position = AtScreen(viewX, .56f, depth);
            MoveLandmark(lamp.transform, position.x, position.z, Quaternion.Euler(0f, yaw, 0f), height);
            foreach (var renderer in lamp.GetComponentsInChildren<MeshRenderer>())
            {
                renderer.sharedMaterial = stone;
                PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
            }
        }

        PlaceLamp(third, .043f, 9.4f, 1.45f, 17f);
        PlaceLamp(first, .410f, 9.35f, 2.04f, -8f);
        PlaceLamp(second, .939f, 9.55f, 1.76f, -23f);
    }

    private void BuildFence()
    {
        var mesh = new PaintedMesh();
        Color red = Tint(0xa85857).linear;
        Vector3 Foot(float x)
        {
            float z = CountrysideMenuBuilder.Far(x) + 1.5f;
            return new Vector3(x, CountrysideMenuBuilder.Meadow(x, z), z);
        }

        foreach (var (start, end) in new[] { (-9f, -2.9f), (1.8f, 11.8f), (14.25f, 19f) })
        {
            int spans = Mathf.CeilToInt((end - start) / 1.22f);
            for (int i = 0; i <= spans; i++)
            {
                float x = Mathf.Lerp(start, end, i / (float)spans);
                Vector3 foot = Foot(x);
                mesh.Box(foot + Vector3.up * .30f, new Vector3(.13f, .60f, .14f), red);
                if (i == spans) continue;
                Vector3 next = Foot(Mathf.Lerp(start, end, (i + 1) / (float)spans));
                foreach (float y in new[] { .21f, .43f })
                {
                    Vector3 a = foot + new Vector3(0f, y, -.055f);
                    Vector3 b = next + new Vector3(0f, y, -.055f);
                    Vector3 h = Vector3.up * .042f;
                    Vector3 d = Vector3.forward * .11f;
                    mesh.Quad(a - h, b - h, b + h, a + h, red);
                    mesh.Quad(a + h, b + h, b + h + d, a + h + d, red * 1.25f);
                }
            }
        }
        Place("Vermilion fence", mesh.Save("Shrine fence"), Vector3.zero);
    }

    private Transform BuildSanctuary()
    {
        Color wood = Tint(0xa44443).linear;
        Color pale = Tint(0xd4b4a4).linear;
        Color dark = Tint(0x3e2f36).linear;
        Color slate = Tint(0x535663).linear;
        Color gold = Tint(0xbf8a56).linear;
        var mesh = new PaintedMesh();
        Color stone = Tint(0x777078).linear;
        mesh.Box(new Vector3(0f, .12f, .15f), new Vector3(8.2f, .24f, 4.12f), stone);
        mesh.Box(new Vector3(0f, .26f, .15f), new Vector3(8f, .10f, 4f), stone * 1.23f);
        mesh.Box(new Vector3(0f, 1.43f, .32f), new Vector3(7.43f, 2.25f, 3.30f), pale);
        mesh.Box(new Vector3(0f, 1.44f, -1.36f), new Vector3(2.29f, 2.14f, .12f), dark * .74f);
        for (int step = 0; step < 3; step++)
            mesh.Box(new Vector3(0f, .048f + step * .081f, -2.09f + step * .13f),
                new Vector3(2.92f, .092f, .60f), stone * (1f + step * .08f));
        for (int i = 0; i <= 6; i++)
        {
            float x = (i - 3) * 1.22f;
            mesh.Box(new Vector3(x, 1.48f, -1.56f), new Vector3(.22f, 2.44f, .28f), wood);
            mesh.Box(new Vector3(x, .36f, -1.56f), new Vector3(.29f, .18f, .34f), stone);
            mesh.Box(new Vector3(x, 2.50f, -1.60f), new Vector3(.36f, .14f, .45f), wood * 1.18f);
            mesh.Box(new Vector3(x, 2.65f, -1.67f), new Vector3(.49f, .14f, .48f), wood);
            if (i == 6) break;
            float bay = x + .61f;
            if (i is 2 or 3)
            {
                mesh.Box(new Vector3(bay, 1.59f, -1.48f), new Vector3(.92f, 1.93f, .10f), dark);
                mesh.Box(new Vector3(bay, 1.82f, -1.545f), new Vector3(.72f, 1.30f, .045f), pale * .80f);
                AddLattice(mesh, bay, -1.58f, 1.82f, .68f, 1.30f, wood * .77f);
                mesh.Box(new Vector3(bay, .83f, -1.55f), new Vector3(.74f, .47f, .046f), wood * .68f);
                mesh.Box(new Vector3(bay + (i == 2 ? .30f : -.30f), 1.15f, -1.592f),
                    new Vector3(.067f, .10f, .046f), gold);
            }
            else
            {
                mesh.Box(new Vector3(bay, 1.59f, -1.45f), new Vector3(1.04f, 1.09f, .17f), wood);
                mesh.Box(new Vector3(bay, 1.59f, -1.55f), new Vector3(.86f, .85f, .035f), pale * (i % 2 == 0 ? .91f : .79f));
                AddLattice(mesh, bay, -1.59f, 1.59f, .86f, .86f, dark);
                mesh.Box(new Vector3(bay, .66f, -1.47f), new Vector3(1.09f, .45f, .15f), pale * .82f);
                mesh.Box(new Vector3(bay, .89f, -1.55f), new Vector3(1.10f, .075f, .12f), wood);
            }
        }
        foreach (float side in new[] { -1f, 1f })
        {
            for (int i = 0; i < 4; i++)
                mesh.Box(new Vector3(side * 3.75f, 1.46f, -1.48f + i * 1.1f), new Vector3(.24f, 2.32f, .2f), wood);
            mesh.Box(new Vector3(side * 3.76f, .6f, .15f), new Vector3(.14f, .18f, 3.5f), wood);
            mesh.Box(new Vector3(side * 3.76f, 2.22f, .15f), new Vector3(.14f, .13f, 3.5f), wood);
        }
        mesh.Box(new Vector3(0f, 2.57f, .11f), new Vector3(7.84f, .25f, 3.53f), wood);
        mesh.Box(new Vector3(0f, 2.72f, -.30f), new Vector3(8.3f, .12f, 3.71f), dark);
        mesh.Box(new Vector3(0f, 3.27f, .34f), new Vector3(5.62f, 1.01f, 2.08f), wood);
        for (int i = 0; i < 9; i++)
        {
            float x = (i - 4) * .61f;
            mesh.Box(new Vector3(x, 3.55f, -.76f), new Vector3(.49f, .37f, .09f), dark);
            mesh.Box(new Vector3(x, 3.55f, -.815f), new Vector3(.32f, .23f, .047f), pale * .54f);
        }
        Roof(mesh, 4.82f, 2.68f, 2.90f, 1.02f, slate, dark, wood, gold);
        Roof(mesh, 3.64f, 1.77f, 3.75f, 1.03f, slate * 1.09f, dark, wood, gold);

        // A lower side wing is set back from the portico, giving a visible gap
        // between its own eave and the main hall from the menu camera.
        Vector3 wing = new Vector3(-4.49f, 0f, .68f);
        mesh.Box(wing + new Vector3(0f, 1.15f, .01f), new Vector3(2.38f, 1.86f, 2.28f), pale);
        for (int i = -1; i <= 1; i++)
        {
            mesh.Box(wing + new Vector3(i * .99f, 1.24f, -1.17f), new Vector3(.13f, 2.19f, .17f), wood);
            if (i == 1) continue;
            AddLattice(mesh, wing.x + i * .99f + .5f, wing.z - 1.18f, 1.20f, .78f, .78f, wood);
        }
        mesh.Box(wing + new Vector3(0f, 2.11f, -.75f), new Vector3(2.71f, .17f, 1.33f), wood);
        Roof(mesh, 1.62f, 1.38f, 2.22f, .57f, slate, dark, wood, gold, wing);

        var shrine = Place("Two-tier shrine hall", mesh.Save("Shrine hall"), new Vector3(13.58f, .44f, 17.35f));
        shrine.localRotation = Quaternion.Euler(0f, 27f, 0f);
        return shrine;
    }

    private static void AddLattice(PaintedMesh mesh, float x, float z, float y, float width, float height, Color paint)
    {
        for (int i = 0; i <= 5; i++)
            mesh.Box(new Vector3(x + width * (i / 5f - .5f), y, z), new Vector3(.042f, height, .036f), paint);
        for (int i = 0; i <= 3; i++)
            mesh.Box(new Vector3(x, y + height * (i / 3f - .5f), z), new Vector3(width, .045f, .042f), paint);
    }

    private static void Roof(PaintedMesh mesh, float width, float depth, float eave, float rise, Color slate, Color trim,
        Color wood, Color gold, Vector3 offset = default)
    {
        int tiles = Mathf.CeilToInt(width * 9f);
        Vector3 Point(float x, float t)
        {
            float tips = Mathf.Pow(Mathf.Abs(x), 6f);
            return offset + new Vector3(x * width * (1f - .20f * (1f - Mathf.Abs(t))),
                eave + (.25f + width * .035f) * tips + rise * Mathf.Pow(1f - Mathf.Abs(t), 1.54f), t * depth);
        }
        for (int i = 0; i < tiles; i++)
        {
            float a = -1f + 2f * i / tiles;
            float b = a + 2f / tiles;
            float mid = Mathf.Lerp(a, b, .43f);
            for (int j = 0; j < 12; j++)
            {
                float near = (j - 6) / 6f;
                float far = near + 1f / 6f;
                Vector3 roll = Vector3.up * .023f;
                Color tile = slate * (.86f + .19f * Mathf.PerlinNoise(i * .62f, j * .82f + 4f));
                mesh.Quad(Point(a, near), Point(mid, near) + roll, Point(mid, far) + roll, Point(a, far), tile * 1.17f);
                mesh.Quad(Point(mid, near) + roll, Point(b, near), Point(b, far), Point(mid, far) + roll, tile * .91f);
                float seam = near + .012f;
                mesh.Quad(Point(a, near) + roll, Point(b, near) + roll, Point(b, seam) + roll, Point(a, seam) + roll, tile * .81f);
            }
            foreach (float t in new[] { -1f, 1f })
            {
                Vector3 left = Point(a, t), right = Point(b, t);
                var lip = Vector3.up * .105f;
                mesh.Quad(left, right, right - lip, left - lip, trim);
                Vector3 inner = Vector3.forward * (-t * .13f);
                mesh.Quad(left - lip + inner, right - lip + inner, right - lip * 1.85f + inner,
                    left - lip * 1.85f + inner, wood * .75f);
                if (i % 2 == 0)
                    mesh.Box((left + right) * .5f - lip * 1.54f + inner,
                        new Vector3(.067f, .060f, .085f), gold);
            }
            mesh.Quad(Point(a, -.06f) + Vector3.up * .07f, Point(b, -.06f) + Vector3.up * .07f,
                Point(b, .06f) + Vector3.up * .07f, Point(a, .06f) + Vector3.up * .07f, trim);
        }
        foreach (float side in new[] { -1f, 1f })
        {
            for (int i = 0; i < 8; i++)
            {
                float near = (i - 4) * .25f;
                float far = near + .25f;
                mesh.Quad(Point(side, near), Point(side, far), Point(side * .97f, far) - Vector3.up * .12f,
                    Point(side * .97f, near) - Vector3.up * .12f, trim);
            }
            Vector3 crest = Point(side, 0f);
            mesh.Box(crest + Vector3.up * .085f, new Vector3(.26f, .17f, .22f), trim);
            mesh.Box(crest + new Vector3(side * .08f, .23f, 0f), new Vector3(.16f, .16f, .165f), slate * .78f);
            mesh.Box(crest + new Vector3(side * .12f, .32f, 0f), new Vector3(.12f, .058f, .13f), trim);
        }
    }

    private void BuildLanterns(Transform hall)
    {
        var paper = new PaintedMesh();
        paper.Rings(new[] { .025f, .10f, .31f, .66f, .83f, .965f, 1f },
            new[] { .255f, .317f, .358f, .395f, .384f, .31f, .226f },
            new[] { Tint(0xffcb62).linear * 2.35f, Tint(0xffad38).linear * 1.86f,
                Tint(0xff722a).linear * 1.25f, Tint(0xef4241).linear, Tint(0xdc354b).linear,
                Tint(0xc53b53).linear, Tint(0x9a3149).linear }, 7, .074f, false);
        paper.Rings(new[] { -.004f, .027f }, new[] { .258f, .263f },
            new[] { Tint(0xf08b38).linear * 1.32f, Tint(0xffbe55).linear * 1.64f }, 7, 0f, false);
        paper.Rings(new[] { .012f, .056f }, new[] { .173f, .231f },
            new[] { Tint(0xffe48b).linear * 2.1f, Tint(0xffb632).linear * 1.73f }, 7);
        paper.Rings(new[] { .945f, 1f }, new[] { .23f, .223f },
            new[] { Tint(0xb93b51).linear, Tint(0xab334d).linear }, 7);
        Mesh flame = paper.Save("Paper lantern");
        var lanternPaper = CopyMaterial("Outlined lantern paper", paint);
        lanternPaper.shader = Shader.Find("Chasing Horizon/Shrine Lantern Toon");

        var quad = new PaintedMesh();
        quad.Quad(new Vector3(-.5f, -.5f), new Vector3(.5f, -.5f), new Vector3(.5f, .5f),
            new Vector3(-.5f, .5f), Color.white);
        Mesh haloMesh = quad.Save("Lantern glow quad");
        var glow = CopyMaterial("Warm lantern halo", paint);
        glow.shader = Shader.Find("Chasing Horizon/Shrine Lantern Halo");
        glow.SetColor("_Glow", new Color(.48f, .142f, .027f, 1f));

        void AddHalo(Transform lantern)
        {
            var halo = Place("Soft amber glow", haloMesh, new Vector3(0f, .135f));
            halo.SetParent(lantern, false);
            halo.localScale = Vector3.one * 1.46f;
            halo.GetComponent<MeshRenderer>().sharedMaterial = glow;
        }

        var stars = new (float x, float y, float depth, float height)[]
        {
            (.803f,.160f,13f,.83f), (.669f,.218f,21f,.62f), (.854f,.243f,26f,.56f),
            (.913f,.151f,34f,.60f), (.687f,.369f,36f,.52f), (.719f,.354f,44f,.49f),
            (.731f,.351f,46f,.50f)
        };
        for (int i = 0; i < stars.Length; i++)
        {
            var light = stars[i];
            var lantern = Place($"Sky lantern {i + 1}", flame, AtScreen(light.x, light.y, light.depth));
            lantern.GetComponent<MeshRenderer>().sharedMaterial = lanternPaper;
            lantern.localScale = Vector3.one * light.height;
            lantern.localRotation = Quaternion.Euler(0f, 13f + i * 39f, 0f);
            lantern.gameObject.AddComponent<ShrineLanternDrift>().SetMotion(
                new Vector3(.011f, .018f, .009f) * light.depth, 21f + i * 2.2f, i * .89f, 4f);
            AddHalo(lantern);
        }
        var eaves = new (float x, float y, float z, float height, float beam)[]
            { (-4.31f, 1.72f, -.58f, .43f, 2.24f), (-.65f, 2.17f, -2.37f, .48f, 2.91f),
                (2.48f, 2.14f, -2.40f, .42f, 2.91f) };
        var cord = new PaintedMesh();
        foreach (var light in eaves)
        {
            var local = new Vector3(light.x, light.y, light.z);
            var lantern = Place("Shrine paper lantern", flame, local);
            lantern.GetComponent<MeshRenderer>().sharedMaterial = lanternPaper;
            lantern.SetParent(hall, false);
            lantern.localScale = Vector3.one * light.height;
            lantern.gameObject.AddComponent<ShrineLanternDrift>().SetMotion(Vector3.zero, 6.5f, light.x * 6f, 2.7f);
            AddHalo(lantern);
            float top = local.y + light.height;
            cord.Box(new Vector3(local.x, (light.beam + top) * .5f, local.z),
                new Vector3(.022f, light.beam - top, .023f), Tint(0x593b42).linear);
        }
        Place("Lantern hangers", cord.Save("Lantern hangers"), Vector3.zero).SetParent(hall, false);
    }

    private void ScatterPetals()
    {
        if (camera.TryGetComponent(out MenuDriftingLeaves leaves))
        {
            var serialized = new SerializedObject(leaves);
            serialized.FindProperty("leafCount").intValue = 64;
            serialized.FindProperty("lightTint").colorValue = Tint(0xffdaea);
            serialized.FindProperty("darkTint").colorValue = Tint(0xffb8d7);
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        var mesh = new PaintedMesh();
        var random = new System.Random(6895);
        float Range(float min, float max) => Mathf.Lerp(min, max, (float)random.NextDouble());
        for (int i = 0; i < 180; i++)
        {
            float x = Range(-10f, 10f);
            float z = Range(Mathf.Max(.8f, CountrysideMenuBuilder.Near(x)), CountrysideMenuBuilder.Far(x) - .05f);
            float theta = Range(0f, 2f * Mathf.PI);
            Vector3 center = new Vector3(x, .009f, z);
            Vector3 u = new Vector3(Mathf.Cos(theta), 0f, Mathf.Sin(theta)) * Range(.013f, .065f);
            Vector3 v = Vector3.Cross(Vector3.up, u) * .54f;
            mesh.Quad(center - u, center + v, center + u, center - v,
                Color.Lerp(Tint(0xd56eae).linear, Tint(0xffa8ca).linear, Range(0f, 1f)));
        }
        Place("Cherry petals on the road", mesh.Save("Fallen cherry petals"), Vector3.zero);
    }

    private Vector3 AtScreen(float x, float y, float depth) =>
        landscape.InverseTransformPoint(camera.ViewportToWorldPoint(new Vector3(x, 1f - y, depth)));

    private Transform Place(string name, Mesh mesh, Vector3 position)
    {
        var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
        go.transform.SetParent(group, false);
        go.transform.localPosition = position;
        go.GetComponent<MeshFilter>().sharedMesh = mesh;
        var renderer = go.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = paint;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        return go.transform;
    }

    private static Color Tint(int hex) => new Color32((byte)(hex >> 16), (byte)(hex >> 8), (byte)hex, 255);

    private static T Load<T>(string path) where T : Object
    {
        var asset = AssetDatabase.LoadAssetAtPath<T>(path);
        return asset ? asset : throw new InvalidOperationException("Missing shrine scenery asset: " + path);
    }

    private static Material CopyMaterial(string name, Material source)
    {
        string path = $"{Folder}/{name}.mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!material)
        {
            material = new Material(source) { name = name };
            AssetDatabase.CreateAsset(material, path);
        }
        else material.CopyPropertiesFromMaterial(source);
        EditorUtility.SetDirty(material);
        return material;
    }

    private sealed class PaintedMesh
    {
        private readonly List<Vector3> positions = new();
        private readonly List<Color> colors = new();

        public void Triangle(Vector3 a, Vector3 b, Vector3 c, Color tint)
        {
            positions.Add(a); positions.Add(b); positions.Add(c);
            colors.Add(tint); colors.Add(tint); colors.Add(tint);
        }

        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color tint)
        {
            Triangle(a, b, c, tint);
            Triangle(a, c, d, tint);
        }

        public void Box(Vector3 center, Vector3 size, Color tint, bool shade = true)
        {
            Vector3 h = size * .5f;
            Vector3 P(float x, float y, float z) => center + Vector3.Scale(h, new Vector3(x, y, z));
            Quad(P(-1, -1, -1), P(1, -1, -1), P(1, 1, -1), P(-1, 1, -1), tint);
            Quad(P(1, -1, 1), P(-1, -1, 1), P(-1, 1, 1), P(1, 1, 1), tint * (shade ? .68f : 1f));
            Quad(P(-1, -1, 1), P(-1, -1, -1), P(-1, 1, -1), P(-1, 1, 1), tint * (shade ? .84f : 1f));
            Quad(P(1, -1, -1), P(1, -1, 1), P(1, 1, 1), P(1, 1, -1), tint * (shade ? .61f : 1f));
            Quad(P(-1, 1, -1), P(1, 1, -1), P(1, 1, 1), P(-1, 1, 1), tint * (shade ? 1.28f : 1f));
            Quad(P(-1, -1, 1), P(1, -1, 1), P(1, -1, -1), P(-1, -1, -1), tint * (shade ? .58f : 1f));
        }

        public void Rings(float[] y, float[] radius, Color[] tint, int sides, float rib = 0f, bool cap = true)
        {
            Vector3 P(int row, float side)
            {
                float a = (side + .5f) * Mathf.PI * 2f / sides;
                return new Vector3(Mathf.Cos(a) * radius[row], y[row], Mathf.Sin(a) * radius[row]);
            }
            for (int side = 0; side < sides; side++)
            {
                float shade = .90f + .17f * Mathf.Sin((side + .5f) * Mathf.PI * 2f / sides + .7f);
                for (int row = 0; row < y.Length - 1; row++)
                {
                    var a = P(row, side);
                    var b = P(row, side + 1);
                    var c = P(row + 1, side + 1);
                    var d = P(row + 1, side);
                    positions.AddRange(new[] { a, b, c, a, c, d });
                    Color low = tint[row] * shade, high = tint[row + 1] * shade;
                    colors.AddRange(new[] { low, low, high, low, high, high });
                    if (rib <= 0f) continue;
                    Vector3 nudge = Vector3.ProjectOnPlane(a + b, Vector3.up).normalized * .002f;
                    var edge = Vector3.Lerp(a, b, rib) + nudge;
                    var shoulder = Vector3.Lerp(d, c, rib) + nudge;
                    positions.AddRange(new[] { a + nudge, edge, shoulder, a + nudge, shoulder, d + nudge });
                    colors.AddRange(new[] { low * .78f, low * .86f, high * .86f, low * .78f, high * .86f, high * .78f });
                }
                if (!cap) continue;
                Triangle(Vector3.up * y[0], P(0, side), P(0, side + 1), tint[0]);
                int last = y.Length - 1;
                Triangle(Vector3.up * y[last], P(last, side + 1), P(last, side), tint[last]);
            }
        }

        public Mesh Save(string name)
        {
            var mesh = new Mesh { name = name };
            mesh.SetVertices(positions);
            mesh.SetColors(colors);
            mesh.SetTriangles(Enumerable.Range(0, positions.Count).ToArray(), 0);
            mesh.RecalculateNormals();
            string path = $"{Folder}/{name}.asset";
            var asset = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (!asset)
            {
                AssetDatabase.CreateAsset(mesh, path);
                return mesh;
            }
            EditorUtility.CopySerialized(mesh, asset);
            Object.DestroyImmediate(mesh);
            return asset;
        }
    }
}
