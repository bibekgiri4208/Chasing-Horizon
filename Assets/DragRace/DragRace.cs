using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ChasingHorizon.Drag
{
    [RequireComponent(typeof(TrackPauseMenu))]
    public sealed class DragRace : MonoBehaviour
    {
        public DragDrive drive = new DragDrive();
        public Transform skyline;
        public DragChaseCamera chase;
        public DragEngineAudio sound;
        public TMP_FontAsset font;
        public Shader dialShader;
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
        private TrackPauseMenu pauseMenu;
        public bool IsPaused => pauseMenu && pauseMenu.IsPaused;

        private void Start()
        {
            lamp = new MaterialPropertyBlock();
            pauseMenu = GetComponent<TrackPauseMenu>();
            pauseMenu.RestartRace = Restart;
            GarageBodyKit.Apply(skyline, GarageCar.Skyline, GarageBodyKit.Widebody);
            grid = skyline.position;
            body = skyline.Find("Car body");
            bodyRest = body.localPosition;
            bodyRotation = body.localRotation;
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

        public void Restart()
        {
            drive.Reset();
            lastLights = -1;
            Present();
            chase.Snap();
        }

        public void ReturnToMenu() => pauseMenu.ExitToMenu();

        private void Update()
        {
            if (TrackSceneLoader.IsLoading) return;
            hud.SetVisible(!IsPaused);
            if (IsPaused || Time.deltaTime <= 0) return;
            var keys = Keyboard.current;
            if (keys != null && keys.rKey.wasPressedThisFrame) { Restart(); return; }
            var pad = Gamepad.current;
            float gas = Mathf.Max(keys?.wKey.isPressed == true ? 1 : 0, Pedal(pad?.rightTrigger.ReadValue() ?? 0));
            float brake = Mathf.Max(keys?.sKey.isPressed == true ? 1 : 0, Pedal(pad?.leftTrigger.ReadValue() ?? 0));
            bool up = keys?.eKey.wasPressedThisFrame == true || pad?.rightShoulder.wasPressedThisFrame == true;
            bool down = keys?.qKey.wasPressedThisFrame == true || pad?.leftShoulder.wasPressedThisFrame == true;
            // Opposing simultaneous presses cancel. A held shoulder never
            // repeats through multiple gears or queues a shift after pause.
            drive.Advance(Time.deltaTime, gas, brake, (up ? 1 : 0) - (down ? 1 : 0));
            Present();
        }

        private static float Pedal(float value) => value > .05f ? Mathf.InverseLerp(.05f, 1, value) : 0;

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
            Quaternion spin = Quaternion.AngleAxis(drive.WheelAngle, Vector3.right);
            for (int i = 0; i < wheels.Length; i++) wheels[i].localRotation = spin * rest[i];
            foreach (var light in brakes) light.enabled = drive.Braking;
            sound.Follow(drive);
            hud.Refresh(drive);

            // Paired pre-stage, stage, three ambers, green and foul lenses.
            int lights = drive.State switch
            {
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
