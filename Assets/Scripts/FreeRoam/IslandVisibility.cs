using UnityEngine;

// The world streams collision before vehicle physics. Visibility needs
// the final camera pose, after RacingChaseCamera's LateUpdate (order 100).
[DefaultExecutionOrder(120)]
public sealed class IslandVisibility : MonoBehaviour
{
    internal FreeRoamWorld world;

    private void LateUpdate()
    {
        if(world && world.isActiveAndEnabled && world.Ready) world.DrawScenery();
    }
}
