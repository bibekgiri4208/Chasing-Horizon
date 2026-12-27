using System;
using System.IO;
using System.Linq;
using System.Reflection;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

public static class TougeDownhillValidation
{
    private static void Require(bool ok, string message) { if (!ok) throw new Exception(message); }
    public static void LayoutOnly()
    {
        try { ValidateLayout(); EditorApplication.Exit(0); }
        catch (Exception e) { File.WriteAllText("TougeLayoutResult.txt", e.ToString()); Debug.LogException(e); EditorApplication.Exit(1); }
    }
    public static void BuildAndValidate()
    {
        try
        {
            ValidateLayout();
            EditorSceneManager.OpenScene("Assets/Scenes/Main menu.unity");
            if (!File.Exists(TougeDownhillBuilder.ScenePath)) TougeDownhillBuilder.Build();
            // Preparation restores project settings on every run, while the
            // generated scene may already exist from an earlier validation.
            if (!EditorBuildSettings.scenes.Any(s => s.path == TougeDownhillBuilder.ScenePath && s.enabled))
                EditorBuildSettings.scenes = EditorBuildSettings.scenes
                    .Where(s => s.path != TougeDownhillBuilder.ScenePath)
                    .Concat(new[] { new EditorBuildSettingsScene(TougeDownhillBuilder.ScenePath, true) }).ToArray();
            var scene = EditorSceneManager.OpenScene(TougeDownhillBuilder.ScenePath);
            // Reproduce an already-open preview after a script reload. The
            // authoring pass below would otherwise mask missing references.
            var preview = Object.FindAnyObjectByType<AlpineEndlessRoad>();
            preview.enabled = false;
            preview.finishWall = preview.finishPier = preview.finishDownpipe = preview.finishSconce = null;
            preview.enabled = true;
            Require(preview.StartupProgress == 1 && preview.finishWall && preview.finishPier &&
                preview.finishDownpipe && preview.finishSconce && preview.FinishPaddock &&
                preview.FinishPaddock.GetComponentsInChildren<MeshFilter>().Count(f =>
                    f.sharedMesh && f.sharedMesh.name == "Sakura parking wall") == 5,
                "OnEnable did not restore the missing menu assets and complete the finish preview.");
            TougeDownhillBuilder.Revise();
            var course = Object.FindAnyObjectByType<AlpineEndlessRoad>();
            Require(course.tougeDownhill, "Incorrect course identity.");
            Require(course.GetComponent<TougeDownhillRun>(), "Missing finite run.");
            Require(scene.GetRootGameObjects().SelectMany(g =>
                g.GetComponentsInChildren<ArcadeCarController>(true)).Count() == Enum.GetValues(typeof(GarageCar)).Length, "Missing garage cars.");
            var originals = AssetDatabase.LoadAllAssetsAtPath("Assets/UI/MainMenu/Sakura Parking Lot.asset")
                .OfType<Mesh>().Where(m => m.name == "Maple" || m.name == "Garden maple").ToArray();
            var maples = originals.Select(m => AssetDatabase.LoadAssetAtPath<Mesh>("Assets/Touge/" + m.name + ".asset")).ToArray();
            foreach (var original in originals)
            {
                var refined = maples.Single(m => m && m.name == original.name);
                var sourcePaint = original.colors32;
                var refinedPaint = refined.colors32;
                var joins = refined.uv;
                var originalNormals = original.normals;
                var refinedNormals = refined.normals;
                Require(original.vertices.SequenceEqual(refined.vertices) &&
                    original.triangles.SequenceEqual(refined.triangles) && sourcePaint.SequenceEqual(refinedPaint) &&
                    joins.Length == original.vertexCount && joins.Any(j => j.x > 0) &&
                    Enumerable.Range(0, joins.Length).All(i => joins[i].x > 0
                        ? sourcePaint[i].a == 64 : originalNormals[i] == refinedNormals[i]),
                    "Only inner leaf joins may change normals; keep the menu silhouette and paint: " + original.name);
                var cover = joins.Where((_, i) => sourcePaint[i].a == 64).Select(j => j.y);
                Require(cover.Min() < .2f && cover.Max() > .7f,
                    "Missing exposed and sheltered foliage in the maple bake: " + original.name);
            }
            var mapleMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/UI/MainMenu/Sakura Parking Lot.mat");
            var mapleInk = AssetDatabase.LoadAssetAtPath<Material>("Assets/UI/MainMenu/Outlines/Scenery ink.mat");
            var roadside = course.GetComponentsInChildren<MeshFilter>()
                .Where(f => maples.Contains(f.sharedMesh) && f.GetComponent<MeshRenderer>().sharedMaterial != mapleInk).ToArray();
            Require(maples.Length == 2 && maples.All(m => roadside.Any(f => f.sharedMesh == m)) &&
                roadside.Length == course.TougeMeshTreeRoots.Count && roadside.All(f =>
                    f.GetComponent<MeshRenderer>().sharedMaterial == mapleMaterial && !f.GetComponent<Collider>()),
                "Roadside trees must use both refined parking lot maples and their painted material.");
            int inkLayer = LayerMask.NameToLayer("Touge Tree Ink");
            Require(inkLayer >= 0 && Camera.main.layerCullDistances[inkLayer] == 55 &&
                mapleInk && mapleMaterial && roadside.All(f =>
                f.GetComponentsInChildren<MeshRenderer>().Any(r => r.sharedMaterial == mapleInk &&
                    r.gameObject.layer == inkLayer && f.gameObject.layer != inkLayer &&
                    r.GetComponent<MeshFilter>().sharedMesh == f.sharedMesh)),
                "Only the matching outline hulls should be culled at the end of the ink fade.");
            var cameraData = Camera.main.GetUniversalAdditionalCameraData();
            Require(!cameraData.requiresColorTexture && cameraData.requiresDepthTexture,
                "Touge needs depth for fog, but no opaque colour copy.");
            var views = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Touge/Maple Views.png");
            Require(views && course.forestMaterial.GetTexture("_TreeAtlas") == views &&
                course.forestMaterial.enableInstancing && course.forestMaterial.GetFloat("_ForestPaletteStrength") == 0,
                "Instanced maple views must preserve the baked foliage colours.");
            Require(Mathf.Abs(course.roadHalfWidth - 2.4f) < .001f, "Road no longer has Alpine's narrow 4.8m width.");
            Require(course.asphaltMaterial == AssetDatabase.LoadAssetAtPath<Material>("Assets/Alpine/Alpine Asphalt.mat") &&
                course.waterMaterial == AssetDatabase.LoadAssetAtPath<Material>("Assets/Touge/Valley Lake.mat"),
                "Expected Alpine asphalt and the depth-writing valley lake.");
            Require(course.tougeHillMaterial && !ShaderUtil.ShaderHasError(course.tougeHillMaterial.shader),
                "Missing or invalid painted hill material.");
            Require(course.asphaltMaterial.GetFloat("_RoadRelief") == 0 &&
                course.paintMaterial.GetFloat("_RoadRelief") == 0,
                "Touge pavement must not replace the shared Alpine materials.");
            var pavement = course.GetComponentsInChildren<MeshRenderer>().Where(r =>
                r.sharedMaterial == course.asphaltMaterial || r.sharedMaterial == course.paintMaterial).ToArray();
            var aggregate = mapleMaterial.GetTexture("_Aggregate");
            var relief = mapleMaterial.GetTexture("_Relief");
            Require(aggregate && relief && pavement.Any(r => r.name == "Alpine Asphalt") &&
                pavement.Any(r => r.name.StartsWith("Ivory Lane Paint")), "Missing menu pavement textures or lane geometry.");
            float previousDistance = 0, previousTurn = 0, minTurn = 1, maxTurn = 0;
            foreach (var renderer in pavement)
            {
                var properties = new MaterialPropertyBlock();
                renderer.GetPropertyBlock(properties);
                Require(properties.GetTexture("_AsphaltMap") == aggregate &&
                    properties.GetTexture("_RoadNormalMap") == relief &&
                    !properties.GetTexture("_CanopyLight") && renderer.receiveShadows && properties.GetFloat("_RoadRelief") == 1,
                    "Expected textured pavement with real shadows and no projected light mask on " + renderer.name);
                if (renderer.name == "Alpine Asphalt")
                {
                    var mesh = renderer.GetComponent<MeshFilter>().sharedMesh;
                    var uv = mesh.uv;
                    var colors = mesh.colors;
                    Require(properties.GetFloat("_RoadHalfWidth") == course.roadHalfWidth &&
                        uv.All(p => Mathf.Abs(Mathf.Abs(p.x) - course.roadHalfWidth) < .001f) &&
                        Mathf.Abs(uv[0].y - previousDistance) < .001f &&
                        (previousDistance == 0 || Mathf.Abs(colors[0].a - previousTurn) < .001f),
                        "Drift wear must follow the banked road, including at chunk joins.");
                    previousDistance = uv[uv.Length - 2].y;
                    previousTurn = colors[colors.Length - 2].a;
                    minTurn = Mathf.Min(minTurn, colors.Min(c => c.a));
                    maxTurn = Mathf.Max(maxTurn, colors.Max(c => c.a));
                }
            }
            Require(minTurn < .3f && maxTurn > .7f, "Missing signed curvature for left or right hairpins.");
            int billboardCount = course.TougeBillboardRoots.Count;
            int meshTreeCount = course.TougeMeshTreeRoots.Count;
            Require(billboardCount > 786 && billboardCount < 1800,
                "Road-visible billboard population is outside its budget: " + billboardCount);
            Require(course.TougeMeshTreeRoots.Count > 0 && course.TougeMeshTreeRoots.Count < 256,
                "Mesh-tree population is outside its roadside budget: " + course.TougeMeshTreeRoots.Count);
            Require(billboardCount == course.GetComponentsInChildren<AlpineForestPatch>().Sum(p => p.TreeCount),
                "Unexpected additional forest population exists.");
            foreach (Vector3 root in course.TougeBillboardRoots)
                Require(course.TougeForestRoadClearance(root) <= 176 && root.z < 900,
                    "Distant or far-shore tree survived the visibility bake: " + root);
            foreach (Vector3 root in course.TougeMeshTreeRoots)
                Require(course.TougeForestRoadClearance(root) <= 34,
                    "Full tree mesh exists away from the road: " + root);
            int maximumBakedTrees = Enumerable.Range(0, course.TougeForestViewCount)
                .Max(v => course.TougeVisibleForestCount(v));
            Require(maximumBakedTrees < 384, "Baked forest front exceeds its density budget: " + maximumBakedTrees);
            int nearBillboards = course.TougeBillboardRoots.Count(p => course.TougeForestRoadClearance(p) < 80);
            Require(nearBillboards > 100 && course.TougeBillboardRoots.All(p => course.TougeForestRoadClearance(p) >= 41),
                "Denser nearby billboard belt is missing or overlaps mesh trees.");
            var descendants = course.GetComponentsInChildren<Transform>(true);
            foreach (string rejected in new[] { "Touge Timing Gates", "Touge Checkered Lines",
                "Summit start", "Start arch", "START sign", "Summit grid",
                "SUMMIT / START", "VALLEY / FINISH", "Bend Chevrons and Reflectors",
                "Outlined Verge Stones", "Scattered Limestone", "Angular Alpine Pines", "Drawn Branch Edges",
                "Roadside Pine Silhouettes", "Pine Branch Ink" })
                Require(!descendants.Any(t => t.name == rejected), "Rejected scenery still generated: " + rejected);
            Require(course.GetComponentsInChildren<AlpineRoadsidePost>(true).Length == 0,
                "Roadside delineator poles still generated.");
            foreach (var filter in course.GetComponentsInChildren<MeshFilter>())
                if (filter.name == "Ivory Lane Paint")
                    Require(!filter.sharedMesh.colors.Any(c => c.r > c.g * 1.5f),
                        "Red/white race kerbs are still generated.");
            int lakeParts = 0;
            double waterArea = 0;
            foreach (var renderer in course.GetComponentsInChildren<MeshRenderer>())
                if (renderer.sharedMaterial == course.waterMaterial)
                {
                    var properties = new MaterialPropertyBlock();
                    renderer.GetPropertyBlock(properties);
                    Require(renderer.sharedMaterial.renderQueue <= 2500, "Lake must render before valley air.");
                    foreach (string map in new[] { "_HillNear", "_HillMiddle", "_HillFar" })
                        Require(properties.GetTexture(map) && properties.GetTexture(map) == course.tougeHillMaterial.GetTexture(map),
                            "A lake partition is missing its matching reflection: " + map);
                    var mesh = renderer.GetComponent<MeshFilter>().sharedMesh;
                    Require(mesh.uv2.Length == mesh.vertexCount, "Water partition lost its wave UVs.");
                    var vertices = mesh.vertices;
                    var triangles = mesh.triangles;
                    bool distant = properties.GetFloat("_DistantWater") > .5f;
                    for (int t = 0; t < triangles.Length; t += 3)
                    {
                        Vector3 a = renderer.transform.TransformPoint(vertices[triangles[t]]);
                        Vector3 b = renderer.transform.TransformPoint(vertices[triangles[t + 1]]);
                        Vector3 c = renderer.transform.TransformPoint(vertices[triangles[t + 2]]);
                        Vector3 middle = (a + b + c) / 3;
                        bool inside = middle.x > -256 && middle.x < 256 && middle.z > -128 && middle.z < 768;
                        if (distant && inside)
                        {
                            Require(Mathf.Abs(middle.x) >= 240 || middle.z <= -112 || middle.z >= 752,
                                "Hidden lake geometry was built under the detailed terrain corridor.");
                            continue;
                        }
                        if (!distant && !inside) continue;
                        float area = Vector3.Cross(b - a, c - a).y * .5f;
                        Require(area > 0, "Lake surface contains a back-facing or degenerate triangle.");
                        waterArea += area;
                    }
                    lakeParts++;
                }
            Require(lakeParts > 0, "Lake has no surface renderers.");
            Require(waterArea > 3800000 && waterArea < 4500000,
                "Lake surface is incomplete or overlaps itself: " + waterArea + " square metres.");
            var air = course.GetComponent<AlpineAtmosphere>();
            Require(!air.lightweightMist && air.mistDensity > 0 && air.sunShadows && air.mistDistance > 2200 &&
                air.mistBaseHeight > 35 && air.mistBaseHeight + 2 * air.mistHeight > 200,
                "Fog volume must reach from the lake to the wooded slopes.");
            Require(Camera.main.GetComponent<MenuParkingLighting>() && RenderSettings.skybox &&
                !ShaderUtil.ShaderHasError(RenderSettings.skybox.shader) &&
                RenderSettings.sun && RenderSettings.sun.enabled && RenderSettings.sun.shadows == LightShadows.Soft &&
                RenderSettings.sun.color.r > RenderSettings.sun.color.b * 1.1f &&
                Quaternion.Angle(RenderSettings.sun.transform.rotation,
                    new Quaternion(.11020905f, .887355f, -.34953842f, .279782f)) < .1f,
                "Warm directional sunlight is missing.");
            float maximumTreeShade = 0;
            foreach (var renderer in course.GetComponentsInChildren<MeshRenderer>())
            {
                var properties = new MaterialPropertyBlock();
                renderer.GetPropertyBlock(properties);
                if (renderer.sharedMaterial == course.foliageMaterial)
                    Require(properties.GetFloat("_TougeToon") == 0 &&
                        properties.GetVector("_FoliageShadow") == Vector4.zero,
                        "Alpine shrub appearance is overridden.");
                if (renderer.sharedMaterial == course.meadowMaterial)
                    Require(properties.GetFloat("_TougeToon") == 0,
                        "The flat meadow replacement is still active.");
                if (renderer.sharedMaterial == course.meadowMaterial)
                    foreach (var color in renderer.GetComponent<MeshFilter>().sharedMesh.colors)
                        maximumTreeShade = Mathf.Max(maximumTreeShade, color.b);
            }
            Require(maximumTreeShade > .3f, "Actual tree positions did not produce baked contact/cast shadows.");
            Physics.SyncTransforms();
            int railProbes = ValidateRailSupport(course);
            ValidateVergeGrounding(course);
            int rays = 0;
            for (double d = 4; d < course.FinishDistance - 14; d += 4.7)
            {
                var sample = course.SampleAtDistance(d);
                foreach (float offset in new[] { -2.05f, 0, 2.05f })
                {
                    Vector3 p = sample.position + sample.Right * offset;
                    var hits = Physics.RaycastAll(p + Vector3.up * 3, Vector3.down, 6)
                        .Where(h => !h.collider.attachedRigidbody).OrderBy(h => h.distance).ToArray();
                    Require(hits.Length > 0, "Collision gap at " + d + " / " + offset);
                    Require(TireEffectSurface.Resolve(hits[0].collider) == TireEffectSurface.Kind.Road,
                        "Terrain or rail covering asphalt at " + d + " / " + offset);
                    Require(Mathf.Abs(hits[0].point.y - p.y - .13f) < .08f, "Surface height at " + d);
                    rays++;
                }
            }
            foreach (var material in new[] { course.asphaltMaterial, course.meadowMaterial,
                course.mountainMaterial, course.foliageMaterial, course.forestMaterial, mapleMaterial, mapleInk, course.waterMaterial })
                Require(!ShaderUtil.ShaderHasError(material.shader), "Shader error: " + material.name);
            foreach (var label in course.GetComponentsInChildren<TMPro.TextMeshPro>(true))
            {
                Require(label.fontSharedMaterial && !ShaderUtil.ShaderHasError(label.fontSharedMaterial.shader),
                    "Gate label shader error: " + label.name);
                Require(!string.IsNullOrWhiteSpace(label.text), "Missing gate label.");
            }
            Require(course.LiveSceneryTiles == 28 && course.StreamingReady, "Finite panorama not fully ready.");
            var waterQuery = typeof(AlpineEndlessRoad).GetMethod("TougeWater", BindingFlags.NonPublic | BindingFlags.Instance);
            AlpineLandscape.Water Water(double x, double z) =>
                (AlpineLandscape.Water)waterQuery.Invoke(course, new object[] { x, z });
            Require(Water(-900, 0).shoreDistance > 0 && Water(900, 0).shoreDistance > 0,
                "The road is still on a lake-surrounded island instead of a mainland slope.");
            Require(Water(0, 1300).shoreDistance < -100, "Main lake basin is missing.");
            var finish = course.SampleAtDistance(course.FinishDistance).position;
            var inlet = Water(finish.x, finish.z);
            Require(inlet.shoreDistance > 30 && inlet.shoreDistance < 55 &&
                finish.y - inlet.level > 3 && finish.y - inlet.level < 10,
                $"Finish should overlook the inlet: {inlet.shoreDistance}m inland at {finish.y}m.");
            for (int z = 8; z <= 40; z += 4)
            {
                var fence = course.PaddockPoint(new Vector3(-22, 0, z));
                float bank = Water(fence.x, fence.z).shoreDistance;
                Require(bank > 6 && bank < 30, $"Lake-facing paddock fence is {bank}m inland at {z}.");
            }
            Require(Vector2.Distance(Water(0, 1300).streamUV, Water(100, 1300).streamUV) > 90,
                "Water stream UVs are constant, so Alpine's surface cannot ripple normally.");
            var heightQuery = typeof(AlpineEndlessRoad).GetMethod("TougeGroundHeight", BindingFlags.NonPublic | BindingFlags.Instance);
            var banksQuery = typeof(AlpineEndlessRoad).GetMethod("TougeLakeBanks", BindingFlags.NonPublic | BindingFlags.Static);
            float FarBank(float x)
            {
                object[] args = { x, 0f, 0f };
                banksQuery.Invoke(null, args);
                return (float)args[2];
            }
            Require(FarBank(-100) > (FarBank(-500) + FarBank(300)) * .5f + 80 &&
                FarBank(500) < (FarBank(100) + FarBank(900)) * .5f - 80,
                "The far shoreline has lost its cove and projecting headland.");
            Require((float)heightQuery.Invoke(course, new object[] { 0d, 1300d }) < 15,
                "The broad lake is still using a shallow flat riverbed.");
            foreach (double x in new[] { -900d, 0, 900 })
            {
                double low = 1500, high = 2800;
                for (int iteration = 0; iteration < 18; iteration++)
                {
                    double middle = (low + high) * .5;
                    if (Water(x, middle).shoreDistance < 0) low = middle; else high = middle;
                }
                float shoreHeight = (float)heightQuery.Invoke(course, new object[] { x, high + 1 });
                Require(shoreHeight < 40, "Far hills form a vertical wall at the lake edge instead of a continuous shore.");
            }
            Require(!course.GetComponentsInChildren<Transform>().Any(t => t.name.Contains("Snow Capped")),
                "Rejected snow-peak background is still being generated.");
            var camera = Camera.main;
            int vistas = 0, probes = 0, vistaPositions = 0, positions = 0;
            var sightlines = new System.Text.StringBuilder();
            for (double d = 7; d < course.FinishDistance; d += 90)
            {
                bool openVista = false;
                positions++;
                var s = course.SampleAtDistance(d);
                course.driver.transform.SetPositionAndRotation(s.position + Vector3.up * .35f,
                    Quaternion.LookRotation(s.forward));
                Physics.SyncTransforms();
                camera.GetComponent<RacingChaseCamera>().SetTarget(course.driver);
                camera.GetComponent<RacingChaseCamera>().SnapToTarget();
                Vector3 eye = camera.transform.position;
                foreach (float x in new[] { -1400f, -900f, -450f, 0, 450f, 900f, 1400f })
                    foreach (float z in new[] { 1000f, 1350f, 1700f, 1950f })
                {
                    if (Water(x, z).shoreDistance > -20) continue;
                    Vector3 lake = new Vector3(x, 35.1f, z);
                    Vector3 viewport = camera.WorldToViewportPoint(lake);
                    if (viewport.z <= 0 || viewport.x < .03f || viewport.x > .97f ||
                        viewport.y < .03f || viewport.y > .97f) continue;
                    probes++;
                    Vector3 ray = lake - eye;
                    var hit = Physics.RaycastAll(eye, ray.normalized, ray.magnitude, ~0, QueryTriggerInteraction.Ignore)
                        .Where(h => !h.collider.attachedRigidbody).OrderBy(h => h.distance).FirstOrDefault();
                    if (!hit.collider) { vistas++; openVista = true; }
                    else sightlines.AppendLine(d + " blocked by " + hit.collider.name + " at " + hit.distance + "m.");
                }
                if (openVista) vistaPositions++;
            }
            File.WriteAllText("TougeSightlines.txt", sightlines.ToString());
            Directory.CreateDirectory("Captures");
            int maximumSubmittedTrees = 0;
            foreach (double d in new[] { 7d, 50d, 95d, 160d, 280d, 500d, 900d, course.FinishDistance - 12 })
            {
                var s = course.SampleAtDistance(d);
                course.driver.transform.SetPositionAndRotation(s.position + Vector3.up * .35f,
                    Quaternion.LookRotation(s.forward));
                camera.GetComponent<RacingChaseCamera>().SetTarget(course.driver);
                camera.GetComponent<RacingChaseCamera>().SnapToTarget();
                var view = Capture(camera, "Captures/Touge-" + (int)d + ".png");
                if (d == 280)
                {
                    var roadBlock = new MaterialPropertyBlock();
                    void RoadRelief(float strength)
                    {
                        foreach (var r in pavement)
                        {
                            r.GetPropertyBlock(roadBlock);
                            roadBlock.SetFloat("_RoadRelief", strength);
                            r.SetPropertyBlock(roadBlock);
                        }
                    }
                    RoadRelief(0);
                    var plain = Capture(camera, "Captures/Touge-without-road-lighting.png");
                    RoadRelief(1);
                    int litRoad = Enumerable.Range(0, view.Length / 3).Count(i =>
                        Math.Abs(view[i].g - plain[i].g) > 15);
                    Require(litRoad > 30000, "Pavement shading is missing from the chase view: " + litRoad);
                    var meadow = course.GetComponentsInChildren<MeshRenderer>()
                        .Where(r => r.sharedMaterial == course.meadowMaterial).ToArray();
                    var block = new MaterialPropertyBlock();
                    void Hillside(float strength)
                    {
                        foreach (var r in meadow)
                        {
                            r.GetPropertyBlock(block);
                            block.SetFloat("_TougeHillside", strength);
                            r.SetPropertyBlock(block);
                        }
                    }
                    Hillside(0);
                    var bare = Capture(camera, "Captures/Touge-without-hillside.png");
                    Hillside(1);
                    int exposed = Enumerable.Range(view.Length / 2, view.Length / 2).Count(i =>
                        Math.Abs(view[i].g - bare[i].g) > 12);
                    Require(exposed > 30000, "No visible hillside treatment on the uphill cut: " + exposed);
                }
                maximumSubmittedTrees = Mathf.Max(maximumSubmittedTrees, AlpineForestPatch.LastCameraTrees);
            }
            Require(maximumSubmittedTrees < 1024, "Stable-union tree submission budget exceeded: " + maximumSubmittedTrees);
            ValidateForestContinuity(course, camera);
            ValidateVergeRendering(course, camera);
            ValidateHillside(course, camera);
            int footings = course.HillsideFootings.Count;
            ValidateFinishPaddock(course, camera);
            File.WriteAllText("TougeForestOptimization.txt", "retainedBillboards=" + billboardCount +
                "\nmeshTrees=" + course.TougeMeshTreeRoots.Count + "\ncandidates=" + course.TougeForestCandidates +
                "\nmaximumBakedView=" + maximumBakedTrees + "\nmaximumSubmitted=" + maximumSubmittedTrees +
                "\nnearBillboards=" + nearBillboards + "\nruntimeRoadMasks=disabled\n");
            // Render ablations, not just enabled-setting assertions. Both ink
            // geometry and height-localized mist must visibly affect the image.
            var ablationPose = course.SampleAtDistance(7);
            course.driver.transform.SetPositionAndRotation(ablationPose.position + Vector3.up * .35f,
                Quaternion.LookRotation(ablationPose.forward));
            camera.GetComponent<RacingChaseCamera>().SnapToTarget();
            var complete = Capture(camera, "Captures/Touge-render-effects.png");
            var inkRenderers = course.GetComponentsInChildren<MeshRenderer>()
                .Where(r => r.name.StartsWith("Touge Rail Ink")).ToArray();
            Require(inkRenderers.Length > 0, "Rails still depend on an unrendered extra shader pass.");
            foreach (var renderer in inkRenderers) renderer.enabled = false;
            var noInk = Capture(camera, "Captures/Touge-without-rail-ink.png");
            foreach (var renderer in inkRenderers) renderer.enabled = true;
            int inkPixels = Enumerable.Range(0, complete.Length).Count(i =>
                noInk[i].r + noInk[i].g + noInk[i].b - complete[i].r - complete[i].g - complete[i].b > 35);
            Require(inkPixels > 450, "Rail ink is not visibly rendering: " + inkPixels + " affected pixels.");
            float mistDensity = air.mistDensity;
            air.mistDensity = 0;
            var noMist = Capture(camera, "Captures/Touge-without-volume.png");
            air.mistDensity = mistDensity;
            int volumePixels = Enumerable.Range(0, complete.Length).Count(i =>
                Math.Abs(noMist[i].r - complete[i].r) + Math.Abs(noMist[i].g - complete[i].g) +
                Math.Abs(noMist[i].b - complete[i].b) > 15);
            Require(volumePixels > 8000, "Volumetric mist is not visible from the driving camera: " + volumePixels);
            camera.GetComponent<RacingChaseCamera>().enabled = false;
            var asphaltPose = course.SampleAtDistance(51);
            camera.transform.SetPositionAndRotation(asphaltPose.position + Vector3.up * .95f,
                Quaternion.LookRotation(asphaltPose.forward - Vector3.up * .34f));
            Capture(camera, "Captures/Touge-asphalt-close.png");
            camera.transform.position = new Vector3(-125, 265, -65);
            camera.transform.LookAt(new Vector3(0, 140, 400));
            Capture(camera, "Captures/Touge-overview.png");
            foreach (int side in new[] { -1, 1 })
            {
                camera.transform.position = course.SampleAtDistance(160).position + Vector3.up * 3;
                camera.transform.LookAt(new Vector3(side * 2000, 145, 910));
                Capture(camera, "Captures/Touge-bank-" + (side < 0 ? "left" : "right") + ".png");
            }
            camera.transform.position = new Vector3(-65, 215, -35);
            camera.transform.LookAt(new Vector3(80, 145, 310));
            Capture(camera, "Captures/Touge-reference-panorama.png");
            camera.transform.position = new Vector3(-100, 100, 700);
            camera.transform.LookAt(new Vector3(100, 35, 1350));
            ValidateLakeVista(course, camera, Water);
            // A one-sided mountainside naturally faces uphill in some corners.
            // Count actual close-camera frustum views, not rays from a raised
            // 3.5m observer to points that might not even be on the water.
            Require(vistaPositions >= positions * .4f,
                "Lake not visible often enough from the actual close camera: " + vistaPositions + "/" + positions);
            // Capture the original authored Alpine scene, without saving it.
            // The same close chase lens exposes material/tree-style mismatches.
            EditorSceneManager.OpenScene("Assets/Scenes/Alpine Endless.unity");
            var alpine = Object.FindAnyObjectByType<AlpineEndlessRoad>();
            var alpinePose = alpine.SampleAtDistance(7);
            alpine.driver.transform.SetPositionAndRotation(alpinePose.position + Vector3.up * .35f,
                Quaternion.LookRotation(alpinePose.forward));
            var alpineCamera = Camera.main;
            alpineCamera.GetComponent<RacingChaseCamera>().SetTarget(alpine.driver);
            alpineCamera.GetComponent<RacingChaseCamera>().SnapToTarget();
            Capture(alpineCamera, "Captures/Alpine-original-close.png");
            EditorSceneManager.OpenScene("Assets/Scenes/Main menu.unity");
            var menu = Object.FindAnyObjectByType<MainMenuController>();
            Require(menu.tougeButton && menu.tougeButton.onClick.GetPersistentMethodName(0) ==
                "PlayTougeDownhill", "Menu route missing.");
            Require(menu.alpineButton.navigation.selectOnDown == menu.tougeButton &&
                menu.tougeButton.navigation.selectOnDown == menu.trainingButton, "Menu navigation missing.");
            File.WriteAllText("TougeAuthoringResult.txt", "PASS: " + rays +
                " centre/left/right collision rays through the descent; finish aisle checked separately; no terrain covers asphalt; " +
                "11 garage cars; unmarked summit, seven flower fields with density LODs, forest camp, solar farm, three sponsors, village and lookout; " +
                "small drift-style chimney and fire pit smoke, visible prop ink and " + footings + " supported footing probes; " +
                "shared solar racks and tent meshes; lake-facing 3D POKHARA sign and seven timber landmarks with non-casting distance LODs; " +
                "menu asphalt, shaded lane paint and bend-following wear; parking lot maples, toon ink and matching atlas; " +
                billboardCount + " retained roadside billboards; " + meshTreeCount + " near-road mesh trees; " +
                maximumSubmittedTrees + " maximum submitted billboards; coves/headlands; no far-shore trees; " +
                $"finish {inlet.shoreDistance:F1}m inland and {finish.y - inlet.level:F1}m above water; " +
                railProbes + " supported rail-verge probes; " +
                "stable forest across road-cell changes; continuous billboard depth colour; " +
                inkPixels + " visible rail-ink pixels; " + volumePixels + " visible volumetric-mist pixels; " +
                "baked tree contact/cast shadows and open-lake shading; " +
                "no intermediate gates/banners/stone blocks/chevrons/kerbs/delineators or snow peaks; " +
                vistaPositions + "/" + positions + " actual close-camera poses with visible lake; " +
                vistas + "/" + probes + " clear in-frustum water probes; captures.");
            EditorApplication.Exit(0);
        }
        catch (Exception e) { File.WriteAllText("TougeAuthoringResult.txt", e.ToString()); Debug.LogException(e); EditorApplication.Exit(1); }
    }

    private static void ValidateLakeVista(AlpineEndlessRoad course, Camera camera,
        Func<double, double, AlpineLandscape.Water> water)
    {
        var cards = course.GetComponentsInChildren<MeshRenderer>()
            .Where(r => r.sharedMaterial == course.tougeHillMaterial).ToArray();
        Require(cards.Length > 1, "Missing layered hill billboards.");
        foreach (var card in cards)
        {
            Require(!card.GetComponent<Collider>(), "Hill artwork has collision.");
            foreach (var vertex in card.GetComponent<MeshFilter>().sharedMesh.vertices)
            {
                var p = card.transform.TransformPoint(vertex);
                Require(water(p.x, p.z).shoreDistance > 100, "Billboard intrudes into the lake: " + p);
            }
        }
        var original = course.waterMaterial.GetFloat("_WaterTimeOverride");
        var air = course.GetComponent<AlpineAtmosphere>();
        float shafts = air.valleySunShafts;
        try
        {
            course.waterMaterial.SetFloat("_WaterTimeOverride", 0);
            var lake = Capture(camera, "Captures/Touge-lake.png");
            air.valleySunShafts = 0;
            var diffuse = Capture(camera, "Captures/Touge-without-shafts.png");
            air.valleySunShafts = shafts;
            foreach (var card in cards) card.enabled = false;
            var bare = Capture(camera, "Captures/Touge-without-hills.png");
            foreach (var card in cards) card.enabled = true;
            course.waterMaterial.SetFloat("_WaterTimeOverride", 2);
            var ripples = Capture(camera, "Captures/Touge-lake-wind.png");
            // ReadPixels starts at the bottom. Separate water motion in the
            // lower third from the skyline and sun shafts above the horizon.
            int changed = Enumerable.Range(0, lake.Length / 3).Count(i =>
                Math.Abs(lake[i].g - ripples[i].g) + Math.Abs(lake[i].b - ripples[i].b) > 20);
            int hills = Enumerable.Range(lake.Length / 2, lake.Length / 2).Count(i =>
                Math.Abs(lake[i].r - bare[i].r) + Math.Abs(lake[i].g - bare[i].g) > 24);
            int lit = Enumerable.Range(lake.Length / 2, lake.Length / 2).Count(i =>
                lake[i].r - diffuse[i].r > 6);
            int waterLit = Enumerable.Range(0, lake.Length / 2).Count(i => lake[i].r - diffuse[i].r > 4);
            Require(changed > 12000, "Water reads as a stationary solid: " + changed);
            Require(hills > 40000, "Painted hills lost in fog or missing: " + hills);
            Require(lit > 8000, "Sun shafts are not lighting the valley mist: " + lit);
            Require(waterLit > 8000, "Lake is bypassing the volumetric lighting: " + waterLit);
        }
        finally
        {
            course.waterMaterial.SetFloat("_WaterTimeOverride", original);
            air.valleySunShafts = shafts;
            foreach (var card in cards) card.enabled = true;
        }
    }

    private static void ValidateFinishPaddock(AlpineEndlessRoad course, Camera camera)
    {
        var root=course.FinishPaddock;
        Require(root && root.GetComponentsInChildren<TextMeshPro>().Any(t=>t.text=="FINISH"),"Readable finish banner missing.");
        var architecture=root.Find("Finish Rally Architecture").GetComponentsInChildren<MeshFilter>();
        var walls=root.GetComponentsInChildren<MeshFilter>().Where(f=>f.name=="Sakura parking wall").ToArray();
        Require(walls.Length==5 && walls.All(f=>f.GetComponent<MeshRenderer>().sharedMaterial==course.tougeMapleMaterial &&
            f.sharedMesh.colors32.Any(c=>c.a==192) && f.sharedMesh.colors32.Any(c=>c.a==0)),
            "Missing Sakura Parking stucco panels or luminous wall fixtures.");
        Require(architecture.Length>0 && architecture.All(f=>f.GetComponent<MeshRenderer>().sharedMaterial==course.tougeMapleMaterial)
            && !ShaderUtil.ShaderHasError(course.tougeMapleMaterial.shader),"Missing finish architecture toon material.");
        var flags=root.GetComponentsInChildren<MeshRenderer>().Where(r=>r.sharedMaterial==course.finishFlagMaterial).ToArray();
        Require(course.finishFlagMaterial && course.finishFlagMaterial.GetTexture("_Wordmark") &&
            !ShaderUtil.ShaderHasError(course.finishFlagMaterial.shader) && flags.Length==6,
            "The finish needs six printed Chasing Horizon flags.");
        var stripe=root.Find("Finish checker and parking bays").GetComponent<MeshFilter>();
        var enamel=new MaterialPropertyBlock();
        stripe.GetComponent<MeshRenderer>().GetPropertyBlock(enamel);
        Require(enamel.GetFloat("_FinishPaint")==1 && stripe.sharedMesh.normals.All(n=>n.y>.99f),
            "Finish paint must be flat on the asphalt, with the enamel and tyre-wear treatment.");
        var apron=root.Find("Finish Paddock Asphalt").GetComponent<MeshCollider>();
        foreach(var vertex in stripe.sharedMesh.vertices.Distinct())
        {
            var p=stripe.transform.TransformPoint(vertex);
            Require(apron.Raycast(new Ray(p+Vector3.up*.02f,Vector3.down),out var hit, .05f) &&
                p.y > hit.point.y && p.y - hit.point.y < .002f,
                "Unsupported or floating finish paint at "+vertex);
        }
        // Check the actual wheel contact surface across the road/apron join,
        // down both lanes and through wide crossings on either side of the gate.
        int crossingProbes=0;
        foreach(float x in new[]{-4.5f,-2f,-.8f,0,.8f,2f,4.5f})
        {
            float previous=float.PositiveInfinity;
            for(int i=Mathf.Abs(x)>2 ? -40 : -150;i<=30;i++)
            {
                float z=i*.1f;
                var sample=course.SampleAtDistance(course.FinishDistance+z);
                Vector3 p=z<0 ? sample.position+sample.Right*x : course.PaddockPoint(new Vector3(x,0,z));
                var hits=Physics.RaycastAll(p+Vector3.up,Vector3.down,1.5f)
                    .Where(h=>h.collider.gameObject.scene==course.gameObject.scene && !h.collider.attachedRigidbody)
                    .OrderBy(h=>h.distance).ToArray();
                Require(hits.Length>0 && (hits[0].collider==apron || hits[0].collider.name=="Alpine Asphalt") &&
                    hits.Count(h=>h.collider==apron || h.collider.name=="Alpine Asphalt")==1,
                    $"Gap, obstruction or duplicate road collider at finish {x}/{z}");
                float y=hits[0].point.y;
                Require(y<=previous+.0005f && (float.IsInfinity(previous) || previous-y<.015f),
                    $"Bump at finish {x}/{z}: {previous} -> {y}");
                if(z>=-2)
                    Require(Mathf.Abs(y-root.position.y-.13f)<.0005f && hits[0].normal.y>.99999f,
                        $"Finish crossing is not level at {x}/{z}");
                previous=y;
                crossingProbes++;
            }
        }
        var cars=root.GetComponentsInChildren<TougeParkedCar>();
        Require(cars.Length==6 && course.finishDisplayCars.All(p=>p),"Native widebody parking displays missing.");
        foreach(var car in cars)
        {
            Require(!car.GetComponent<Rigidbody>() && car.GetComponentsInChildren<ArcadeCarController>(true).Length==0 &&
                car.GetComponentsInChildren<AudioSource>(true).Length==0,"Parked display woke a second driving/audio stack.");
            Require(car.kitPaintRenderers.Length>0 && car.GetComponentsInChildren<Transform>()
                .Any(t=>t.name.StartsWith("Equipped")&&t.name.Contains("Widebody")),"Car is not using its real widebody kit: "+car.name);
            foreach(var filter in car.GetComponentsInChildren<MeshFilter>())
                Require(filter.sharedMesh && !string.IsNullOrEmpty(AssetDatabase.GetAssetPath(filter.sharedMesh)),
                    "Parked car uses a missing/non-project placeholder mesh.");
        }
        int groundProbes=0;
        for(int z=1;z<=27;z+=2)
            foreach(float x in new[]{-2f,0,2})
            {
                Vector3 p=course.PaddockPoint(new Vector3(x,.13f,z));
                var hits=Physics.RaycastAll(p+Vector3.up*2,Vector3.down,4)
                    .Where(h=>h.collider.gameObject.scene==course.gameObject.scene&&!h.collider.attachedRigidbody)
                    .OrderBy(h=>h.distance).ToArray();
                Require(hits.Length>0 && hits[0].collider.name=="Finish Paddock Asphalt" &&
                    Mathf.Abs(hits[0].point.y-p.y)<.0005f,"Obstructed/unsupported paddock driving aisle at "+x+"/"+z);
                groundProbes++;
            }
        var crowd=root.GetComponentInChildren<TougeFinishCrowd>();
        Require(crowd && crowd.SpectatorCount>=34 && crowd.GetComponentsInChildren<Collider>().Length==0,
            "Batched, non-physics rally crowd missing.");
        Physics.SyncTransforms();
        // Collision alone cannot detect two visible decks at the same height.
        // Count horizontal faces covering a point between each pair of shoes.
        var decks=architecture.Select(f=>(points:f.sharedMesh.vertices,indices:f.sharedMesh.triangles)).ToArray();
        for(int i=0;i<crowd.SpectatorCount;i++)
        {
            Vector3 foot=crowd.SpectatorFoot(i);
            var support=Physics.RaycastAll(foot+Vector3.up*.5f,Vector3.down,1)
                .Where(h=>h.collider.gameObject.scene==course.gameObject.scene).OrderBy(h=>h.distance).FirstOrDefault();
            Require(support.collider && Mathf.Abs(support.point.y-foot.y)<.02f,"Spectator is not seated on its terrace: "+i+
                " foot="+foot+" support="+support.point+" collider="+(support.collider?support.collider.name:"none"));
            Vector3 p=root.InverseTransformPoint(foot);
            int surfaces=0;
            foreach(var (points,indices) in decks)
                for(int j=0;j<indices.Length;j+=3)
                {
                    Vector3 a=points[indices[j]], b=points[indices[j+1]], c=points[indices[j+2]];
                    if(Mathf.Abs(a.y-p.y)>.001f || Mathf.Abs(b.y-p.y)>.001f || Mathf.Abs(c.y-p.y)>.001f) continue;
                    float u=Vector3.Cross(b-a,p-a).y, v=Vector3.Cross(c-b,p-b).y, w=Vector3.Cross(a-c,p-c).y;
                    if((u>0 && v>0 && w>0) || (u<0 && v<0 && w<0)) surfaces++;
                }
            Require(surfaces==1,$"Spectator {i} has {surfaces} overlapping deck faces at {p}.");
        }
        crowd.SetPose(0); var armsA=crowd.AnimatedMesh.vertices;
        crowd.SetPose(.6f); var armsB=crowd.AnimatedMesh.vertices;
        Require(armsA.Length==armsB.Length && Enumerable.Range(0,armsA.Length).Count(i=>(armsA[i]-armsB[i]).sqrMagnitude>.001f)>100,
            "Cheering arm animations do not move.");
        Require(!root.GetComponentsInChildren<Light>().Any(l=>l.enabled),"Decorative floodlights added unnecessary real-time lights.");
        var chase=camera.GetComponent<RacingChaseCamera>();
        var bend=course.SampleAtDistance(course.FinishDistance-21);
        course.driver.transform.SetPositionAndRotation(bend.position+Vector3.up*.35f,Quaternion.LookRotation(bend.forward));
        chase.SnapToTarget();
        Capture(camera,"Captures/Touge-finish-bend.png");
        var pose=course.SampleAtDistance(course.FinishDistance-12);
        course.driver.transform.SetPositionAndRotation(pose.position+Vector3.up*.35f,Quaternion.LookRotation(pose.forward));
        chase.SnapToTarget();
        var inked=Capture(camera,"Captures/Touge-finish-approach.png");
        // Disable only face borders, keeping cel lighting, distance and exposure fixed.
        var panels=architecture.Select(f=>f.sharedMesh.uv).ToArray();
        foreach(var f in architecture) f.sharedMesh.uv=new Vector2[f.sharedMesh.vertexCount];
        var plain=Capture(camera,"Captures/Touge-finish-without-ink.png");
        for(int i=0;i<architecture.Length;i++) architecture[i].sharedMesh.uv=panels[i];
        int propInk=Enumerable.Range(0,inked.Length).Count(i=>
            plain[i].r+plain[i].g+plain[i].b-inked[i].r-inked[i].g-inked[i].b>60);
        Require(propInk>2500,"Finish architecture ink is missing in the chase view: "+propInk);
        crowd.SetPose(1.3f);
        Capture(camera,"Captures/Touge-finish-cheering.png");
        pose=course.SampleAtDistance(course.FinishDistance-5);
        course.driver.transform.SetPositionAndRotation(pose.position+Vector3.up*.35f,Quaternion.LookRotation(pose.forward));
        chase.SnapToTarget();
        Capture(camera,"Captures/Touge-finish-close.png");
        Vector3 saved=camera.transform.position; Quaternion rotation=camera.transform.rotation;
        camera.transform.SetPositionAndRotation(course.PaddockPoint(new Vector3(25,19,-14)),
            Quaternion.LookRotation(course.PaddockPoint(new Vector3(0,1.4f,17))-course.PaddockPoint(new Vector3(25,19,-14))));
        Capture(camera,"Captures/Touge-finish-paddock-overview.png");
        camera.transform.position=course.PaddockPoint(new Vector3(8, 8, 23));
        camera.transform.LookAt(course.PaddockPoint(new Vector3(-22, 1, 14)));
        Capture(camera,"Captures/Touge-finish-lake.png");
        camera.transform.position=course.PaddockPoint(new Vector3(2,2.25f,14));
        camera.transform.LookAt(course.PaddockPoint(new Vector3(1,2.15f,33)));
        Capture(camera,"Captures/Touge-finish-bays.png");
        camera.transform.position=course.PaddockPoint(new Vector3(-3,2.2f,-6));
        camera.transform.LookAt(course.PaddockPoint(new Vector3(-9,1.8f,-1)));
        Capture(camera,"Captures/Touge-finish-stand.png");
        camera.transform.position=course.PaddockPoint(new Vector3(-9.4f,3.3f,-7.2f));
        camera.transform.LookAt(course.PaddockPoint(new Vector3(-9.55f,1,-4)));
        Capture(camera,"Captures/Touge-finish-deck.png");
        camera.transform.position=course.PaddockPoint(new Vector3(17.9f,1.37f,23.6f));
        camera.transform.LookAt(course.PaddockPoint(new Vector3(22,1,26)));
        Capture(camera,"Captures/Touge-finish-wall.png");
        camera.transform.position=course.PaddockPoint(new Vector3(10,2.1f,11.5f));
        camera.transform.LookAt(course.PaddockPoint(new Vector3(16.6f,1.55f,18)));
        Capture(camera,"Captures/Touge-finish-office.png");
        camera.transform.position=course.PaddockPoint(new Vector3(5.6f,3.05f,4.2f));
        camera.transform.LookAt(course.PaddockPoint(new Vector3(6.85f,3.23f,8.25f)));
        Color32[] FlagPose(float time)
        {
            foreach(var flag in flags)
            {
                var block=new MaterialPropertyBlock();
                flag.GetPropertyBlock(block);
                block.SetFloat("_WeatherTime",time);
                flag.SetPropertyBlock(block);
            }
            return Capture(camera,"Captures/Touge-finish-flag-"+(time==0?"a":"b")+".png");
        }
        var still=FlagPose(0);
        var wave=FlagPose(.67f);
        int changedPrint=Enumerable.Range(0,still.Length).Count(i=>
            still[i].r>175 && still[i].g>175 && wave[i].r>120 && wave[i].g<80);
        Require(changedPrint>1200,"Flag wordmark does not travel with the cloth: "+changedPrint);
        foreach(var flag in flags)
        {
            var block=new MaterialPropertyBlock();
            flag.GetPropertyBlock(block);
            block.SetFloat("_WeatherTime",-1);
            flag.SetPropertyBlock(block);
        }
        camera.transform.SetPositionAndRotation(saved,rotation);
        File.WriteAllText("TougeFinishPaddock.txt","PASS: two-sided FINISH gate, flat painted checker stripe, covered spectator terraces, "+
            "waving flags, pit tents, race control, floodlight arrays and numbered parking bays.\nparkedNativeWidebodyCars="+cars.Length+
            "\nprintedFlags="+flags.Length+"\nanimatedPrintPixels="+changedPrint+
            "\ninkedPropPixels="+propInk+"\nmenuWallBatches="+walls.Length+"\nsingleSurfaceDeckProbes="+crowd.SpectatorCount+
            "\ncheeringSpectators="+crowd.SpectatorCount+"\nfinishCrossingProbes="+crossingProbes+
            "\ndrivingAisleCollisionProbes="+groundProbes+
            "\nextraDrivingControllers=0\nextraRealtimeLights=0\n");
    }

    private static void ValidateVergeGrounding(AlpineEndlessRoad course)
    {
        Require(course.TougeGrassRoots.Count > 5500 && course.TougeGrassRoots.Count < 14000,
            "Dense roadside grass is missing or exceeds its population budget: " + course.TougeGrassRoots.Count);
        Require(course.TougeBushes.Count > 24 && course.TougeBushes.Count < 650,
            "Grounded shrub population is missing or excessive: " + course.TougeBushes.Count);
        RaycastHit Ground(Vector3 point)
        {
            var hits = Physics.RaycastAll(point + Vector3.up * 3, Vector3.down, 6, ~0,
                QueryTriggerInteraction.Ignore).Where(h => h.collider.gameObject.scene == course.gameObject.scene &&
                !h.collider.attachedRigidbody).OrderBy(h => h.distance).ToArray();
            Require(hits.Length > 0 && TireEffectSurface.Resolve(hits[0].collider) == TireEffectSurface.Kind.Grass,
                "Vegetation is not on an actual grass surface: " + point);
            return hits[0];
        }
        foreach (var point in course.TougeGrassRoots)
        {
            var hit = Ground(point);
            Require(Mathf.Abs(hit.point.y - point.y - .025f) < .012f && hit.normal.y >= .869f,
                "Grass floats above terrain or grows on a steep bank: " + point);
            Require(course.TougeForestRoadClearance(point) < 10,
                "Dense grass was spread across distant hills instead of the roadside.");
        }
        float maximumSpread = 0, minimumUp = 1;
        foreach (var bush in course.TougeBushes)
        {
            var center = Ground(bush.root);
            Require(Mathf.Abs(center.point.y - bush.root.y - bush.size * .04f) < .012f,
                "Shrub base is not seated in the ground: " + bush.root);
            float low = center.point.y, high = low;
            minimumUp = Mathf.Min(minimumUp, center.normal.y);
            for (int i = 0; i < 8; i++)
            {
                float angle = i * Mathf.PI * .25f;
                Vector3 offset = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * (bush.size * 1.1f + .08f);
                var edge = Ground(bush.root + offset);
                minimumUp = Mathf.Min(minimumUp, edge.normal.y);
                low = Mathf.Min(low, edge.point.y); high = Mathf.Max(high, edge.point.y);
            }
            Require(high - low <= bush.size * .3f + .001f, "Shrub straddles an irregular bank or ledge.");
            maximumSpread = Mathf.Max(maximumSpread, high - low);
        }
        Require(minimumUp >= .9849f, "Shrub footprint extends onto a steep roadside slope.");
        var renderers = course.GetComponentsInChildren<MeshRenderer>()
            .Where(r => r.name.StartsWith("Touge Dense Verge Grass") ||
                r.name.StartsWith("Touge Grounded Alpine Shrubs")).ToArray();
        int triangles = renderers.Sum(r => r.GetComponent<MeshFilter>().sharedMesh.triangles.Length / 3);
        Require(triangles < 200000 && renderers.Length < 130, "Roadside vegetation geometry/draw budget exceeded.");
        foreach (var renderer in renderers)
            Require(renderer.shadowCastingMode == UnityEngine.Rendering.ShadowCastingMode.Off &&
                !renderer.GetComponent<Collider>(), "Roadside grass/shrubs gained shadows or per-plant collision.");
        Require(!course.GetComponentsInChildren<MeshRenderer>().Any(r =>
            r.name.StartsWith("Pale Grass Flecks") || r.name.StartsWith("Clustered Alpine Shrubs") ||
            r.name.StartsWith("Tufted Roadside Verge")), "Unbounded old tile/verge vegetation still exists on Touge.");
        File.WriteAllText("TougeVergeVegetation.txt", "PASS: roadside-only vegetation; all roots match actual collision surfaces.\n" +
            "grassClumps=" + course.TougeGrassRoots.Count + "\nbushes=" + course.TougeBushes.Count +
            "\ntriangles=" + triangles + "\nrendererBatches=" + renderers.Length +
            "\nminimumBushFootprintUp=" + minimumUp + "\nmaximumBushFootprintHeightSpread=" + maximumSpread +
            "\nplantShadowCasters=0\nplantColliders=0\n");
    }

    private static void ValidateVergeRendering(AlpineEndlessRoad course, Camera camera)
    {
        var grass = course.GetComponentsInChildren<MeshRenderer>()
            .Where(r => r.name.StartsWith("Touge Dense Verge Grass")).ToArray();
        var shrubs = course.GetComponentsInChildren<MeshRenderer>()
            .Where(r => r.name.StartsWith("Touge Grounded Alpine Shrubs")).ToArray();
        double bestPose = 50;
        float bestScore = -1;
        for (double d = 7; d < course.FinishDistance; d += 25)
        {
            var pose = course.SampleAtDistance(d);
            course.driver.transform.SetPositionAndRotation(pose.position + Vector3.up * .35f,
                Quaternion.LookRotation(pose.forward));
            camera.GetComponent<RacingChaseCamera>().SnapToTarget();
            float score = 0;
            foreach (var bush in course.TougeBushes)
            {
                Vector3 screen = camera.WorldToViewportPoint(bush.root + Vector3.up * bush.size * .35f);
                if (screen.z < 2 || screen.z > 25 || screen.x < .03f || screen.x > .97f ||
                    screen.y < .05f || screen.y > .95f) continue;
                score += bush.size * bush.size / (screen.z * screen.z);
            }
            if (score <= bestScore) continue;
            bestScore = score; bestPose = d;
        }
        var sample = course.SampleAtDistance(bestPose);
        course.driver.transform.SetPositionAndRotation(sample.position + Vector3.up * .35f,
            Quaternion.LookRotation(sample.forward));
        camera.GetComponent<RacingChaseCamera>().SnapToTarget();
        var full = Capture(camera, "Captures/Touge-dense-roadside.png");
        foreach (var renderer in grass) renderer.enabled = false;
        var noGrass = Capture(camera, "Captures/Touge-without-dense-grass.png");
        foreach (var renderer in grass) renderer.enabled = true;
        foreach (var renderer in shrubs) renderer.enabled = false;
        var noShrubs = Capture(camera, "Captures/Touge-without-grounded-shrubs.png");
        foreach (var renderer in shrubs) renderer.enabled = true;
        int Changed(Color32[] other) => Enumerable.Range(0, full.Length).Count(i =>
            Math.Abs(full[i].r - other[i].r) + Math.Abs(full[i].g - other[i].g) + Math.Abs(full[i].b - other[i].b) > 12);
        Require(Changed(noGrass) > 1000, "Denser grass has no visible effect from the driving camera.");
        Require(Changed(noShrubs) > 250, "Grounded shrubs are not visible from the driving camera.");
        File.AppendAllText("TougeVergeVegetation.txt", "captureDistance=" + bestPose +
            "\nvisibleGrassPixels=" + Changed(noGrass) + "\nvisibleShrubPixels=" + Changed(noShrubs) + "\n");
    }

    private static void ValidateHillside(AlpineEndlessRoad course, Camera camera)
    {
        var sites = course.GetComponentsInChildren<Transform>().Where(t => t.name.StartsWith("Hillside ")).ToArray();
        var cabins = sites.Where(t => t.Find("Cabin walls")).ToArray();
        var districts = sites.Select(t => t.parent).Distinct().ToDictionary(t => t.name);
        Require(cabins.Length == 5 && cabins.All(t => t.parent == districts["CedarHollow"]) &&
            districts["CedarHollow"].Find("Hillside Green") && districts["PineCamp"].Find("Hillside FireCircle") &&
            districts["PineCamp"].Find("Hillside RidgeTent") && districts["PineCamp"].Find("Hillside Dome") &&
            districts["LakeLookout"].Find("Hillside Tower") && districts["LakeLookout"].Find("Hillside Deck"),
            "Incomplete camp, hamlet or lookout.");
        var fields = sites.Where(t => t.Find("Meadow blooms")).ToArray();
        Require(sites.Count(t => t.name == "Hillside Billboard") == 3 &&
            fields.Length == 7 && districts["SunFarm"].Find("Hillside Solar"),
            "Missing flower fields, sponsors or solar farm.");
        Require(Vector3.Distance(course.SampleAtDistance(7).position,
            districts["PineCamp"].Find("Hillside FireCircle").position)>120, "Camp still at spawn.");
        var parked = districts["PassParking"].GetComponentsInChildren<TougeParkedCar>();
        Require(parked.Length == 4, "Missing cars at the pass turnout.");
        long Indices(LOD level) => level.renderers.Sum(r => {
            var mesh = r.GetComponent<MeshFilter>().sharedMesh;
            return Enumerable.Range(0,mesh.subMeshCount).Sum(i => (long)mesh.GetIndexCount(i));
        });
        long nearFlowers = 0, midFlowers = 0, farFlowers = 0;
        foreach (var field in fields)
        {
            var levels = field.GetComponent<LODGroup>().GetLODs();
            Require(levels.Length == 3 && levels[2].screenRelativeTransitionHeight > 0 &&
                levels[0].renderers.Length == 1 && levels[1].renderers.Length == 2 &&
                levels[2].renderers.Length == 1 && levels[1].renderers.Contains(levels[2].renderers[0]) &&
                field.GetComponentsInChildren<MeshRenderer>().All(r => !r.GetComponent<Collider>() &&
                    r.shadowCastingMode == UnityEngine.Rendering.ShadowCastingMode.Off),
                "Missing flower density reduction, distance cutoff or plant budget at "+field.position);
            long near = Indices(levels[0])/3, mid = Indices(levels[1])/3, far = Indices(levels[2])/3;
            Require(near >= 7200 && near <= 14000 && mid*3 < near && far*6 < near && mid > far && far > 0,
                $"Meadow detail outside budget at {field.position}: {near}, {mid}, {far} triangles");
            nearFlowers += near; midFlowers += mid; farFlowers += far;
            // Both sides of the stem share a base. Check its midpoint against
            // the actual collider and require every proxy to reuse a near root.
            var v = levels[0].renderers[0].GetComponent<MeshFilter>().sharedMesh.vertices;
            var roots = new System.Collections.Generic.HashSet<Vector3>();
            for (int i = 0; i < v.Length; i += 24)
            {
                var root = (v[i]+v[i+2])*.5f;
                roots.Add(root);
                var p = field.TransformPoint(root);
                Require(Physics.RaycastAll(p+Vector3.up,Vector3.down,2).Any(h =>
                    TireEffectSurface.Resolve(h.collider) == TireEffectSurface.Kind.Grass &&
                    Mathf.Abs(h.point.y-p.y-.035f) < .012f), "Ungrounded flower at "+p);
            }
            foreach (var renderer in levels[1].renderers)
            {
                var proxy = renderer.GetComponent<MeshFilter>().sharedMesh.vertices;
                for (int i = 0; i < proxy.Length; i += 12)
                    Require(roots.Remove((proxy[i]+proxy[i+2])*.5f), "Moved or repeated flower at "+field.position);
            }
        }
        Debug.Log($"Seven meadows: {nearFlowers} near, {midFlowers} middle, {farFlowers} distant triangles.");
        foreach (var car in course.GetComponentsInChildren<TougeParkedCar>())
        {
            var levels = car.GetComponent<LODGroup>().GetLODs();
            Require(levels.Length == 2 && Indices(levels[1])*2 < Indices(levels[0]) &&
                levels[1].renderers.Contains(car.transform.Find("Car body").GetComponentInChildren<MeshRenderer>()) &&
                car.GetComponent<BoxCollider>().enabled, "Invalid distant parking display: "+car.name);
        }
        var lot = districts["PassParking"].Find("Hillside Parking");
        // Check the actual collision surface on both lanes, across the lip
        // and along the entire driveway. A locally smooth ramp is not flat.
        float level = parked[0].transform.position.y-parked[0].groundOffset;
        int flatProbes = 0;
        void CheckLevel(Vector3 p, string surface)
        {
            var hit = Physics.RaycastAll(p+Vector3.up*3,Vector3.down,6).OrderBy(h => h.distance).FirstOrDefault();
            Require(hit.collider && hit.collider.name == surface && Mathf.Abs(hit.point.y-level) < .002f &&
                hit.normal.y > .99999f, $"Uneven turnout at {p:F3}: {hit.collider} y={hit.point.y:F4}, expected {level:F4}");
            flatProbes++;
        }
        for (float d = 738; d <= 747; d+=.25f)
        {
            var entry = course.SampleAtDistance(d);
            for (int lane = -1; lane <= 1; lane++)
                CheckLevel(entry.position+entry.Right*(lane*2.35f),"Alpine Asphalt");
        }
        for (int track = -4; track <= 4; track++)
        {
            var entry = course.SampleAtDistance(742.5f+track*.85f);
            var mouth = entry.position-entry.Right*(course.roadHalfWidth+.01f);
            var aisle = lot.TransformPoint(new Vector3(6.5f-track*.85f,0,2.5f));
            for (int i = 0; i <= 48; i++)
                CheckLevel(Vector3.Lerp(mouth,aisle,i/48f),"Pass turnout asphalt");
        }
        Debug.Log($"Level turnout: {flatProbes} road and driveway probes within 2 mm of y={level:F4}.");
        foreach (var car in parked)
            foreach (int x in new[] {-1,1})
                foreach (int z in new[] {-1,1})
                {
                    var p = car.transform.TransformPoint(new Vector3(x*.75f,-car.groundOffset,z*1.3f));
                    Require(Physics.RaycastAll(p+Vector3.up*.25f,Vector3.down,.5f).Any(h =>
                        h.collider.name == "Pass turnout asphalt" && Mathf.Abs(h.point.y-p.y) < .01f),
                        "Unsupported parked car: " + car.name);
                }
        var pit = districts["PineCamp"].Find("Hillside FireCircle");
        var smoke = cabins.Append(pit).SelectMany(t => t.GetComponentsInChildren<ParticleSystemRenderer>()).ToArray();
        Require(pit.Find("Campfire flame").GetComponent<MeshRenderer>().sharedMaterial == course.campfireMaterial &&
            pit.Find("Woodsmoke").GetComponent<ParticleSystemRenderer>(), "Missing separate campfire flame or woodsmoke.");
        Require(course.chimneySmokeMaterial == AssetDatabase.LoadAssetAtPath<Material>("Assets/Effects/Tire Smoke.mat") &&
            !ShaderUtil.ShaderHasError(course.chimneySmokeMaterial.shader) && smoke.Length == 5 &&
            smoke.All(r => r.sharedMaterial == course.chimneySmokeMaterial && r.meshCount == 3 && r.mesh == smoke[0].mesh),
            "Missing chimney or campfire smoke.");
        foreach (var renderer in smoke)
        {
            var system = renderer.GetComponent<ParticleSystem>();
            var particles = new ParticleSystem.Particle[system.main.maxParticles];
            int count = system.GetParticles(particles);
            Require(count > 0 && particles.Take(count).Max(p => p.GetCurrentSize(system)) <= .6f,
                "Missing or oversized woodsmoke at " + renderer.transform.parent.name);
        }
        Require(course.HillsideFootings.Count > 500, "Missing prop footing probes.");
        foreach (Vector3 foot in course.HillsideFootings)
        {
            var ground = Physics.RaycastAll(foot + Vector3.up*4,Vector3.down,6).Where(h =>
                TireEffectSurface.Resolve(h.collider) == TireEffectSurface.Kind.Grass).ToArray();
            Require(ground.Any(h => h.point.y >= foot.y+.03f),
                $"Floating support at {foot:F3}; expected the base inside the meadow.");
        }
        Debug.Log($"Checked {course.HillsideFootings.Count} footing points against meadow collision.");
        var timber = sites.Where(t => t.Find("Cedar timberwork")).SelectMany(t =>
            t.Find("Cedar timberwork").GetComponentsInChildren<MeshRenderer>()).ToArray();
        Require(timber.Length <= 24 && timber.All(r => r.receiveShadows &&
            r.shadowCastingMode == UnityEngine.Rendering.ShadowCastingMode.On &&
            r.sharedMaterial == course.tougeMapleMaterial), "Timber batches lost their lit toon material or shadows.");
        var racks = districts["SunFarm"].GetComponentsInChildren<MeshFilter>().Where(f => f.name == "Solar rack").ToArray();
        var domes = sites.Where(t => t.name == "Hillside Dome")
            .Select(t => t.Find("Cedar timberwork").GetComponent<MeshFilter>()).ToArray();
        Require(racks.Length == 8 && domes.Length == 2 && course.tougeMapleMaterial.enableInstancing &&
            course.tougeMapleInk.enableInstancing && racks.All(r => r.sharedMesh == racks[0].sharedMesh) &&
            domes[0].sharedMesh == domes[1].sharedMesh,"Racks and dome tents must share instancing meshes.");
        foreach (var tent in domes)
            foreach (var v in tent.sharedMesh.vertices.Where(p => p.y < 0).Distinct())
            {
                var p = tent.transform.TransformPoint(v);
                Require(Physics.RaycastAll(p+Vector3.up*2,Vector3.down,2).Any(h =>
                    TireEffectSurface.Resolve(h.collider) == TireEffectSurface.Kind.Grass),
                    "Dome skirt above ground at "+p);
            }
        var distantSites = sites.Where(t => t.Find("Distant timberwork")).ToArray();
        Require(distantSites.Length == 7,"Missing distant cottage, tower or deck.");
        long closeTriangles = 0, distantTriangles = 0;
        foreach (var site in distantSites)
        {
            var lod = site.GetComponent<LODGroup>().GetLODs();
            var detail = new LOD(0,lod[0].renderers.Where(r => r.sharedMaterial == course.tougeMapleMaterial).ToArray());
            Require(lod.Length == 2 && lod[0].renderers.Any(r => r.sharedMaterial == course.tougeMapleInk) &&
                Indices(lod[1])*2 < Indices(detail) &&
                lod[1].renderers.All(r => r.shadowCastingMode == UnityEngine.Rendering.ShadowCastingMode.Off &&
                    r.sharedMaterial == course.tougeMapleMaterial), "Distant detail or shadow budget exceeded: "+site.name);
            closeTriangles += Indices(detail)/3;
            distantTriangles += Indices(lod[1])/3;
        }
        Debug.Log($"Seven landmark meshes without ink: {closeTriangles} near, {distantTriangles} distant triangles.");
        var sign = districts["PassParking"].Find("Hillside Pokhara");
        Require(sign && -sign.forward.z > .97f && sign.position.z > lot.position.z &&
            sign.position.z < lot.position.z+40 && sign.position.x > lot.position.x,
            "POKHARA must face the lake from the slope in front of the turnout.");
        var signLevels = sign.GetComponent<LODGroup>().GetLODs();
        var enamel = sign.Find("POKHARA").GetComponent<MeshRenderer>();
        Require(signLevels.Length == 2 && signLevels[0].renderers.Length == 2 &&
            signLevels[0].renderers.Contains(enamel) && enamel.sharedMaterial == course.tougeMapleMaterial &&
            enamel.shadowCastingMode == UnityEngine.Rendering.ShadowCastingMode.On &&
            signLevels[1].renderers.Length == 1 && signLevels[1].renderers[0].shadowCastingMode ==
                UnityEngine.Rendering.ShadowCastingMode.Off && Indices(signLevels[1])*3 < Indices(signLevels[0])/2,
            "Missing or over-budget POKHARA mesh, ink or distance proxy.");
        foreach (var renderer in new[] {enamel, signLevels[1].renderers[0]})
        {
            var mesh = renderer.GetComponent<MeshFilter>().sharedMesh;
            var v = mesh.vertices;
            var colors = mesh.colors;
            var normals = mesh.normals;
            // Merge horizontal extents of the white front triangles. All seven
            // faces should be separated by visible air at both distances.
            var spans = new System.Collections.Generic.List<(float left,float right)>();
            for (int i = 0; i < v.Length; i += 3)
                if (normals[i].z < -.999f && colors[i].r > .98f)
                    spans.Add((Mathf.Min(v[i].x,v[i+1].x,v[i+2].x),Mathf.Max(v[i].x,v[i+1].x,v[i+2].x)));
            float right = float.NegativeInfinity;
            int letters = 0;
            foreach (var span in spans.OrderBy(s => s.left))
            {
                if (span.left > right+.5f) letters++;
                right = Mathf.Max(right,span.right);
            }
            Require(letters == 7 && mesh.bounds.size.x > 40 && mesh.bounds.size.y > 7 &&
                mesh.bounds.size.z > 1 && mesh.GetIndexCount(0)/3 < 4000,
                "Missing or flat POKHARA letters on "+renderer.name);
            Debug.Log($"{renderer.name}: {mesh.GetIndexCount(0)/3} triangles, bounds {mesh.bounds.size}.");
        }
        var outlines = course.GetComponentsInChildren<MeshRenderer>().Where(r => r.name == "Prop silhouette ink").ToArray();
        Require(outlines.Length == timber.Length+racks.Length+1 && outlines.All(r => r.sharedMaterial == course.tougeMapleInk &&
            r.GetComponent<MeshFilter>().sharedMesh.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.TexCoord1)),
            "Missing prop silhouette ink or welded hull normals.");
        foreach (var site in sites)
        {
            foreach (var collider in site.GetComponentsInChildren<BoxCollider>())
                for (int d = 0; d < course.FinishDistance; d++)
                {
                    var p = course.SampleAtDistance(d).position;
                    p.y = collider.bounds.center.y;
                    Require(Vector3.Distance(collider.ClosestPoint(p), p) > course.roadHalfWidth + 2,
                        "Building obstructs a road or shoulder: " + site.name);
                }
            var wall = site.Find("Cabin walls");
            if (!wall) continue;
            Vector3 half = wall.GetComponent<BoxCollider>().size*.5f;
            foreach (int x in new[] {-1,1})
                foreach (int z in new[] {-1,1})
                {
                    Vector3 foot = site.TransformPoint(new Vector3(x*half.x,0,z*half.z));
                    Require(Physics.RaycastAll(foot + Vector3.up,Vector3.down,2).Any(h =>
                        TireEffectSurface.Resolve(h.collider) == TireEffectSurface.Kind.Grass &&
                        Mathf.Abs(h.point.y - foot.y) < .4f), "Unsupported foundation: " + site.name);
                }
        }
        Color32[] DriveView(int d)
        {
            var pose = course.SampleAtDistance(d);
            course.driver.transform.SetPositionAndRotation(pose.position + Vector3.up * .35f, Quaternion.LookRotation(pose.forward));
            camera.GetComponent<RacingChaseCamera>().SnapToTarget();
            return Capture(camera, $"Captures/Touge-hillside-{d}.png");
        }
        Color32[] CheckView(string district, int distance)
        {
            var full = DriveView(distance);
            var parts = sites.Where(t => t.parent == districts[district] && t != sign).ToArray();
            foreach (var site in parts) site.gameObject.SetActive(false);
            var empty = Capture(camera, $"Captures/Touge-without-{district}.png");
            foreach (var site in parts)
            {
                site.gameObject.SetActive(true);
                // Deactivation clears the editor's prewarmed smoke. Restore it
                // for the outline comparison and subsequent detail captures.
                foreach (var puff in site.GetComponentsInChildren<ParticleSystem>())
                    if (puff.name == "Woodsmoke") puff.Simulate(puff.main.startLifetime.constant,true,true,false);
            }
            int pixels = Enumerable.Range(0, full.Length).Count(i => Math.Abs(full[i].r-empty[i].r) +
                Math.Abs(full[i].g-empty[i].g) + Math.Abs(full[i].b-empty[i].b) > 45);
            Require(pixels > 9000, $"Poor chase view of {district} at {distance}: {pixels} pixels.");
            return full;
        }
        DriveView(8);
        CheckView("HighMeadow", 149);
        var painted = CheckView("PineCamp", 544);
        foreach (var renderer in outlines) renderer.enabled = false;
        var noHull = Capture(camera,"Captures/Touge-camp-without-ink.png");
        foreach (var renderer in outlines) renderer.enabled = true;
        int inkPixels = Enumerable.Range(0,painted.Length).Count(i => noHull[i].g-painted[i].g > 24);
        Require(inkPixels > 150,"Missing visible tent and prop silhouettes: "+inkPixels);
        Debug.Log($"Camp silhouette ink: {inkPixels} visible pixels.");
        CheckView("CedarHollow", 332);
        CheckView("PassParking", 734);
        CheckView("SunFarm", 939);
        CheckView("LakeLookout", 1142);
        CheckView("LowerMeadow", 1355);
        foreach (int d in new[] {282,446,686,1084,1248}) CheckView("WildMeadows",d);
        foreach (int d in new[] {228,815,1422}) CheckView("Sponsors",d);

        // Close views expose gaps under supports, missing sides of the canvas
        // and overlapping panels which a drive-by screenshot can hide.
        void Detail(string name, Vector3 eye, Vector3 target)
        {
            camera.transform.position = eye;
            camera.transform.LookAt(target);
            Capture(camera,"Captures/Touge-detail-"+name+".png");
        }
        Detail("camp",new Vector3(65,156,173),new Vector3(80,148,177));
        Detail("village",new Vector3(-51,180,108),new Vector3(-81,167,105));
        Detail("solar",new Vector3(35,121,304),new Vector3(53,110,280));
        Detail("lookout",new Vector3(-51,98,378),new Vector3(-71,89,395));
        Detail("parking",new Vector3(-51,141,228),new Vector3(-71,128,224));
        float fov = camera.fieldOfView;
        camera.fieldOfView = 44;
        Detail("pokhara-field",new Vector3(-38,148,308),new Vector3(-15,130,229));
        camera.fieldOfView = 45;
        Detail("pokhara",new Vector3(-17,133,285),new Vector3(-19.5f,130,251));
        camera.fieldOfView = 53;
        Detail("pokhara-side",new Vector3(-2,138,281),new Vector3(-15,130,251));
        camera.fieldOfView = 68;
        Detail("pokhara-back",new Vector3(-36,133,225),new Vector3(-25,129,249));
        camera.fieldOfView = fov;
        camera.GetComponent<RacingChaseCamera>().SnapToTarget();
    }

    private static bool HasRail(AlpineEndlessRoad course, double distance, float side)
    {
        if (distance < 0 || distance >= course.FinishDistance - 14) return false;
        double start = Math.Floor(distance / 2.5) * 2.5;
        var a = course.SampleAtDistance(start);
        var b = course.SampleAtDistance(Math.Min(start + 2.5, course.CourseLength));
        float bend = Vector3.SignedAngle(a.forward, b.forward, Vector3.up);
        return Mathf.Abs(a.forward.z) > .65f ? side == -Mathf.Sign(bend) : side == (a.Right.z >= 0 ? 1 : -1);
    }

    private static int ValidateRailSupport(AlpineEndlessRoad course)
    {
        var colliders = course.GetComponentsInChildren<MeshCollider>();
        Require(!colliders.Any(c => c.name.StartsWith("Touge Safety Rail") ||
            c.name == "Touge Runoff End Barrier"), "Decorative rail posts/beam ends still have collision.");
        var walls = colliders.Where(c => c.name.StartsWith("Touge Sliding Rail")).ToArray();
        Require(walls.Length == 1, "Rail must use one continuous collision mesh without artificial batch seams.");
        foreach (var wall in walls)
            Require(wall.sharedMaterial && wall.sharedMaterial.dynamicFriction == 0 &&
                wall.sharedMaterial.staticFriction == 0 &&
                wall.sharedMaterial.frictionCombine == PhysicsMaterialCombine.Minimum &&
                !wall.GetComponent<MeshRenderer>().enabled, "Rail contact is not separate and low-friction.");
        int probes = 0;
        for (double d = 1.25; d < course.CourseLength - 2; d += 2.5)
            foreach (float side in new[] { -1f, 1f })
            {
                if (!HasRail(course, d, side)) continue;
                var s = course.SampleAtDistance(d);
                foreach (float width in new[] { .59f, .69f, .72f })
                {
                    Vector3 p = s.position + s.Right * (side * (course.roadHalfWidth + width));
                    var hits = Physics.RaycastAll(p + Vector3.up * 2, Vector3.down, 4)
                        .Where(h => h.collider.name.StartsWith("Touge Rail Verge")).ToArray();
                    Require(hits.Length > 0 && hits.Any(h => Mathf.Abs(h.point.y - p.y - .085f) < .025f),
                        "Unsupported wheel gap beside rail at " + d + "/" + side + "/" + width);
                    probes++;
                }
                // The collision curtain must reach below wheel/chassis height.
                Vector3 from = s.position + s.Right * (side * (course.roadHalfWidth + .5f)) + Vector3.up * .22f;
                Require(Physics.RaycastAll(from, s.Right * side, .7f)
                    .Any(h => h.collider.name.StartsWith("Touge Sliding Rail")),
                    "Car can get underneath a rail at " + d + "/" + side);
            }
        return probes;
    }

    private static int ValidateRailSliding(AlpineEndlessRoad course)
    {
        var testScene = UnityEngine.SceneManagement.SceneManager.CreateScene("Touge rail physics test",
            new UnityEngine.SceneManagement.CreateSceneParameters(UnityEngine.SceneManagement.LocalPhysicsMode.Physics3D));
        int tested = 0;
        Physics.ContactEventDelegate onContact = null;
        try
        {
            var physics = testScene.GetPhysicsScene();
            var cars = course.gameObject.scene.GetRootGameObjects()
                .SelectMany(g => g.GetComponentsInChildren<ArcadeCarController>(true)).ToArray();
            Require(cars.Length == Enum.GetValues(typeof(GarageCar)).Length, "Rail test must cover every garage chassis, including inactive cars.");
            foreach (var source in course.GetComponentsInChildren<MeshCollider>()
                .Where(c => c.name.StartsWith("Touge Sliding Rail")))
            {
                var copy = new GameObject(source.name);
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(copy, testScene);
                copy.transform.SetPositionAndRotation(source.transform.position, source.transform.rotation);
                copy.transform.localScale = source.transform.lossyScale;
                var collider = copy.AddComponent<MeshCollider>();
                collider.cookingOptions = source.cookingOptions;
                collider.sharedMesh = source.sharedMesh;
                collider.sharedMaterial = source.sharedMaterial;
                collider.contactOffset = source.contactOffset;
            }
            var chassis = new GameObject("Garage chassis slide probe");
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(chassis, testScene);
            var box = chassis.AddComponent<BoxCollider>();
            box.providesContacts = true;
            var body = chassis.AddComponent<Rigidbody>();
            body.useGravity = false;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            body.linearDamping = 0;
            bool touched = false;
            var contactDetails = new System.Text.StringBuilder();
            onContact = (scene, headers) => {
                foreach (var header in headers)
                    if (header.body == body || header.otherBody == body)
                        for (int pair = 0; pair < header.pairCount; pair++)
                        {
                            var contact = header.GetContactPair(pair);
                            touched |= contact.contactCount > 0;
                            if (contact.contactCount > 0 && contactDetails.Length < 4000)
                                contactDetails.AppendLine(contact.otherCollider.name + "/" +
                                    contact.GetContactPointFaceIndex(0) + " " + contact.GetContactPoint(0).normal +
                                    " impulse=" + contact.impulseSum);
                        }
            };
            Physics.ContactEvent += onContact;
            int locations = 0;
            // Cross former 100m collision-batch joins, in both directions.
            for (double seam = 100; seam < course.CourseLength - 15 && locations < 4; seam += 100)
            {
                var middle = course.SampleAtDistance(seam);
                if (Vector3.Angle(course.SampleAtDistance(seam - 3).forward,
                    course.SampleAtDistance(seam + 3).forward) > 30) continue;
                float side = HasRail(course, seam, -1) ? -1 : 1;
                if (Enumerable.Range(-2, 5).Any(i => !HasRail(course, seam + i * 2.5, side))) continue;
                locations++;
                foreach (var car in cars)
                    foreach (float travel in new[] { -1f, 1f })
                    {
                        var source = car.GetComponent<BoxCollider>();
                        box.size = Vector3.Scale(source.size, source.transform.lossyScale);
                        box.center = Vector3.zero;
                        box.sharedMaterial = source.sharedMaterial;
                        var sample = course.SampleAtDistance(seam - travel * 1.6);
                        body.constraints = RigidbodyConstraints.None;
                        body.position = sample.position + sample.Right * (side *
                            (course.roadHalfWidth + .85f - .11f - box.size.x * .5f - .08f)) + Vector3.up * .55f;
                        body.rotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(sample.forward, Vector3.up));
                        chassis.transform.SetPositionAndRotation(body.position, body.rotation);
                        Physics.SyncTransforms();
                        body.constraints = RigidbodyConstraints.FreezeRotation;
                        Vector3 tangent = body.rotation * Vector3.forward * travel;
                        Vector3 outward = sample.Right * side;
                        Vector3 start = body.position;
                        body.linearVelocity = tangent * 8 + outward * 2;
                        body.angularVelocity = Vector3.zero;
                        body.WakeUp();
                        touched = false;
                        contactDetails.Clear();
                        for (int frame = 0; frame < 40; frame++)
                        {
                            physics.Simulate(.01f);
                        }
                        float speed = Vector3.Dot(body.linearVelocity, tangent);
                        float moved = Vector3.Dot(body.position - start, tangent);
                        Require(speed > 6 && moved > 2.4f,
                            "Rail snag/stop: " + car.name + " seam=" + seam + " direction=" + travel +
                            " speed=" + speed + " moved=" + moved + " tangent=" + tangent +
                            " start=" + start + " end=" + body.position + "\n" + contactDetails);
                        Require(touched,
                            "Rail test missed collision: " + car.name + " at " + seam + "/" + travel +
                            " side=" + side + " size=" + box.size + " start=" + start +
                            " end=" + body.position + " velocity=" + body.linearVelocity);
                        tested++;
                    }
            }
            Require(locations >= 2, "Not enough former rail batch joins tested.");
            Require(tested == locations * cars.Length * 2 && tested >= 44, "Incomplete garage rail-slide coverage.");
        }
        finally
        {
            if (onContact != null) Physics.ContactEvent -= onContact;
            UnityEngine.SceneManagement.SceneManager.UnloadSceneAsync(testScene);
        }
        return tested;
    }

    private static void ValidateForestContinuity(AlpineEndlessRoad course, Camera camera)
    {
        var chase = camera.GetComponent<RacingChaseCamera>();
        foreach (double center in new[] { 50d, 500d })
        {
            var pose = course.SampleAtDistance(center);
            course.driver.transform.SetPositionAndRotation(pose.position + Vector3.up * .35f,
                Quaternion.LookRotation(pose.forward));
            chase.SnapToTarget();
            Vector3 eye = camera.transform.position;
            Quaternion rotation = camera.transform.rotation;
            int submitted = -1;
            foreach (int offset in new[] { -16, -8, 0, 8, 16 })
            {
                course.driver.transform.position = course.SampleAtDistance(center + offset).position + Vector3.up * .35f;
                camera.transform.SetPositionAndRotation(eye, rotation);
                Capture(camera, "Captures/Touge-stable-" + center + "-" + offset + ".png");
                if (submitted < 0) submitted = AlpineForestPatch.LastCameraTrees;
                Require(AlpineForestPatch.LastCameraTrees == submitted,
                    "Trees changed visibility when only the driver's road cell changed.");
            }
            for (int offset = -4; offset <= 4; offset += 2)
            {
                var s = course.SampleAtDistance(center + offset);
                course.driver.transform.SetPositionAndRotation(s.position + Vector3.up * .35f,
                    Quaternion.LookRotation(s.forward));
                chase.SnapToTarget();
                Capture(camera, "Captures/Touge-sequence-" + (int)(center + offset) + ".png");
            }
        }
        var material = (Material)typeof(AlpineEndlessRoad).GetProperty("ForestMaterial",
            BindingFlags.NonPublic | BindingFlags.Instance).GetValue(course);
        Require(material.GetFloat("_RoadsideDepth") == 1 && course.forestMaterial.GetFloat("_RoadsideDepth") == 0,
            "Depth colouring is missing or changed Alpine's shared material.");
        if (SystemInfo.SupportsTextureFormat(TextureFormat.RFloat))
        {
            Vector4 grid = material.GetVector("_TerrainGrid");
            Require(grid.w > 0 && material.GetTexture("_TerrainMinima") is Texture2D field &&
                field.format == TextureFormat.RFloat && course.forestMaterial.GetVector("_TerrainGrid").w == 0,
                "Missing course-local forest occluders or altered shared material.");
            foreach (int distance in new[] {24,160,500,1142})
            {
                var pose = course.SampleAtDistance(distance);
                course.driver.transform.SetPositionAndRotation(pose.position + Vector3.up * .35f,
                    Quaternion.LookRotation(pose.forward));
                chase.SnapToTarget();
                var culled = Capture(camera, $"Captures/Touge-ridge-{distance}.png");
                material.SetVector("_TerrainGrid",Vector4.zero);
                var reference = Capture(camera, $"Captures/Touge-no-ridge-{distance}.png");
                material.SetVector("_TerrainGrid",grid);
                int differences = Enumerable.Range(0,culled.Length).Count(i =>
                    Math.Abs(culled[i].g-reference[i].g)>15);
                Debug.Log($"Forest occlusion at {distance} m: {differences} changed pixels.");
                Require(differences < 64, $"Visible trees lost to terrain occlusion at {distance} m.");
            }
        }
        var depthPose = course.SampleAtDistance(50);
        course.driver.transform.SetPositionAndRotation(depthPose.position + Vector3.up * .35f,
            Quaternion.LookRotation(depthPose.forward));
        chase.SnapToTarget();
        var full = Capture(camera, "Captures/Touge-tree-depth.png");
        var outlines = course.GetComponentsInChildren<MeshRenderer>()
            .Where(r => r.sharedMaterial == course.tougeMapleInk && r.name != "Prop silhouette ink").ToArray();
        foreach (var r in outlines) r.enabled = false;
        var noInk = Capture(camera, "Captures/Touge-without-maple-ink.png");
        foreach (var r in outlines) r.enabled = true;
        int inkPixels = Enumerable.Range(0, full.Length).Count(i => noInk[i].g - full[i].g > 30);
        Require(inkPixels > 1000, "Parking-lot toon ink is not visible on the road: " + inkPixels);
        material.SetFloat("_RoadsideDepth", 0);
        var flat = Capture(camera, "Captures/Touge-without-tree-depth.png");
        material.SetFloat("_RoadsideDepth", 1);
        int changed = Enumerable.Range(0, full.Length).Count(i =>
            Math.Abs(full[i].r - flat[i].r) + Math.Abs(full[i].g - flat[i].g) + Math.Abs(full[i].b - flat[i].b) > 5);
        Require(changed > 100, "Billboard depth colouring has no visible effect: " + changed);
    }

    private static void ValidateLayout()
    {
        var p = new AlpineRoadPath(61423, downhill: true);
        int count = p.Samples.Count, reversals = 0;
        double length = p.Length;
        p.EnsureAhead(1000000); p.AppendCell(); p.TrimBefore(1000000);
        Require(p.Samples.Count == count && p.Length == length, "Finite path grew or was trimmed.");
        float longest = 0, straight = 0, lowGrade = 1, highGrade = 0, separation = float.MaxValue;
        float previousGrade = 0, approachGrade = 0;
        int direction = 1;
        for (int i = 1; i < count; i++)
        {
            var a = p.Samples[i - 1]; var b = p.Samples[i];
            Vector3 delta = b.position - a.position;
            float horizontal = new Vector2(delta.x, delta.z).magnitude;
            float grade = -delta.y / horizontal;
            Require(grade > -.0001f, "Uphill bump at " + b.distance);
            if (b.distance >= 647 && a.distance <= 838)
            {
                Require(grade < .145f && Mathf.Abs(grade-previousGrade) < .01f,
                    "Steep or abrupt transition at the parking turnout: " + b.distance);
                approachGrade = Mathf.Max(approachGrade,grade);
                if (b.distance >= 738 && a.distance <= 747)
                    Require(Mathf.Abs(grade) < .0001f && Mathf.Abs(b.crossfall) < .0001f,
                        "Road has grade or banking in front of parking.");
            }
            else if (b.distance < length - 50)
            { lowGrade = Mathf.Min(lowGrade, grade); highGrade = Mathf.Max(highGrade, grade); }
            previousGrade = grade;
            straight = Vector3.Angle(a.forward, b.forward) / horizontal < .2f ? straight + horizontal : 0;
            longest = Mathf.Max(longest, straight);
            if (b.forward.x * direction < -.8f) { direction *= -1; reversals++; }
            if (i % 4 == 0)
                for (int j = 0; j < i - 24; j += 4)
                    separation = Mathf.Min(separation, new Vector2(b.position.x - p.Samples[j].position.x,
                        b.position.z - p.Samples[j].position.z).magnitude);
        }
        Require(lowGrade > .087f && highGrade < .113f, "Course must have a smooth, noticeable 8.9–11.1% downhill grade.");
        float descent = p.Samples[0].position.y - p.Samples[count - 1].position.y;
        Require(length > 1620 && length < 1660 && descent > 155 && descent < 164,
            $"Expected the shorter eight-switchback course, got {length}m with {descent}m descent.");
        Require(Mathf.Abs(p.Samples[count - 1].forward.y) < .001f, "Finish paddock has no level braking/runoff area.");
        var majorBends = new System.Collections.Generic.List<(double distance, Vector3 position, float sweep)>();
        float minX = p.Samples.Min(s => s.position.x), maxX = p.Samples.Max(s => s.position.x);
        int runStart = 0, turnSign = 0;
        float turnSum = 0;
        for (int i = 1; i < count; i++)
        {
            float yaw = Vector3.SignedAngle(p.Samples[i - 1].forward, p.Samples[i].forward, Vector3.up);
            int sign = yaw > .015f ? 1 : yaw < -.015f ? -1 : 0;
            if (sign == 0) continue;
            if (turnSign != 0 && sign != turnSign)
            {
                RecordBend(i - 1);
                runStart = i - 1; turnSum = 0;
            }
            turnSign = sign; turnSum += Mathf.Abs(yaw);
        }
        RecordBend(count - 1);
        int centralBends = majorBends.Count(b => b.position.x > Mathf.Lerp(minX, maxX, .20f) &&
            b.position.x < Mathf.Lerp(minX, maxX, .80f));
        double longestBetween = 0;
        for (int i = 1; i < majorBends.Count; i++)
            longestBetween = Math.Max(longestBetween, majorBends[i].distance - majorBends[i - 1].distance);
        Require(majorBends.Count == 24, "Expected eight switchbacks and sixteen central drift corners: " + majorBends.Count);
        Require(centralBends >= 16, "Major corners are still concentrated at the outside edges: " + centralBends);
        Require(longestBetween < 95, "Too much travel between sustained drift corners: " + longestBetween);
        Require(longest < 5, "Straight transfer too long: " + longest);
        Require(separation > 11, "Self-intersection or insufficient road clearance: " + separation);
        var endless = new AlpineRoadPath(61423);
        endless.EnsureAhead(1000);
        int before = endless.Samples.Count; endless.EnsureAhead(2200);
        Require(endless.Samples.Count > before && !endless.IsFinite, "Alpine endless regressed.");
        CaptureRoadPlan(p, "Captures/Touge-road-layout.png", false);
        CaptureRoadPlan(p, "Captures/Touge-central-corners.png", true);
        File.WriteAllText("TougeLayoutResult.txt", string.Format(
            "PASS: {0:F1}m fixed route, {1:F1}m descent; grade {2:P1}-{3:P1}; " +
            "longest low-curvature transfer {4:F2}m; non-adjacent centreline clearance {5:F2}m; " +
            "{6} sustained >=150-degree corners, {7} in the central 60% of the course width; " +
            "maximum distance between major-corner apices {8:F1}m. Level parking entrance at 738–747m, approaches peak at {9:P1}; final 48m eases into a level paddock. Finite guards; Alpine remains endless.",
            length, p.Samples[0].position.y - p.Samples[count - 1].position.y,
            lowGrade, highGrade, longest, separation, majorBends.Count, centralBends, longestBetween, approachGrade));

        void RecordBend(int end)
        {
            if (turnSum < 150) return;
            int mid = (runStart + end) / 2;
            majorBends.Add((p.Samples[mid].distance, p.Samples[mid].position, turnSum));
        }
    }

    // A geometry-only plan of the ACTUAL sampled road, not a scenery render.
    private static void CaptureRoadPlan(AlpineRoadPath path, string file, bool detail)
    {
        Directory.CreateDirectory("Captures");
        const int width = 900, height = 1400;
        var samples = path.Samples;
        float minX = samples.Min(s => s.position.x) - 10, maxX = samples.Max(s => s.position.x) + 10;
        float minZ = samples.Min(s => s.position.z) - 10;
        float maxZ = detail ? minZ + 190 : samples.Max(s => s.position.z) + 10;
        float scale = Mathf.Min((width - 40) / (maxX - minX), (height - 40) / (maxZ - minZ));
        float left = (width - (maxX - minX) * scale) * .5f;
        float bottom = (height - (maxZ - minZ) * scale) * .5f;
        var pixels = Enumerable.Repeat(new Color32(24, 32, 36, 255), width * height).ToArray();
        foreach (bool outline in new[] { true, false })
            for (int i = 1; i < samples.Count; i++)
            {
                Vector3 a3 = samples[i - 1].position, b3 = samples[i].position;
                if (a3.z > maxZ + 5 && b3.z > maxZ + 5) continue;
                Vector2 a = new Vector2(left + (a3.x - minX) * scale, bottom + (maxZ - a3.z) * scale);
                Vector2 b = new Vector2(left + (b3.x - minX) * scale, bottom + (maxZ - b3.z) * scale);
                float r = (outline ? 2.65f : 2.4f) * scale;
                Vector2 ab = b - a;
                int x0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.x, b.x) - r));
                int x1 = Mathf.Min(width - 1, Mathf.CeilToInt(Mathf.Max(a.x, b.x) + r));
                int y0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.y, b.y) - r));
                int y1 = Mathf.Min(height - 1, Mathf.CeilToInt(Mathf.Max(a.y, b.y) + r));
                for (int y = y0; y <= y1; y++)
                    for (int x = x0; x <= x1; x++)
                    {
                        Vector2 p = new Vector2(x + .5f, y + .5f);
                        float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(.0001f, ab.sqrMagnitude));
                        if ((p - a - ab * t).sqrMagnitude <= r * r)
                            pixels[y * width + x] = outline ? new Color32(225, 225, 207, 255) :
                                new Color32(69, 76, 83, 255);
                    }
            }
        var image = new Texture2D(width, height, TextureFormat.RGBA32, false);
        image.SetPixels32(pixels); image.Apply();
        File.WriteAllBytes(file, image.EncodeToPNG());
        Object.DestroyImmediate(image);
    }

    private static Color32[] Capture(Camera camera, string path)
    {
        var rt = new RenderTexture(1440, 810, 24);
        var previous = RenderTexture.active;
        camera.targetTexture = rt;
        camera.Render(); camera.Render();
        RenderTexture.active = rt;
        var image = new Texture2D(1440, 810, TextureFormat.RGB24, false);
        image.ReadPixels(new Rect(0, 0, 1440, 810), 0, 0); image.Apply();
        var pixels = image.GetPixels32();
        Require(pixels.Count(p => p.r > 220 && p.g < 30 && p.b > 220) < 16,
            "Error-shader magenta in " + path);
        File.WriteAllBytes(path, image.EncodeToPNG());
        camera.targetTexture = null; RenderTexture.active = previous;
        Object.DestroyImmediate(image); rt.Release(); Object.DestroyImmediate(rt);
        return pixels;
    }

    private static int stage, waits, checkpoint, railSlides;
    private static double deadline, spawnTime;
    private static TougeDownhillRun run;
    public static void Runtime()
    {
        Require(File.ReadAllText("ProjectSettings/AudioManager.asset").Contains("m_DisableAudio: 1"), "Audio must be disabled.");
        PlayerSettings.companyName = "Chasing Horizon Touge Validation";
        PlayerSettings.runInBackground = true;
        GarageChoice.Equip(GarageCar.Skyline);
        EditorSceneManager.OpenScene("Assets/Scenes/Main menu.unity");
        SessionState.SetBool("TougeValidation", true);
        EditorApplication.isPlaying = true;
    }
    [InitializeOnLoadMethod]
    private static void Resume()
    {
        if (!SessionState.GetBool("TougeValidation", false)) return;
        deadline = EditorApplication.timeSinceStartup + 360;
        stage = -1; waits = checkpoint = 0;
        EditorApplication.update += Tick;
    }
    private static void Tick()
    {
        if (!EditorApplication.isPlaying) return;
        AudioListener.pause = true; AudioListener.volume = 0;
        try
        {
            Require(EditorApplication.timeSinceStartup < deadline, "Runtime timeout, stage " + stage +
                ", scene=" + UnityEngine.SceneManagement.SceneManager.GetActiveScene().name +
                ", loading=" + TrackSceneLoader.IsLoading + ", run=" + (bool)run);
            if (stage == -1)
            {
                var menu = Object.FindAnyObjectByType<MainMenuController>();
                if (!menu || ++waits < 10) return;
                Require(Application.CanStreamedLevelBeLoaded("Touge Downhill"), "Touge scene missing from test build settings.");
                menu.Play(); menu.tougeButton.onClick.Invoke();
                Require(TrackSceneLoader.IsLoading, "Menu did not begin Touge loading.");
                stage = waits = 0; return;
            }
            if (!run) run = Object.FindAnyObjectByType<TougeDownhillRun>();
            if (!run) return;
            var course = run.GetComponent<AlpineEndlessRoad>();
            if (!course.StartupReady || TrackSceneLoader.IsLoading) return;
            if (stage == 0)
            {
                // ResetCar clears all wheel contacts. In headless runs the
                // editor can tick 100 times before the suspension settles.
                if (waits++ == 0) spawnTime = Time.fixedTimeAsDouble;
                if (Time.fixedTimeAsDouble - spawnTime < .5) return;
                Require(course.driver.name.Contains("Skyline"), "Selected garage car not active.");
                Require(course.driver.enabled && !course.driver.Body.isKinematic, "Driver still held.");
                Require(course.driver.GroundedFraction >= .5f, "Spawn is not grounded.");
                Require(course.GetComponentsInChildren<Canvas>(true).Length == 0, "Timer/progress HUD exists at spawn.");
                railSlides = ValidateRailSliding(course);
                // A finish teleport without the ordered checkpoints must not win.
                Place(course, course.FinishDistance - 1);
                stage = 1; waits = 0; return;
            }
            if (++waits < 3) return;
            waits = 0;
            if (stage == 1) { Place(course, course.FinishDistance + 1); stage = 2; return; }
            if (stage == 2)
            {
                Require(!run.Finished, "Shortcut completed the course.");
                run.RestartRun();
                Place(course, 17); stage = 3; return;
            }
            if (stage == 3) { Place(course, 19); stage = 4; return; }
            if (stage == 4)
            {
                Require(run.Running, "Invisible summit trigger did not begin the finite run.");
                double d = 18 + (checkpoint + 1) * 160;
                if (d >= course.FinishDistance - 25) { Place(course, course.FinishDistance - 1, 4.5f); stage = 7; return; }
                Place(course, d - 1); stage = 5; return;
            }
            if (stage == 5) { Place(course, 18 + (checkpoint + 1) * 160 + 1); stage = 6; return; }
            if (stage == 6)
            {
                Require(run.CheckpointsPassed == ++checkpoint, "Ordered checkpoint failed: " + checkpoint);
                stage = 4; return;
            }
            if (stage == 7) { Place(course, course.FinishDistance + 1, 4.5f); stage = 8; return; }
            if (stage == 8)
            {
                Require(run.Finished && !run.Running && course.driver.enabled && !course.driver.Body.isKinematic,
                    "Finish must complete without freezing the driver.");
                Require(course.FinishPaddock && course.FinishPaddock.GetComponentInChildren<TougeFinishCrowd>().LastPoseTime > 0,
                    "Spectator cheering does not animate automatically near the finish.");
                Require(course.GetComponentsInChildren<Canvas>(true).Length == 0, "Timer/progress/result HUD still exists.");
                run.RestartRun();
                Require(!run.Finished && !run.Running &&
                    run.CheckpointsPassed == 0 && course.driver.enabled && !course.driver.Body.isKinematic, "Restart failed.");
                Require(Vector3.Distance(course.driver.Body.position, course.SampleAtDistance(7).position) < 2, "Restart spawn wrong.");
                File.WriteAllText("TougeRuntimeResult.txt", "PASS: menu loading/progress, equipped Skyline, grounded summit spawn, " +
                    "shortcut rejection, start crossing, ordered checkpoints, finish without a freeze or timer HUD, restart; " +
                    railSlides + " bidirectional garage-chassis rail-slide tests across former collision batch joins; " +
                    "wide finish crossing at 4.5m lateral offset; paddock remains drivable with automatically animated cheering spectators.");
                SessionState.SetBool("TougeValidation", false);
                EditorApplication.isPlaying = false; EditorApplication.Exit(0);
            }
        }
        catch (Exception e)
        {
            File.WriteAllText("TougeRuntimeResult.txt", e.ToString()); Debug.LogException(e);
            SessionState.SetBool("TougeValidation", false); EditorApplication.isPlaying = false; EditorApplication.Exit(1);
        }
    }
    private static void Place(AlpineEndlessRoad course, double distance, float lateral = 0)
    {
        var s = course.SampleAtDistance(distance);
        course.driver.SetRecoveryPose(s.position + s.Right * lateral, Quaternion.LookRotation(s.forward));
        course.driver.ResetCar();
        Physics.SyncTransforms();
    }
}
