using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

public static partial class SakuraTreeModels
{
    internal const string Folder = "Assets/Prefab/Sakura";
    internal const string GreenFolder = "Assets/Prefab/Woodland";
    private const string ScenePath = "Assets/Scenes/Main menu.unity";
    private const string OrchardName = "Concept sheet sakura";

    [MenuItem("Tools/Chasing Horizon/Build Main Menu Trees")]
    public static void Build()
    {
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        var scene = EditorSceneManager.OpenScene(ScenePath);
        Install(GameObject.Find("Countryside - Blossom Bend").transform);
        AssetDatabase.SaveAssets();
        if (!EditorSceneManager.SaveScene(scene))
            throw new InvalidOperationException("Could not save the woodland to " + ScenePath);
    }

    internal static GameObject[] BuildAssets()
    {
        if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/Prefab", "Sakura");
        if (!AssetDatabase.IsValidFolder(GreenFolder)) AssetDatabase.CreateFolder("Assets/Prefab", "Woodland");
        string materialPath = Folder + "/Sakura painted facets.mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
        if (!material)
        {
            material = new Material(Shader.Find("Chasing Horizon/Sakura Facets")) { name = "Sakura painted facets" };
            AssetDatabase.CreateAsset(material, materialPath);
        }

        var designs = Designs().Concat(GreenDesigns()).ToArray();
        var prefabs = new GameObject[designs.Length];
        for (int i = 0; i < designs.Length; i++)
        {
            string folder = designs[i].Green ? GreenFolder : Folder;
            Mesh mesh = designs[i].CreateMesh();
            string meshPath = $"{folder}/{mesh.name}.asset";
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
            if (existing)
            {
                EditorUtility.CopySerialized(mesh, existing);
                EditorUtility.SetDirty(existing);
                Object.DestroyImmediate(mesh);
                mesh = existing;
            }
            else AssetDatabase.CreateAsset(mesh, meshPath);

            string prefabPath = $"{folder}/{mesh.name}.prefab";
            prefabs[i] = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            if (prefabs[i]) continue;
            var tree = new GameObject(mesh.name, typeof(MeshFilter), typeof(MeshRenderer));
            try
            {
                tree.GetComponent<MeshFilter>().sharedMesh = mesh;
                tree.GetComponent<MeshRenderer>().sharedMaterial = material;
                prefabs[i] = PrefabUtility.SaveAsPrefabAsset(tree, prefabPath);
            }
            finally
            {
                Object.DestroyImmediate(tree);
            }
        }
        AssetDatabase.SaveAssets();
        return prefabs;
    }

    private static bool IsCherry(int index, Vector3 position) =>
        position.z > 16f && (position.x < 3f && index % 4 != 0 || position.x > 5f && index % 3 != 1);

    internal static void Install(Transform landscape)
    {
        const int greenStart = 8;
        var prefabs = BuildAssets();
        var grove = landscape.Find("Orchard and distant groves");
        var originalTrees = grove.Cast<Transform>().Where(tree => tree.name.StartsWith("Tree_", StringComparison.Ordinal)).ToArray();
        var previous = landscape.Find(OrchardName);
        if (previous) Object.DestroyImmediate(previous.gameObject);
        var orchard = new GameObject(OrchardName).transform;
        orchard.SetParent(landscape, false);

        var obsolete = landscape.Find("Shrine overlook");
        if (obsolete)
        {
            foreach (string name in new[] { "Foreground cherry boughs", "Blossoms beyond the torii",
                "Blossoms below the mountain", "Blossoms at the left fence" })
            {
                var tree = obsolete.Find(name);
                if (tree) Object.DestroyImmediate(tree.gameObject);
            }
        }

        void HideOriginal(Transform tree)
        {
            tree.gameObject.SetActive(false);
            PrefabUtility.RecordPrefabInstancePropertyModifications(tree.gameObject);
        }

        void Plant(int style, string role, float x, float z, Vector3 scale, float yaw)
        {
            var tree = (GameObject)PrefabUtility.InstantiatePrefab(prefabs[style], orchard);
            if (role != null) tree.name += " - " + role;
            tree.transform.localPosition = new Vector3(x, CountrysideMenuBuilder.Meadow(x, z), z);
            tree.transform.localScale = scale;
            tree.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
        }

        HideOriginal(grove.Find("Big Tree"));
        Plant(4, "foreground canopy", -5.35f, 17.4f, new Vector3(8.5f, 11.4f, 7.9f), -8f);
        var right = originalTrees.First(tree => tree.name == "Tree_03");
        HideOriginal(right);
        Plant(2, "right frame", 11.86f, 12.05f, new Vector3(3.85f, 4.8f, 4.13f), 21f);

        var left = originalTrees.First(tree => tree.name == "Tree_04");
        HideOriginal(left);
        Plant(greenStart + 2, "left foreground", -7.72f, 7.45f, new Vector3(7.3f, 6.75f, 4.3f), 12f);

        int cherry = 0;
        int green = 0;
        for (int i = 0; i < originalTrees.Length; i++)
        {
            var tree = originalTrees[i];
            if (tree == right || tree == left) continue;
            Vector3 position = tree.localPosition;
            var filter = tree.GetComponentInChildren<MeshRenderer>(true).GetComponent<MeshFilter>();
            float height = Mathf.Clamp(filter.sharedMesh.bounds.size.y * Mathf.Abs(filter.transform.lossyScale.y), 2.1f, 4f);
            HideOriginal(tree);
            int style = IsCherry(i, position) ? cherry++ % greenStart : greenStart + green++ % (prefabs.Length - greenStart);
            Plant(style, null, position.x, position.z, Vector3.one * height, (i * 71 % 360) - 180f);
        }
        Plant(1, "behind the torii", -2.32f, 16.92f, Vector3.one * 3.95f, 9f);
        Plant(5, "below the mountain", 8.46f, 19.55f, Vector3.one * 3.85f, -13f);
        Plant(0, "left verge", -14.55f, 16.4f, Vector3.one * 3.04f, 12f);
    }

    private static Design[] GreenDesigns()
    {
        var oak = new Design("Woodland Broadleaf", 0, 400, 400, true);
        oak.Wood((0,407,0,24),(-5,354,6,19),(2,294,3,15),(12,235,1,12),(3,182,8,8),(1,100,4,4));
        oak.Wood((7,256,3,13),(-38,218,-14,10),(-91,185,-25,7),(-120,135,-40,4));
        oak.Wood((8,247,2,12),(52,210,18,10),(95,170,26,7),(132,133,32,4));
        oak.Wood((5,218,5,10),(24,181,33,8),(43,127,68,5));
        oak.Wood((4,236,-2,10),(-10,196,-48,7),(-15,147,-79,4));
        oak.Roots(0, 400, 23);
        oak.Foliage(0, 116, 8, 118, 111, 107);
        oak.Foliage(-103, 140, -29, 73, 64, 68);
        oak.Foliage(111, 139, 25, 77, 66, 74);
        oak.Foliage(-14, 145, -92, 86, 59, 64);
        oak.Foliage(52, 119, 89, 81, 64, 68);

        var column = new Design("Woodland Columnar", 0, 400, 400, true);
        column.Wood((0,402,0,17),(-4,345,-4,13),(1,279,1,10),(2,213,-2,8),
            (-3,155,2,6),(1,67,4,3));
        column.Wood((1,283,1,9),(-25,245,-16,7),(-40,197,-29,4));
        column.Wood((1,254,0,9),(32,218,12,7),(47,166,20,4));
        column.Wood((0,220,3,7),(-23,183,24,6),(-46,143,35,4));
        column.Wood((0,194,-4,6),(19,151,-36,5),(25,100,-45,3));
        column.Roots(0, 400, 19);
        column.Foliage(1, 98, 5, 63, 95, 58);
        column.Foliage(-38, 169, -21, 60, 75, 56);
        column.Foliage(40, 155, 22, 53, 84, 52);
        column.Foliage(-34, 147, 42, 55, 63, 50);
        column.Foliage(24, 122, -38, 54, 68, 55);

        var spreading = new Design("Woodland Spreading", 0, 400, 400, true);
        spreading.Wood((0,408,0,34),(-6,355,3,26),(5,314,6,23),(7,269,0,18),
            (30,214,-1,15),(29,148,2,10),(34,92,11,4));
        spreading.Wood((4,297,1,20),(-30,248,-8,16),(-105,217,-22,13),(-147,178,-23,7),(-154,117,-29,4));
        spreading.Wood((27,232,0,16),(64,209,8,12),(132,180,26,9),(161,132,41,5));
        spreading.Wood((20,253,8,16),(20,213,46,12),(8,163,100,8),(1,126,119,4));
        spreading.Wood((-36,245,-8,15),(-65,215,-54,10),(-73,146,-98,5));
        spreading.Roots(0, 400, 30);
        spreading.Foliage(12, 98, 11, 116, 99, 97);
        spreading.Foliage(-126, 128, -29, 104, 73, 79);
        spreading.Foliage(129, 123, 29, 96, 74, 77);
        spreading.Foliage(-76, 131, -99, 91, 65, 65);
        spreading.Foliage(15, 126, 96, 95, 68, 81);
        return new[] { oak, column, spreading };
    }
}
