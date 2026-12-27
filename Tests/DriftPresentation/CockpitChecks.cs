// Copy into Assets/Editor of an isolated graphical project; see README.
using System;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

public static class CockpitChecks
{
    private const BindingFlags Fields = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    private static void Call(object obj, string method, params object[] args) =>
        obj.GetType().GetMethod(method, Fields).Invoke(obj, args);
    private static void Set(object obj, string field, object value) =>
        obj.GetType().GetField(field, Fields).SetValue(obj, value);
    private static void Check(bool ok, string message)
    {
        if (!ok) throw new InvalidOperationException(message);
    }

    public static void Run()
    {
        Check(Application.isBatchMode, "Use an isolated graphical batch project.");
        ShaderUtil.allowAsyncCompilation = false;
        EditorSceneManager.OpenScene("Assets/Scenes/Track.unity");
        var grid = Object.FindAnyObjectByType<TrackCarSelection>();
        GameObject[] entries = { grid.redCoupe, grid.tofu86, grid.bmwM3, grid.roadster, grid.lancerEvo,
            grid.skyline, grid.syclone, grid.peugeot, grid.porsche911, grid.dodgeViper };
        foreach (var entry in entries) entry.SetActive(false);
        var camera = Camera.main;
        var chase = camera.GetComponent<RacingChaseCamera>();
        Call(chase, "Awake");
        chase.SetFirstPerson(false);
        Directory.CreateDirectory("CockpitPreviews");
        int cases = 0;
        foreach (GarageCar id in Enum.GetValues(typeof(GarageCar)))
        for (int kit = 0; kit < GarageBodyKit.CountFor(id); kit++)
        {
            var model = Object.Instantiate(entries[Array.IndexOf((GarageCar[])Enum.GetValues(typeof(GarageCar)), id)]);
            var t = model.transform;
            var car = model.GetComponent<ArcadeCarController>();
            string name = id + "-" + kit;
            Check(GarageBodyKit.Apply(t, id, kit), name + " body kit");
            Check(GarageWheels.Apply(t, cases % GarageWheels.Count), name + " wheels");
            GarageTunes.Apply(t, cases % GarageTunes.Count);
            GarageEngines.Apply(t, cases % GarageEngines.Count);
            model.SetActive(true);
            GarageLivery.Apply(t, id, cases % GarageLivery.Count);
            Check(GarageUnderglow.Apply(t, cases % GarageUnderglow.Count), name + " underglow");
            Call(car, "Awake");
            var box = car.GetComponent<BoxCollider>();
            var size = box.size;
            var centre = box.center;
            chase.SetTarget(car);
            Transform body = t.Find("Car body");
            var shell = (body.Find("Body") ?? body).GetComponent<MeshRenderer>();
            var ink = shell.transform.Find("Toon Panel Lines").GetComponent<MeshRenderer>();
            var shadows = shell.shadowCastingMode;
            bool hidden = ink.forceRenderingOff;
            Check(!body.Find("Cockpit"), "Unexpected cockpit in chase mode");
            chase.SetFirstPerson(true);
            Transform seat = body.Find("Cockpit");
            Check(seat && chase.IsFirstPerson && seat.gameObject.activeInHierarchy, name + " missing cockpit");
            Check(seat.GetComponentsInChildren<Collider>().Length == 0 && box.size == size && box.center == centre,
                name + " changed the chassis");
            Check(Vector3.Distance(camera.transform.position, seat.position) < .0001f, name + " eye position");
            Capture(camera, name);
            var pivot = seat.Find("Steering wheel");
            if (id == GarageCar.RedCoupe && kit == 0)
            {
                Capture(camera, "Wide", 1680, 720);
                CheckInk(camera, pivot.GetComponent<MeshRenderer>().sharedMaterial);
            }
            var rest = pivot.localRotation;
            var wheels = (Array)typeof(ArcadeCarController).GetField("wheels", Fields).GetValue(car);
            Transform fl = t.Find("FL"), fr = t.Find("FR");
            Call(car, "UpdateWheelVisuals", .016f, 1f);
            Quaternion left = fl.localRotation, right = fr.localRotation;
            float Yaw(Transform visual, Quaternion initial) =>
                Mathf.DeltaAngle(0, (visual.localRotation * Quaternion.Inverse(initial)).eulerAngles.y);
            var elbow = seat.Find("Left forearm").localPosition;
            // Opposite lock with positive input. The first sample also exercises
            // render interpolation and asymmetric inner/outer steering angles.
            Set(car, "steering", 1f);
            foreach (float angle in new[] { -37f, -42f, 42f })
            {
                for (int i = 0; i < 2; i++)
                {
                    Set(wheels.GetValue(i), "previousSteer", 0f);
                    Set(wheels.GetValue(i), "steer", angle + (i == 0 ? -5 : 5));
                }
                Call(car, "UpdateWheelVisuals", .016f, angle == -37f ? .65f : 1f);
                Call(chase, "UpdateCamera", .016f);
                float rendered = (Yaw(fl, left) + Yaw(fr, right)) * .5f;
                Check(Mathf.Abs(rendered - car.FrontWheelAngle) < .01f, name + " axle mismatch");
                float roll = Mathf.DeltaAngle(0, (Quaternion.Inverse(rest) * pivot.localRotation).eulerAngles.z);
                Check(roll * rendered < 0 && Mathf.Abs(roll) > 20, name + " steering sign");
                foreach (var side in new[] { "Left", "Right" })
                {
                    var grip = pivot.Find(side + " grip");
                    var hand = seat.Find(side + " glove");
                    Check(Vector3.Distance(hand.position, grip.position) < .0001f &&
                        Quaternion.Angle(hand.rotation, grip.rotation) < .1f, name + " lost " + side + " grip");
                    // A rotated grip can still match its own marker with
                    // the wrist wrapped around the wrong side of the rim.
                    var cuff = seat.Find(side + " forearm").TransformPoint(0,0,.226f);
                    Check(pivot.InverseTransformPoint(cuff).z < -.032f, name + " reversed " + side + " grip");
                }
                Check(Vector3.Distance(elbow, seat.Find("Left forearm").localPosition) > .01f, name + " fixed elbow");
                if (id == GarageCar.RedCoupe && kit == 0) Capture(camera, "Turn" + angle);
            }
            car.ResetCar();
            Check(Quaternion.Angle(pivot.localRotation, rest) < .1f, name + " reset");
            CheckDriver(name, car, chase, seat, camera, kit == 0 && id == GarageCar.RedCoupe);
            CheckControls(name, car, chase, seat, camera, kit == 0 && (id == GarageCar.RedCoupe || id == GarageCar.BmwM3));
            chase.SetFreeLook(true);
            Check(!seat.gameObject.activeSelf && !chase.IsFirstPerson, name + " exterior orbit");
            Check(shell.shadowCastingMode == shadows && ink.forceRenderingOff == hidden, name + " lost exterior");
            chase.SetFreeLook(false);
            Check(seat.gameObject.activeSelf && chase.IsFirstPerson, name + " return from orbit");
            chase.SetFirstPerson(false);
            Check(!seat.gameObject.activeSelf && camera.nearClipPlane == .1f &&
                Vector3.Distance(camera.transform.position, seat.position) > 1, name + " chase restore");
            chase.SetFirstPerson(true);
            Check(body.Find("Cockpit") == seat && seat.gameObject.activeSelf, name + " cockpit reuse");
            chase.SetTarget(null);
            Check(!seat.gameObject.activeSelf && !chase.IsFirstPerson, name + " target release");
            Check(shell.shadowCastingMode == shadows && ink.forceRenderingOff == hidden, name + " shell restore");
            chase.SetFirstPerson(false);
            Object.DestroyImmediate(model);
            cases++;
        }
        Check(!ShaderUtil.ShaderHasError(Shader.Find("Chasing Horizon/Cockpit")), "cockpit shader");
        Check(!ShaderUtil.ShaderHasError(Shader.Find("Hidden/Chasing Horizon/Car Outer Outline")), "ink shader");
        Debug.Log($"Cockpit checks passed for {cases} car/kit combinations.");
    }

    private static void CheckDriver(string name, ArcadeCarController car, RacingChaseCamera chase,
        Transform seat, Camera camera, bool preview)
    {
        var gas = seat.Find("Gas pedal");
        var brake = seat.Find("Brake pedal");
        var right = seat.Find("Right boot");
        var left = seat.Find("Left boot");
        var rightRest = right.localPosition;
        var leftRest = left.localPosition;
        Check(rightRest.x - leftRest.x > .15f, name + " narrow pedal stance");
        var knee = seat.Find("Right shin");
        var bent = knee.localPosition;
        Vector3[] Sole(Transform boot) => boot.GetComponent<MeshFilter>().sharedMesh.vertices;
        var legs = new[] { (right, gas, knee, seat.Find("Right thigh"), Sole(right)),
            (left, brake, seat.Find("Left shin"), seat.Find("Left thigh"), Sole(left)) };
        var rest = camera.transform.rotation;
        void Load(Vector3 acceleration) => typeof(ArcadeCarController).GetProperty("LocalAcceleration")
            .SetValue(car, acceleration);
        void Pedals(float accelerator, float pedal)
        {
            Set(car, "accelerator", accelerator);
            Set(car, "serviceBrake", pedal);
            for (int frame = 0; frame < 32; frame++)
            {
                Call(chase, "UpdateCamera", 1f/60);
                foreach (var (boot, hinge, shin, thigh, sole) in legs)
                {
                    Check(Vector3.Distance(boot.position, hinge.TransformPoint(0,-.069f,-.027f)) < .0002f,
                        name + " lost pedal contact");
                    // The ball must touch the pad and the raised toe must
                    // clear it, even as foot and pedal rotate opposite ways.
                    Matrix4x4 toPedal = hinge.worldToLocalMatrix * boot.localToWorldMatrix;
                    float front = float.NegativeInfinity;
                    foreach (var vertex in sole) front = Mathf.Max(front, toPedal.MultiplyPoint3x4(vertex).z);
                    Check(Mathf.Abs(front + .027f) < .0002f, name + " sole crossed " + hinge.name);
                    Check(Vector3.Distance(thigh.TransformPoint(0,0,.227f), shin.position) < .0002f &&
                        Vector3.Distance(shin.TransformPoint(0,0,.108f),boot.TransformPoint(0,-.063f,-.052f)) < .0002f,
                        name + " disconnected " + boot.name);
                }
            }
        }
        typeof(ArcadeCarController).GetProperty("GroundedFraction").SetValue(car, 1f);
        Load(Vector3.forward*9);
        Pedals(1,0);
        Check(right.localPosition.z > rightRest.z + .025f && Vector3.Distance(left.localPosition,leftRest)<.001f
            && Vector3.Distance(knee.localPosition,bent) > .009f, name + " accelerator");
        Check(seat.InverseTransformPoint(camera.transform.position).z < -.008f, name + " acceleration sway");
        if (preview) Capture(camera, name + "-Gas");
        Load(Vector3.back*10);
        Pedals(0,1);
        Check(left.localPosition.z > leftRest.z + .025f && Vector3.Distance(right.localPosition,rightRest)<.001f,
            name + " foot brake");
        Check(seat.InverseTransformPoint(camera.transform.position).z > .008f, name + " braking sway");
        if (preview) Capture(camera, name + "-FootBrake");
        Load(Vector3.left*8);
        typeof(ArcadeCarController).GetProperty("SlipAngle").SetValue(car, 32f);
        typeof(ArcadeCarController).GetProperty("ForwardSpeedKmh").SetValue(car, 38f);
        Pedals(.5f,1f);
        Check(right.localPosition.z > rightRest.z + .01f && right.localPosition.z < rightRest.z + .022f &&
            left.localPosition.z > leftRest.z + .025f, name + " independent analog triggers");
        Check(Vector3.Dot(camera.transform.forward, seat.right) > .09f, name + " slide look-ahead");
        if (preview) Capture(camera, name + "-Slip");
        var paused = camera.transform.rotation;
        Call(chase, "UpdateCamera", 0f);
        Check(Quaternion.Angle(paused, camera.transform.rotation) < .1f, name + " camera moved on pause");
        car.ResetCar();
        Check(Quaternion.Angle(rest,camera.transform.rotation) < .1f &&
            Vector3.Distance(camera.transform.position,seat.position) < .0001f &&
            right.localPosition == rightRest && left.localPosition == leftRest, name + " stale head or foot pose");
    }

    private static void CheckControls(string name, ArcadeCarController car, RacingChaseCamera chase,
        Transform seat, Camera camera, bool preview)
    {
        var drive = typeof(ArcadeCarController).GetField("powertrain", Fields).GetValue(car);
        var gear = typeof(ArcadePowertrain).GetProperty("Gear");
        var angle = typeof(ArcadeCarController).GetProperty("FrontWheelAngle");
        var stick = seat.Find("Gear lever");
        var brake = seat.Find("Handbrake");
        var knob = stick.Find("Grip");
        var handle = brake.Find("Grip");
        int sign = seat.localPosition.x > 0 ? -1 : 1;
        string inside = sign < 0 ? "Left " : "Right ", outside = sign < 0 ? "Right " : "Left ";
        var glove = seat.Find(inside + "glove");
        var grip = seat.Find("Steering wheel/" + inside + "grip");
        var other = seat.Find(outside + "glove");
        var steering = seat.Find("Steering wheel/" + outside + "grip");
        var arms = new[] { (glove, seat.Find(inside + "upper arm"), seat.Find(inside + "forearm")),
            (other, seat.Find(outside + "upper arm"), seat.Find(outside + "forearm")) };
        var vertices = new System.Collections.Generic.List<Vector3>();
        bool Holding(Transform hand, Transform target) => Vector3.Distance(hand.position, target.position) < .0001f &&
            Quaternion.Angle(hand.rotation, target.rotation) < .1f;
        var first = stick.localRotation;
        var down = brake.localRotation;
        var gloveMesh = glove.GetComponent<MeshFilter>().sharedMesh;
        var closed = gloveMesh.bounds;
        bool pulled = false, shifted = false;
        void Step(bool braking)
        {
            Set(car, "handbrake", braking);
            var lastGear = stick.localRotation;
            var lastBrake = brake.localRotation;
            bool onStick = Holding(glove, knob), onBrake = Holding(glove, handle);
            Call(chase, "UpdateCamera", 1f / 60);
            Check(Holding(other, steering), name + " lost steering hand");
            if (Quaternion.Angle(lastGear, stick.localRotation) > .1f)
            {
                Check(onStick && Holding(glove, knob), name + " unattended gear shift");
                var cuff = seat.Find(inside + "forearm").TransformPoint(0,0,.226f);
                var wrist = stick.InverseTransformPoint(cuff) - knob.localPosition;
                Check(wrist.y > .01f && wrist.z < -.025f, name + " wrist not over knob");
            }
            if (Quaternion.Angle(lastBrake, brake.localRotation) > .1f)
                Check(onBrake && Holding(glove, handle), name + " unattended brake");
            foreach (var (hand, upper, forearm) in arms)
            {
                var cuff = forearm.localPosition + forearm.localRotation * (Vector3.forward * .226f);
                var centre = Quaternion.Inverse(hand.localRotation) * (cuff - hand.localPosition);
                hand.GetComponent<MeshFilter>().sharedMesh.GetVertices(vertices);
                // The heel of the glove must actually sit inside the open cuff
                // at the end of the fixed-length sleeve in each grip pose.
                bool connected = false;
                foreach (var v in vertices)
                    if ((v-centre).sqrMagnitude < .019f*.019f) { connected = true; break; }
                Check(Mathf.Abs(Vector3.Distance(upper.localPosition, forearm.localPosition) - .213f) < .0001f &&
                    connected, name + " stretched " + hand.name);
            }
            pulled |= Quaternion.Angle(down, brake.localRotation) > 18;
            shifted |= Quaternion.Angle(first, stick.localRotation) > 19;
        }

        // Trigger a one-frame drift kick mid-shift, then turn during recovery.
        gear.SetValue(drive, 2);
        for (int i = 0; i < 70; i++)
        {
            angle.SetValue(car, Mathf.Sin(i * .09f) * 40);
            Step(i == 11);
            if (i == 4)
            {
                Check(gloveMesh.bounds.max.z > closed.max.z + .01f, name + " fingers stayed closed");
                if (preview) Capture(camera, name + "-Reach");
            }
            if (preview && i == 13) Capture(camera, name + "-Shift");
        }
        Check(shifted && pulled && Holding(glove, grip) && Quaternion.Angle(down, brake.localRotation) < .1f,
            name + " lost quick tap, shift or regrip");
        Check(Mathf.Abs(gloveMesh.bounds.max.z - closed.max.z) < .002f, name + " fingers failed to regrip");

        // Change steering lock faster than the shoulders can follow.
        angle.SetValue(car, 42f);
        for (int i = 0; i < 30; i++) Step(false);
        angle.SetValue(car, -42f);
        Step(false);
        angle.SetValue(car, 0f);

        // Holding the brake reserves the hand. A pending reverse selection
        // should be made only after the lever has been lowered.
        var second = stick.localRotation;
        for (int i = 0; i < 40; i++)
        {
            if (i == 18) gear.SetValue(drive, -1);
            Step(true);
            if (i >= 18) Check(Holding(glove, handle) && Quaternion.Angle(down, brake.localRotation) > 18 &&
                Quaternion.Angle(second, stick.localRotation) < .1f, name + " brake hold");
        }
        if (preview) Capture(camera, name + "-Brake");
        for (int i = 0; i < 55; i++) Step(false);
        Check(Quaternion.Angle(second, stick.localRotation) > 16 && Holding(glove, grip), name + " reverse");
        for (int i = 0; i < 5; i++) Step(true);
        var paused = glove.localPosition;
        Call(chase, "UpdateCamera", 0f);
        Check(glove.localPosition == paused, name + " paused reach");
        car.ResetCar();
        Check(Holding(glove, grip) && Quaternion.Angle(first, stick.localRotation) < .1f &&
            Quaternion.Angle(down, brake.localRotation) < .1f, name + " stale control on reset");
    }

    private static void CheckInk(Camera camera, Material cabin)
    {
        float width = cabin.GetFloat("_InkPixels");
        Check(width > 0, "Missing cabin outline");
        // Render identical poses. A compiled shader alone doesn't guarantee
        // that the active renderer picked up the custom contour pass.
        var ink = Capture(camera, null, readPixels: true);
        Color32[] plain;
        try
        {
            cabin.SetFloat("_InkPixels", 0);
            plain = Capture(camera, "NoInk", readPixels: true);
        }
        finally { cabin.SetFloat("_InkPixels", width); }
        int Darkened(int x0, int y0, int x1, int y1)
        {
            int count = 0;
            for (int y = y0; y < y1; y++)
            for (int x = x0; x < x1; x++)
            {
                int i = y*1280+x;
                if (plain[i].r - ink[i].r > 24) count++;
            }
            return count;
        }
        // ReadPixels starts at the bottom left. Exclude the roof and mirrors.
        Check(Darkened(380,0,970,370) > 1200, "Missing driver / wheel ink");
        Check(Darkened(0,0,340,360) > 200, "Missing dash / console ink");
        Check(Darkened(400,460,870,600) < 20, "Cockpit ink on scenery");
    }

    private static Color32[] Capture(Camera camera, string name, int w = 1280, int h = 720, bool readPixels = false)
    {
        var rt = new RenderTexture(w, h, 24);
        camera.targetTexture = rt;
        camera.Render();
        RenderTexture.active = rt;
        var image = new Texture2D(w, h, TextureFormat.RGB24, false);
        image.ReadPixels(new Rect(0, 0, w, h), 0, 0);
        image.Apply();
        if (name != null) File.WriteAllBytes("CockpitPreviews/" + name + ".png", image.EncodeToPNG());
        var pixels = readPixels ? image.GetPixels32() : null;
        RenderTexture.active = null;
        camera.targetTexture = null;
        Object.DestroyImmediate(image);
        Object.DestroyImmediate(rt);
        return pixels;
    }
}
