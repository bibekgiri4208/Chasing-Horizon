using UnityEngine;
using UnityEngine.UI;

namespace ChasingHorizon.Drag
{
    // Analytic signed-distance artwork stays antialiased on overlay canvases,
    // where camera MSAA cannot smooth a hard-edged UI mesh.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class DragTachometer : MaskableGraphic
    {
        public static readonly Color PerfectGreen = new Color32(58, 224, 134, 255);
        private static readonly Color ReadyGreen = new Color32(129, 255, 185, 255);
        public float MaximumRpm { get; private set; }
        public float PerfectLow { get; private set; }
        public float PerfectHigh { get; private set; }
        public float WarningRpm { get; private set; }
        public bool PerfectVisible { get; private set; }
        public bool Ready { get; private set; }
        public float NeedleRpm { get; private set; }
        public float NeedleDegrees => Angle(NeedleRpm / Mathf.Max(1, MaximumRpm));
        private float redline;
        private RectTransform needle;
        private Material drawing;

        public void Initialize(Shader shader, int part = 0)
        {
            drawing = new Material(shader) { hideFlags = HideFlags.DontSave };
            drawing.SetFloat("_Part", part);
            drawing.SetColor("_Ink", RallyMenuTheme.Ink);
            drawing.SetColor("_Paper", RallyMenuTheme.Paper);
            drawing.SetColor("_Accent", RallyMenuTheme.Accent);
            drawing.SetColor("_Perfect", PerfectGreen);
            material = drawing;
            raycastTarget = false;
        }

        public static float Angle(float fraction) => 220 - 260 * Mathf.Clamp01(fraction);
        public static float MaximumFor(float redline) => Mathf.Ceil(redline / 1000) * 1000;

        public void CreateNeedle()
        {
            raycastTarget = false;
            var go = new GameObject("RPM needle", typeof(RectTransform));
            needle = (RectTransform)go.transform;
            needle.SetParent(transform, false);
            needle.anchorMin = needle.anchorMax = needle.pivot = new Vector2(.5f, .5f);
            needle.sizeDelta = new Vector2(240, 240);
            needle.localScale = Vector3.one * (rectTransform.rect.width / 240);
            var hand = go.AddComponent<DragTachometer>();
            hand.Initialize(drawing.shader, 1);
        }

        public void Follow(DragDrive drive)
        {
            float maximum = MaximumFor(drive.redline);
            // Match the original segmented HUD's near-limiter warning.
            float warning = drive.redline - 120;
            bool visible = drive.CanUpshift && drive.State != Stage.Finished && drive.State != Stage.Foul;
            bool ready = drive.CanPerfectShift && drive.Rpm < warning;
            if (MaximumRpm != maximum || redline != drive.redline ||
                PerfectLow != drive.PerfectShiftLow || PerfectHigh != drive.PerfectShiftHigh ||
                PerfectVisible != visible || Ready != ready)
            {
                MaximumRpm = maximum;
                redline = drive.redline;
                PerfectLow = drive.PerfectShiftLow;
                PerfectHigh = drive.PerfectShiftHigh;
                WarningRpm = warning;
                PerfectVisible = visible;
                Ready = ready;
                drawing.SetVector("_Dial", new Vector4(redline / maximum, PerfectLow / maximum,
                    PerfectHigh / maximum, visible ? 1 : 0));
                drawing.SetFloat("_TickCount", Mathf.Round(maximum / 250));
                drawing.SetFloat("_Warning", warning / maximum);
                drawing.SetColor("_Perfect", ready ? ReadyGreen : PerfectGreen);
            }
            NeedleRpm = drive.Rpm;
            needle.localRotation = Quaternion.Euler(0, 0, NeedleDegrees);
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            Rect r = rectTransform.rect;
            // Include the shadow and coverage fringe outside the nominal rim.
            float pad = r.width * 6 / 240;
            const float lo = -6f / 240, hi = 1 + 6f / 240;
            vh.AddVert(new Vector3(r.xMin - pad, r.yMin - pad), color, new Vector2(lo, lo));
            vh.AddVert(new Vector3(r.xMin - pad, r.yMax + pad), color, new Vector2(lo, hi));
            vh.AddVert(new Vector3(r.xMax + pad, r.yMax + pad), color, new Vector2(hi, hi));
            vh.AddVert(new Vector3(r.xMax + pad, r.yMin - pad), color, new Vector2(hi, lo));
            vh.AddTriangle(0, 1, 2);
            vh.AddTriangle(0, 2, 3);
        }

        // The hub is a sibling above the rotating hand, not part of the face.
        public static void CreateHub(RectTransform dial)
        {
            var rect = SessionOverlay.Rect("Needle hub", dial, 111, 111, 22, 22);
            var hub = rect.gameObject.AddComponent<DragTachometer>();
            hub.Initialize(dial.GetComponent<DragTachometer>().drawing.shader, 2);
        }

        protected override void OnDestroy()
        {
            base.OnDestroy();
            if (drawing)
            {
                if (Application.isPlaying) Destroy(drawing);
                else DestroyImmediate(drawing);
            }
        }
    }
}
