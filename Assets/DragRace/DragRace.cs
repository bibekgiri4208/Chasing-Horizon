using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ChasingHorizon.Drag
{
    public sealed class DragRace : MonoBehaviour
    {
        public DragDrive drive = new DragDrive();
        public Transform skyline;
        public DragChaseCamera chase;
        public DragEngineAudio sound;
        public DragWingTrails wingTrails = new DragWingTrails();
        public TMP_FontAsset font;
        public Texture2D loadingArtwork;
        public Renderer[] tree;
        private readonly Transform[] wheels = new Transform[4];
        private readonly Quaternion[] rest = new Quaternion[4];
        private MaterialPropertyBlock lamp;
        private Light[] brakes;
        private Transform body;
        private Vector3 bodyRest;
        private Quaternion bodyRotation;
        private Vector3 grid;
        private DragHud hud;
        private int lastLights;
        private bool leaving;

        private void Start()
        {
            lamp = new MaterialPropertyBlock();
            AudioListener.volume = MenuSettings.Volume;
            grid = skyline.position;
            body = skyline.Find("Car body");
            bodyRest = body.localPosition;
            bodyRotation = body.localRotation;
            wingTrails.Create(body);
            int index = 0;
            foreach (string name in new[] { "FL", "FR", "RL", "RR" })
            {
                wheels[index] = skyline.Find(name);
                rest[index] = wheels[index].localRotation;
                index++;
            }
            brakes = skyline.GetComponentsInChildren<Light>(true);
            hud = new DragHud(this);
            Restart();
        }

        private void OnDestroy() => wingTrails.Dispose();

        public void Restart()
        {
            drive.Reset();
            lastLights = -1;
            Present();
            chase.Snap();
        }

        public void ReturnToMenu()
        {
            if (leaving) return;
            leaving = true;
            var screen = new TrackLoadingScreen(transform, font.sourceFontFile, loadingArtwork);
            screen.LoadScene("Main menu");
        }

        private void Update()
        {
            if (TrackSceneLoader.IsLoading || leaving) return;
            var keys = Keyboard.current;
            if (keys != null && keys.escapeKey.wasPressedThisFrame) { ReturnToMenu(); return; }
            if (keys != null && keys.rKey.wasPressedThisFrame) { Restart(); return; }
            int shift = keys == null ? 0 : keys.eKey.wasPressedThisFrame ? 1 : keys.qKey.wasPressedThisFrame ? -1 : 0;
            drive.Advance(Time.deltaTime, keys != null && keys.wKey.isPressed, keys != null && keys.sKey.isPressed, shift);
            Present();
        }

        private void Present()
        {
            skyline.SetPositionAndRotation(grid + new Vector3(drive.LaneOffset, 0, drive.Distance),
                Quaternion.Euler(0, drive.Yaw, 0));
            var tilt = Quaternion.Euler(drive.Pitch, 0, drive.Roll);
            // Pitch around the sprung mass, keeping tyres on the road and
            // limiting compression at the Skyline's close-fitting wheel arches.
            var pivot = Vector3.up * .31f;
            float drop = (.8f * Mathf.Abs(drive.Pitch) + .48f * Mathf.Abs(drive.Roll)) * Mathf.Deg2Rad;
            Vector3 lift = Vector3.up * Mathf.Max(0, drop - .014f);
            body.SetLocalPositionAndRotation(bodyRest + pivot - tilt * pivot + lift, tilt * bodyRotation);
            wingTrails.Refresh(drive);
            Quaternion spin = Quaternion.AngleAxis(drive.WheelAngle, Vector3.right);
            for (int i = 0; i < wheels.Length; i++) wheels[i].localRotation = spin * rest[i];
            foreach (var light in brakes) light.enabled = drive.Braking;
            sound.Follow(drive);
            hud.Refresh(drive);

            // Paired pre-stage, stage, three ambers, green and foul lenses.
            int lights = drive.State switch
            {
                Stage.Grid => 1,
                Stage.Countdown => (1 << (drive.Lamps + 2)) - 1,
                Stage.Foul => 64,
                _ => 32
            };
            if (lights == lastLights) return;
            lastLights = lights;
            for (int i = 0; i < tree.Length; i++)
            {
                Color color = i < 2 ? Color.white : i < 5 ? new Color(1, .42f, .008f) :
                    i == 5 ? new Color(.02f, 1, .12f) : Color.red;
                bool on = (lights & (1 << i)) != 0;
                lamp.SetVector("_BaseColor", on ? color * 4 : color * .035f);
                lamp.SetFloat("_SceneUnlit", 1);
                tree[i].SetPropertyBlock(lamp);
            }
        }
    }
}
