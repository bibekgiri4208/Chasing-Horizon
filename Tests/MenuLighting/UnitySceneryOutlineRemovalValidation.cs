using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Isolated-project regression. Refreshes/saves only the derived outline mesh;
// temporary model changes are undone and the scene is never saved.
public static class UnitySceneryOutlineRemovalValidation
{
    public static void Run()
    {
        var scene=EditorSceneManager.OpenScene("Assets/Scenes/Main menu.unity");
        MenuSceneryOutlineAutoRefresh.RefreshNow(scene);
        AssertTreeInkMatches(scene);
        Require(!MenuSceneryOutlineAutoRefresh.RefreshNow(scene),"Unchanged scenery does not rebake");
        var lot=GameObject.Find("Sakura Parking Lot").transform;
        var tree=lot.GetComponentsInChildren<MeshFilter>().First(f=>
            MenuSceneryOutlineAuthoring.Classify(f.transform,lot)==MenuSceneryOutlineAuthoring.Kind.Tree &&
            f.GetComponent<MeshRenderer>().enabled);
        int before=TreeVertices(scene);
        int group=NewUndoGroup("Outline removal regression");
        try
        {
            Undo.DestroyObjectImmediate(tree.gameObject);
            Require(MenuSceneryOutlineAutoRefresh.RefreshNow(scene),"Deleting a source tree refreshes ink");
            AssertTreeInkMatches(scene);
            Require(TreeVertices(scene)<before,"Deleted model's black hull vertices are removed");
        }
        finally
        {
            Undo.RevertAllDownToGroup(group);
            MenuSceneryOutlineAutoRefresh.RefreshNow(scene);
        }
        Require(TreeVertices(scene)==before,"Undo restores only the restored model's ink");

        var trees=lot.GetComponentsInChildren<MeshFilter>().Where(f=>
            MenuSceneryOutlineAuthoring.Classify(f.transform,lot)==MenuSceneryOutlineAuthoring.Kind.Tree).ToArray();
        group=NewUndoGroup("Disable all tree outlines regression");
        try
        {
            foreach (var source in trees)
            {
                var renderer=source.GetComponent<MeshRenderer>();
                Undo.RecordObject(renderer,"Disable tree");
                renderer.enabled=false;
            }
            Undo.FlushUndoRecordObjects();
            Require(MenuSceneryOutlineAutoRefresh.RefreshNow(scene),"Disabling the last tree refreshes ink");
            AssertTreeInkMatches(scene);
            Require(TreeVertices(scene)==0,"An empty tree category leaves no orphan hulls");
        }
        finally
        {
            Undo.RevertAllDownToGroup(group);
            MenuSceneryOutlineAutoRefresh.RefreshNow(scene);
        }
        Require(TreeVertices(scene)==before,"Undo of disabled trees restores their outlines");

        tree=lot.GetComponentsInChildren<MeshFilter>().First(f=>
            MenuSceneryOutlineAuthoring.Classify(f.transform,lot)==MenuSceneryOutlineAuthoring.Kind.Tree);
        group=NewUndoGroup("Move tree outline regression");
        var positions=InkMesh(scene).vertices;
        try
        {
            Undo.RecordObject(tree.transform,"Move tree");
            tree.transform.position+=Vector3.right;
            Undo.FlushUndoRecordObjects();
            Require(MenuSceneryOutlineAutoRefresh.RefreshNow(scene),"Moving scenery refreshes ink");
            Require(!InkMesh(scene).vertices.SequenceEqual(positions),"Outline follows the moved model");
        }
        finally
        {
            Undo.RevertAllDownToGroup(group);
            MenuSceneryOutlineAutoRefresh.RefreshNow(scene);
        }
        AssertTreeInkMatches(scene);
        group=NewUndoGroup("Remove all source scenery regression");
        try
        {
            Undo.DestroyObjectImmediate(lot.gameObject);
            Require(MenuSceneryOutlineAutoRefresh.RefreshNow(scene),"Removing the source group refreshes ink");
            Require(InkMesh(scene).vertexCount==0,"No source geometry leaves no black hull geometry");
            Require(!scene.GetRootGameObjects().Single(go=>go.name==MenuSceneryOutlineAuthoring.ObjectName)
                .GetComponent<MeshRenderer>().enabled,"Empty batch is not rendered");
        }
        finally
        {
            Undo.RevertAllDownToGroup(group);
            MenuSceneryOutlineAutoRefresh.RefreshNow(scene);
        }
        AssertTreeInkMatches(scene);
        Require(!MenuSceneryOutlineAutoRefresh.RefreshNow(scene),"No editor refresh/save feedback loop");
        Debug.Log($"SCENERY OUTLINE REMOVAL PASS: source-matched tree hulls ({before} vertices), " +
            "delete, disable-last-tree, move, remove-all, Undo and idle refresh checks; no scene saves.");
    }

    private static int NewUndoGroup(string name)
    {
        Undo.IncrementCurrentGroup();
        Undo.SetCurrentGroupName(name);
        return Undo.GetCurrentGroup();
    }

    private static Mesh InkMesh(Scene scene) => scene.GetRootGameObjects()
        .Single(go=>go.name==MenuSceneryOutlineAuthoring.ObjectName).GetComponent<MeshFilter>().sharedMesh;

    private static int TreeVertices(Scene scene) => InkMesh(scene).colors32
        .Count(c=>c.b==(byte)MenuSceneryOutlineAuthoring.Kind.Tree);

    private static void AssertTreeInkMatches(Scene scene)
    {
        var lot=scene.GetRootGameObjects().Single(go=>go.name=="Sakura Parking Lot").transform;
        int expected=lot.GetComponentsInChildren<MeshFilter>().Where(f=>
            f.sharedMesh && f.GetComponent<MeshRenderer>() && f.GetComponent<MeshRenderer>().enabled &&
            MenuSceneryOutlineAuthoring.Classify(f.transform,lot)==MenuSceneryOutlineAuthoring.Kind.Tree)
            .Sum(f=>f.sharedMesh.vertices.Select(p=>Vector3Int.RoundToInt(p*100000)).Distinct().Count());
        Require(TreeVertices(scene)==expected,"Ink contains exactly the remaining trees, not deleted ones");
    }

    private static void Require(bool condition,string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
