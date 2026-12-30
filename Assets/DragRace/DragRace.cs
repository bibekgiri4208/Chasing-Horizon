using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ChasingHorizon.Drag
{
    [DefaultExecutionOrder(-50), RequireComponent(typeof(TrackPauseMenu))]
    public sealed class DragRace : MonoBehaviour
    {
        // One mapping for both race and island cars. Each gets independent
        // mutable engine state; existing race scene overrides still deserialize.
        internal static DragDrive FactoryDrive(GarageCar vehicle) => vehicle switch
        {
            GarageCar.RedCoupe => DragDrive.RedCoupe(),
            GarageCar.Skyline => new DragDrive(),
            GarageCar.Syclone => DragDrive.Syclone(),
            GarageCar.BmwM3 => DragDrive.CrossPlaneV8(bmwM3: true),
            GarageCar.Roadster => DragDrive.CrossPlaneV8(bmwM3: false),
            GarageCar.LancerEvo => DragDrive.TurboFour(peugeot: false),
            GarageCar.Peugeot => DragDrive.TurboFour(peugeot: true),
            GarageCar.DodgeViper => DragDrive.DodgeViper(),
            GarageCar.Tofu86 => DragDrive.Tofu86(),
            GarageCar.Porsche911 => DragDrive.Porsche911(),
            _ => throw new System.ArgumentOutOfRangeException(nameof(vehicle))
        };

        public DragDrive drive = FactoryDrive(GarageCar.Skyline);
        [SerializeField] private DragDrive sycloneDrive = FactoryDrive(GarageCar.Syclone);
        [SerializeField] private DragDrive redCoupeDrive = FactoryDrive(GarageCar.RedCoupe);
        [SerializeField] private DragDrive roadsterDrive = FactoryDrive(GarageCar.Roadster);
        [SerializeField] private DragDrive lancerEvoDrive = FactoryDrive(GarageCar.LancerEvo);
        [SerializeField] private DragDrive peugeotDrive = FactoryDrive(GarageCar.Peugeot);
        [SerializeField] private DragDrive dodgeViperDrive = FactoryDrive(GarageCar.DodgeViper);
        [SerializeField] private DragDrive tofu86Drive = FactoryDrive(GarageCar.Tofu86);
        [SerializeField] private DragDrive porsche911Drive = FactoryDrive(GarageCar.Porsche911);
        [SerializeField] private DragDrive bmwM3Drive = FactoryDrive(GarageCar.BmwM3);
        public Transform skyline, syclone;
        [SerializeField] private Transform redCoupe, roadster, lancerEvo, peugeot, dodgeViper, tofu86, porsche911, bmwM3;
        public Transform Vehicle { get; private set; }
        public GarageCar Car { get; private set; }
        public Vector3 Clearance { get; private set; }
        internal Bounds InkBounds { get; private set; }
        // Some prefabs pivot at axle height. Reference the chase boom and
        // motion mask to the strip just above the finish paint instead.
        public Vector3 TrackPosition
        {
            get
            {
                var position = Vehicle.position;
                position.y = .018f;
                return position;
            }
        }
        public DragChaseCamera chase;
        public DragEngineAudio sound;
        public TMP_FontAsset font;
        public Shader dialShader;
        public Renderer[] tree;
        private readonly Transform[] wheels = new Transform[4];
        private readonly Quaternion[] rest = new Quaternion[4];
        private readonly Vector3[] spinAxis = new Vector3[4];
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

        private void Awake()
        {
            // Pick the powertrain before the audio source starts.
            Car = GarageChoice.Selected;
            (Vehicle, drive) = Car switch
            {
                GarageCar.RedCoupe => (redCoupe, redCoupeDrive),
                GarageCar.Tofu86 => (tofu86, tofu86Drive),
                GarageCar.BmwM3 => (bmwM3, bmwM3Drive),
                GarageCar.Roadster => (roadster, roadsterDrive),
                GarageCar.LancerEvo => (lancerEvo, lancerEvoDrive),
                GarageCar.Peugeot => (peugeot, peugeotDrive),
                GarageCar.DodgeViper => (dodgeViper, dodgeViperDrive),
                GarageCar.Porsche911 => (porsche911, porsche911Drive),
                GarageCar.Syclone => (syclone, sycloneDrive),
                _ => (skyline, drive)
            };
            if (Vehicle == skyline) Car = GarageCar.Skyline;
            foreach (var car in new[] { skyline, syclone, redCoupe, roadster, lancerEvo, peugeot, dodgeViper, tofu86, porsche911, bmwM3 })
                car.gameObject.SetActive(car == Vehicle);
            drive.powerMultiplier = GarageEngines.Power(GarageEngines.Get(Car));
            sound.SelectEngine(drive);
        }

        private void Start()
        {
            lamp = new MaterialPropertyBlock();
            pauseMenu = GetComponent<TrackPauseMenu>();
            pauseMenu.RestartRace = Restart;
            GarageBodyKit.Apply(Vehicle, Car, GarageBodyKit.Get(Car));
            GarageWheels.Apply(Vehicle, GarageWheels.Get(Car));
            GarageTunes.Apply(Vehicle, GarageTunes.Get(Car));
            GarageLivery.Apply(Vehicle, Car, GarageLivery.Get(Car));
            body = Vehicle.Find("Car body");
            bodyRest = body.localPosition;
            bodyRotation = body.localRotation;
            // Kits can change both the splitter and the rear overhang. Measure
            // the fitted, resting shell before adding the ground-light mesh.
            grid = Vehicle.position;
            var bounds = new Bounds(grid, Vector3.zero);
            foreach (var part in body.GetComponentsInChildren<MeshRenderer>())
                if (part.enabled) bounds.Encapsulate(part.bounds);
            var origin = TrackPosition;
            Clearance = Vector3.Max(bounds.max - origin, origin - bounds.min);
            grid.z -= bounds.max.z;
            Vehicle.position = grid;
            if (CarInkRegion.Measure(Vehicle, out var ink))
            {
                ink.Expand(.3f); // Launch pitch, wheel rotation and shift squat.
                InkBounds = ink;
            }
            GarageUnderglow.Apply(Vehicle, GarageUnderglow.Get(Car));
            int index = 0;
            foreach (string name in new[] { "FL", "FR", "RL", "RR" })
            {
                wheels[index] = Vehicle.Find(name);
                // Spin around the fitted local axle to preserve imported camber
                // and the garage stance. Tofu86 wheels use Y instead of X.
                rest[index] = wheels[index].localRotation;
                var axis = Car == GarageCar.Tofu86 ? Vector3.up : Vector3.right;
                spinAxis[index] = (rest[index] * axis).x < 0 ? -axis : axis;
                index++;
            }
            brakes = Vehicle.GetComponentsInChildren<Light>(true);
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
            Vehicle.SetPositionAndRotation(grid + new Vector3(drive.LaneOffset, 0, drive.Distance),
                Quaternion.Euler(0, drive.Yaw, 0));
            var tilt = Quaternion.Euler(drive.Pitch, 0, drive.Roll);
            // Pitch around the sprung mass, keeping tyres on the road and
            // limiting compression at the close-fitting wheel arches.
            var pivot = Vector3.up * .31f;
            float drop = (.8f * Mathf.Abs(drive.Pitch) + .48f * Mathf.Abs(drive.Roll)) * Mathf.Deg2Rad;
            Vector3 lift = Vector3.up * Mathf.Max(0, drop - .014f);
            body.SetLocalPositionAndRotation(bodyRest + pivot - tilt * pivot + lift, tilt * bodyRotation);
            for (int i = 0; i < wheels.Length; i++)
                wheels[i].localRotation = rest[i] * Quaternion.AngleAxis(drive.WheelAngle, spinAxis[i]);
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
