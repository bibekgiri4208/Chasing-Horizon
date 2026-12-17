// Isolated Unity project only; playback is exercised with its listener muted.
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Debug = UnityEngine.Debug;

[InitializeOnLoad]
public static class AlpinePoleAudioValidation
{
    private const string Running = "AlpinePoleAudioValidation.Running";
    private static GameObject root;
    private static AlpineRoadsidePost post;
    private static Rigidbody car;
    private static BoxCollider carShape;
    private static AudioClip clip;
    private static AudioSource voice;
    private static Mesh mesh;
    private static Vector3 strikePosition;
    private static int stage;
    private static float started, struckAt;
    private static bool observedPlayback;
    private static double deadline;

    static AlpinePoleAudioValidation() { EditorApplication.update += Update; }

    public static void Begin()
    {
        try
        {
            File.WriteAllText("PoleAudioValidation.txt", "");
            clip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/Pole Impact.wav");
            Require(clip && clip.channels == 1 && clip.length > .2f && clip.length < .4f,
                "Missing short mono pole impact asset.");
            var samples = new float[clip.samples];
            Require(clip.GetData(samples, 0), "Cannot read impact PCM.");
            float peak = samples.Max(s => Mathf.Abs(s));
            double rms = Math.Sqrt(samples.Average(s => (double)s * s));
            Require(peak > .7f && peak < .9f && rms > .03 && rms < .4 &&
                Mathf.Abs(samples[0]) < .001f && Mathf.Abs(samples[samples.Length - 1]) < .001f,
                "Impact is silent, clipped, or has a hard boundary click.");
            string guid = AssetDatabase.AssetPathToGUID("Assets/Audio/Pole Impact.wav");
            Require(File.ReadAllText(AlpineEndlessBuilder.ScenePath).Contains("poleImpactSound: {fileID: 8300000, guid: " + guid),
                "The shipped Alpine scene is not wired to the impact clip.");
            File.WriteAllText("PoleAudioValidation.txt",
                $"Asset: {clip.length:F3}s mono; peak {peak:F3}; RMS {rms:F3}; silent endpoints; scene reference assigned.\n");
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            new GameObject("Muted validation listener", typeof(Camera), typeof(AudioListener));
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefab/Cars/Red Coupe.prefab");
            ((GameObject)PrefabUtility.InstantiatePrefab(prefab)).transform.position = new Vector3(0, 3, -20);
            EditorSceneManager.SaveScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene(), "Assets/Pole Audio Test.unity");
            AudioListener.volume = 0; // Test the audio engine without playing into the user's speakers.
            AudioListener.pause = false;
            SessionState.SetBool(Running, true);
            EditorApplication.isPlaying = true;
        }
        catch (Exception error) { Fail(error); }
    }

    private static void Update()
    {
        if (!SessionState.GetBool(Running, false) || !EditorApplication.isPlaying || EditorApplication.isCompiling) return;
        try
        {
            if (deadline == 0) deadline = EditorApplication.timeSinceStartup + 45;
            Require(EditorApplication.timeSinceStartup < deadline, "Pole audio test timed out.");
            if (stage == 0)
            {
                AudioListener.volume = 0;
                AudioListener.pause = false; // Batch-mode Play Mode can begin with its listener paused.
                clip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/Pole Impact.wav");
                var driver = UnityEngine.Object.FindAnyObjectByType<ArcadeCarController>();
                if (!driver || !driver.Body) return;
                driver.enabled = false;
                car = driver.Body;
                car.useGravity = false;
                carShape = driver.GetComponent<BoxCollider>();
                root = new GameObject("Streamed audio test chunk");
                var builder = new AlpineMesh();
                builder.ReflectorPost();
                mesh = builder.ToMesh("Audio test post");
                post = new GameObject("Knockable audio test post").AddComponent<AlpineRoadsidePost>();
                post.transform.SetParent(root.transform, false);
                post.Initialize(mesh, AssetDatabase.LoadAssetAtPath<Material>("Assets/Alpine/Alpine Props Toon.mat"), clip);
                Require(root.GetComponentsInChildren<AudioSource>().Length == 0, "Unhit posts allocate/play audio sources.");
                car.rotation = Quaternion.identity;
                Vector3 offset = Vector3.Scale(carShape.center, car.transform.lossyScale);
                float nose = carShape.size.z * car.transform.lossyScale.z * .5f;
                car.position = Vector3.up * .55f - Vector3.forward * (nose + .8f) - offset;
                car.transform.SetPositionAndRotation(car.position, car.rotation);
                Physics.SyncTransforms();
                car.linearVelocity = Vector3.forward * 12;
                started = Time.time;
                stage = 1;
                return;
            }
            if (stage == 1)
            {
                Require(Time.time < started + 2, "A moving car did not trigger the impact.");
                if (!post.IsKnockedOver) return;
                var sources = root.GetComponentsInChildren<AudioSource>();
                Require(sources.Length == 1, "Impact did not emit exactly one sound.");
                voice = sources[0];
                Require(voice.clip == clip && !voice.loop &&
                    voice.spatialBlend == 1 && voice.minDistance >= 4 && voice.maxDistance <= 40 &&
                    voice.volume > .25f && voice.volume <= .85f && voice.pitch >= .94f && voice.pitch <= 1.08f &&
                    !voice.ignoreListenerPause && !voice.ignoreListenerVolume,
                    $"Impact settings incorrect: clip {voice.clip}, loop {voice.loop}, spatial {voice.spatialBlend}, " +
                    $"range {voice.minDistance}/{voice.maxDistance}, volume {voice.volume}, pitch {voice.pitch}, " +
                    $"ignore listener pause/volume {voice.ignoreListenerPause}/{voice.ignoreListenerVolume}.");
                Require(voice.transform.parent == root.transform, "Impact follows the flying pole instead of the strike.");
                strikePosition = voice.transform.position;
                var hit = typeof(AlpineRoadsidePost).GetMethod("TryKnockOver", BindingFlags.NonPublic | BindingFlags.Instance);
                hit.Invoke(post, new object[] { carShape });
                hit.Invoke(post, new object[] { carShape });
                Require(root.GetComponentsInChildren<AudioSource>().Length == 1, "Repeated contact retriggered the impact sound.");
                struckAt = Time.time;
                observedPlayback = voice.isPlaying;
                stage = 2;
                return;
            }
            if (voice && voice.isPlaying) observedPlayback = true;
            if (Time.time < struckAt + .15f) return;
            Require(observedPlayback,
                $"Audio engine did not start the impact: sample rate {AudioSettings.outputSampleRate}, " +
                $"listener paused {AudioListener.pause}, editor audio muted {EditorUtility.audioMasterMute}.");
            if (voice) Require(Vector3.Distance(voice.transform.position, strikePosition) < .001f, "Impact emitter moved with debris.");
            if (Time.time < struckAt + .65f) return;
            Require(!voice && root.GetComponentsInChildren<AudioSource>().Length == 0, "Finished impact voice leaked.");
            UnityEngine.Object.Destroy(root);
            UnityEngine.Object.Destroy(mesh);
            File.AppendAllText("PoleAudioValidation.txt",
                "PASS: real car hit starts one non-looping spatial impact; repeated contact does not retrigger; " +
                "gain/pitch and master-volume/pause routing correct; sound stays at strike and cleans up after playback. " +
                "Audio engine playback checked with the isolated listener muted, not a subjective listening review.\n");
            SessionState.SetBool(Running, false);
            Debug.Log(File.ReadAllText("PoleAudioValidation.txt"));
            EditorApplication.Exit(0);
        }
        catch (Exception error) { Fail(error); }
    }

    private static void Require(bool condition, string message) { if (!condition) throw new Exception(message); }
    private static void Fail(Exception error)
    {
        SessionState.SetBool(Running, false);
        File.AppendAllText("PoleAudioValidation.txt", "FAIL: " + error);
        Debug.LogException(error);
        EditorApplication.Exit(1);
    }
}
