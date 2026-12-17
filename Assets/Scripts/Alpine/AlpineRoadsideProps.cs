using UnityEngine;

public sealed partial class AlpineEndlessRoad
{
    [Header("Roadside impacts")]
    public AudioClip poleImpactSound;
    private Mesh roadsidePostMesh;

    private void BuildRoadsidePost(Transform parent, Vector3 position, Vector3 forward)
    {
        if (!roadsidePostMesh)
        {
            var mesh = new AlpineMesh();
            mesh.ReflectorPost();
            roadsidePostMesh = mesh.ToMesh("Alpine shared silhouette-only reflector post");
            var bounds = roadsidePostMesh.bounds;
            bounds.Expand(.08f); // Keep the screen-space ink inside culling bounds.
            roadsidePostMesh.bounds = bounds;
        }
        var post = new GameObject("Knockable Roadside Reflector");
        post.transform.SetParent(parent, false);
        post.transform.localPosition = position;
        forward.y = 0;
        post.transform.localRotation = Quaternion.LookRotation(forward.normalized, Vector3.up);
        post.AddComponent<AlpineRoadsidePost>().Initialize(roadsidePostMesh, PropMaterial, poleImpactSound);
    }

    private void ClearRoadsideProps()
    {
        if (!roadsidePostMesh) return;
        if (Application.isPlaying) Destroy(roadsidePostMesh);
        else DestroyImmediate(roadsidePostMesh);
        roadsidePostMesh = null;
    }
}
