using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace ChasingHorizon.Drag
{
    // A local URP pass: the Skyline's toon shaders do not write object motion
    // vectors, so ordinary camera-only blur would smear the car with the road.
    internal sealed class DragMotionPass : ScriptableRenderPass
    {
        // The Alpine pass resolves the full opaque scene, including the car
        // and strip shaders missing from URP's depth-normals prepass.
        private static readonly int SceneDepth = Shader.PropertyToID("_AlpineWaterSceneDepth");
        private static readonly int CarExposure = Shader.PropertyToID("_CarExposure");
        private static readonly int SpeedLines = Shader.PropertyToID("_SpeedLines");
        private readonly Material material;
        private sealed class Data
        {
            public Material material;
            public TextureHandle source;
        }

        public DragMotionPass(Shader shader)
        {
            material = CoreUtils.CreateEngineMaterial(shader);
            // Composite over the opaque atmosphere and ink, before the HUD.
            renderPassEvent = RenderPassEvent.BeforeRenderingTransparents + 1;
            requiresIntermediateTexture = true;
        }

        public void SetExposure(Vector3 centre, float metres, float distance, float opacity)
        {
            material.SetVector(CarExposure, new Vector4(centre.x, centre.y, centre.z, metres));
            material.SetVector(SpeedLines, new Vector4(distance, opacity, 0, 0));
        }

        public override void RecordRenderGraph(RenderGraph graph, ContextContainer frame)
        {
            var resources = frame.Get<UniversalResourceData>();
            if (resources.isActiveTargetBackBuffer || !AlpineAtmosphere.ForCamera(frame.Get<UniversalCameraData>().camera)) return;
            var source = resources.activeColorTexture;
            var desc = graph.GetTextureDesc(source);
            desc.name = "Drag shutter";
            desc.clearBuffer = false;
            // Subsequent transparent draws still use the camera's MSAA depth.
            var destination = graph.CreateTexture(desc);
            using (var builder = graph.AddRasterRenderPass<Data>(desc.name, out var data))
            {
                data.source = source;
                data.material = material;
                builder.UseTexture(source);
                builder.UseGlobalTexture(SceneDepth);
                builder.SetRenderAttachment(destination, 0);
                builder.SetRenderFunc(static (Data d, RasterGraphContext ctx) =>
                    Blitter.BlitTexture(ctx.cmd, d.source, new Vector4(1, 1, 0, 0), d.material, 0));
            }
            resources.cameraColor = destination;
        }

        public void Dispose() => CoreUtils.Destroy(material);
    }
}
