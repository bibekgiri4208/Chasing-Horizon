// Installed only in the disposable project by Run.ps1.
using System;
using System.Collections;
using System.IO;
using System.Linq;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

public sealed class IslandDrive : MonoBehaviour
{
    private FreeRoamWorld world;
    private ArcadeCarController car;
    private readonly FrameTiming[] timing = new FrameTiming[1];
    private bool failed;
    private bool captures;
    private static void Log(string s) => File.AppendAllText("Results.txt", s + "\n");
    private void Check(bool ok, string text) { Log((ok ? "PASS " : "FAIL ") + text); failed |= !ok; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Run()
    {
        if (!Environment.GetCommandLineArgs().Contains("--drive")) return;
        var go = new GameObject("Drive validation");
        DontDestroyOnLoad(go);
        go.AddComponent<IslandDrive>();
    }

    private IEnumerator Start()
    {
        File.WriteAllText("Results.txt", SystemInfo.graphicsDeviceName + " / " + SystemInfo.processorType + "\n");
        captures = Environment.GetCommandLineArgs().Contains("--captures");
        Log($"Screenshots enabled: {captures}");
        Application.runInBackground = true;
        // Keep virtual input devices active when the validation window loses focus.
        InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
        QualitySettings.vSyncCount = 0; Application.targetFrameRate = -1;
        for (int i = 0; i < 10; i++) yield return null;
        var menu = FindAnyObjectByType<MainMenuController>();
        menu.Play();
        menu.MoveSelection(false);
        menu.MoveSelection(false);
        // Check the two navigation steps before a live desktop mouse can
        // hover another row while the menu animation settles.
        var choice = FindObjectsByType<Button>().Single(b => b.name == "Free Roam");
        Check(UnityEngine.EventSystems.EventSystem.current.currentSelectedGameObject == choice.gameObject &&
            choice.navigation.selectOnUp == menu.tougeButton && choice.navigation.selectOnDown.name == "Drag Race", "Menu navigation");
        yield return new WaitForSeconds(.6f);
        if (captures) ScreenCapture.CaptureScreenshot("Courses.png");
        yield return null;
        GarageChoice.Equip(GarageCar.Syclone);
        double start = Time.realtimeSinceStartupAsDouble;
        choice.onClick.Invoke();
        while (!(world = FindAnyObjectByType<FreeRoamWorld>()) || !world.Ready || TrackSceneLoader.IsLoading) yield return null;
        Log($"Menu to ready {Time.realtimeSinceStartupAsDouble - start:F2}s");
        car = FindAnyObjectByType<ArcadeCarController>();
        var chase = Camera.main.GetComponent<RacingChaseCamera>();
        Check(chase.Target == car && car.GroundedFraction == 1 && GarageChoice.Selected == GarageCar.Syclone,
            $"Grounded selection at loading dismissal: {car.name}, {car.GroundedFraction}");
        Check(FindObjectsByType<ArcadeCarController>(FindObjectsInactive.Include).Length == Enum.GetValues(typeof(GarageCar)).Length,
            "All current garage controllers present");
        Check(!FindAnyObjectByType<AlpineEndlessRoad>() && !FindAnyObjectByType<TougeDownhillRun>(), "Independent map");
        chase.SetFirstPerson(true);
        yield return null;
        Check(chase.IsFirstPerson, "Cockpit camera");
        chase.SetFirstPerson(false);
        var pipeline = (UniversalRenderPipelineAsset)GraphicsSettings.currentRenderPipeline;
        while (MenuSettings.Value(MenuSettings.Option.Overall) != "High") MenuSettings.Step(MenuSettings.Option.Overall, 1);
        Log($"{Screen.width}x{Screen.height} scale {pipeline.renderScale}, {MenuSettings.Value(MenuSettings.Option.AA)}, high, development={Debug.isDebugBuild}");
        yield return Sample("Harbour", 180);
        Check(world.rockRelief && world.rockRelief.mipmapCount>1,"Mip-filtered rock relief");
        var air=world.GetComponent<AlpineAtmosphere>();
        Check(RenderSettings.skybox && RenderSettings.skybox.name=="Pass Sky","Original Pass Sky and clouds");
        Check(air.localFogDensity>0 && air.sunShadows && !air.lightweightMist &&
            world.roadShader.isSupported && world.waterShader.isSupported,"Island road, sea and shadowed volumetric air");
        var ao=VolumeManager.instance.stack.GetComponent<ScreenSpaceAmbientOcclusionVolumeOverride>();
        var colorGrade=VolumeManager.instance.stack.GetComponent<ColorAdjustments>();
        Check(ao.IsActive() && ao.intensity>.5f && ao.radius>.4f && colorGrade.saturation.value>0,
            $"Island grade, ambient occlusion intensity {ao.intensity:F2}, radius {ao.radius:F2}");
        var layers=world.GetComponentsInChildren<MeshRenderer>().Where(r=>r.sharedMaterial.shader==world.horizonShader).ToArray();
        Check(world.horizonShader.isSupported && layers.Length==3 && layers.All(r=>
            !r.GetComponent<Collider>() && r.bounds.min.y<0 && r.bounds.max.y>40 &&
            r.bounds.size.x>2400 && r.bounds.size.z>2400),"Three depth-writing offshore layers, submerged bases and no collisions");
        var irradiance=world.GetComponentsInChildren<MeshRenderer>().First(r=>r.sharedMaterial.shader==world.roadShader)
            .sharedMaterial.GetTexture("_GroundLight");
        Check(irradiance && irradiance.width==Island.N && irradiance.height==Island.N,"Road receives diffuse bounce field");
        Check(world.CheckPlanting(out string placement), placement);
        bool rooted=world.CheckMeadows(out int grass);
        Check(SystemInfo.supportsInstancing && world.grassMaterial.enableInstancing &&
            world.grassMaterial.shader.isSupported && world.groundShader.isSupported && rooted,
            $"Instanced meadow meshes: {grass} rooted tufts, terrain occlusion");
        Check(FindObjectsByType<Light>().Any(l=>l.type==LightType.Directional && l.shadows==LightShadows.Soft)
            && pipeline.supportsSoftShadows, "Soft directional shadows on High");
        CheckNetwork();
        int probes = 0, miss = 0, clipping = 0, obstructions = 0;
        float wheelPitchStep=0,steepestTrack=0;
        var disabled = world.GetComponentsInChildren<MeshCollider>().Where(c => !c.enabled && c.sharedMesh).ToArray();
        foreach (var c in disabled) c.enabled = true;
        var boxes = world.GetComponentsInChildren<BoxCollider>().Where(c => !c.enabled).ToArray();
        foreach (var c in boxes) c.enabled = true;
        Physics.SyncTransforms();
        int lamps=0, floating=0;
        foreach(var box in world.GetComponentsInChildren<BoxCollider>())
        {
            if(box.name!="Town streetlamp") continue;
            var p=box.bounds.center;
            lamps++;
            if(Mathf.Abs(world.island.Ground(p.x,p.z)-box.bounds.min.y-.2f)>.01f) floating++;
        }
        Check(lamps>15 && floating==0,$"{lamps} town lamps, {floating} ungrounded");
        int pierErrors=0;
        foreach(int v in new[]{589,655,720})
            for(int u=379;u<=434;u++)
                if(!Physics.Raycast(Island.Point(u,v,6),Vector3.down,out var surface,6) ||
                    surface.collider.name!="Pier deck") pierErrors++;
        Check(pierErrors==0,$"Pier centre lines: {pierErrors} missing or obstructed samples");
        using (var trace=new StreamWriter("Roads.csv"))
        foreach(var route in world.island.roads)
        {
            float grade = 0, minRadius = float.PositiveInfinity;
            var list = route.path;
            foreach(var s in list)
                trace.WriteLine(FormattableString.Invariant($"{route.kind},{Island.U(s.p.x):F2},{Island.V(s.p.z):F2},{s.p.y:F2}"));
            trace.WriteLine();
            for (int i = 1; i < list.Count; i++)
            {
                var section = list[i]; var last = list[i - 1];
                grade = Mathf.Max(grade, Mathf.Abs(section.forward.y));
                minRadius = Mathf.Min(minRadius, (section.p - last.p).magnitude / Vector3.Angle(last.forward, section.forward) * Mathf.Rad2Deg);
                if (route.kind is Island.Route.Hill or Island.Route.Mountain or Island.Route.Link)
                {
                    foreach(float lateral in new[]{-1.6f,1.6f})
                    {
                        float Pitch(Island.Section a,Island.Section b)
                        {
                            var d=b.At(lateral)-a.At(lateral);
                            return Mathf.Asin(d.normalized.y)*Mathf.Rad2Deg;
                        }
                        float angle=Pitch(last,section);
                        steepestTrack=Mathf.Max(steepestTrack,Mathf.Abs(angle));
                        if(i>1) wheelPitchStep=Mathf.Max(wheelPitchStep,Mathf.Abs(angle-Pitch(list[i-2],last)));
                    }
                }
                for (int j = -1; j <= 1; j++)
                {
                    float offset = j * (route.half - .24f);
                    var p = (section.At(offset) + last.At(offset)) * .5f;
                    probes++;
                    if (Physics.Raycast(p + Vector3.up * 2.5f, Vector3.down, out var obstacle, 2.25f) &&
                        obstacle.transform.IsChildOf(world.transform))
                        if (++obstructions<=10) Log($"Obstacle at {p}: {obstacle.collider}");
                    if (world.island.Ground(p.x, p.z) > p.y - .01f && ++clipping<=10) Log($"Clipping at {p}");
                    if (!Physics.Raycast(p + Vector3.up * .26f, Vector3.down, out var hit, .35f) ||
                        Mathf.Abs(hit.point.y - p.y) > .04f || TireEffectSurface.Resolve(hit.collider) !=
                        TireEffectSurface.Kind.Road)
                    {
                        if (++miss <= 8) Log("Bad surface " + p + " " + hit.collider);
                    }
                }
            }
            Log($"{route.kind}: {list[^1].distance:F1}m; max vertical component {grade:P1}, min radius {minRadius:F1}m");
            if(route.loop) Check(list[0].p == list[^1].p && list[0].forward == list[^1].forward, "Continuous loop seam");
        }
        foreach (var c in disabled) c.enabled = false;
        foreach (var c in boxes) c.enabled = false;
        Check(obstructions == 0, $"{obstructions} overhead or roadside obstructions");
        Check(wheelPitchStep<1 && steepestTrack<10,$"Climb wheel tracks: maximum pitch {steepestTrack:F2} deg, maximum adjacent pitch change {wheelPitchStep:F2} deg");
        Check(miss == 0 && clipping == 0, $"{probes} lane probes: {miss} contact failures, {clipping} terrain intrusions");
        var keyboard = InputSystem.AddDevice<Keyboard>();
        Move(441,698);
        for (int i = 0; i < 45; i++) yield return null;
        InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W));
        yield return new WaitForSeconds(2);
        Check(car.ForwardSpeedKmh > 5 && car.GroundedFraction > .5f, $"W acceleration {car.ForwardSpeedKmh:F1} km/h");
        car.Body.linearVelocity = Vector3.forward * 68;
        float initial = car.transform.position.z;
        yield return Sample("QuayDrive", 1500, 1.28f);
        Check(car.transform.position.z - initial > 75 && car.GroundedFraction > .5f, $"Straight run {car.transform.position.z - initial:F0}m, exit {car.ForwardSpeedKmh:F1} km/h");
        InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.R));
        yield return null;
        InputSystem.QueueStateEvent(keyboard, new KeyboardState());
        yield return new WaitForSeconds(.6f);
        Check(car.ForwardSpeedKmh < 2 && car.GroundedFraction > .5f, "R recovery");
        var pad = InputSystem.AddDevice<Gamepad>();
        InputSystem.QueueStateEvent(pad, new GamepadState { rightTrigger = 1 });
        yield return new WaitForSeconds(1);
        Check(car.ForwardSpeedKmh > 4, "Gamepad throttle");
        int revision = car.ResetRevision;
        InputSystem.QueueStateEvent(pad, new GamepadState().WithButton(GamepadButton.Select));
        yield return null; yield return null;
        Check(car.ResetRevision > revision, "Gamepad recovery");
        InputSystem.QueueStateEvent(pad, new GamepadState().WithButton(GamepadButton.North));
        yield return null; yield return null;
        Check(chase.IsFreeLooking, "Gamepad free look");
        InputSystem.QueueStateEvent(pad, new GamepadState());
        chase.SetFreeLook(false);
        foreach (var (title, x, z) in new[]{("Market",441,655),("Cove",389,325),("Cape",367,241),
            ("Beach",665,186),("Shore",755,196),("Cliff",1242,286),("Descent",1284,376),
            ("Village",490,620),("Drift",764,411),("Summit",608,311),("Ascent",829,235),
            ("EastHill",1144,406),("Lake",933,531),("Bridge",802,636),("South",785,794)})
        {
            Move(x, z);
            yield return Sample(title, 200);
            if(captures && (title=="Shore" || title=="Cliff" || title=="South" || title=="Beach"))
            {
                chase.enabled=false;
                var camera=Camera.main.transform;
                var original=camera.position;
                var rotation=camera.rotation;
                var focus=car.Body.position+Vector3.up*.81f;
                var eye=focus+car.transform.right*6.15f-car.transform.forward*1.64f+Vector3.up*1.64f;
                camera.SetPositionAndRotation(eye,Quaternion.LookRotation(focus-eye));
                yield return new WaitForSeconds(.48f);
                ScreenCapture.CaptureScreenshot(title+"Side.png");
                yield return null; yield return null;
                camera.SetPositionAndRotation(original,rotation);
                chase.enabled=true;
            }
            if(captures && title=="Shore")
            {
                var sun=RenderSettings.sun.transform;
                var original=sun.rotation;
                sun.rotation=Quaternion.AngleAxis(180,Vector3.up)*original;
                yield return new WaitForSeconds(.4f);
                ScreenCapture.CaptureScreenshot("ReverseSun.png");
                yield return null; yield return null;
                sun.rotation=original;
            }
            if(title=="Drift") Check(world.SubmittedGrass>0,"Visible grass on mountain route");
        }
        var field=Island.Point(534,583);
        field.y=world.island.Ground(field.x,field.z);
        car.SetRecoveryPose(field,Quaternion.Euler(0,18,0));
        car.ResetCar();
        yield return Sample("Meadow",200);
        Check(car.GroundedFraction>=.75f && world.SubmittedGrass>0,"Off-road meadow support and grass");
        var sand=Island.Point(725,155);
        sand.y=world.island.Ground(sand.x,sand.z);
        car.SetRecoveryPose(sand,Quaternion.identity);
        car.ResetCar();
        revision=car.ResetRevision;
        yield return Sample("Bay",200);
        if(captures)
        {
            yield return new WaitForSeconds(2);
            ScreenCapture.CaptureScreenshot("BaySurge.png");
            yield return null; yield return null;
            Move(441,680);
            yield return new WaitForSeconds(.65f);
            chase.enabled=false;
            var camera=Camera.main.transform;
            var original=camera.position;
            var rotation=camera.rotation;
            foreach(var (label,eye,target) in new[]{
                ("Pier",Island.Point(428,655,5.6f),Island.Point(396,655,1.8f)),
                ("Wharf",Island.Point(404,638,7),Island.Point(392,655,1)),
                ("Verge",Island.Point(488.6f,604,5.35f),Island.Point(487.2f,600,3.9f)),
                ("Junction",Island.Point(492,630,14),Island.Point(490,619))})
            {
                camera.SetPositionAndRotation(eye,Quaternion.LookRotation(target-eye));
                yield return new WaitForSeconds(.45f);
                ScreenCapture.CaptureScreenshot(label+".png");
                yield return null; yield return null;
            }
            camera.SetPositionAndRotation(original,rotation);
            chase.enabled=true;
            car.SetRecoveryPose(sand,Quaternion.identity);
            car.ResetCar();
            revision=car.ResetRevision;
            yield return new WaitForSeconds(.65f);
            chase.enabled=false;
            var shore=Island.Point(716,148,2.3f);
            camera.SetPositionAndRotation(shore,Quaternion.LookRotation(Island.Point(753,135,.6f)-shore));
            foreach(var label in new[]{"Surf","SurfBreak","SurfReturn"})
            {
                yield return new WaitForSeconds(1.5f);
                ScreenCapture.CaptureScreenshot(label+".png");
                yield return null; yield return null;
            }
            camera.SetPositionAndRotation(original,rotation);
            chase.enabled=true;
        }
        InputSystem.QueueStateEvent(pad,new GamepadState {rightTrigger=1});
        yield return new WaitForSeconds(2.4f);
        InputSystem.QueueStateEvent(pad,new GamepadState());
        Check(car.ResetRevision==revision && car.Body.position.z>sand.z+6 && car.GroundedFraction>=.5f,
            $"Drive off road, {car.Body.position.z-sand.z:F1}m across sand, resets {car.ResetRevision-revision}");
        car.Body.position=Island.Point(733,124,-.7f);
        yield return new WaitForSeconds(.65f);
        Check(car.ResetRevision==revision && car.Body.position.y<0,"No forced reset in shallows");
        // A moving, sloped sample with real suspension and tyres, separate
        // from the road-wide geometric checks and the coastal benchmark.
        yield return Climb(pad);
        yield return DriveBend(pad);
        Move(367,241);
        while (MenuSettings.Value(MenuSettings.Option.Overall) != "Low") MenuSettings.Step(MenuSettings.Option.Overall, -1);
        yield return Sample("LowCape", 200);
        car.Body.position = Vector3.down * 50;
        yield return new WaitForSeconds(1);
        Check(car.Body.position.y > 0 && car.GroundedFraction > .5f, "Out-of-bounds reset");
        var pause = FindAnyObjectByType<TrackPauseMenu>();
        InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Escape));
        yield return null; yield return null;
        Check(pause.IsPaused, "Pause");
        InputSystem.QueueStateEvent(keyboard, new KeyboardState());
        var map = FindObjectsByType<Button>().Single(b => b.name == "Map");
        map.onClick.Invoke();
        yield return null; yield return null;
        Check(FindAnyObjectByType<IslandChart>(), "Pause map");
        if (captures) ScreenCapture.CaptureScreenshot("Map.png");
        yield return null;
        pause.Restart();
        while (TrackSceneLoader.IsLoading) yield return null;
        world = FindAnyObjectByType<FreeRoamWorld>();
        Check(world && world.Ready && (FindAnyObjectByType<ArcadeCarController>().transform.position - Island.Start).magnitude < 2, "Restart to harbour");
        if (Environment.GetCommandLineArgs().Contains("--garage"))
        {
            foreach (GarageCar vehicle in Enum.GetValues(typeof(GarageCar)))
            {
                GarageChoice.Equip(vehicle);
                GarageBodyKit.Save(vehicle, GarageBodyKit.Widebody);
                yield return UnityEngine.SceneManagement.SceneManager.LoadSceneAsync("Free Roam");
                world = FindAnyObjectByType<FreeRoamWorld>();
                while (!world.Ready) yield return null;
                car = FindAnyObjectByType<ArcadeCarController>();
                var selection = FindAnyObjectByType<TrackCarSelection>();
                var chosen = (GameObject)typeof(TrackCarSelection).GetFields().Single(f =>
                    f.Name.Equals(vehicle.ToString(), StringComparison.OrdinalIgnoreCase)).GetValue(selection);
                Check(chosen == car.gameObject && car.GroundedFraction == 1 && Camera.main.GetComponent<RacingChaseCamera>().Target == car &&
                    GarageBodyKit.PaintRenderers(car.transform, vehicle)?.Any(r => r && r.gameObject.activeInHierarchy) == true,
                    vehicle + " widebody spawn / chase / suspension");
                GarageBodyKit.Save(vehicle, GarageBodyKit.Factory);
            }
        }
        InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Escape));
        yield return null; yield return null;
        FindAnyObjectByType<TrackPauseMenu>().ExitToMenu();
        while (TrackSceneLoader.IsLoading) yield return null;
        Check(FindAnyObjectByType<MainMenuController>() && !world, "Exit to menu");
        Application.Quit(failed ? 1 : 0);
    }

    private IEnumerator Climb(Gamepad pad)
    {
        var path=world.island.roads.First(r=>r.kind==Island.Route.Hill).path;
        int index=path.FindIndex(s=>s.distance>80), airborne=0;
        var start=path[index];
        car.SetRecoveryPose(start.p,Quaternion.LookRotation(start.forward));
        car.ResetCar();
        yield return new WaitForSeconds(.55f);
        int revision=car.ResetRevision;
        double deadline=Time.realtimeSinceStartupAsDouble+26;
        float offset=0;
        while(path[index].distance<start.distance+126 && Time.realtimeSinceStartupAsDouble<deadline)
        {
            var p=car.Body.position;
            while(index<path.Count-1 && (path[index+1].p-p).sqrMagnitude<(path[index].p-p).sqrMagnitude) index++;
            offset=Mathf.Max(offset,Mathf.Abs(Vector3.Dot(p-path[index].p,path[index].right)));
            if(offset>4 || index+13>=path.Count) break;
            if(car.GroundedFraction==0) airborne++;
            var aim=car.transform.InverseTransformPoint(path[index+13].p);
            float steer=Mathf.Clamp(9.2f*aim.x/Mathf.Max(1,aim.sqrMagnitude),-1,1);
            float stick=Mathf.Sign(steer)*Mathf.Lerp(InputSystem.settings.defaultDeadzoneMin,InputSystem.settings.defaultDeadzoneMax,Mathf.Abs(steer));
            InputSystem.QueueStateEvent(pad,new GamepadState {leftStick=new Vector2(stick,0),
                rightTrigger=Mathf.Clamp01((36-car.ForwardSpeedKmh)*.25f),
                leftTrigger=Mathf.Clamp01((car.ForwardSpeedKmh-38)*.1f)});
            yield return null;
        }
        InputSystem.QueueStateEvent(pad,new GamepadState());
        float distance=path[index].distance-start.distance;
        Check(offset<3 && distance>=126 && airborne==0 && revision==car.ResetRevision,
            $"Hill drive {distance:F0}m, offset {offset:F2}m, airborne {airborne}");
    }

    private void CheckNetwork()
    {
        // Flood from the highway through drivable intersections. A road
        // crossing at a different height must not masquerade as a junction.
        var roads=world.island.roads;
        var reached=new System.Collections.Generic.HashSet<Island.Road> {roads[0]};
        bool changed;
        do
        {
            changed=false;
            foreach(var road in roads)
            {
                if(reached.Contains(road)) continue;
                foreach(var other in roads)
                {
                    if(!reached.Contains(other)) continue;
                    bool Overlaps(Island.Section p,Island.Road r) => r.path.Any(s=>
                        Mathf.Abs(p.p.y-s.p.y)<.15f && (p.p-s.p).sqrMagnitude<r.half*r.half);
                    if(!Overlaps(road.path[0],other) && !Overlaps(road.path[^1],other) &&
                        !Overlaps(other.path[0],road) && !Overlaps(other.path[^1],road)) continue;
                    reached.Add(road);
                    changed=true;
                    break;
                }
            }
        } while(changed);
        Check(reached.Count==roads.Count,$"{reached.Count}/{roads.Count} roads connected to highway, {roads.Sum(r=>r.path[^1].distance):F0}m total");
    }

    private IEnumerator DriveBend(Gamepad pad)
    {
        // Pure pursuit through the input system, including the loop seam.
        bool lap = Environment.GetCommandLineArgs().Contains("--lap");
        var path = world.island.samples;
        int index = 0, nextMarker = 250;
        float goal = lap ? path[^1].distance : 335;
        var start = path[index];
        car.SetRecoveryPose(start.p, Quaternion.LookRotation(start.forward));
        car.ResetCar();
        yield return new WaitForSeconds(.7f);
        int revision = car.ResetRevision, airborne = 0, frames = 0;
        var times = new double[240000];
        float offset = 0, peakSpeed = 0;
        var input = InputSystem.settings;
        int collections = GC.CollectionCount(0);
        double began = Time.realtimeSinceStartupAsDouble;
        int nextCapture = 130;
        while (Time.realtimeSinceStartupAsDouble - began < goal/12+30 && path[index].distance < goal)
        {
            Vector3 p = car.Body.position;
            while (index < path.Count-1 && (path[index + 1].p - p).sqrMagnitude < (path[index].p - p).sqrMagnitude) index++;
            var aim = car.transform.InverseTransformPoint(path[(index + 11) % (path.Count-1)].p);
            float steer = Mathf.Clamp(9.2f * aim.x / Mathf.Max(1, aim.sqrMagnitude), -1, 1);
            float stick = Mathf.Sign(steer) * Mathf.Lerp(input.defaultDeadzoneMin, input.defaultDeadzoneMax, Mathf.Abs(steer));
            InputSystem.QueueStateEvent(pad, new GamepadState
            {
                leftStick = new Vector2(stick, 0),
                rightTrigger = Mathf.Clamp01((57 - car.ForwardSpeedKmh) * .25f),
                leftTrigger = Mathf.Clamp01((car.ForwardSpeedKmh - 59) * .1f)
            });
            offset = Mathf.Max(offset, Mathf.Abs(Vector3.Dot(p - path[index].p, path[index].right)));
            peakSpeed = Mathf.Max(peakSpeed, car.ForwardSpeedKmh);
            if (car.GroundedFraction == 0) airborne++;
            if (captures && nextCapture <= 210 && path[index].distance >= nextCapture)
            {
                ScreenCapture.CaptureScreenshot("Approach" + nextCapture + ".png");
                nextCapture += 10;
            }
            if (path[index].distance >= nextMarker || offset > 5 || revision != car.ResetRevision)
            {
                Log($"At {path[index].distance:F0}m after {Time.realtimeSinceStartupAsDouble-began:F1}s: position {p}, speed {car.ForwardSpeedKmh:F1}, max offset {offset:F2}, pad active {Gamepad.current==pad && pad.enabled}, steer {pad.leftStick.x.ReadValue():F2}, throttle {pad.rightTrigger.ReadValue():F2}, resets {car.ResetRevision-revision}");
                nextMarker += 250;
            }
            if (offset > 5 || revision != car.ResetRevision) break;
            yield return null;
            if (frames < times.Length) times[frames++] = Time.unscaledDeltaTime * 1000;
        }
        InputSystem.QueueStateEvent(pad, new GamepadState());
        float distance = path[index].distance - start.distance;
        double fps = frames / (Time.realtimeSinceStartupAsDouble - began);
        collections = GC.CollectionCount(0) - collections;
        Array.Resize(ref times, frames);
        Array.Sort(times);
        Check(distance >= goal && offset < 3 && airborne == 0 && revision == car.ResetRevision,
            $"Gamepad coastal drive: {distance:F0}m, peak {peakSpeed:F1} km/h, max offset {offset:F2}m, airborne {airborne}, {fps:F1} fps, {Distribution(times)}, collections {collections}");
    }

    private static string Distribution(double[] times)
    {
        int n = times.Length;
        if (n == 0) return "no frames";
        int late = times.Count(t => t > 1000.0 / 120);
        return $"median/p95/p99/max {times[n / 2]:F2}/{times[n * 95 / 100]:F2}/{times[n * 99 / 100]:F2}/{times[^1]:F2}ms, over 120 Hz budget {late}/{n}";
    }

    private void Move(float x, float z)
    {
        var p=Island.Point(x,z);
        var s = world.island.roads.SelectMany(r=>r.path).OrderBy(a =>
            (a.p.x-p.x)*(a.p.x-p.x)+(a.p.z-p.z)*(a.p.z-p.z)).First();
        car.SetRecoveryPose(s.p, Quaternion.LookRotation(s.forward));
        car.ResetCar();
    }

    private IEnumerator Sample(string title, int frames, float driveSeconds = 0)
    {
        bool drive = driveSeconds > 0;
        using var draws = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Draw Calls Count");
        using var tris = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Triangles Count");
        using var gc = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame");
        using var stream = ProfilerRecorder.StartNew(ProfilerCategory.Scripts, "Island.Stream");
        using var vegetation = ProfilerRecorder.StartNew(ProfilerCategory.Scripts, "Island.Vegetation");
        using var upload = ProfilerRecorder.StartNew(ProfilerCategory.Scripts, "Island.TerrainUpload");
        var times = new double[frames];
        double gpu = 0, cpu = 0, calls = 0, triangles = 0, bytes = 0, peak = 0, forest = 0, terrain = 0;
        int samples = 0, airborne = 0;
        if (!drive) yield return new WaitForSeconds(.6f);
        else { yield return null; yield return null; }
        double end = Time.timeAsDouble + driveSeconds;
        int collections = GC.CollectionCount(0);
        for (int i = 0; i < frames; i++)
        {
            FrameTimingManager.CaptureFrameTimings();
            yield return null;
            times[i] = Time.unscaledDeltaTime * 1000;
            if (car.GroundedFraction == 0) airborne++;
            if (FrameTimingManager.GetLatestTimings(1, timing) > 0 && timing[0].gpuFrameTime > 0)
            {
                samples++; gpu += timing[0].gpuFrameTime; cpu += timing[0].cpuMainThreadFrameTime;
            }
            if (draws.Valid) calls += draws.LastValue;
            if (tris.Valid) triangles += tris.LastValue;
            if (gc.Valid) bytes += gc.LastValue;
            if (stream.Valid) peak = Math.Max(peak, stream.LastValue);
            if (vegetation.Valid) forest += vegetation.LastValue;
            if (upload.Valid) terrain = Math.Max(terrain, upload.LastValue);
            if (drive && Time.timeAsDouble >= end) frames = i + 1;
        }
        collections = GC.CollectionCount(0) - collections;
        Array.Resize(ref times, frames);
        Array.Sort(times);
        var result = $"{title}: {1000 / times.Average():F1} fps, {Distribution(times)}, collections {collections}";
        if (samples > 0) result += $", main/GPU {cpu / samples:F2}/{gpu / samples:F2}ms";
        if (draws.Valid && tris.Valid) result += $", draws {calls / frames:F0}, tris {triangles / frames:F0}";
        if (gc.Valid) result += $", GC {bytes / frames:F0} B/frame";
        if (stream.Valid && upload.Valid) result += $", stream/upload peak {peak / 1e6:F3}/{terrain / 1e6:F3}ms";
        if (vegetation.Valid) result += $", vegetation {forest / frames / 1e6:F3}ms";
        Log(result + $", {world.SubmittedTrees} plants, {world.HiddenTrees} occluded, {world.SubmittedGrass} grass instances, Unity allocated {UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong() / 1048576}MiB, airborne {airborne}");
        if (drive) Check(airborne == 0, "High-speed wheel support");
        if (captures) ScreenCapture.CaptureScreenshot(title + ".png");
        yield return null; yield return null;
    }
#if UNITY_EDITOR
    public static void Build()
    {
        // Limit the disposable project's build callbacks to the two scenes under test.
        string[] scenes = {"Assets/Scenes/Main menu.unity","Assets/Scenes/Free Roam.unity"};
        UnityEditor.EditorBuildSettings.scenes = scenes.Select(s => new UnityEditor.EditorBuildSettingsScene(s,true)).ToArray();
        UnityEditor.PlayerSettings.companyName="HorizonValidation";
        UnityEditor.PlayerSettings.productName="IslandQA";
        UnityEditor.PlayerSettings.enableFrameTimingStats=true;
        UnityEditor.PlayerSettings.SetScriptingBackend(UnityEditor.Build.NamedBuildTarget.Standalone,UnityEditor.ScriptingImplementation.Mono2x);
        var report=UnityEditor.BuildPipeline.BuildPlayer(new UnityEditor.BuildPlayerOptions {
            scenes=scenes,
            target=UnityEditor.BuildTarget.StandaloneWindows64,
            options=Environment.GetCommandLineArgs().Contains("--development") ? UnityEditor.BuildOptions.Development:0,
            locationPathName="IslandPlayer/Island.exe" });
        UnityEditor.EditorApplication.Exit(report.summary.result==UnityEditor.Build.Reporting.BuildResult.Succeeded ? 0:1);
    }
#endif
}

// Compiled only in the disposable QA project. Inspect the generated instances
// directly so a regression at the back of the island is covered too.
public sealed partial class FreeRoamWorld
{
    internal bool CheckMeadows(out int count)
    {
        count=0;
        foreach(var cell in meadows)
            foreach(var (matrix,form) in cell.tufts)
            {
                Vector3 p=matrix.GetColumn(3);
                if(!grasses[form].mesh || island.clearance[Island.Index(p.x,p.z)]<2.2f ||
                    Mathf.Abs(island.Ground(p.x,p.z)-p.y-.069f)>.001f) return false;
                count++;
            }
        return count>10000 && island.occlusion.Any(value=>value>64);
    }

    internal bool CheckPlanting(out string report)
    {
        int trees = 0, scrub = 0, rocks = 0, coastal = 0, errors = 0;
        float steepTree = 0, steepStone = 0, steepScrub = 0;
        foreach (var grove in groves)
            foreach (var plant in grove.trees)
            {
                bool low = plant.species == 3;
                var p = plant.root;
                float radius = plant.height * (low ? .82f : .19f);
                float grade = island.SteepestGrade(p.x,p.z,radius);
                if (grade > (low ? .60f : .50f) || !ClearOfStones(p,radius)) errors++;
                if (low) { scrub++; steepScrub = Mathf.Max(steepScrub,grade); }
                else { trees++; steepTree = Mathf.Max(steepTree,grade); }
            }
        foreach (var (p,size) in stones)
        {
            float grade = island.SteepestGrade(p.x,p.z,size);
            if (grade > .4f || Mathf.Abs(p.y-island.Ground(p.x,p.z)) > .01f) errors++;
            steepStone = Mathf.Max(steepStone,grade);
            if (p.y < 0) coastal++; else rocks++;
        }
        if(!treeMaterial.shader.isSupported || !treeMaterial.enableInstancing ||
            !treeMaterial.GetTexture("_Sprig") || !cherrySprig || !RenderSettings.sun) errors++;
        if(blossom.GetFloat("_Cherry")!=1 || this.scrub.shader!=treeMaterial.shader) errors++;
        var detail=new string[ModelCount];
        for(int species=0;species<ModelCount;species++)
        {
            var a=models[species,0].mesh; var b=models[species,1].mesh; var c=models[species,2].mesh;
            if(a.GetIndexCount(0)<=b.GetIndexCount(0) || b.GetIndexCount(0)<=c.GetIndexCount(0) ||
                Mathf.Abs(a.bounds.max.y-c.bounds.max.y)>.2f) errors++;
            detail[species]=$"{a.GetIndexCount(0)/3}/{b.GetIndexCount(0)/3}/{c.GetIndexCount(0)/3}";
        }
        float Angle(float grade) => Mathf.Atan(grade)*Mathf.Rad2Deg;
        report = $"Tree LOD triangles ({string.Join(", ",detail)}), {trees} trees (max {Angle(steepTree):F1} deg), {scrub} shrubs (max {Angle(steepScrub):F1} deg), {rocks} road and {coastal} shelf rocks (max {Angle(steepStone):F1} deg), {errors} violations";
        return errors == 0 && trees > 0 && scrub > 0 && rocks > 0 && coastal > 0;
    }
}
