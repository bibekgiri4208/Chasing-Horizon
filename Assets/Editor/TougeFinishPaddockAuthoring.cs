using System;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

public static class TougeFinishPaddockAuthoring
{
    public const string AssetFolder = "Assets/Touge/Finish Paddock";
    public static void Configure(AlpineEndlessRoad course)
    {
        if (!AssetDatabase.IsValidFolder("Assets/Touge")) AssetDatabase.CreateFolder("Assets","Touge");
        if (!AssetDatabase.IsValidFolder(AssetFolder)) AssetDatabase.CreateFolder("Assets/Touge","Finish Paddock");
        var selection = course.gameObject.scene.GetRootGameObjects()
            .SelectMany(g => g.GetComponentsInChildren<TrackCarSelection>(true)).First();
        GameObject[] sources = { selection.redCoupe, selection.tofu86, selection.porsche911,
            selection.skyline, selection.roadster, selection.bmwM3 };
        GarageCar[] kinds = { GarageCar.RedCoupe, GarageCar.Tofu86, GarageCar.Porsche911,
            GarageCar.Skyline, GarageCar.Roadster, GarageCar.BmwM3 };
        int[] paints = { 6, 1, 3, 5, 4, 1 };
        course.finishFlagMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/UI/MainMenu/Horizon flag.mat");
        if (!course.finishFlagMaterial) throw new InvalidOperationException("Missing Chasing Horizon festival flag material.");
        if (!course.BindFinishWallMeshes()) throw new InvalidOperationException("Missing Sakura Parking Lot wall meshes.");
        course.finishDisplayCars = new GameObject[sources.Length];
        for (int i=0;i<sources.Length;i++)
        {
            string path = AssetFolder+"/"+kinds[i]+" Widebody Display.prefab";
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (!prefab || prefab.GetComponent<Rigidbody>() || prefab.GetComponent<ArcadeCarController>())
                prefab = Bake(sources[i],kinds[i],paints[i],path);
            course.finishDisplayCars[i]=prefab;
        }
        EditorUtility.SetDirty(course);
        AssetDatabase.SaveAssets();
    }

    private static GameObject Bake(GameObject source,GarageCar kind,int paint,string path)
    {
        if (!source) throw new InvalidOperationException("Missing native garage car: "+kind);
        var staging = new GameObject("Inactive widebody display authoring");
        staging.SetActive(false);
        try
        {
            // Never wake a second controller/audio/input stack or touch the
            // original player's kit, tune, livery, wheel choice or preferences.
            var clone = Object.Instantiate(source,staging.transform,false);
            clone.transform.SetLocalPositionAndRotation(Vector3.zero,Quaternion.identity);
            clone.SetActive(true);
            if (!GarageBodyKit.Apply(clone.transform,kind,GarageBodyKit.Widebody))
                throw new InvalidOperationException("Cannot fit native widebody kit: "+kind);
            var kitPaint = GarageBodyKit.PaintRenderers(clone.transform,kind)?.ToArray();
            foreach(var script in clone.GetComponentsInChildren<MonoBehaviour>(true))
                if (!(script is ArcadeCarController)) Object.DestroyImmediate(script);
            foreach(var controller in clone.GetComponentsInChildren<ArcadeCarController>(true)) Object.DestroyImmediate(controller);
            foreach(var component in clone.GetComponentsInChildren<Component>(true))
                if (component && !(component is Transform) && !(component is MeshFilter) && !(component is MeshRenderer))
                    Object.DestroyImmediate(component);
            foreach(var child in clone.GetComponentsInChildren<Transform>(true).Reverse())
                if (child && child != clone.transform && !child.gameObject.activeSelf) Object.DestroyImmediate(child.gameObject);
            var tag = clone.AddComponent<TougeParkedCar>();
            tag.car=kind;tag.paint=paint;
            tag.kitPaintRenderers=kitPaint?.Where(r=>r).ToArray();
            bool found=false;
            Bounds bounds=default;
            foreach(var filter in clone.GetComponentsInChildren<MeshFilter>())
            {
                if (!filter.sharedMesh) continue;
                Bounds local=filter.sharedMesh.bounds;
                Matrix4x4 matrix=clone.transform.worldToLocalMatrix*filter.transform.localToWorldMatrix;
                for(int corner=0;corner<8;corner++)
                {
                    Vector3 p=local.center+Vector3.Scale(local.extents,new Vector3(
                        (corner&1)==0?-1:1,(corner&2)==0?-1:1,(corner&4)==0?-1:1));
                    p=matrix.MultiplyPoint3x4(p);
                    if(!found){bounds=new Bounds(p,Vector3.zero);found=true;}else bounds.Encapsulate(p);
                }
            }
            if (!found) throw new InvalidOperationException("Widebody display has no meshes: "+kind);
            tag.groundOffset=-bounds.min.y;
            var collision=clone.AddComponent<BoxCollider>();
            collision.center=bounds.center;
            collision.size=new Vector3(bounds.size.x*.94f,bounds.size.y*.85f,bounds.size.z*.94f);
            clone.name=kind+" Widebody Display";
            return PrefabUtility.SaveAsPrefabAsset(clone,path);
        }
        finally { Object.DestroyImmediate(staging); }
    }
}
