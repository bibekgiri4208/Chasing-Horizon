using UnityEngine;
using UnityEngine.Rendering;

namespace ChasingHorizon.Drag
{
    [System.Serializable]
    public sealed class DragWingTrails
    {
        public Shader shader;
        [Min(0)] public float onsetKmh = 90;
        [Min(1)] public float fullKmh = 150;
        [Range(0, 1)] public float opacity = .26f;
        [Range(.5f, 2.6f)] public float length = 1.94f;
        [Range(.002f, .025f)] public float width = .008f;

        private readonly LineRenderer[] trails = new LineRenderer[2];
        private Material material;
        private Transform body;

        public void Create(Transform shell)
        {
            if (!shader) return;
            body = shell;
            material = new Material(shader) { hideFlags = HideFlags.DontSave };
            for (int i = 0; i < trails.Length; i++)
            {
                var line = new GameObject(i == 0 ? "Left wing vortex" : "Right wing vortex").AddComponent<LineRenderer>();
                line.transform.SetParent(body, false);
                line.sharedMaterial = material;
                line.useWorldSpace = true;
                line.positionCount = 2;
                line.widthCurve = AnimationCurve.Linear(0, 1, 1, .56f);
                line.shadowCastingMode = ShadowCastingMode.Off;
                line.receiveShadows = false;
                line.lightProbeUsage = LightProbeUsage.Off;
                line.enabled = false;
                trails[i] = line;
            }
        }

        public void Refresh(DragDrive drive)
        {
            if (!material) return;
            float air = Mathf.InverseLerp(onsetKmh, Mathf.Max(onsetKmh + 1, fullKmh), drive.Kmh);
            float visibility = opacity * Mathf.SmoothStep(0, 1, air);
            for (int i = 0; i < trails.Length; ++i)
            {
                var line = trails[i];
                line.enabled = visibility > .005f;
                if (!line.enabled) continue;

                // Straight downwash from the lower trailing edge of each
                // endplate. Perspective supplies the outward spread.
                float side = i == 0 ? -1 : 1;
                var tip = body.TransformPoint(side * .509f, .678f, -1.337f);
                float reach = length * Mathf.Lerp(.65f, 1, air);
                line.SetPosition(0, tip);
                line.SetPosition(1, tip + new Vector3(0, -.14f, -1) * reach);
                line.widthMultiplier = width;
                line.startColor = line.endColor = new Color(1, 1, 1, visibility);
            }
        }

        public void Dispose()
        {
            if (material) Object.Destroy(material);
        }
    }
}
