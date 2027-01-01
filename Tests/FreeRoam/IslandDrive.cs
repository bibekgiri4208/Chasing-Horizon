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
using ChasingHorizon.Drag;

public sealed class IslandDrive : MonoBehaviour
{
    private FreeRoamWorld world;
    private ArcadeCarController car;
    private readonly FrameTiming[] timing = new FrameTiming[1];
    private bool failed;
    private bool captures;
    private bool testAudio;
    private bool measuring;
    private void LateUpdate() { if (testAudio) AudioListener.volume = measuring ? EngineMeter.TestGain : 0; }
    private static void Log(string s) => File.AppendAllText("Results.txt", s + "\n");
    private void Check(bool ok, string text) { Log((ok ? "PASS " : "FAIL ") + text); failed |= !ok; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Run()
    {
        var args=Environment.GetCommandLineArgs();
        if (!args.Contains("--drive") && !args.Contains("--editor-drive")) return;
        var go = new GameObject("Drive validation");
        DontDestroyOnLoad(go);
        go.AddComponent<IslandDrive>();
    }

    private IEnumerator Start()
    {
        File.WriteAllText("Results.txt", SystemInfo.graphicsDeviceName + " / " + SystemInfo.processorType + "\n");
#if UNITY_EDITOR
        if(Environment.GetCommandLineArgs().Contains("--editor-drive"))
        {
            yield return EditorSamples();
            UnityEditor.EditorApplication.Exit(failed ? 1 : 0);
            yield break;
        }
#endif
        bool architecture=Environment.GetCommandLineArgs().Contains("--architecture");
        captures = architecture || Environment.GetCommandLineArgs().Contains("--captures");
        testAudio = Environment.GetCommandLineArgs().Contains("--audio");
        Log($"Screenshots enabled: {captures}");
        Application.runInBackground = true;
        // Keep virtual input devices active when the validation window loses focus.
        InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
        // A live controller can otherwise move the car before the idle sample
        // or take over from the scripted keyboard during the driving checks.
        foreach (var device in InputSystem.devices)
            if (device is Keyboard or Gamepad) InputSystem.DisableDevice(device, keepSendingEvents: true);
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
        void RetainMeshes(UnityEngine.SceneManagement.Scene scene,UnityEngine.SceneManagement.LoadSceneMode mode)
        {
            var island=FindAnyObjectByType<FreeRoamWorld>();
            if(island) island.retainHarbourMeshes=true;
        }
        if(architecture) UnityEngine.SceneManagement.SceneManager.sceneLoaded+=RetainMeshes;
        double start = Time.realtimeSinceStartupAsDouble;
        choice.onClick.Invoke();
        while (!(world = FindAnyObjectByType<FreeRoamWorld>()) || !world.Ready || TrackSceneLoader.IsLoading) yield return null;
        Log($"Menu to ready {Time.realtimeSinceStartupAsDouble - start:F2}s");
        car = FindAnyObjectByType<ArcadeCarController>();
        if (testAudio) yield return CheckIdleAudio(GarageChoice.Selected);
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
        if(Environment.GetCommandLineArgs().Contains("--markings"))
        {
            yield return CheckSpeedView(chase);
            yield return ShiftDrive();
            yield return RoadMarkings(chase);
            MenuSettings.Step(MenuSettings.Option.Overall,1);
            yield return RoadMarkings(chase);
            Application.Quit(failed ? 1 : 0);
            yield break;
        }
        if(architecture)
        {
            UnityEngine.SceneManagement.SceneManager.sceneLoaded-=RetainMeshes;
            yield return Architecture(chase);
            Application.Quit(failed ? 1 : 0);
            yield break;
        }
        if (Environment.GetCommandLineArgs().Contains("--lighting"))
        {
            yield return LightingBenchmark();
            Application.Quit(failed ? 1 : 0);
            yield break;
        }
        var cameraData = Camera.main.GetUniversalAdditionalCameraData();
        Check(cameraData.antialiasing == AntialiasingMode.TemporalAntiAliasing &&
            cameraData.taaSettings.quality == TemporalAAQuality.High && cameraData.taaSettings.jitterScale>=.85f &&
            cameraData.taaSettings.baseBlendFactor <= .8f && cameraData.taaSettings.contrastAdaptiveSharpening >= .5f,
            "Free Roam TAA uses reduced history and sharpening at native scale");
        Log($"{Screen.width}x{Screen.height} scale {pipeline.renderScale}, {MenuSettings.Value(MenuSettings.Option.AA)}, high, development={Debug.isDebugBuild}");
        if (Environment.GetCommandLineArgs().Contains("--water"))
        {
            Check(world.CheckPlanting(out string planting), planting);
            yield return CheckShore(chase);
            yield return WaterTests();
            yield return CheckSeabed(chase);
            Application.Quit(failed ? 1 : 0);
            yield break;
        }
        yield return Sample("Harbour", 180);
        Check(world.rockRelief && world.rockRelief.mipmapCount>1 && world.rockRelief.anisoLevel>=8 &&
            world.cherrySprig.anisoLevel>=4,"Anisotropic mip filtering on rock relief and blossoms");
        var air=world.GetComponent<AlpineAtmosphere>();
        Check(RenderSettings.skybox && RenderSettings.skybox.name=="Pass Sky","Original Pass Sky and clouds");
        Check(air.IsIsland && air.localFogDensity>0 && air.sunShadows && !air.lightweightMist &&
            air.shaftStrength>=.8f && air.raySteps>=24 &&
            world.roadShader.isSupported && world.waterShader.isSupported,"Island road, sea and shadowed volumetric air");
        var ao=VolumeManager.instance.stack.GetComponent<ScreenSpaceAmbientOcclusionVolumeOverride>();
        var colorGrade=VolumeManager.instance.stack.GetComponent<ColorAdjustments>();
        Check(ao.IsActive() && ao.mode==ScreenSpaceAmbientOcclusionMode.SSAO && !ao.afterOpaque && ao.downsample &&
            ao.depthSource==ScreenSpaceAmbientOcclusionDepthSource.DepthNormals &&
            ao.blurQuality==ScreenSpaceAmbientOcclusionBlurQuality.High && ao.directLightingStrength<.2f &&
            ao.intensity>.5f && ao.radius>.4f && ao.falloffDistance==63,
            $"Depth-normal SSAO before toon shading: intensity {ao.intensity:F2}, radius {ao.radius:F2}");
        var bloom=VolumeManager.instance.stack.GetComponent<Bloom>();
        Check(bloom.IsActive() && bloom.intensity.value<.1f && bloom.threshold.value>1 &&
            colorGrade.contrast.value is >0 and <10 && Mathf.Abs(colorGrade.saturation.value)<=3 &&
            Mathf.Abs(colorGrade.postExposure.value)<.1f,"Subtle bloom and balanced island grade");
        var layers=world.GetComponentsInChildren<MeshRenderer>().Where(r=>r.sharedMaterial.shader==world.horizonShader).ToArray();
        Check(world.horizonShader.isSupported && layers.Length==3 && layers.All(r=>
            !r.GetComponent<Collider>() && r.bounds.min.y<0 && r.bounds.max.y>40 &&
            r.bounds.size.x>2400 && r.bounds.size.z>2400),"Three depth-writing offshore layers, submerged bases and no collisions");
        Check(layers.All(r=>r.sharedMaterial.GetTexture("_Canopy").mipmapCount>=8 &&
            r.sharedMaterial.GetTexture("_RockRelief")==world.rockRelief),"Filtered canopy and cliff relief on offshore islands");
        var irradiance=world.GetComponentsInChildren<MeshRenderer>().First(r=>r.sharedMaterial.shader==world.roadShader)
            .sharedMaterial.GetTexture("_GroundLight");
        Check(irradiance && irradiance.width==Island.N && irradiance.height==Island.N,"Road receives diffuse bounce field");
        Check(world.CheckPlanting(out string placement), placement);
        Check(world.CheckVisibility(out int hidden),$"Ridge visibility: {hidden} hidden batches, unobstructed close views");
        bool rooted=world.CheckMeadows(out int grass);
        Check(SystemInfo.supportsInstancing && world.grassMaterial.enableInstancing &&
            world.grassMaterial.shader.isSupported && world.groundShader.isSupported && rooted,
            $"Instanced meadow meshes: {grass} rooted tufts, terrain occlusion");
        var keyLight=RenderSettings.sun;
        Check(keyLight && keyLight.color.r>keyLight.color.b && RenderSettings.ambientSkyColor.b>RenderSettings.ambientSkyColor.r &&
            keyLight.shadows==LightShadows.Soft && pipeline.supportsSoftShadows &&
            keyLight.GetUniversalAdditionalLightData().softShadowQuality==SoftShadowQuality.High &&
            pipeline.mainLightShadowmapResolution==3072 && pipeline.shadowCascadeCount==4 &&
            Mathf.Approximately(pipeline.cascade4Split.x*pipeline.shadowDistance,7.5f),
            "Warm sun, cool sky and four soft 1536px shadow cascades on High");
        CheckNetwork();
        int probes = 0, miss = 0, clipping = 0, obstructions = 0;
        float wheelPitchStep=0,steepestTrack=0;
        var disabled = world.GetComponentsInChildren<MeshCollider>().Where(c => !c.enabled && c.sharedMesh).ToArray();
        foreach (var c in disabled) c.enabled = true;
        var boxes = world.GetComponentsInChildren<BoxCollider>().Where(c => !c.enabled).ToArray();
        foreach (var c in boxes) c.enabled = true;
        Physics.SyncTransforms();
        int lamps=0, floating=0;
        float lampClearance=float.PositiveInfinity;
        foreach(var box in world.GetComponentsInChildren<BoxCollider>())
        {
            if(box.name!="Town streetlamp") continue;
            var p=box.bounds.center;
            lamps++;
            if(Mathf.Abs(world.island.Ground(p.x,p.z)-box.bounds.min.y-.2f)>.01f) floating++;
            foreach(var route in world.island.roads)
            foreach(var sample in route.path)
            {
                p.y=sample.p.y;
                lampClearance=Mathf.Min(lampClearance,Vector3.Distance(p,sample.p)-route.half-.33f);
            }
        }
        Check(lamps>15 && floating==0 && lampClearance>1,$"{lamps} town lamps, {floating} ungrounded, minimum {lampClearance:F2} m from road edge");
        CheckTown();
        int pierErrors=0;
        foreach(int v in new[]{589,655,720})
            for(int u=379;u<=434;u++)
                if(!Physics.Raycast(Island.Point(u,v,6),Vector3.down,out var surface,6) ||
                    surface.collider.name!="Pier deck") pierErrors++;
        Check(pierErrors==0,$"Pier centre lines: {pierErrors} missing or obstructed samples");
        foreach(int v in new[]{589,655,720})
        {
            int misses=0;
            for(float u=378.25f;u<434;u+=.125f)
            for(int s=-1;s<=1;s+=2)
            {
                var ray=Island.Point(u,v,6)+Vector3.forward*(s*.62f);
                if(!Physics.Raycast(ray,Vector3.down,out var hit,6) || hit.collider.name!="Pier deck" ||
                    hit.normal.y<.99f || hit.collider.GetComponent<TireEffectSurface>().surface!=TireEffectSurface.Kind.Road)
                    misses++;
            }
            Check(misses==0,$"Pier {v}: {misses} wheel lane defects");
        }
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
        var entry=Island.Point(441,667);
        car.SetRecoveryPose(entry,Quaternion.LookRotation(Vector3.right));
        car.ResetCar();
        yield return new WaitForSeconds(.65f);
        car.Body.linearVelocity=Vector3.right*6;
        float endTime=Time.time+3;
        while(car.Body.position.x-entry.x<11 && Time.time<endTime) yield return new WaitForFixedUpdate();
        Check(car.Body.position.x-entry.x>=11 && car.GroundedFraction==1 &&
            Physics.Raycast(car.Body.position+Vector3.forward*2+Vector3.up*3,Vector3.down,out var parkingHit,6,
                Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore) &&
            parkingHit.collider.name=="Harbour parking",
            $"Harbour car park arrival: {car.Body.position.x-entry.x:F1} m, support {car.GroundedFraction:P0}");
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
        InputSystem.QueueStateEvent(pad, new GamepadState { leftTrigger = 1 });
        yield return new WaitForSeconds(.1f);
        Check(car.IsBraking && car.Gear > 0 && car.ForwardSpeedKmh > 0, "Brake before selecting reverse");
        yield return new WaitForSeconds(1.9f);
        Check(car.Gear == -1 && car.ForwardSpeedKmh < -2, $"Reverse {car.ForwardSpeedKmh:F1} km/h");
        InputSystem.QueueStateEvent(pad, new GamepadState { rightTrigger = 1 });
        yield return new WaitForSeconds(1.35f);
        Check(car.Gear == 1 && car.ForwardSpeedKmh > 4, $"Forward after reverse {car.ForwardSpeedKmh:F1} km/h");
        int revision = car.ResetRevision;
        InputSystem.QueueStateEvent(pad, new GamepadState().WithButton(GamepadButton.Select));
        yield return null; yield return null;
        Check(car.ResetRevision > revision, "Gamepad recovery");
        Check(car.Gear == 1 && car.EngineRpm == car.FreeRoam.Powertrain.Spec.idle &&
            car.FreeRoam.Powertrain.Spec.Boost == 0 && !car.IsShifting, "Recovery clears boost, gear and shift state");
        InputSystem.QueueStateEvent(pad, new GamepadState().WithButton(GamepadButton.North));
        yield return null; yield return null;
        Check(chase.IsFreeLooking, "Gamepad free look");
        InputSystem.QueueStateEvent(pad, new GamepadState());
        chase.SetFreeLook(false);
        yield return Slide(pad);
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
        Check(world.GrassCasters>0 && world.GrassCasters<world.SubmittedGrass,
            $"Local grass shadows: {world.GrassCasters}/{world.SubmittedGrass} tufts");
        var thicket = world.BushForDrive();
        car.SetRecoveryPose(thicket, Quaternion.Euler(0, 35, 0));
        car.ResetCar();
        yield return new WaitForSeconds(.8f);
        Check(car.GroundedFraction == 1 && world.SubmittedGrass > 0, $"Bush drive at {thicket}, grass {world.SubmittedGrass}");
        if (captures) ScreenCapture.CaptureScreenshot("BushChase.png");
        yield return null;
        chase.SetFirstPerson(true);
        yield return new WaitForSeconds(.35f);
        if (captures) ScreenCapture.CaptureScreenshot("BushCockpit.png");
        yield return null;
        chase.SetFirstPerson(false);
        if (captures)
        {
            MenuSettings.Step(MenuSettings.Option.Overall, 1);
            yield return new WaitForSeconds(.4f);
            Check(MenuSettings.Value(MenuSettings.Option.Overall) == "Ultra" && pipeline.renderScale == 1.1f &&
                cameraData.taaSettings.baseBlendFactor <= .8f && cameraData.taaSettings.quality==TemporalAAQuality.VeryHigh &&
                pipeline.mainLightShadowmapResolution==4096, "Ultra 110% Free Roam TAA and 4K shadow atlas");
            ScreenCapture.CaptureScreenshot("BushUltra.png");
            yield return null;
            MenuSettings.Step(MenuSettings.Option.Overall, -1);
        }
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
                ("Skerries",new Vector3(-751,8,-395),new Vector3(-993,13,-474)),
                ("Pier",Island.Point(428,655,5.6f),Island.Point(396,655,1.8f)),
                ("Wharf",Island.Point(404,638,7),Island.Point(392,655,1)),
                ("Town",Island.Point(391,691,92),Island.Point(487,608,3)),
                ("FishMarket",Island.Point(440,654,6.3f),Island.Point(447,638,7)),
                ("Shops",Island.Point(453,617,6.1f),Island.Point(461,601,6.7f)),
                ("ClockSquare",Island.Point(489,640,7),Island.Point(501,621,10)),
                ("CarPark",Island.Point(440,667,7.8f),Island.Point(455,667,5)),
                ("Gardens",Island.Point(449,718,6.4f),Island.Point(457,734,6.8f)),
                ("Farm",Island.Point(557,684,19),Island.Point(537,710,7)),
                ("Fields",Island.Point(551,667,17),Island.Point(529,645,6)),
                ("HighStreet",Island.Point(490,615,6.6f),Island.Point(488,574,7)),
                ("PassShops",Island.Point(553,504,7),Island.Point(533,498,6)),
                ("Verge",Island.Point(488.6f,604,5.35f),Island.Point(487.2f,600,3.9f)),
                ("Junction",Island.Point(492,630,14),Island.Point(490,619))})
            {
                // Sign streaming follows the vehicle, even with the chase camera off.
                if(label=="PassShops") Move(567,504);
                if(label=="Verge") Move(441,680);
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
        yield return new WaitForSeconds(4.5f);
        InputSystem.QueueStateEvent(pad,new GamepadState());
        Check(car.ResetRevision==revision && car.Body.position.z>sand.z+6 && car.GroundedFraction>=.5f,
            $"Drive off road, {car.Body.position.z-sand.z:F1}m across sand, resets {car.ResetRevision-revision}");
        car.Body.position=Island.Point(733,124,-.7f);
        yield return new WaitForSeconds(.65f);
        Check(car.ResetRevision==revision && car.Body.position.y<0,"No forced reset in shallows");
        // A moving, sloped sample with real suspension and tyres, separate
        // from the road-wide geometric checks and the coastal benchmark.
        yield return HillDrive(pad, 80);
        yield return HillDrive(pad, 400);
        yield return CameraJump();
        yield return DriveBend(pad);
        Move(367,241);
        while (MenuSettings.Value(MenuSettings.Option.Overall) != "Low") MenuSettings.Step(MenuSettings.Option.Overall, -1);
        yield return Sample("LowCape", 200);
        Check(world.GrassCasters==0 && pipeline.shadowCascadeCount==1 && air.localFogDensity==0 &&
            !VolumeManager.instance.stack.GetComponent<ScreenSpaceAmbientOcclusionVolumeOverride>().IsActive(),
            "Low skips grass shadows, local fog and SSAO");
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
                var expected = vehicle switch
                {
                    GarageCar.RedCoupe or GarageCar.Skyline => "TwinTurboSix",
                    GarageCar.Syclone => "SuperchargedHemi",
                    GarageCar.BmwM3 or GarageCar.Roadster => "CrossPlaneV8",
                    GarageCar.LancerEvo or GarageCar.Peugeot => "TurboFour",
                    GarageCar.DodgeViper => "CommonPinV10",
                    GarageCar.Tofu86 => "Blacktop",
                    GarageCar.Porsche911 => "FlatSix",
                    _ => throw new ArgumentOutOfRangeException()
                };
                var audio = car.GetComponentInChildren<DragEngineAudio>();
                float idle = car.EngineRpm;
                Check(car.FreeRoam && audio && audio.SelectedModel == expected && !car.GetComponent<CarEngineAudio>().enabled &&
                    idle == car.FreeRoam.Powertrain.Spec.idle, $"{vehicle} {expected} idle {idle:F0}");
                if (testAudio && expected is "TwinTurboSix" or "TurboFour")
                {
                    string profile = expected == "TwinTurboSix" ? "RB26DETT" : "4G63T";
                    Check(audio.ActiveProfile == profile && FindObjectsByType<DragEngineAudio>().Length == 1,
                        $"{vehicle} active synthesizer: {audio.ActiveProfile}, expected {profile}");
                }
                Check(world.CheckClearance(), $"{vehicle} vegetation clears body, underfloor and cockpit");
                if (testAudio) yield return CheckIdleAudio(vehicle);
                yield return Handling(vehicle, keyboard, pad);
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

    private IEnumerator Handling(GarageCar vehicle, Keyboard keyboard, Gamepad pad)
    {
        // A factory-geared launch needs a longer straight than the harbour.
        // Keep the same flat surface for acceleration, turning and drifting.
        var padSurface = new GameObject("Driving test");
        var origin = Island.Start + Vector3.up * 80;
        padSurface.transform.position = origin - Vector3.up * .5f + Vector3.forward * 220;
        padSurface.AddComponent<BoxCollider>().size = new Vector3(320, 1, 760);
        padSurface.AddComponent<TireEffectSurface>().surface = TireEffectSurface.Kind.Road;
        car.SetRecoveryPose(origin - Vector3.forward * 70, Quaternion.identity);
        car.ResetCar();
        yield return new WaitForSeconds(.55f);
        var tick = new WaitForFixedUpdate();
        float start = Time.fixedTime, support = 1, peak = 0, rise = 0;
        float height = car.Body.position.y, first = 0, second = 0, fourth = 0;
        float intoSecond = 0, intoThird = 0, lastShift = 0;
        float previousSpeed = car.Body.linearVelocity.z, previousAccel = 0, maxStep = 0;
        float beforeCut = 0, duringCut = float.MaxValue, afterCut = 0;
        float previousRpm = car.EngineRpm, plateau = 0, longestPlateau = 0, openingRpm = 0;
        float renderedError = 0, shiftRelease = 0;
        float firstShift = 0, cutSeconds = 0, shiftSeconds = 0;
        bool twinTurbo = vehicle is GarageCar.RedCoupe or GarageCar.Skyline;
        bool turbo = twinTurbo || vehicle is GarageCar.LancerEvo or GarageCar.Peugeot;
        int flashes = 0;
        bool lit = false, matched = true;
        MeshRenderer pilot = null;
        AudioSource ignition = null;
        if (testAudio) BeginAudio(captures);
        InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W));
        while (Time.fixedTime - start < 20)
        {
            yield return tick;
            float elapsed = Time.fixedTime - start;
            if (!pilot)
            {
                var packet = car.transform.Find("Exhaust flame packet 1");
                if (packet)
                {
                    pilot = packet.GetComponent<MeshRenderer>();
                    ignition = car.transform.Find("Exhaust afterfire")?.GetComponent<AudioSource>();
                }
            }
            if (pilot && pilot.enabled && !lit)
            {
                flashes++;
                matched &= car.IsShifting && car.Gear == flashes + 1 && ignition && ignition.clip &&
                    ignition.clip.name == "Afterfire Shift" && (!testAudio || ignition.isPlaying);
            }
            lit = pilot && pilot.enabled;
            if (car.Gear == 2 && intoSecond == 0) intoSecond = car.ForwardSpeedKmh;
            if (car.Gear == 3 && intoThird == 0) intoThird = car.ForwardSpeedKmh;
            if (car.IsShifting) lastShift = elapsed;
            if (car.IsShifting)
            {
                if (testAudio) shiftRelease = Mathf.Max(shiftRelease, engine.RenderedTurboRelease);
                if (twinTurbo && car.Gear == 2)
                {
                    if (shiftSeconds == 0) firstShift = car.EngineRpm;
                    shiftSeconds += Time.fixedDeltaTime;
                    if (car.FreeRoam.Powertrain.SoundThrottle < .001f) cutSeconds += Time.fixedDeltaTime;
                }
            }
            if (elapsed <= 1) first = car.ForwardSpeedKmh;
            if (elapsed <= 2) second = car.ForwardSpeedKmh;
            if (elapsed <= 4) fourth = car.ForwardSpeedKmh;
            // Measure the actual speed gain per physics tick, before the
            // smoothing used for the camera and body animation.
            float dt = Time.fixedDeltaTime;
            float speed = car.Body.linearVelocity.z;
            float accel = (speed - previousSpeed) / dt;
            float step = Mathf.Abs(accel - previousAccel);
            maxStep = Mathf.Max(maxStep, step);
            if (car.Gear == 1) beforeCut = accel;
            else if (car.Gear == 2 && car.IsShifting) duringCut = Mathf.Min(duringCut, accel);
            else if (car.Gear == 2 && elapsed > lastShift + .3f) afterCut = Mathf.Max(afterCut, accel);
            previousSpeed = speed;
            previousAccel = accel;
            if (elapsed <= .5f) openingRpm = car.EngineRpm;
            if (elapsed > .25f && elapsed < 1.6f)
            {
                plateau = car.EngineRpm - previousRpm < 250 * dt ? plateau + dt : 0;
                longestPlateau = Mathf.Max(longestPlateau, plateau);
                if (testAudio) renderedError = Mathf.Max(renderedError, Mathf.Abs(engine.RenderedRpm - car.EngineRpm));
            }
            previousRpm = car.EngineRpm;
            peak = Mathf.Max(peak, car.LocalAcceleration.z);
            support = Mathf.Min(support, car.GroundedFraction);
            rise = Mathf.Max(rise, car.Body.position.y - height);
            // Give the compressors time to recover before the lift-off check.
            if (car.ForwardSpeedKmh >= 165 && elapsed > lastShift + 1) break;
        }
        Check(first > 4 && first < 16 && second > 12 && second < 32 && fourth > 30 &&
            fourth < 63 && peak < 4.6f && support == 1 && rise < .05f,
            $"{vehicle} W launch 1/2/4s: {first:F1}/{second:F1}/{fourth:F1} km/h, " +
            $"peak {peak:F2} m/s^2, min support {support:P0}, rise {rise:F3}m");
        var spec = DragRace.FactoryDrive(vehicle);
        float shiftRpm = spec.redline * (spec.IsTwinTurboSix ? .95f : .9f);
        float expectedSpeed(int gear) => shiftRpm * 2 * Mathf.PI * spec.tyreRadius * .06f /
            (spec.ratios[gear - 1] * spec.finalDrive);
        Check(Mathf.Abs(intoSecond - expectedSpeed(1)) < 1 && Mathf.Abs(intoThird - expectedSpeed(2)) < 1,
            $"{vehicle} full-throttle shifts: 1-2 at {intoSecond:F1}, 2-3 at {intoThird:F1} km/h");
        Check(car.ForwardSpeedKmh >= 165 && car.DriveAcceleration > 0 &&
            Mathf.Abs(car.TopSpeedKmh - expectedSpeed(spec.ratios.Length) * spec.redline / shiftRpm) < .1f,
            $"{vehicle} still accelerating at {car.ForwardSpeedKmh:F1} km/h in gear {car.Gear}, " +
            $"top-gear redline {car.TopSpeedKmh:F1} km/h");
        Check(maxStep < 1 && duringCut > 0 && duringCut < .72f*Mathf.Min(beforeCut,afterCut),
            $"{vehicle} first shift acceleration {beforeCut:F2}/{duringCut:F2}/{afterCut:F2} m/s^2, max step {maxStep:F3}");
        if (twinTurbo)
            Check(Mathf.Abs(firstShift - 7600) < 100 && Mathf.Abs(shiftSeconds - .27f) < .021f &&
                Mathf.Abs(cutSeconds - .27f * .72f) < .021f,
                $"{vehicle} bench upshift at {firstShift:F0} RPM, {cutSeconds:F3}s throttle cut in {shiftSeconds:F3}s");
        Check(openingRpm > car.FreeRoam.Powertrain.Spec.idle + 200 && longestPlateau < .1f && renderedError < 500,
            $"{vehicle} launch at 0.5s {openingRpm:F0} rpm, flat pitch {longestPlateau:F2}s, mixer lag {renderedError:F0} rpm");
        // Let any shift already in progress finish before releasing the pedal.
        while (car.IsShifting) yield return tick;
        float powered = testAudio ? meter.recentRms : 0;
        float beforeLift = car.EngineRpm;
        int gearAtLift = car.Gear;
        Check(matched && flashes == gearAtLift - 1 && flashes >= 2 && !lit,
            $"{vehicle} afterfire: {flashes} separate upshift flashes with matching shift audio");
        InputSystem.QueueStateEvent(keyboard, new KeyboardState());
        float liftStart = Time.time;
        bool liftFlash = false;
        while (Time.time - liftStart < .28f)
        {
            yield return null;
            if (pilot && pilot.enabled && ignition && ignition.clip && ignition.clip.name == "Afterfire Lift")
                liftFlash |= !testAudio || ignition.isPlaying;
        }
        Check(liftFlash && !pilot.enabled, $"{vehicle} afterfire: brief lift flash with separate overrun audio");
        float afterLift = car.EngineRpm;
        float level = testAudio ? meter.recentRms / Mathf.Max(powered, .00001f) : 1;
        var powertrain = car.FreeRoam.Powertrain;
        Check(car.Gear == gearAtLift && afterLift > beforeLift * .90f && car.DriveAcceleration < .1f &&
            powertrain.SoundThrottle < .06f && powertrain.SoundLoad < .05f &&
            level > .05f && (!testAudio || level < .9f), $"{vehicle} lift: gear {gearAtLift}->{car.Gear}, RPM {beforeLift:F0}->{afterLift:F0}, " +
            $"drive {car.DriveAcceleration:F2}, relative audio {level:P0}");
        if (testAudio && turbo)
        {
            // The short shift release ends by 195 ms. A boosted lift should
            // still be fluttering well beyond that point.
            float flutter = 0;
            float startCoast = Time.time;
            while (Time.time - startCoast < .28f)
            {
                flutter = Mathf.Max(flutter, engine.RenderedTurboRelease);
                yield return null;
            }
            Check(engine.flutter && shiftRelease > .01f && flutter > .01f,
                $"{vehicle} Shift + Flutter: shift {shiftRelease:F3}, lift at 280-560 ms {flutter:F3}");
            yield return new WaitForSeconds(.52f);
        }
        else
        {
            if (testAudio) Check(shiftRelease == 0 && engine.RenderedTurboRelease == 0,
                $"{vehicle} no turbo release on a non-turbo engine");
            yield return new WaitForSeconds(.8f);
        }
        Check(car.Gear == gearAtLift && car.EngineRpm < afterLift && car.EngineRpm > beforeLift * .75f &&
            powertrain.SoundThrottle < .12f,
            $"{vehicle} coast: gear {car.Gear}, RPM {car.EngineRpm:F0}");
        Check(pilot && !pilot.enabled && ignition && !ignition.isPlaying, $"{vehicle} afterfire clears on coast");
        if (testAudio) CheckAudio(vehicle, true);

        // Measure the actual path, since turning the nose alone can leave
        // the car sliding straight.
        foreach (int kmh in new[] { 100, 135 })
        {
            car.SetRecoveryPose(origin - Vector3.forward * 70, Quaternion.identity);
            car.ResetCar();
            yield return new WaitForSeconds(.6f);
            car.Body.linearVelocity = Vector3.forward * (kmh / 3.6f);
            yield return new WaitForSeconds(1.25f);
            // The gearbox has settled. Restore the small speed lost to coasting.
            car.Body.linearVelocity = Vector3.forward * (kmh / 3.6f);
            float sign = kmh == 100 ? 1 : -1;
            if (sign > 0) InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W, Key.D));
            else InputSystem.QueueStateEvent(pad, new GamepadState { leftStick = Vector2.left, rightTrigger = 1 });
            float travelAngle() => sign * Vector3.SignedAngle(Vector3.forward,
                Vector3.ProjectOnPlane(car.Body.linearVelocity, Vector3.up), Vector3.up);
            start = Time.fixedTime;
            float initial = 0, slip = 0;
            support = 1;
            int gear = car.Gear;
            while (Time.fixedTime - start < 1.25f)
            {
                yield return tick;
                if (Time.fixedTime - start <= .32f) initial = travelAngle();
                slip = Mathf.Max(slip, Mathf.Abs(car.SlipAngle));
                support = Mathf.Min(support, car.GroundedFraction);
            }
            float angle = travelAngle(), exit = car.SpeedKmh;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            InputSystem.QueueStateEvent(pad, new GamepadState());
            yield return new WaitForSeconds(.85f);
            Check(gear >= 2 && initial > 2.5f && angle > (kmh == 100 ? 31 : 23) && angle < 55 &&
                exit > kmh * .70f && slip < 14 && support == 1 && Mathf.Abs(car.SlipAngle) < 2,
                $"{vehicle} {kmh} turn gear {gear}, path at .32/1.25s {initial:F1}/{angle:F1} deg, " +
                $"exit {exit:F1} km/h, peak/end slip {slip:F1}/{car.SlipAngle:F1}, min support {support:P0}");
        }
        // Stop on the same flat road, measuring the actual progression from a
        // half trigger to a full emergency stop and the body's forward pitch.
        car.SetRecoveryPose(origin, Quaternion.identity);
        car.ResetCar();
        yield return new WaitForSeconds(.6f);
        car.Body.linearVelocity = Vector3.forward * (100 / 3.6f);
        yield return new WaitForSeconds(1.25f);
        car.Body.linearVelocity = Vector3.forward * (100 / 3.6f);
        float brakeStart = car.Body.position.z;
        InputSystem.QueueStateEvent(pad, new GamepadState { leftTrigger = .5f });
        yield return new WaitForSeconds(.45f);
        float partial = -car.LocalAcceleration.z;
        InputSystem.QueueStateEvent(pad, new GamepadState { leftTrigger = 1 });
        float full = 0, dive = 0;
        start = Time.fixedTime;
        support = 1;
        while (car.Body.linearVelocity.z > .2f && Time.fixedTime - start < 3)
        {
            yield return tick;
            full = Mathf.Max(full, -car.LocalAcceleration.z);
            float pitch = (Quaternion.Inverse(car.transform.rotation) * car.RenderedBodyRotation).eulerAngles.x;
            dive = Mathf.Max(dive, Mathf.DeltaAngle(0, pitch));
            support = Mathf.Min(support, car.GroundedFraction);
        }
        float distance = car.Body.position.z - brakeStart;
        Check(partial > 3 && partial < 7 && full > 10 && full < 12 && dive > .4f && dive <= 1.65f &&
            distance > 37 && distance < 46 && car.SpeedKmh < 2 && car.Gear > 0 && support == 1,
            $"{vehicle} braking from 100: half/full {partial:F1}/{full:F1} m/s^2, dive {dive:F2} deg, " +
            $"{distance:F1} m to {car.SpeedKmh:F1} km/h, support {support:P0}");
        InputSystem.QueueStateEvent(pad, new GamepadState());
        yield return DriftTransfer(vehicle, keyboard, origin, 13);
        if (vehicle == GarageCar.Syclone)
            yield return DriftTransfer(vehicle, keyboard, origin, 31);
        Destroy(padSurface);
    }

    private IEnumerator DriftTransfer(GarageCar vehicle, Keyboard keyboard, Vector3 origin, float entrySpeed)
    {
        car.SetRecoveryPose(origin, Quaternion.identity);
        car.ResetCar();
        yield return new WaitForSeconds(.6f);
        car.Body.linearVelocity = Vector3.forward * entrySpeed;
        InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W, Key.D, Key.Space));
        yield return new WaitForSeconds(.12f);
        InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W, Key.D));
        yield return new WaitForSeconds(1.15f);
        float right = car.SlipAngle;
        Check(car.IsArcadeDrifting && !car.IsHandbraking && TireSmoke.HasVisibleParticles && right < -20 && right > -42 &&
            car.FrontWheelAngle < -10 && car.RearScrub > .5f && car.SpeedKmh > 25,
            $"{vehicle} sustained drift: slip {right:F1}, countersteer {car.FrontWheelAngle:F1}, " +
            $"speed {car.SpeedKmh:F1} km/h, smoke {TireSmoke.HasVisibleParticles}");
        InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W, Key.A));
        yield return new WaitForSeconds(1.6f);
        Check(car.IsArcadeDrifting && car.SlipAngle > 20 && car.SlipAngle < 42 && car.FrontWheelAngle > 10,
            $"{vehicle} opposite drift without second tap: slip {car.SlipAngle:F1}, countersteer {car.FrontWheelAngle:F1}");
        InputSystem.QueueStateEvent(keyboard, new KeyboardState());
        yield return new WaitForSeconds(1);
        Check(!car.IsArcadeDrifting && Mathf.Abs(car.SlipAngle) < 3 && car.GroundedFraction == 1,
            $"{vehicle} drift release: slip {car.SlipAngle:F1}, support {car.GroundedFraction:P0}");
    }

    // Rasterise the combined mesh from the street, sides, back and above.
    // Equal depths on overlapping faces are potential z-fighting. Exclude
    // shared edges and buried joinery by testing triangle interiors and
    // retaining only the frontmost intersections on each sightline.
    // Reuse the software depth buffer across designs and detail levels.
    private sealed class DepthBuffer
    {
        internal const int Size=1024;
        internal readonly int[] other=new int[Size*Size],surface=new int[Size*Size];
        internal readonly float[] depth=new float[Size*Size];
        internal readonly bool[] ties=new bool[Size*Size];
    }
    private sealed class StudyMesh
    {
        internal readonly string name;
        internal readonly Vector3[] vertices,normals;
        internal readonly int[] indices;
        internal readonly Bounds bounds;
        internal StudyMesh(Mesh mesh)
        {
            name=mesh.name; bounds=mesh.bounds;
            vertices=mesh.vertices; normals=mesh.normals; indices=mesh.triangles;
        }
    }
    private static int DepthTies(StudyMesh mesh,DepthBuffer buffer)
    {
        var vertices=mesh.vertices;
        var normals=mesh.normals;
        var indices=mesh.indices;
        const int size=DepthBuffer.Size;
        var other=buffer.other;
        var depth=buffer.depth;
        var surface=buffer.surface;
        var ties=buffer.ties;
        float scale=Mathf.Min(40,970/mesh.bounds.size.magnitude);
        int conflicts=0;
        foreach(var view in new[]{Vector3.forward,Vector3.back,Vector3.left,Vector3.right,Vector3.up,
            new Vector3(.62f,.32f,1),new Vector3(-.67f,.56f,1)})
        {
            var rotation=Quaternion.Inverse(Quaternion.LookRotation(view,view==Vector3.up ? Vector3.forward : Vector3.up));
            var centre=mesh.bounds.center;
            Vector3 Pixel(Vector3 p) => rotation*(p-centre)*scale+new Vector3(512.313f,512.467f,0);
            Array.Fill(depth,float.NegativeInfinity);
            Array.Clear(ties,0,ties.Length);
            for(int i=0;i<indices.Length;i+=3)
            {
                int id=indices[i];
                var a=Pixel(vertices[id]); var b=Pixel(vertices[indices[i+1]]); var c=Pixel(vertices[indices[i+2]]);
                var lo=Vector3.Min(a,Vector3.Min(b,c)); var hi=Vector3.Max(a,Vector3.Max(b,c));
                var u=b-a; var v=c-a;
                float det=u.x*v.y-u.y*v.x;
                if(Mathf.Abs(det)<.001f) continue;
                int startX=Mathf.Max(0,Mathf.CeilToInt(lo.x));
                for(int y=Mathf.Max(0,Mathf.CeilToInt(lo.y));y<=hi.y && y<size;y++)
                for(int x=startX;x<=hi.x && x<size;x++)
                {
                    float s=((x-a.x)*v.y-(y-a.y)*v.x)/det;
                    float t=((y-a.y)*u.x-(x-a.x)*u.y)/det;
                    if(s<.0001f || t<.0001f || s+t>.9999f) continue;
                    float z=a.z+s*u.z+t*v.z;
                    int k=x+y*size;
                    if(z>depth[k]+.0002f*scale)
                    {
                        depth[k]=z; surface[k]=id; ties[k]=false;
                    }
                    else if(Mathf.Abs(z-depth[k])<=.0002f*scale &&
                        Mathf.Abs(Vector3.Dot(normals[id],normals[surface[k]]))>.99999f)
                    {
                        ties[k]=true;
                        other[k]=id;
                    }
                }
            }
            int n=0;
            for(int k=0;k<ties.Length;k++)
            {
                if(!ties[k]) continue;
                if(n++%12==0 && n<121)
                    Debug.Log($"{mesh.name} overlap {view} near {vertices[surface[k]].ToString("F3")} and {vertices[other[k]].ToString("F3")}");
            }
            conflicts+=n;
        }
        return conflicts;
    }
    // Translate by less than a pixel per frame. On continuous surfaces,
    // reject large colour changes outside the previous 3x3 neighbourhood.
    // Silhouettes and thin rails can move across a pixel legitimately.
    private IEnumerator SlowPan(Camera camera,string label,float travel=.003f)
    {
        Color32[] previous=null;
        int peak=0;
        var changes=new Color32[Screen.width*Screen.height];
        for(int frame=0;frame<16;frame++)
        {
            camera.transform.position+=camera.transform.right*travel;
            yield return new WaitForEndOfFrame();
            var shot=ScreenCapture.CaptureScreenshotAsTexture();
            var current=shot.GetPixels32();
            int w=shot.width,h=shot.height;
            Destroy(shot);
            if(previous!=null)
            {
                int spikes=0;
                for(int y=h/10;y<9*h/10;y+=2)
                for(int x=w/5;x<4*w/5;x+=2)
                {
                    int index=x+y*w;
                    int Luma(Color32 p)=>(p.r+2*p.g+p.b)/4;
                    int l=Luma(current[index]);
                    if(Mathf.Abs(l-Luma(previous[index]))<=32) continue;
                    int low=255,high=0;
                    for(int i=-1;i<=1;i++)
                    for(int j=-1;j<=1;j++)
                    {
                        int v=Luma(previous[index+i+j*w]);
                        low=Mathf.Min(low,v); high=Mathf.Max(high,v);
                    }
                    if(l<low-32 || l>high+32)
                    {
                        spikes++;
                        for(int dy=-3;dy<=3;dy++)
                        for(int dx=-3;dx<=3;dx++)
                            changes[index+dy*w+dx]=new Color32(255,0,0,255);
                    }
                }
                peak=Mathf.Max(peak,spikes);
            }
            previous=current;
        }
        var diff=new Texture2D(Screen.width,Screen.height);
        for(int i=0;i<changes.Length;i++) if(changes[i].a==0) changes[i]=previous[i];
        diff.SetPixels32(changes);
        File.WriteAllBytes(label+"Pan.png",diff.EncodeToPNG());
        Destroy(diff);
        Check(peak<24,$"{label} slow pan: peak {peak} outlier samples across 15 frame comparisons");
    }
    private IEnumerator CheckFootways()
    {
        int probes=0,misses=0;
        void Probe(Vector3 p,string name)
        {
            probes++;
            if(!Physics.Raycast(p+Vector3.up*.09f,Vector3.down,out var hit,.14f) ||
                hit.collider.name!=name || Mathf.Abs(p.y-hit.point.y)>.003f ||
                TireEffectSurface.Resolve(hit.collider)!=TireEffectSurface.Kind.Road)
            {
                if(++misses<=4) Log($"Missing support at {p:F3}: {hit.collider} {hit.point:F3}");
            }
        }
        var bakery=Island.Point(461.6f,597.8f);
        var promenade=Island.Point(447.5f,600);
        const string support="Harbour steps and foundations";
        var shopping=world.GetComponentsInChildren<MeshCollider>().Single(c=>c.name=="Shopping street pavement").sharedMesh;
        var corners=shopping.vertices;
        var faces=shopping.triangles;
        int folded=0;
        for(int i=0;i<faces.Length;i+=3)
        {
            var a=corners[faces[i]];
            var b=corners[faces[i+1]];
            var c=corners[faces[i+2]];
            if(Vector3.Cross(b-a,c-a).y<-.00001f) folded++;
        }
        Check(folded==0,$"Shopping pavement: {folded} downward faces in {faces.Length/3} triangles");
        for(float x=-22.73f;x<24.8f;x+=.07f)
            foreach(float z in new[]{5.81f,6.57f,7.38f,8.48f})
                Probe(bakery+new Vector3(-z,.116f,x),"Quay pavement");
        for(float x=-17.4f;x<17.4f;x+=.08f)
            Probe(promenade+new Vector3(.91f,0,x),support);
        for(float x=-8.9f;x<9;x+=.08f)
            if(Mathf.Abs(x)>4) Probe(Island.Point(484,666)+new Vector3(0,-.0335f,x),support);
        foreach(var (name,x,y,z) in new[]{
            ("Bakery",-1.87f,.2545f,2.91f),("Hotel",0f,.389f,4.32f),
            ("Hotel",0f,.26f,6.60f),("Residence",5.94f,.123f,4.2f),
            ("Residence",-4.62f,.1525f,5.44f),("South dairy",-2.85f,.106f,8f)})
        {
            var root=world.GetComponentsInChildren<LODGroup>().Single(g=>g.name==name).transform;
            Probe(root.TransformPoint(x,y,z),support);
        }
        Check(misses==0,$"Harbour paths, steps and aprons: {misses} misses in {probes} probes");
        foreach(var (point,heading) in new[]{
            (bakery+new Vector3(-7.25f,.116f,0),Vector3.forward),
            (promenade-Vector3.forward*3.06f,Vector3.left)})
        {
            car.SetRecoveryPose(point,Quaternion.LookRotation(heading));
            car.ResetCar();
            yield return new WaitForSeconds(.95f);
            yield return new WaitForEndOfFrame();
            int wheels=0;
            float error=0;
            for(int k=0;k<4;k++)
                if(car.TryGetWheelVisualContact(k,out var tyre,out _))
                {
                    wheels++;
                    error=Mathf.Max(error,Mathf.Abs(tyre.y-point.y));
                }
            Check(wheels==4 && error<.012f,$"Footway at {point:F1}: {wheels} tyres, max error {error*1000:F1} mm");
        }
    }
    private IEnumerator CheckSpeedView(RacingChaseCamera chase)
    {
        var camera=chase.GetComponent<Camera>();
        var frame=new WaitForEndOfFrame();
        string preset=MenuSettings.Value(MenuSettings.Option.Overall);
        Move(441,698);
        yield return new WaitForSeconds(.9f);
        yield return frame;
        var resting=camera.transform.rotation;
        float fov=camera.fieldOfView;
        float Range()=>Vector3.ProjectOnPlane(camera.transform.position-car.transform.position,Vector3.up).magnitude;
        float range=Range(),maxRange=0,maxAngle=0,maxLens=0;
        foreach(float speed in new[]{60f,90f,135f,70f})
        {
            // Match the actual road heading so the velocity step adds no slip.
            car.Body.linearVelocity=car.transform.forward*(speed/3.6f);
            float end=Time.time+.45f;
            do
            {
                yield return frame;
                var change=Quaternion.Inverse(resting)*camera.transform.rotation;
                float sine=new Vector3(change.x,change.y,change.z).magnitude;
                maxAngle=Mathf.Max(maxAngle,2*Mathf.Atan2(sine,Mathf.Abs(change.w))*Mathf.Rad2Deg);
                maxRange=Mathf.Max(maxRange,Mathf.Abs(range-Range()));
                maxLens=Mathf.Max(maxLens,Mathf.Abs(fov-camera.fieldOfView));
            } while(Time.time<end);
        }
        Check(maxAngle<.05f && maxLens<.01f && maxRange<.015f,
            $"Straight chase peak changes: pitch/yaw/roll {maxAngle:F2} deg, FOV {maxLens:F2} deg, distance {maxRange:F3} m");

        // Compare adjacent TAA frames at the same physics step.
        // A tiny positive time scale still runs the chase and render passes.
        Move(441,680);
        yield return new WaitForSeconds(.9f);
        yield return frame;
        Time.timeScale=.00001f;
        car.Body.linearVelocity=Vector3.forward*25;
        for(int i=0;i<28;i++) yield return frame;
        var moving=ScreenCapture.CaptureScreenshotAsTexture();
        Time.timeScale=0;
        yield return frame;
        var clear=ScreenCapture.CaptureScreenshotAsTexture();
        Time.timeScale=1;
        var a=moving.GetPixels32();
        var b=clear.GetPixels32();
        int w=moving.width,h=moving.height;
        Destroy(moving);
        Destroy(clear);
        // Compare horizontal edge detail along the roadside and at the aim point.
        float Detail(Color32[] pixels,int left,int right)
        {
            double sum=0;
            for(int y=h/4;y<3*h/5;y++)
            for(int x=left;x<right;x++)
            {
                int k=y*w+x;
                float delta=pixels[k].g-pixels[k+1].g;
                sum+=delta*delta;
            }
            return (float)Math.Sqrt(sum);
        }
        float sides=(Detail(a,0,w/4)+Detail(a,3*w/4,w-1))/(Detail(b,0,w/4)+Detail(b,3*w/4,w-1));
        float centre=Detail(a,9*w/20,11*w/20)/Detail(b,9*w/20,11*w/20);
        Check(Mathf.Abs(sides-1)<.05f && Mathf.Abs(centre-1)<.05f,
            $"{preset} 90 km/h edge detail vs paused: sides {sides:P1}, centre {centre:P1}");
        chase.SetFreeLook(true);
        yield return frame;
        Check(chase.IsFreeLooking,"Free look at speed");
        chase.SetFreeLook(false);
        chase.SetFirstPerson(true);
        yield return frame;
        float cockpitLens=camera.fieldOfView;
        Quaternion relative=Quaternion.Inverse(car.transform.rotation)*camera.transform.rotation;
        Vector3 eye=car.transform.InverseTransformPoint(camera.transform.position);
        car.Body.linearVelocity=Vector3.forward*10;
        float finish=Time.time+.4f;
        bool steady=true;
        do
        {
            yield return frame;
            steady &= camera.fieldOfView==cockpitLens &&
                Quaternion.Angle(relative,Quaternion.Inverse(car.transform.rotation)*camera.transform.rotation)<.08f &&
                Vector3.Distance(eye,car.transform.InverseTransformPoint(camera.transform.position))<.002f;
        } while (Time.time<finish);
        Check(chase.IsFirstPerson && steady,"Stable cockpit position, orientation and FOV on deceleration");
        chase.SetFirstPerson(false);
    }

    private IEnumerator ShiftDrive()
    {
        // Seed only the rolling start. Use real pedal input, gearbox timing,
        // suspension and chase camera for the rest of the quay straight.
        void StartOnQuay()
        {
            car.SetRecoveryPose(Island.Point(441,712),Quaternion.Euler(0,1,0));
            car.ResetCar();
        }
        StartOnQuay();
        yield return new WaitForSeconds(.9f);
        var camera=Camera.main;
        var frame=new WaitForEndOfFrame();
        var pad=InputSystem.AddDevice<Gamepad>();
        pad.MakeCurrent();
        var held = new GamepadState { rightTrigger = 1 }.WithButton(GamepadButton.East);
        float revEnd = Time.time + 1.1f;
        do
        {
            InputSystem.QueueStateEvent(pad, held);
            yield return frame;
        } while (Time.time < revEnd);
        Check(car.IsHandbraking && car.IsEngineUnloaded && car.EngineRpm > .8f * car.RedlineRpm &&
            !car.transform.Find("Exhaust flame packet 1") && !car.transform.Find("Exhaust afterfire"),
            $"No afterfire from a stationary handbrake rev: {car.EngineRpm:F0} rpm, handbrake {car.IsHandbraking}");
        InputSystem.QueueStateEvent(pad, new GamepadState());
        StartOnQuay();
        yield return new WaitForSeconds(.6f);
        car.Body.linearVelocity=car.transform.forward*13;
        InputSystem.QueueStateEvent(pad,new GamepadState {rightTrigger=1});
        yield return new WaitForSeconds(.65f);
        bool loaded=car.EngineLoad>.8f && car.EngineRpm>.62f*car.RedlineRpm;
        InputSystem.QueueStateEvent(pad,new GamepadState().WithButton(GamepadButton.East));
        yield return new WaitForSeconds(.45f);
        Check(loaded && car.IsHandbraking && !car.transform.Find("Exhaust flame packet 1") &&
            !car.transform.Find("Exhaust afterfire"), "Handbrake cancels a loaded high-RPM lift");
        InputSystem.QueueStateEvent(pad,new GamepadState());
        StartOnQuay();
        yield return new WaitForSeconds(.9f);
        float lens=camera.fieldOfView,basePitch=camera.transform.eulerAngles.x;
        float ShellPitch()=>Mathf.DeltaAngle(0,(Quaternion.Inverse(car.transform.rotation)*car.RenderedBodyRotation).eulerAngles.x);
        car.Body.linearVelocity=car.transform.forward*14;
        InputSystem.QueueStateEvent(pad,new GamepadState {rightTrigger=1});
        float start=Time.time,shiftTime=-1,before=0,cut=-10,pickup=10,maxPitchChange=0;
        int shifts=0;
        bool stable=true;
#if UNITY_EDITOR
        float captureAt = -1;
#endif
        try
        {
            do
            {
                yield return frame;
#if UNITY_EDITOR
                if (captureAt < 0 && car.IsShifting && car.transform.Find("Exhaust flame packet 1") is Transform pilot &&
                    pilot.GetComponent<MeshRenderer>().enabled)
                    captureAt = Time.time + .05f;
                if (captureAt > 0 && Time.time >= captureAt)
                {
                    ScreenCapture.CaptureScreenshot("Afterfire.png");
                    captureAt = float.PositiveInfinity;
                }
#endif
                if(car.AcceleratorPedal<.99f) InputSystem.QueueStateEvent(pad,new GamepadState {rightTrigger=1});
                stable &= camera.fieldOfView==lens && car.GroundedFraction==1;
                float pitch=ShellPitch();
                if(shiftTime<0)
                {
                    if(!car.IsShifting) before=pitch;
                    else shiftTime=Time.time;
                }
                if(shiftTime>=0)
                {
                    maxPitchChange=Mathf.Max(maxPitchChange,Mathf.Abs(Mathf.DeltaAngle(basePitch,camera.transform.eulerAngles.x)));
                    if(car.IsShifting)
                        cut=Mathf.Max(cut,pitch);
                    else
                        pickup=Mathf.Min(pickup,pitch);
                    if(Time.time-shiftTime>.65f)
                    {
                        shifts++;
                        Check(cut-before>.45f && cut-pickup>.45f && maxPitchChange<.05f,
                            $"Shift {car.Gear-1}->{car.Gear}: shell {before:F2}/{cut:F2}/{pickup:F2} deg, camera change {maxPitchChange:F2} deg");
                        shiftTime=-1;
                        cut=-10;
                        pickup=10;
                        maxPitchChange=0;
                    }
                }
            } while(Time.time-start<6.5f && car.Gear<=3);
            Check(stable && shifts>=(car.FreeRoam.Powertrain.Spec.IsTwinTurboSix ? 2 : 1),
                $"Loaded upshifts: {shifts}, exit {car.SpeedKmh:F1} km/h, wheel support and fixed {lens:F1} deg lens");
            // Start another straight with room for a braking downshift.
            InputSystem.QueueStateEvent(pad,new GamepadState());
            Move(441,698);
            yield return new WaitForSeconds(.9f);
            car.Body.linearVelocity=Vector3.forward*23;
            InputSystem.QueueStateEvent(pad,new GamepadState {rightTrigger=1});
            yield return new WaitForSeconds(.9f);
            InputSystem.QueueStateEvent(pad,new GamepadState {leftTrigger=1});
            float timeout=Time.time+3;
            while(car.Gear>1 && Time.time<timeout) yield return frame;
            float front=ShellPitch(),minPitch=front;
            basePitch=camera.transform.eulerAngles.x;
            maxPitchChange=0;
            while(car.IsShifting && Time.time<timeout)
            {
                yield return frame;
                minPitch=Mathf.Min(minPitch,ShellPitch());
                maxPitchChange=Mathf.Max(maxPitchChange,Mathf.Abs(Mathf.DeltaAngle(basePitch,camera.transform.eulerAngles.x)));
            }
            Check(car.Gear==1 && maxPitchChange<.05f && front-minPitch>.25f,
                $"Downshift on braking: shell {front:F2}->{minPitch:F2} deg, camera change {maxPitchChange:F2} deg");
        }
        finally { InputSystem.RemoveDevice(pad); }
    }
    private IEnumerator RoadMarkings(RacingChaseCamera chase)
    {
        var camera=Camera.main;
        string preset=MenuSettings.Value(MenuSettings.Option.Overall);
        chase.enabled=false;
        var end=new WaitForEndOfFrame();
        // Frame the actual paint at grazing angles. Keep the car out of the
        // view and let TAA settle after each cut. Measure the centre strip
        // separately from the buildings, sky and animated sea.
        Move(441,698);
        yield return new WaitForSeconds(.6f);
        // Move calls SnapToTarget even with the chase disabled. Restore the
        // original 60 degree reference lens after the reset for matched crops.
        camera.fieldOfView=60;
        Time.timeScale=0;
        foreach(var (name,eye,aim,w,h) in new[]{
            ("Bays",Island.Point(428,670,6.75f),Island.Point(452,667),520,44),
            ("Pavers",Island.Point(452,615,5.45f),Island.Point(455.8f,598,4.12f),124,22),
            ("Walk",Island.Point(490,609,5.6f),Island.Point(486.6f,594),104,18),
            ("Across",Island.Point(415,666,7.4f),Island.Point(441,666),440,24),
            ("Lanes",Island.Point(489,614,5.85f),Island.Point(490,580),116,38)})
        {
            string label=preset+name;
            camera.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(aim-eye));
            MenuSettings.ResetCameraHistory(camera);
            for(int i=0;i<24;i++) yield return end;
            var crop=new Texture2D(w,h,TextureFormat.RGB24,false);
            var rect=new Rect((Screen.width-w)/2,(Screen.height-h)/2,w,h);
            for(int pass=0;pass<2;pass++)
            {
                int[] last=new int[w*h];
                var changed=new bool[w*h];
                double energy=0;
                int spikes=0,peak=0;
                for(int frame=0;frame<=24;frame++)
                {
                    if(pass==1) camera.transform.position+=camera.transform.right*.005f+Vector3.up*.003f;
                    yield return end;
                    if(frame==0 && pass==0)
                    {
                        var image=ScreenCapture.CaptureScreenshotAsTexture();
                        File.WriteAllBytes(label+".png",image.EncodeToPNG());
                        Destroy(image);
                    }
                    crop.ReadPixels(rect,0,0,false);
                    var pixels=crop.GetPixels32();
                    for(int k=0;k<pixels.Length;k++)
                    {
                        var c=pixels[k];
                        int value=(c.r+2*c.g+c.b)/4;
                        int change=Math.Abs(value-last[k]);
                        last[k]=value;
                        if(frame==0) continue;
                        energy+=change*change;
                        if(change>16) { changed[k]=true; spikes++; }
                        peak=Math.Max(peak,change);
                    }
                }
                double rms=Math.Sqrt(energy/(24*w*h));
                // Red marks pixels exceeding the same threshold as the
                // count below, overlaid on the final frame of this pass.
                var overlay=crop.GetPixels32();
                for(int k=0;k<overlay.Length;k++)
                    if(changed[k]) overlay[k]=new Color32(255,0,0,255);
                crop.SetPixels32(overlay);
                File.WriteAllBytes($"{label}{(pass==0 ? "Fixed" : "Moving")}.png",crop.EncodeToPNG());
                Log($"{label} {(pass==0 ? "fixed" : "moving")}: RMS {rms:F2}, changes >16: {spikes}, peak {peak}");
                if(name=="Pavers") Check(rms<3.5 && spikes<400,"Quay paving stable at driving height");
                if(name=="Bays") Check(spikes<9500,"Parking dividers stable at shallow angle");
            }
            Destroy(crop);
        }
        Time.timeScale=1;
        chase.enabled=true;
    }
    private IEnumerator Architecture(RacingChaseCamera chase)
    {
        yield return CheckFootways();
        var groups=world.GetComponentsInChildren<LODGroup>();
        foreach(var (height,near,far) in new[]{(.36f,0,1),(.126f,1,2)})
        {
            int a=FreeRoamWorld.HarbourLevel(height*1.2f,-1);
            int b=FreeRoamWorld.HarbourLevel(height*.8f,-1);
            bool steady=true;
            for(int i=0;i<60;i++)
            {
                float h=height*(1+.055f*Mathf.Sin(i*1.4f));
                a=FreeRoamWorld.HarbourLevel(h,a);
                b=FreeRoamWorld.HarbourLevel(h,b);
                steady&=a==near && b==far;
            }
            Check(steady && FreeRoamWorld.HarbourLevel(height*.8f,a)==far &&
                FreeRoamWorld.HarbourLevel(height*1.2f,b)==near && FreeRoamWorld.HarbourLevel(.01f,a)==-1,
                $"Harbour LOD {near}/{far} stable around switch and released at distance");
        }
        var designs=groups.GroupBy(g=>g.name).ToArray();
        Check(new[]{"Residence","Bakery","Hotel","South dairy","Hill granary","Sakura Park","Harbour Hall"}
            .All(title=>groups.Count(g=>g.name==title)==1) && groups.Count(g=>g.name.StartsWith("AFrame "))==6 &&
            groups.Count(g=>g.name.EndsWith("carport"))==4 && groups.Count(g=>g.name.StartsWith("Cottage "))>=8,
            $"Harbour: {groups.Length} plots, {designs.Length} shared designs");
        var paint=world.PanelPaint(false);
        var distant=world.PanelPaint(true);
        Check(paint.GetTexture("_Shelter") is Texture3D && paint.shader.isSupported &&
            distant.shader==paint.shader && distant.GetTexture("_Shelter")==paint.GetTexture("_Shelter") &&
            !distant.GetShaderPassEnabled("DepthNormals") && groups.All(g=>g.GetLODs().All(l=>
            l.renderers.Single().sharedMaterial==paint || l.renderers.Single().sharedMaterial==distant)),
            "Shared harbour material and 3D contact shade, distant normals skipped");
        var ink=Resources.Load<Material>("HarbourInk");
        Check(ink && ink.shader.isSupported && groups.All(g=>g.GetLODs().Take(2).All(l=>
            (l.renderers.Single().sharedMaterial==distant ?
                l.renderers.Single().bounds.SqrDistance(Camera.main.transform.position)>78*78 :
                l.renderers.Single().sharedMaterials.SequenceEqual(new[]{paint,ink})) &&
            l.renderers.Single().GetComponent<MeshFilter>().sharedMesh.HasVertexAttribute(VertexAttribute.TexCoord1))),
            "Near and middle levels share a welded silhouette outline");
        var studies=new System.Collections.Generic.List<StudyMesh>();
        foreach(var design in designs)
        {
            var group=design.First();
            var meshes=group.GetLODs().Select(l=>l.renderers.Single().GetComponent<MeshFilter>().sharedMesh).ToArray();
            var counts=meshes.Select(m=>m.GetIndexCount(0)/3).ToArray();
            Check(counts.Length==3 && counts[0]>counts[1] && counts[1]>counts[2] &&
                meshes.All(m=>m.bounds.size.y>1 && m.bounds.size.x<=35) &&
                design.All(g=>g.GetLODs().Select(l=>l.renderers.Single().GetComponent<MeshFilter>().sharedMesh).SequenceEqual(meshes)),
                $"{group.name}: {string.Join("/",counts)} triangles");
            studies.AddRange(meshes.Select(m=>new StudyMesh(m)));
            foreach(var mesh in meshes) mesh.UploadMeshData(true);
        }
        int corners=studies.Sum(m=>m.indices.Length),vertices=studies.Sum(m=>m.vertices.Length);
        Check(vertices<corners*.85f,$"Shared harbour panel corners: {vertices} vertices for {corners} indices");
        // Read Unity objects on the main thread. Each worker gets a private
        // raster and a stripe of independent geometry snapshots.
        int workers=Mathf.Clamp(SystemInfo.processorCount/2,1,6);
        var samples=new int[studies.Count];
        var checks=System.Threading.Tasks.Task.Run(()=>System.Threading.Tasks.Parallel.For(0,workers,k=>
        {
            var buffer=new DepthBuffer();
            for(int i=k;i<studies.Count;i+=workers) samples[i]=DepthTies(studies[i],buffer);
        }));
        while(!checks.IsCompleted) yield return null;
        checks.GetAwaiter().GetResult();
        studies.Clear();
        for(int i=0;i<designs.Length;i++)
        {
            var ties=samples.Skip(i*3).Take(3).ToArray();
            Check(ties.All(t=>t==0),$"{designs[i].Key} coplanar samples per LOD: {string.Join("/",ties)}");
        }
        chase.enabled=false;
        var camera=Camera.main;
        // Frame the actual player car in its lane. Keep poses in island metres
        // so changes in building dimensions don't move the camera or the car.
        Check(CarInkRegion.Measure(car.transform,out var body),"Player car has measurable bodywork");
        var vehicle=Vector3.Scale(body.size,car.transform.lossyScale);
        Log("Player car width/height/length (m): "+vehicle.ToString("F2"));
        var garage=groups.Single(g=>g.name=="HORIZON AUTO").transform;
        var wall=world.GetComponentsInChildren<BoxCollider>().Single(b=>b.name==garage.name);
        float frontage=garage.TransformVector(Vector3.right*11.4f).magnitude;
        Check(Mathf.Abs(wall.size.x-frontage)<.01f && frontage>vehicle.z*2.6f && frontage<vehicle.z*3.3f,
            $"Workshop wall and collision span {frontage:F2} m, {frontage/vehicle.z:F2} car lengths");
        foreach(var (building,height) in new[]{("Residence",2.57f),("Bakery",2.85f),("HORIZON AUTO",2.8f)})
        {
            var entrance=groups.Single(g=>g.name==building).transform;
            float opening=entrance.TransformVector(Vector3.up*height).magnitude;
            Check(opening>vehicle.y*1.85f && opening<vehicle.y*2.35f,
                $"{building} entrance {opening:F2} m, {opening/vehicle.y:F2} cab heights");
        }
        foreach(var (label,x,z,outward) in new[]{
            ("ScaleBakery",452f,597.8f,Vector3.left),
            ("ScaleHome",452f,610.4f,Vector3.left),
            ("ScaleFlats",490f,564f,Vector3.left),
            ("ScaleWorkshop",530f,504f,Vector3.back)})
        {
            var lane=Island.Point(x,z);
            var along=Vector3.Cross(outward,Vector3.up);
            car.SetRecoveryPose(lane-outward*1.26f,Quaternion.LookRotation(along));
            car.ResetCar();
            var eye=lane+outward*8.4f+Vector3.up*1.78f-along*4.6f;
            var target=lane-outward*5.3f+Vector3.up*2.39f;
            camera.fieldOfView=40;
            camera.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(target-eye));
            yield return new WaitForSeconds(.85f);
            Check(car.GroundedFraction==1,$"{label} on the road");
            ScreenCapture.CaptureScreenshot(label+".png");
            yield return new WaitForEndOfFrame();
        }
        Move(441,655);
        foreach(var (label,v,x,y,z,aim,level,fov) in new[]{
            ("Residence",610.4f,6f,4.15f,19f,0f,3.67f,36f),
            ("Gate",610.4f,-6.8f,1.85f,11.6f,-1.8f,2.23f,43f),
            ("Bakery",597.8f,6.8f,3.15f,20f,0f,4.49f,39f),
            ("BakeryLane",597.8f,11f,1.58f,13.5f,0f,4.15f,53f),
            ("Bakehouse",597.8f,4.8f,1.6f,9.4f,2.6f,1.92f,38f),
            ("Counter",597.8f,-3.4f,1.8f,11.3f,1.22f,1.98f,41f),
            ("Hotel",584f,9.3f,6.65f,24.5f,0f,8.08f,48f),
            ("Lobby",584f,-8.1f,1.9f,14.6f,0f,3.81f,48f),
            ("QuayBlock",597f,10f,16f,38f,0f,5.8f,46f),
            ("ServiceLane",597f,-21f,1.84f,12.1f,0f,3.4f,56f)})
        {
            var centre=Island.Point(461.6f,v);
            var eye=centre+Vector3.forward*x+Vector3.up*y+Vector3.left*z;
            var target=centre+Vector3.forward*aim+Vector3.up*level+Vector3.left*2;
            camera.fieldOfView=fov;
            camera.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(target-eye));
            yield return new WaitForSeconds(.5f);
            if(label=="Gate")
            {
                // Compare the same framed entrance with and without the
                // proximity field. The outer corner of the volume is empty.
                var scale=paint.GetVector("_ShelterScale");
                paint.SetVector("_ShelterScale",Vector4.zero);
                yield return new WaitForEndOfFrame();
                var bare=ScreenCapture.CaptureScreenshotAsTexture();
                paint.SetVector("_ShelterScale",scale);
                yield return new WaitForEndOfFrame();
                var shaded=ScreenCapture.CaptureScreenshotAsTexture();
                var a=bare.GetPixels32();
                var b=shaded.GetPixels32();
                int darker=0;
                for(int i=0;i<a.Length;i++)
                    if(a[i].r+a[i].g+a[i].b>b[i].r+b[i].g+b[i].b+18) darker++;
                Check(darker>a.Length/50,$"Entrance: {100f*darker/a.Length:F1}% of pixels darkened by contact shade");
                Destroy(bare);
                Destroy(shaded);
                yield return null;
            }
            ScreenCapture.CaptureScreenshot(label+".png");
            yield return new WaitForEndOfFrame();
            if(label is "Residence" or "Bakery" or "BakeryLane" or "Bakehouse" or "Hotel")
                yield return SlowPan(camera,label);
        }
        foreach(var (label,eye,target) in new[]{
            ("AFrame",Island.Point(445,722,6.65f),Island.Point(459,728,8.19f)),
            ("Cottage",Island.Point(493,701,6.35f),Island.Point(488,689,7.05f)),
            ("Park",Island.Point(470,661,8.4f),Island.Point(484,666,5.68f)),
            ("Fountain",Island.Point(479,668,5.66f),Island.Point(488,666,6.28f)),
            ("Dairy",Island.Point(549,686,10.3f),Island.Point(539,705,9.58f)),
            ("Granary",Island.Point(558,639,8.3f),Island.Point(539,646,9.24f)),
            ("Parking",Island.Point(438,663,9.35f),Island.Point(452,667,5.35f)),
            ("Arcade",Island.Point(489,586,6.12f),Island.Point(480,594,7.05f)),
            ("Ramen",Island.Point(441,636,5.92f),Island.Point(449,631,7.59f)),
            ("Garage",Island.Point(525,506,6.29f),Island.Point(530,494,7.31f)),
            ("Square",Island.Point(483,614,11.6f),Island.Point(502,623,12.9f)),
            ("Harbour",Island.Point(410,685,73),Island.Point(488,608,4)),
            ("Corners",Island.Point(449,617,22),Island.Point(453,620)),
            ("PassTurns",Island.Point(497,502,23),Island.Point(513,512)),
            ("PassRoad",Island.Point(504,525,5.65f),Island.Point(518,523,5.85f)),
            ("Flats",Island.Point(490,551,11.25f),Island.Point(497,565,5.41f)),
            ("ShopsWalk",Island.Point(490,560,5.66f),Island.Point(497,572,6.06f)),
            ("PassLot",Island.Point(530,498,18),Island.Point(541,514,4)),
            ("SouthTurns",Island.Point(481,699,30),Island.Point(496,687,4)),
            ("PierTurns",Island.Point(459,686,27),Island.Point(441,692,4)),
            ("PierDrive",Island.Point(425,655,4.62f),Island.Point(407,655,1.18f)),
            ("PierBoards",Island.Point(392,655.9f,2.74f),Island.Point(389,654.2f,1.47f)),
            ("PierBraces",Island.Point(404,646,1.01f),Island.Point(412,655,1.31f)),
            ("PierEnd",Island.Point(386,655,3.28f),Island.Point(378,655,1.67f)),
            ("Veranda",Island.Point(458.1f,612.25f,5.33f),Island.Point(459.7f,610.4f,4.59f)),
            ("SquareTurn",Island.Point(492,630,14),Island.Point(490,619)),
            ("Grain",Island.Point(530,724,6.3f),Island.Point(540,732,4.5f)),
            ("Blooms",Island.Point(528,749,5.65f),Island.Point(539,751,4.5f))})
        {
            if(label=="Garage") Move(518,504);
            if(label=="Square") Move(441,655);
            camera.fieldOfView=49;
            camera.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(target-eye));
            yield return new WaitForSeconds(.5f);
            ScreenCapture.CaptureScreenshot(label+".png");
            yield return new WaitForEndOfFrame();
            if(label is "AFrame" or "Cottage" or "Park" or "Dairy" or "Parking" or "ShopsWalk" or "Flats" or "Arcade")
                yield return SlowPan(camera,label);
            // Keep close-ups below a pixel per frame, even across the first
            // board. Freeze the sea so moving whitecaps don't trigger a spike.
            if(label is "Veranda" or "PierBoards" or "PierDrive")
            {
                float speed=Time.timeScale;
                Time.timeScale=0;
                yield return SlowPan(camera,label,label=="PierDrive" ? .002f : .00055f);
                Time.timeScale=speed;
            }
        }
        yield return new WaitForSeconds(.65f);
    }

    private void CheckTown()
    {
        var contacts=world.GetComponentsInChildren<BoxCollider>();
        int Count(string name)=>contacts.Count(c=>c.name==name);
        Check(Count("Harbour home")>=30 && Count("Farm barn")==2 && Count("Clock tower")==1 &&
            Count("Harbour apartments")>=4 && Count("Market stand")>=3,"Homes, farms, hall, apartments and markets");
        Check(world.CheckTownLots(out string placement),placement);
        Check(world.CheckWallSectors(out string sightlines),sightlines);
        // Cross both the old apron seam and the gap between the apartments
        // and workshop. The entire route should be one flush, paved walk.
        int pavementMisses=0;
        void Walk(float u,float v)
        {
            if(!Physics.Raycast(Island.Point(u,v,4.3f),Vector3.down,out var hit,.42f) ||
                hit.collider.name!="Shopping street pavement" || Mathf.Abs(hit.point.y-4)>.01f)
                pavementMisses++;
        }
        for(float v=559;v<585;v+=.125f) Walk(492.65f,v);
        for(float u=492.65f;u<496.42f;u+=.125f) Walk(u,564);
        Check(pavementMisses==0,$"Apartment to cycle shop: {pavementMisses} steps or gaps across and along the footway");
        int cornerSamples=0,holes=0;
        float largestOffset=0;
        foreach(var road in world.island.roads)
        {
            if(road.kind!=Island.Route.Village) continue;
            for(int k=1;k<road.path.Count;k++)
            {
                var a=road.path[k-1]; var b=road.path[k];
                if(!a.junction && !b.junction) continue;
                for(int i=-6;i<=6;i++)
                for(int j=0;j<4;j++)
                {
                    var p=Vector3.Lerp(a.At(i*.425f),b.At(i*.425f),(j+.5f)/4);
                    cornerSamples++;
                    if(Physics.Raycast(p+Vector3.up*.15f,Vector3.down,out var h,.2f) &&
                        (h.collider.name=="Harbour turns" || h.collider.name.StartsWith("Coast road")))
                    {
                        // At the north and south joins the highway rises away
                        // from the village datum. Use the lane probe tolerance.
                        float offset=Mathf.Abs(h.point.y-p.y);
                        largestOffset=Mathf.Max(largestOffset,offset);
                        if(offset<(Island.InTown(Island.U(p.x),Island.V(p.z)) && Island.V(p.z)>410 ? .01f : .04f)) continue;
                    }
                    if(++holes<=8) Log($"Bad turn at {Island.U(p.x):F2},{Island.V(p.z):F2}: {h.collider}");
                }
            }
        }
        Check(holes==0 && cornerSamples>1000,$"Harbour junctions: {holes} gaps or intrusions in {cornerSamples} asphalt probes, peak offset {largestOffset*1000:F1} mm");
        // The verge shader reserves green for beach sand. White outer
        // vertices previously left bright wedges on otherwise sound turns.
        var turnVerge=world.GetComponentsInChildren<MeshCollider>()
            .Single(c=>c.name=="Harbour turn verges").sharedMesh.colors32;
        Check(turnVerge.Length>0 && turnVerge.All(c=>c.g==0 && c.b==0) &&
            turnVerge.Any(c=>c.a==0) && turnVerge.Any(c=>c.a==255),
            "Town corners use the gravel shoulder gradient without beach paint");
        var parking=world.GetComponentsInChildren<MeshCollider>().Single(c=>c.name=="Harbour parking").sharedMesh;
        var vertices=parking.vertices;
        var masks=parking.colors32;
        var metres=parking.uv;
        int misses=0,free=0,marked=0;
        foreach(var (u,v,face,reach) in new[]{(452,667,Vector3.left,10.25f),(502,602,Vector3.left,12.5f),
            (488,737,Vector3.right,10.35f),(541,514,Vector3.forward,9.95f)})
        {
            var p=Island.Point(u,v,8);
            var side=Vector3.Cross(Vector3.up,face);
            int corners=0;
            for(int k=0;k<vertices.Length;k++)
            {
                if(masks[k].g!=255 || masks[k].a!=0) continue;
                var expected=Island.Point(u,v)+side*metres[k].x+face*metres[k].y;
                if((expected-vertices[k]).sqrMagnitude<.00001f &&
                    Mathf.Abs(metres[k].x)==9 && Mathf.Abs(metres[k].y)==9) corners++;
            }
            if(corners==6) marked++;
            for(int x=-2;x<=2;x++)
            for(float z=-8;z<reach;z+=.5f)
                if(!Physics.Raycast(p+side*x+face*z,Vector3.down,out var hit,5) ||
                    TireEffectSurface.Resolve(hit.collider)!=TireEffectSurface.Kind.Road ||
                    Mathf.Abs(hit.point.y-4)>.025f) misses++;
            for(int i=-2;i<=2;i++)
            for(int s=-1;s<=1;s+=2)
            {
                var centre=p+side*(s*5.89f)+face*(i*3.14f);
                if(Physics.Raycast(centre,Vector3.down,out var bay,5) && bay.collider.name=="Harbour parking" &&
                    !Physics.CheckBox(centre-Vector3.up*2.92f,new Vector3(2.22f,.95f,1.12f),Quaternion.LookRotation(face))) free++;
                else misses++;
            }
        }
        Check(misses==0 && free==40 && Count("Parked vehicle")==0,$"Parking: {free} open, {misses} bad bay or aisle probes");
        Check(marked==4 && masks.Count(c=>c.g==255)==24,
            $"Parking paint: {marked} correctly oriented lots with unmarked entries");
    }

    private IEnumerator Slide(Gamepad pad)
    {
        // Leave room for the arc to finish in the cross street at spawn.
        car.SetRecoveryPose(Island.Start - Vector3.forward * 12, Quaternion.identity);
        car.ResetCar();
        yield return new WaitForSeconds(.6f);
        car.Body.linearVelocity = Vector3.forward * 13;
        var turn = new GamepadState { leftStick = new Vector2(.72f, 0) };
        InputSystem.QueueStateEvent(pad, turn.WithButton(GamepadButton.East));
        bool quiet = true;
        float release = Time.time + .34f;
        while (Time.time < release)
        {
            yield return null;
            var pilot = car.transform.Find("Exhaust flame packet 1");
            var sound = car.transform.Find("Exhaust afterfire");
            quiet &= (!pilot || !pilot.GetComponent<MeshRenderer>().enabled) &&
                (!sound || !sound.GetComponent<AudioSource>().isPlaying);
        }
        Check(quiet, "No exhaust flash or ignition sound on handbrake entry");
        float slip = Mathf.Abs(car.SlipAngle);
        Check(car.IsHandbraking && car.IsArcadeDrifting && car.IsEngineUnloaded &&
            car.FrontWheelAngle < 0, $"Handbrake drift: slip {slip:F1}, countersteer {car.FrontWheelAngle:F1} degrees");
        turn.rightTrigger = 1;
        InputSystem.QueueStateEvent(pad, turn);
        var view=Camera.main;
        var frame=new WaitForEndOfFrame();
        float lens=view.fieldOfView,maxDrift=0,maxRoll=0;
        float end=Time.time+.5f;
        do
        {
            yield return frame;
            var centre=view.WorldToViewportPoint(car.transform.position+Vector3.up*.5f);
            maxDrift=Mathf.Max(maxDrift,Mathf.Abs(centre.x-.5f));
            maxRoll=Mathf.Max(maxRoll,Mathf.Abs(Mathf.DeltaAngle(0,view.transform.eulerAngles.z)));
        } while(Time.time<end);
        Check(view.fieldOfView==lens && maxDrift<.015f && maxRoll<.1f,
            $"Drift chase: horizontal offset {maxDrift:P2}, roll {maxRoll:F2} deg, FOV {view.fieldOfView:F1}");
        Check(car.IsArcadeDrifting && TireSmoke.HasVisibleParticles, "Harbour drift emits road smoke");
        if (captures)
        {
            ScreenCapture.CaptureScreenshot("HarbourDrift.png");
            yield return new WaitForEndOfFrame();
            yield return DriftOutlines();
        }
        InputSystem.QueueStateEvent(pad, new GamepadState());
        yield return new WaitForSeconds(.9f);
        Check(!car.IsEngineUnloaded && car.GroundedFraction >= .75f && car.ForwardSpeedKmh > 15 &&
            Mathf.Abs(car.SlipAngle) < 5, $"Grip recovery: {car.SlipAngle:F1} degrees at {car.ForwardSpeedKmh:F1} km/h");
    }

    // Keep the same plume, car pose and lens while the camera moves away.
    private IEnumerator DriftOutlines()
    {
        var view = Camera.main;
        var chase = view.GetComponent<RacingChaseCamera>();
        var pose = new Pose(view.transform.position, view.transform.rotation);
        float speed = Time.timeScale;
        var focus = car.Body.position + Vector3.up * .45f - car.transform.forward * .65f;
        var direction = (car.transform.right - car.transform.forward * .36f + Vector3.up * .22f).normalized;
        try
        {
            Time.timeScale = 0;
            chase.enabled = false;
            foreach (int metres in new[] { 5, 10, 20 })
            {
                view.transform.SetPositionAndRotation(focus + direction * metres, Quaternion.LookRotation(-direction));
                for (int frame = 0; frame < 24; ++frame) yield return null;
                ScreenCapture.CaptureScreenshot($"DriftInk{metres}.png");
                yield return new WaitForEndOfFrame();
            }
        }
        finally
        {
            Time.timeScale = speed;
            chase.enabled = true;
            view.transform.SetPositionAndRotation(pose.position, pose.rotation);
        }
    }

    private DragEngineAudio engine;
    private EngineMeter meter;

    private IEnumerator CheckIdleAudio(GarageCar vehicle)
    {
        BeginAudio();
        yield return new WaitForSeconds(.4f);
        CheckAudio(vehicle, false);
    }

    private void BeginAudio(bool record = false)
    {
        // Zero listener gain also zeros the filter input. Use a low gain and
        // clear each buffer after measuring it in the final filter instead.
        engine = car.GetComponentInChildren<DragEngineAudio>();
        meter = engine.gameObject.AddComponent<EngineMeter>();
        if (record) meter.Record(AudioSettings.outputSampleRate);
        measuring = true;
    }

    private void CheckAudio(GarageCar vehicle, bool accelerating)
    {
        measuring = false;
        AudioListener.volume = 0;
        float rpm = engine.RenderedRpm;
        bool follows = Mathf.Abs(rpm - car.EngineRpm) < (accelerating ? 650 : 10);
        Check(meter.buffers >= 5 && meter.rms > .0001f && meter.peak < 1 && follows && (!accelerating || rpm > 1800),
            $"{vehicle} engine output RMS {meter.rms:F4}, peak {meter.peak:F3}, audio {rpm:F0} vs crank {car.EngineRpm:F0} rpm, {meter.buffers} buffers");
        if(captures && accelerating) meter.Save(vehicle+"Drive.wav");
        Destroy(meter);
    }

    private static float ChaseHeight(Camera view) => (float)typeof(RacingChaseCamera)
        .GetField("height", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
        .GetValue(view.GetComponent<RacingChaseCamera>());

    private IEnumerator HillDrive(Gamepad pad, float startDistance)
    {
        var path=world.island.roads.First(r=>r.kind==Island.Route.Hill).path;
        int index=path.FindIndex(s=>s.distance>startDistance), airborne=0;
        var start=path[index];
        car.SetRecoveryPose(start.p,Quaternion.LookRotation(start.forward));
        car.ResetCar();
        yield return new WaitForSeconds(.55f);
        int revision=car.ResetRevision;
        double deadline=Time.realtimeSinceStartupAsDouble+26;
        float offset=0;
        var view = Camera.main;
        float chaseHeight = ChaseHeight(view);
        var frame = new WaitForEndOfFrame();
        float heightError = 0, minScreenY = 1, maxScreenY = 0;
        while(path[index].distance<start.distance+126 && Time.realtimeSinceStartupAsDouble<deadline)
        {
            var p=car.Body.position;
            while(index<path.Count-1 && (path[index+1].p-p).sqrMagnitude<(path[index].p-p).sqrMagnitude) index++;
            offset=Mathf.Max(offset,Mathf.Abs(Vector3.Dot(p-path[index].p,path[index].right)));
            if(offset>4 || index+13>=path.Count) break;
            if(car.GroundedFraction==0) airborne++;
            var aim=car.transform.InverseTransformPoint(path[index+13].p);
            float steer=FollowCurve(aim);
            float stick=Mathf.Sign(steer)*Mathf.Lerp(InputSystem.settings.defaultDeadzoneMin,InputSystem.settings.defaultDeadzoneMax,Mathf.Abs(steer));
            InputSystem.QueueStateEvent(pad,new GamepadState {leftStick=new Vector2(stick,0),
                rightTrigger=Mathf.Clamp01((36-car.ForwardSpeedKmh)*.25f),
                leftTrigger=Mathf.Clamp01((car.ForwardSpeedKmh-38)*.1f)});
            // Measure after both Rigidbody interpolation and camera LateUpdate.
            yield return frame;
            var anchor = car.transform.position;
            heightError = Mathf.Max(heightError, Mathf.Abs(view.transform.position.y - anchor.y - chaseHeight));
            float screenY = view.WorldToViewportPoint(anchor + Vector3.up * .5f).y;
            minScreenY = Mathf.Min(minScreenY, screenY);
            maxScreenY = Mathf.Max(maxScreenY, screenY);
        }
        InputSystem.QueueStateEvent(pad,new GamepadState());
        float distance=path[index].distance-start.distance;
        Check(offset<3 && distance>=126 && airborne==0 && revision==car.ResetRevision,
            $"Hill drive {distance:F0}m, offset {offset:F2}m, airborne {airborne}");
        float rise = path[index].p.y - start.p.y;
        Check(Mathf.Abs(rise) > 5 && heightError < .12f && minScreenY > .30f && maxScreenY < .50f,
            $"Hill chase: rise {rise:F1}m, maximum height error {heightError:F3}m, screen Y {minScreenY:F3}-{maxScreenY:F3}");
    }

    private IEnumerator CameraJump()
    {
        var view = Camera.main;
        float chaseHeight = ChaseHeight(view);
        var frame = new WaitForEndOfFrame();
        car.SetRecoveryPose(Island.Start + Vector3.up * 15, Quaternion.identity);
        car.ResetCar();
        car.Body.linearVelocity = new Vector3(0, 4, 14);
        int revision = car.ResetRevision;
        float fallSpeed = 0, heightError = 0, minScreenY = 1, maxScreenY = 0;
        float end = Time.time + 3.5f;
        while (Time.time < end)
        {
            yield return frame;
            var anchor = car.transform.position;
            fallSpeed = Mathf.Max(fallSpeed, -car.Body.linearVelocity.y);
            heightError = Mathf.Max(heightError, Mathf.Abs(view.transform.position.y - anchor.y - chaseHeight));
            float screenY = view.WorldToViewportPoint(anchor + Vector3.up * .5f).y;
            minScreenY = Mathf.Min(minScreenY, screenY);
            maxScreenY = Mathf.Max(maxScreenY, screenY);
        }
        Check(fallSpeed > 15 && car.GroundedFraction == 1 && revision == car.ResetRevision &&
            heightError < .12f && minScreenY > .30f && maxScreenY < .50f,
            $"Jump chase: fall {fallSpeed:F1}m/s, maximum height error {heightError:F3}m, " +
            $"screen Y {minScreenY:F3}-{maxScreenY:F3}, support after landing {car.GroundedFraction:P0}");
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

    private float FollowCurve(Vector3 aim)
    {
        // Pure pursuit requests yaw rate = speed * curvature. The arcade
        // steering input represents a fraction of the available yaw rate.
        float speed = Mathf.Max(5, car.ForwardSpeedKmh / 3.6f);
        float yaw = 2 * speed * aim.x / Mathf.Max(1, aim.sqrMagnitude);
        return Mathf.Clamp(yaw / Mathf.Lerp(1.5f, .7f, Mathf.InverseLerp(5, 35, speed)), -1, 1);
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
            float steer = FollowCurve(aim);
            float stick = Mathf.Sign(steer) * Mathf.Lerp(input.defaultDeadzoneMin, input.defaultDeadzoneMax, Mathf.Abs(steer));
            InputSystem.QueueStateEvent(pad, new GamepadState
            {
                leftStick = new Vector2(stick, 0),
                rightTrigger = Mathf.Clamp01((88 - car.ForwardSpeedKmh) * .25f),
                leftTrigger = Mathf.Clamp01((car.ForwardSpeedKmh - 90) * .1f)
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

    private IEnumerator LightingBenchmark()
    {
        // Alternate preset order to reduce warm-up bias. Exclude captures
        // and wait for camera cuts, exposure and TAA to settle before timing.
        captures=false;
        yield return new WaitForSeconds(4);
        foreach(int direction in new[]{1,-1})
        {
            for(int i=0;i<4;i++)
            {
                string preset=MenuSettings.Value(MenuSettings.Option.Overall);
                foreach(var (name,x,z) in new[]{("Market",441,655),("Shore",755,196),("Drift",764,411),("Lake",933,531)})
                {
                    Move(x,z);
                    yield return Sample(preset+" "+name,300);
                }
                if(i<3) MenuSettings.Step(MenuSettings.Option.Overall,direction);
            }
        }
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
    private IEnumerator CheckShore(RacingChaseCamera chase)
    {
        var camera=Camera.main.transform;
        var original=camera.position;
        var rotation=camera.rotation;
        chase.enabled=false;
        foreach(var (label,eye,target) in new[]{
            ("HarbourTide",Island.Point(421,636,3),Island.Point(425,658,.4f)),
            ("Shallows",Island.Point(428,633,3.8f),Island.Point(424,636,0)),
            ("Moorings",Island.Point(402,640,2.1f),Island.Point(397,651,.9f)),
            ("Waterline",Island.Point(426,642,2.5f),Island.Point(430,640,0)),
            ("QuayNorth",Island.Point(441,657,6),Island.Point(441,625,3)),
            ("QuaySouth",Island.Point(441,637,6),Island.Point(441,669,3)),
            ("HarbourTrees",Island.Point(472,606,6),Island.Point(481,598,8))})
        {
            camera.SetPositionAndRotation(eye,Quaternion.LookRotation(target-eye));
            if (label=="HarbourTide")
            {
                foreach(int step in new[]{0,-1,1,1,-1})
                {
                    if(step!=0) MenuSettings.Step(MenuSettings.Option.Effects,step);
                    yield return null;
                    yield return new WaitForEndOfFrame();
                    Check(world.CheckReflection(MenuSettings.Effects),
                        $"Planar reflection at {MenuSettings.Value(MenuSettings.Option.Effects)} effects");
                }
            }
            yield return null;
            yield return new WaitForEndOfFrame();
            Check(world.CheckMirrorCoverage(out string coverage),label+": "+coverage);
            if (!captures) continue;
            yield return new WaitForSeconds(.55f);
            ScreenCapture.CaptureScreenshot(label+".png");
            yield return null;
            yield return null;
        }
        // Frame an actual raised crest. Hold the waves still for the frame
        // comparison so a moving whitecap cannot register as a flashing island.
        float scale=Time.timeScale;
        Time.timeScale=0;
        var peak=new Vector3(0,-2,0);
        for(int x=-564;x<=-523;x++)
        for(int z=-225;z<=-193;z++)
        {
            var p=new Vector3(x,0,z);
            if(world.WaterLevel(p,out float level) && level>peak.y) peak=new Vector3(x,level,z);
        }
        Check(peak.y>-.3f,"Found an offshore crest");
        camera.SetPositionAndRotation(peak+new Vector3(14,4,0),Quaternion.LookRotation(new Vector3(-14,-2,0)));
        var endFrame=new WaitForEndOfFrame();
        for(int i=0;i<20;i++) yield return endFrame;
        if(captures) ScreenCapture.CaptureScreenshot("Whitecaps.png");
        var previous=ScreenCapture.CaptureScreenshotAsTexture();
        int flashes=0,samples=0;
        for(int i=0;i<5;i++)
        {
            yield return endFrame;
            var current=ScreenCapture.CaptureScreenshotAsTexture();
            for(int y=8;y<current.height*.60f;y+=8)
            for(int x=8;x<current.width;x+=8)
            {
                float change=current.GetPixel(x,y).grayscale-previous.GetPixel(x,y).grayscale;
                if(Mathf.Abs(change)>.16f) flashes++;
                samples++;
            }
            Destroy(previous);
            previous=current;
        }
        Destroy(previous);
        Time.timeScale=scale;
        Check(flashes<samples*.001f,$"Stationary water: {flashes}/{samples} large brightness changes");
        var dive=Island.Point(410,648,-1.55f);
        camera.SetPositionAndRotation(dive,Quaternion.LookRotation(Island.Point(416,655,-.6f)-dive));
        yield return new WaitForSeconds(.35f);
        var immersion=world.WaterView(camera.position);
        Check(immersion.x==1 && immersion.y>0 && immersion.w>immersion.y,"Camera submerged below the live tide");
        if(captures) ScreenCapture.CaptureScreenshot("Underwater.png");
        yield return new WaitForEndOfFrame();
        var frame=ScreenCapture.CaptureScreenshotAsTexture();
        Color mean=Color.clear;
        for(int y=1;y<10;y++)
            for(int x=1;x<10;x++) mean+=frame.GetPixel(frame.width*x/10,frame.height*y/10)/81;
        Destroy(frame);
        Check(mean.b>mean.r+.12f && mean.g>mean.r+.12f,$"Underwater blue-green visibility {mean}");
        camera.SetPositionAndRotation(original,rotation);
        Check(world.WaterView(camera.position).x==0,"Camera clears underwater tint above the tide");
        chase.enabled=true;
    }

    private IEnumerator CheckSeabed(RacingChaseCamera chase)
    {
        var camera=Camera.main.transform;
        var end=new WaitForEndOfFrame();
        var p=new Vector3(-704,0,460);
        p.y=world.island.Ground(p.x,p.z);
        car.SetRecoveryPose(p,Quaternion.Euler(0,-35,0));
        car.ResetCar();
        yield return new WaitForSeconds(1);
        chase.enabled=false;
        var focus=car.transform.position+Vector3.up*.75f;
        Check(car.GroundedFraction==1 && p.y<-11,"Truck grounded on the deep seabed");
        foreach(var preset in new[]{"High","Ultra"})
        {
            if(preset=="Ultra") MenuSettings.Step(MenuSettings.Option.Overall,1);
            var offset=preset=="High" ? new Vector3(0,3.6f,-5.3f) : new Vector3(0,2.1f,-3.1f);
            camera.SetPositionAndRotation(focus+offset,Quaternion.Euler(34,0,0));
            yield return new WaitForSeconds(.45f);
            Check(world.WaterView(camera.position).x==1,$"{preset} camera fully submerged");
            // Look at bare sand to the left of the truck. Compare adjacent
            // scanlines and subsequent frames during a live camera move.
            int stripes=0,flashes=0,samples=0;
            Texture2D previous=null;
            for(int i=0;i<16;i++)
            {
                camera.position=focus+offset+new Vector3(.016f,.003f,.021f)*i;
                yield return end;
                var frame=ScreenCapture.CaptureScreenshotAsTexture();
                if(i==0 && captures) File.WriteAllBytes("Seabed"+preset+".png",frame.EncodeToPNG());
                if(previous)
                {
                    for(int y=frame.height/6;y<frame.height*2/3;y++)
                    for(int x=frame.width/20;x<frame.width/4;x+=12)
                    {
                        float r=frame.GetPixel(x,y).r;
                        if(Mathf.Abs(r-frame.GetPixel(x,y+1).r)>6f/255) stripes++;
                        if(Mathf.Abs(r-previous.GetPixel(x,y).r)>8f/255) flashes++;
                        samples++;
                    }
                    Destroy(previous);
                }
                previous=frame;
            }
            Destroy(previous);
            Check(stripes<samples*.005f && flashes<samples*.005f,
                $"{preset} moving underwater: {stripes} scanline jumps, {flashes} flashes in {samples} samples");
        }
        MenuSettings.Step(MenuSettings.Option.Overall,-1);
        chase.enabled=true;
    }

    // An invisible flat test deck sets tyre depth independently of the seabed.
    // The tide, driver, suspension, drag, effects and water shader all run live.
    private IEnumerator WaterTests()
    {
        var water = car.Water;
        var body = car.Body;
        var tick = new WaitForFixedUpdate();
        var deck = new GameObject("Immersion test deck").AddComponent<BoxCollider>();
        deck.size = new Vector3(38,1,100);
        var origin = new Vector3(-740,0,470);
        Check(world.WaterLevel(origin,out _) && world.island.Ground(origin.x,origin.z)<-5,
            "Open sea test location");
        Check(water != null && water.Immersion==0 && water.Drive==1 && water.Grip==1 &&
            water.Steering==1 && Shader.GetGlobalVector("_VehicleWaterPatch").z==0,"Dry harbour");
        int Drops() => car.transform.Find("Island wheel spray") is Transform p ?
            p.GetComponent<ParticleSystem>().particleCount : 0;
        void Place(float depth,float speed,float drop=0)
        {
            world.WaterLevel(origin,out float y);
            var surface = origin+Vector3.up*(y-depth);
            deck.transform.position = surface-Vector3.up*.5f;
            car.SetRecoveryPose(surface+Vector3.up*(drop-.31f),Quaternion.identity);
            car.ResetCar();
            body.linearVelocity = Vector3.forward*speed;
            Physics.SyncTransforms();
        }
        float previous = -1, previousSpeed = 100;
        foreach(float depth in new[]{-.45f,.12f,.48f,1.05f})
        {
            Place(depth,16);
            yield return tick;
            float initial = water.Immersion;
            for(int i=0;i<Mathf.RoundToInt(.55f/Time.fixedDeltaTime);i++) yield return tick;
            float speed = body.linearVelocity.z;
            Check(car.GroundedFraction==1 && water.Immersion>previous && speed<previousSpeed &&
                initial<.2f && speed>0 && (depth<0 ? water.Immersion==0 :
                water.Drive<1 && water.Steering<1 && water.Grip<1),
                $"Deck {depth:F2} m, immersion {initial:F2} -> {water.Immersion:F2}, " +
                $"16 -> {speed:F2} m/s, drive/grip/steer {water.Drive:F2}/{water.Grip:F2}/{water.Steering:F2}");
            previous = water.Immersion;
            previousSpeed = speed;
        }
        int last = -1;
        foreach(float speed in new[]{0,4,12,25})
        {
            Place(.45f,speed);
            yield return new WaitForSeconds(.36f);
            int count = Drops();
            Check(count>last && count<=world.vehicleWater.particleBudget && (speed>0 || count==0),
                $"Entry {speed:F0} m/s, {count} live drops");
            if(speed==0)
            {
                yield return new WaitForEndOfFrame();
                var rings=Shader.GetGlobalTexture("_VehicleWaterMap") as RenderTexture;
                var prior=RenderTexture.active;
                RenderTexture.active=rings;
                var still=new Texture2D(rings.width,rings.height,TextureFormat.RGBA32,false,true);
                still.ReadPixels(new Rect(0,0,rings.width,rings.height),0,0);
                RenderTexture.active=prior;
                var texels=still.GetPixels32();
                Check(texels.Any(c=>c.a>30) && texels.All(c=>c.r==0 && c.g==0 && c.b==0),
                    "Idle ripples affect only the fine surface, no spikes or solid foam rings");
                Destroy(still);
                if(captures)
                {
                    var camera=Camera.main;
                    var chase=camera.GetComponent<RacingChaseCamera>();
                    chase.enabled=false;
                    var eye=body.position+new Vector3(3.7f,3.1f,-4.2f);
                    camera.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(body.position-eye));
                    yield return new WaitForSeconds(.52f);
                    ScreenCapture.CaptureScreenshot("Ripples.png");
                    yield return null;
                    chase.enabled=true;
                }
            }
            last = count;
        }
        yield return new WaitForSeconds(.25f);
        yield return new WaitForEndOfFrame();
        var field = Shader.GetGlobalTexture("_VehicleWaterMap") as RenderTexture;
        Check(field && field.width==world.vehicleWater.resolution,"Localized render texture");
        if (field)
        {
            var old = RenderTexture.active;
            RenderTexture.active = field;
            var image = new Texture2D(field.width,field.height,TextureFormat.RGBA32,false,true);
            image.ReadPixels(new Rect(0,0,field.width,field.height),0,0);
            RenderTexture.active = old;
            var pixels = image.GetPixels32();
            int left=0, right=0, bow=0;
            for(int y=0;y<image.height;y++)
            for(int x=0;x<image.width;x++)
            {
                if(pixels[y*image.width+x].b<45) continue;
                float z=(y/(float)image.height-.5f)*world.vehicleWater.patchMetres;
                if(z>1 && z<3) bow++;
                if(z>-5) continue;
                if(x<image.width/2) left++; else right++;
            }
            Check(pixels.Any(c=>c.r>75) && pixels.Any(c=>c.g>12) && left>20 && right>20 && bow>10,
                $"Crests and troughs, bow {bow}, trailing foam left/right {left}/{right}");
            if(captures) File.WriteAllBytes("WaterField.png",image.EncodeToPNG());
            Destroy(image);
        }
        yield return null;
        if(captures)
        {
            ScreenCapture.CaptureScreenshot("Wake.png");
            yield return null;
            var camera=Camera.main;
            var chase=camera.GetComponent<RacingChaseCamera>();
            chase.enabled=false;
            for(int i=0;i<10;i++)
            {
                Vector3 eye=body.position+new Vector3(5,7,-10);
                camera.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(body.position-Vector3.forward*3-eye));
                yield return null;
            }
            ScreenCapture.CaptureScreenshot("WakeSide.png");
            yield return null;
            chase.enabled=true;
        }
        float wet = water.Immersion;
        deck.enabled = false;
        body.position += Vector3.up*6;
        body.useGravity = false;
        body.linearVelocity = Vector3.zero;
        yield return tick;
        Check(water.Immersion>0 && water.Immersion<wet && Shader.GetGlobalVector("_VehicleWaterPatch").z>0,
            "Smooth exit and persistent wake");
        yield return new WaitForSeconds(world.vehicleWater.wakeLife+.3f);
        Check(water.Immersion==0 && Drops()==0 && Shader.GetGlobalVector("_VehicleWaterPatch").z==0,
            "Wake, spray and resistance expire");
        body.useGravity = deck.enabled = true;
        Place(.85f,0,2);
        int peak=0;
        for(int i=0;i<Mathf.RoundToInt(1/Time.fixedDeltaTime);i++)
        {
            yield return tick;
            peak=Mathf.Max(peak,Drops());
            if(captures && i==Mathf.RoundToInt(.65f/Time.fixedDeltaTime))
                ScreenCapture.CaptureScreenshot("Splash.png");
        }
        Check(peak>18,$"Vertical impact without throttle: {peak} drops");
        var pad=InputSystem.AddDevice<Gamepad>();
        // Use the island's actual loose-ground classification. Start from rest
        // so the test catches cars that coast through water but can't pull away.
        deck.gameObject.AddComponent<TireEffectSurface>().surface=TireEffectSurface.Kind.Grass;
        foreach (var (angle,depth) in new[]{(0,1.3f),(20,-3f),(20,1.3f)})
        foreach (bool reverse in new[]{false,true})
        {
            world.WaterLevel(origin,out float level);
            var slope=Quaternion.Euler(-angle,0,0);
            var up=slope*Vector3.up;
            var climb=slope*Vector3.forward;
            var centre=origin+Vector3.up*(level-depth);
            deck.transform.SetPositionAndRotation(centre-up*.5f,slope);
            car.SetRecoveryPose(centre+up*.04f-Vector3.up*.35f,
                Quaternion.LookRotation(reverse ? -climb : climb,up));
            car.ResetCar();
            Physics.SyncTransforms();
            yield return new WaitForSeconds(.65f);
            var start=body.position;
            float submerged=water.Immersion, rollback=0;
            InputSystem.QueueStateEvent(pad,reverse ? new GamepadState {leftTrigger=1} : new GamepadState {rightTrigger=1});
            for(int i=0;i<Mathf.RoundToInt(3/Time.fixedDeltaTime);i++)
            {
                yield return tick;
                rollback=Mathf.Max(rollback,Vector3.Dot(start-body.position,climb));
            }
            float travel=Vector3.Dot(body.position-start,climb);
            float speed=Vector3.Dot(body.linearVelocity,climb)*3.6f;
            Check((depth>0 ? submerged>.85f : submerged==0) && (car.Gear<0)==reverse &&
                car.GroundedFraction==1 && rollback<.15f && travel>4 && speed>10,
                $"{(reverse ? "Reverse" : "Forward")} start {angle} degrees, {(depth>0 ? "submerged" : "dry")}: " +
                $"{travel:F2}m in 3s, exit {speed:F1} km/h, rollback {rollback:F2}m");
            InputSystem.QueueStateEvent(pad,new GamepadState());
            yield return null;
        }
        deck.transform.rotation=Quaternion.identity;
        // Exercise lake water with the actual pedal and steering inputs.
        origin=Island.Point(856,618,0);
        Check(world.island.lake[Island.Index(origin.x,origin.z)] && world.WaterLevel(origin,out _) &&
            world.island.Ground(origin.x,origin.z)<-2,"Lake test location");
        float drySpeed=0, dryYaw=0;
        foreach(float depth in new[]{-.45f,.65f})
        {
            Place(depth,8);
            InputSystem.QueueStateEvent(pad,new GamepadState { rightTrigger=1,leftStick=new Vector2(.72f,0) });
            yield return new WaitForSeconds(.72f);
            float speed=body.linearVelocity.magnitude;
            float yaw=Vector3.Angle(Vector3.forward,body.rotation*Vector3.forward);
            if(depth<0) { drySpeed=speed; dryYaw=yaw; }
            else
            {
                Check(water.Immersion>.35f && speed<drySpeed && yaw>1 && yaw<dryYaw && Drops()>0,
                    $"Lake dry/wet speed {drySpeed:F2}/{speed:F2} m/s, turn {dryYaw:F1}/{yaw:F1} deg");
                if(captures) ScreenCapture.CaptureScreenshot("LakeTurn.png");
            }
            InputSystem.QueueStateEvent(pad,new GamepadState());
            yield return null;
        }
        origin = new Vector3(-740,0,470);
        Place(.45f,0);
        deck.enabled=false;
        world.vehicleWater.amphibious=true;
        InputSystem.QueueStateEvent(pad,new GamepadState {rightTrigger=1});
        yield return new WaitForSeconds(3);
        Check(car.GroundedFraction==0 && body.position.y>-1.5f && body.linearVelocity.z>2,
            $"Optional flotation and propulsion: y={body.position.y:F2}, {body.linearVelocity.z:F2} m/s");
        world.vehicleWater.amphibious=false;
        InputSystem.RemoveDevice(pad);
        Destroy(deck.gameObject);
        car.SetRecoveryPose(Island.Start,Quaternion.identity);
        car.ResetCar();
        yield return new WaitForSeconds(.7f);
        Check(water.Immersion==0 && car.GroundedFraction==1 && Drops()==0 &&
            Shader.GetGlobalVector("_VehicleWaterPatch").z==0,"Recovery clears water and restores land");
    }

#if UNITY_EDITOR
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void EditorVehicle()
    {
        if(!Environment.GetCommandLineArgs().Contains("--editor-drive") ||
            Application.companyName!="HorizonValidation" || Application.productName!="IslandEditorQA") return;
        PlayerPrefs.SetInt("Garage.BodyKit.Skyline",1);
        PlayerPrefs.SetInt("Garage.Wheels.Skyline",7);
        PlayerPrefs.SetInt("Garage.Engine.Skyline",1);
        GarageChoice.Equip(GarageCar.Skyline);
    }

    public static void EditorDrive()
    {
        UnityEditor.PlayerSettings.companyName="HorizonValidation";
        UnityEditor.PlayerSettings.productName="IslandEditorQA";
        UnityEditor.PlayerSettings.enableFrameTimingStats=true;
        UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/Scenes/Free Roam.unity");
        FreeRoamWorld.CheckDeckPreview(StartEditorDrive);
    }

    private static void StartEditorDrive()
    {
        var type=typeof(UnityEditor.EditorWindow).Assembly.GetType("UnityEditor.GameView");
        var game=UnityEditor.EditorWindow.GetWindow(type);
        game.Focus();
        game.maximized=true;
        var flags=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Public;
        type.GetProperty("selectedSizeIndex",flags).SetValue(game,3); // 1920 x 1080
        type.GetField("m_Stats",flags)?.SetValue(game,true);
        UnityEditor.EditorApplication.EnterPlaymode();
    }

    private IEnumerator EditorSamples()
    {
        Application.runInBackground=true;
        InputSystem.settings.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;
        foreach(var device in InputSystem.devices)
            if(device is Keyboard or Gamepad) InputSystem.DisableDevice(device,keepSendingEvents:true);
        while(!(world=FindAnyObjectByType<FreeRoamWorld>()) || !world.Ready) yield return null;
        car=FindAnyObjectByType<ArcadeCarController>();
        var pipeline=(UniversalRenderPipelineAsset)GraphicsSettings.currentRenderPipeline;
        Log($"Editor {Application.unityVersion} {SystemInfo.graphicsDeviceType} Play Mode, {car.name}, " +
            $"{Screen.width}x{Screen.height}, {MenuSettings.Value(MenuSettings.Option.Overall)}, " +
            $"{MenuSettings.Value(MenuSettings.Option.AA)}, scale {pipeline.renderScale}, " +
            $"VSync {QualitySettings.vSyncCount}, limit {Application.targetFrameRate}");
        Check(Screen.width==1920 && Screen.height==1080 && MenuSettings.Value(MenuSettings.Option.Overall)=="Ultra" &&
            Mathf.Abs(pipeline.renderScale-1.1f)<.001f && MenuSettings.Value(MenuSettings.Option.AA)=="TAA" &&
            QualitySettings.vSyncCount==0 && Application.targetFrameRate==-1 && GarageChoice.Selected==GarageCar.Skyline,
            "Full HD Ultra editor settings, uncapped Skyline drive");
        yield return new WaitForSeconds(4);
        yield return Sample("Harbour",480);
        foreach(var (title,x,z) in new[]{("Market",441,655),("Village",490,620),("Cape",367,241)})
        {
            Move(x,z);
            yield return Sample(title,360);
        }
        Move(441,680);
        yield return Sample("Harbour return",480);
        Move(441,698);
        yield return new WaitForSeconds(.85f);
        car.Body.linearVelocity=Vector3.forward*38;
        yield return Sample("Quay drive",1200,2.4f);
        if(Environment.GetCommandLineArgs().Contains("--markings"))
        {
            var chase=Camera.main.GetComponent<RacingChaseCamera>();
            yield return CheckSpeedView(chase);
            yield return ShiftDrive();
            Move(441,698);
            yield return new WaitForSeconds(.9f);
            car.Body.linearVelocity=Vector3.forward*55;
            yield return new WaitForSeconds(.45f);
            ScreenCapture.CaptureScreenshot("Speed.png");
            yield return new WaitForEndOfFrame();
            yield return RoadMarkings(chase);
            yield return CheckFootways();
        }
    }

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

// Last filter in the chain. Undo the test's low listener gain for telemetry
// and sample export. The measured buffer is cleared before playback.
public sealed class EngineMeter : MonoBehaviour
{
    internal const float TestGain = .01f;
    internal volatile float rms;
    internal volatile float peak;
    internal volatile float recentRms;
    internal volatile int buffers;
    private double energy;
    private int samples;
    private int rate;
    private volatile int recorded;
    private volatile short[] mono;
    internal void Record(int sampleRate)
    {
        rate=sampleRate;
        mono=new short[rate*24];
    }
    internal void Save(string path)
    {
        // Write the completed prefix on the main thread.
        int count=recorded;
        using var w=new BinaryWriter(File.Create(path));
        w.Write("RIFF".ToCharArray()); w.Write(36+count*2);
        w.Write("WAVEfmt ".ToCharArray()); w.Write(16); w.Write((short)1); w.Write((short)1);
        w.Write(rate); w.Write(rate*2); w.Write((short)2); w.Write((short)16);
        w.Write("data".ToCharArray()); w.Write(count*2);
        for(int i=0;i<count;i++) w.Write(mono[i]);
    }
    private void OnAudioFilterRead(float[] data, int channels)
    {
        // Average across firing cycles. At idle a single buffer can fall
        // between the exhaust pulses of a four-cylinder engine.
        double block = 0;
        float high=peak;
        foreach (float value in data)
        {
            float x=value/TestGain;
            block += x*x;
            high=Math.Max(high,Math.Abs(x));
        }
        peak=high;
        var dest=mono;
        if(dest!=null)
        {
            int pos=recorded;
            for(int i=0;i<data.Length && pos<dest.Length;i+=channels)
            {
                float sample=0;
                for(int c=0;c<channels;c++) sample+=data[i+c];
                dest[pos++]=(short)(Math.Max(-1f, Math.Min(1f, sample/(channels*TestGain)))*32767);
            }
            recorded=pos;
        }
        // About 100 ms of recent output at the player's normal buffer size.
        recentRms = (float)Math.Sqrt(.8 * recentRms * recentRms + .2 * block / data.Length);
        energy += block;
        samples += data.Length;
        rms = (float)Math.Sqrt(energy / samples);
        Array.Clear(data, 0, data.Length);
        buffers++;
    }
}

// Compiled only in the disposable QA project. Inspect the generated instances
// directly so a regression at the back of the island is covered too.
public sealed partial class FreeRoamWorld
{
#if UNITY_EDITOR
    internal static void CheckDeckPreview(Action start)
    {
        // Exercise the edit-mode path before entering Play Mode. It must
        // retain the timber meshes without generating the driving colliders.
        OpenPreview();
        UnityEditor.EditorApplication.update+=CheckPreview;
        void CheckPreview()
        {
            if(building!=null) return;
            UnityEditor.EditorApplication.update-=CheckPreview;
            var meshes=preview ? preview.GetComponentsInChildren<MeshFilter>() : null;
            bool valid=preview && preview.GetComponentsInChildren<Collider>().Length==0 &&
                Piers.All(v=>meshes.Any(m=>m.name=="Wharf fittings "+v && m.sharedMesh &&
                    m.GetComponent<MeshRenderer>().sharedMaterial==preview.joinery));
            ClearPreview();
            if(!valid)
            {
                Debug.LogError("Incomplete pier preview or unexpected collision.");
                UnityEditor.EditorApplication.Exit(1);
                return;
            }
            Debug.Log("PASS Harbour preview: all three timber piers, no colliders");
            start();
        }
    }
#endif
    internal Material PanelPaint(bool distant) => distant ? remotePanels[0] : joinery;
    internal bool CheckWallSectors(out string report)
    {
        int rays=0,blocked=0,errors=0;
        foreach(var eye in new[]{Island.Point(441,680,6),Island.Point(441,655,6),
            Island.Point(490,620,5),Island.Point(490,707,5.8f),Island.Point(518,536,7)})
        {
            IndexWalls(eye);
            foreach(var grove in groves)
            foreach(var plant in grove.trees)
            {
                var delta=plant.root-eye;
                if(delta.sqrMagnitude<=130*130) continue;
                float height=plant.height, radius=height*(plant.species==3 ? 1.65f : .78f);
                // Reference: the full wall scan used before indexing.
                bool hidden=false;
                foreach(var wall in shopWalls)
                {
                    var centre=wall.center;
                    float t=Mathf.Abs(delta.x)>Mathf.Abs(delta.z) ? (centre.x-eye.x)/delta.x : (centre.z-eye.z)/delta.z;
                    if(t<=0 || t>=1) continue;
                    var crossing=eye+delta*t-centre;
                    float spread=t*radius+.1f;
                    var half=wall.extents;
                    if(Mathf.Abs(crossing.x)+spread<half.x && Mathf.Abs(crossing.z)+spread<half.z &&
                        crossing.y-t*height*(radius>height ? .65f : .04f)>-half.y && crossing.y+t*height<half.y)
                    { hidden=true; break; }
                }
                rays++;
                if(hidden) blocked++;
                if(BehindShop(eye,plant.root,radius,height)!=hidden) errors++;
            }
        }
        report=$"Tree sightlines: {rays} checked, {blocked} blocked, {errors} differences from full scan";
        return errors==0 && blocked>0;
    }

    // Project visible points on the displaced water through the actual
    // mirror matrix, independent of the coarse water occupancy grid.
    internal bool CheckMirrorCoverage(out string report)
    {
        int visible=0,missed=0;
        var eye=view.transform.position;
        bool active=water.GetFloat("_ReflectionWeight")>0;
        var projection=water.GetMatrix("_ReflectionVP");
        for(int x=-118;x<=118;x+=2)
        for(int z=-118;z<=118;z+=2)
        {
            if(x*x+z*z>118*118) continue;
            var p=new Vector3(eye.x+x,0,eye.z+z);
            if(!WaterLevel(p,out float level)) continue;
            p.y=level;
            var screen=view.WorldToViewportPoint(p);
            if(screen.z<=0 || screen.x<0 || screen.x>1 || screen.y<0 || screen.y>1) continue;
            var delta=p-eye;
            if(-delta.normalized.y<=.036f || Physics.Linecast(eye,p)) continue;
            visible++;
            if(!active) { missed++; continue; }
            var uv=projection.MultiplyPoint(p);
            if(Mathf.Abs(uv.x)>=1 || Mathf.Abs(uv.y)>=1) continue;
            if(Mathf.Abs(mirror.cullingMatrix.MultiplyPoint(p).x)>1.001f) missed++;
        }
        report=$"{visible} water samples, {missed} outside reflection coverage, mirror active: {active}";
        return missed==0;
    }

    internal bool CheckTownLots(out string report)
    {
        float setback=float.PositiveInfinity;
        int conflicts=0;
        // The tower intersects its own hall, as do the stacked storeys of
        // the hotel. Compare walls belonging to different plot centres.
        var plots=GetComponentsInChildren<LODGroup>().Select(g=>g.transform.position).ToArray();
        var owners=shopWalls.Select(w=>{
            var c=w.center;
            c.y=4;
            return plots.OrderBy(p=>(p-c).sqrMagnitude).First();
        }).ToArray();
        for(int i=0;i<shopWalls.Count;i++)
        for(int j=0;j<i;j++)
            if(owners[i]!=owners[j] && shopWalls[i].Intersects(shopWalls[j])) conflicts++;
        foreach(var wall in shopWalls)
        foreach(var road in island.roads)
        foreach(var sample in road.path)
            setback=Mathf.Min(setback,Mathf.Sqrt(wall.SqrDistance(sample.p))-road.half);
        int intrusions=0;
        foreach(var grove in groves)
        foreach(var tree in grove.trees)
            if(OnTownPlot(tree.root,0)) intrusions++;
        foreach(var cell in meadows)
        foreach(var (pose,_) in cell.tufts)
        {
            Vector3 root=pose.GetColumn(3);
            if(Island.InTown(Island.U(root.x),Island.V(root.z)) && OnTownPlot(root,0)) intrusions++;
        }
        report=$"Harbour: closest wall {setback:F2} m from a road edge, {conflicts} intersecting buildings, {intrusions} roots on occupied plots";
        return setback>.4f && conflicts==0 && intrusions==0;
    }

    internal bool CheckReflection(int effects)
    {
        var target=water.GetTexture("_ShoreReflection") as RenderTexture;
        if(effects<2) return !target && water.GetFloat("_ReflectionWeight")==0;
        return mirror && !mirror.enabled && mirror.cameraType==CameraType.Reflection &&
            (mirror.cullingMask & (1<<WaterLayer))==0 && water.GetFloat("_ReflectionWeight")>.9f &&
            target && target.IsCreated() && target.updateCount>0 && target.useMipMap &&
            target.width==Mathf.Min(view.pixelWidth,effects==3 ? 1280 : 896);
    }

    internal Vector3 BushForDrive()
    {
        var bush = groves.SelectMany(g => g.trees)
            .Where(p => p.species == 3 && island.SteepestGrade(p.root.x, p.root.z, 2) < .09f)
            .OrderByDescending(p => p.height).First();
        return bush.root + Vector3.up * (.18f * bush.height);
    }

    internal bool CheckClearance()
    {
        var body = driver.ChassisBounds;
        body.Encapsulate(new Vector3(0, -.1f, 0));
        var clearance = new CarClearance(driver);
        foreach (var model in grasses.Append(models[3, 0]))
        {
            // Sweep tilted grass and a shrub from under the floor past the
            // door. Check the actual transformed mesh corners independently.
            for (int step = 0; step <= 20; step++)
            {
                var root = new Vector3(step * .2f, -.08f, 0);
                var pose = driver.transform.localToWorldMatrix * Matrix4x4.TRS(root,
                    Quaternion.Euler(12, 41, 7), Vector3.one * (model == models[3, 0] ? .3f : 1.2f));
                var original = pose;
                bool visible = clearance.Fit(ref pose, model.reach);
                if (step == 0 && visible || step == 20 && (!visible || pose != original)) return false;
                if (!visible) continue;
                var local = driver.transform.worldToLocalMatrix * pose;
                var b = model.mesh.bounds;
                var ext = new Bounds(local.MultiplyPoint3x4(b.center), Vector3.zero);
                for (int c = 0; c < 8; c++)
                    ext.Encapsulate(local.MultiplyPoint3x4(new Vector3((c&1)==0 ? b.min.x : b.max.x,
                        (c&2)==0 ? b.min.y : b.max.y, (c&4)==0 ? b.min.z : b.max.z)));
                if (ext.Intersects(body)) return false;
            }
        }
        return true;
    }

    internal bool CheckVisibility(out int hidden)
    {
        hidden=0;
        // Sample the upper corners from both edges of the 2 m cache radius.
        // A rejected batch must have terrain above every one of these rays.
        var eye=view.transform.position;
        foreach(var item in scenery)
        {
            var b=item.bounds;
            if(!item.hidden && item.distant && (item.far && b.SqrDistance(eye)<(lastReach-2)*(lastReach-2) ||
                item.renderer.sharedMaterial.GetShaderPassEnabled("DepthNormals")==item.far)) return false;
            if(island.HiddenTile(b.center+Up*(b.extents.y+1),b)) return false;
            if(!island.HiddenTile(eye,b)) continue;
            hidden++;
            for(int i=0;i<4;i++)
            {
                var corner=new Vector3((i&1)==0 ? b.min.x : b.max.x,b.max.y,(i&2)==0 ? b.min.z : b.max.z);
                for(int j=-1;j<=1;j+=2)
                {
                    var origin=eye+new Vector3(j,1.4f,j);
                    var direction=(corner-origin).normalized;
                    bool blocked=false;
                    float length=Vector3.Distance(origin,corner);
                    for(float t=1;t<length;t+=1)
                    {
                        var p=origin+direction*t;
                        if(island.Ground(p.x,p.z)>p.y) { blocked=true; break; }
                    }
                    if(!blocked) return false;
                }
            }
        }
        return hidden>0;
    }

    internal bool CheckMeadows(out int count)
    {
        count=0;
        foreach(var cell in meadows)
            for(int i=0;i<cell.tufts.Count;i++)
            {
                var (matrix,form)=cell.tufts[i];
                Vector3 p=matrix.GetColumn(3);
                if((i<cell.shortCount)!=(form==ShortGrass) || !grasses[form].mesh ||
                    island.clearance[Island.Index(p.x,p.z)]<2.2f ||
                    Mathf.Abs(island.Ground(p.x,p.z)-p.y-.069f)>.001f) return false;
                count++;
            }
        return count>200000 && island.occlusion.Any(value=>value>64);
    }

    internal bool CheckPlanting(out string report)
    {
        int trees = 0, scrub = 0, rocks = 0, coastal = 0, errors = 0;
        float steepTree = 0, steepStone = 0, steepScrub = 0;
        foreach (var grove in groves)
            for(int index=0;index<grove.trees.Count;index++)
            {
                var plant=grove.trees[index];
                bool low = plant.species == 3;
                var p = plant.root;
                float radius = plant.height * (low ? .82f : .19f);
                float grade = island.SteepestGrade(p.x,p.z,radius);
                if (grade > (low ? .60f : .50f) || !ClearOfStones(p,radius)) errors++;
                if(Mathf.Abs(p.y+plant.height*(low ? .18f : .022f)-island.Ground(p.x,p.z))>.001f ||
                    island.clearance[Island.Index(p.x,p.z)]+.001f<1.65f+plant.height*(low ? 1.55f : .76f)) errors++;
                // Check all three meshes against the cached culling bounds.
                var bounds=grove.silhouettes[index];
                bounds.Expand(.002f);
                for(int lod=0;lod<3;lod++)
                {
                    var meshBounds=models[plant.model,lod].mesh.bounds;
                    for(int c=0;c<8;c++)
                    {
                        var corner=new Vector3((c&1)==0 ? meshBounds.min.x : meshBounds.max.x,
                            (c&2)==0 ? meshBounds.min.y : meshBounds.max.y,
                            (c&4)==0 ? meshBounds.min.z : meshBounds.max.z);
                        if(!bounds.Contains(grove.poses[index].MultiplyPoint3x4(corner))) errors++;
                    }
                }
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
        return errors == 0 && trees > 1500 && scrub > 800 && rocks > 0 && coastal > 0;
    }
}
