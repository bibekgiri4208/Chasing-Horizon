using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

[DefaultExecutionOrder(-70), DisallowMultipleComponent, RequireComponent(typeof(AlpineEndlessRoad))]
public sealed class TougeDownhillRun : MonoBehaviour
{
    public TMP_FontAsset labelFont;
    public bool Running { get; private set; }
    public bool Finished { get; private set; }
    public int CheckpointsPassed { get; private set; }
    public const double StartDistance = 18;
    private const double CheckpointSpacing = 160;
    private AlpineEndlessRoad course;
    private Vector3 previous;
    private bool ready;

    private void Awake() => course = GetComponent<AlpineEndlessRoad>();

    private void OnEnable()
    {
        // Also remove the old owned HUD after a play-mode script reload.
        if (!Application.isPlaying) return;
        var legacy = transform.Find("Touge Run");
        if (legacy && legacy.GetComponent<Canvas>()) Destroy(legacy.gameObject);
    }

    private void Update()
    {
        if (!course.StartupReady || !course.driver || TrackSceneLoader.IsLoading) return;
        if (!ready)
        {
            ready = true;
            previous = course.driver.Body.position;
        }
        if (Time.timeScale <= 0) return;
        Vector3 position = course.driver.Body.position;
        if (!Running && !Finished && Crossed(StartDistance, previous, position)) Running = true;
        if (Running)
        {
            double next = StartDistance + (CheckpointsPassed + 1) * CheckpointSpacing;
            if (next < course.FinishDistance - 25 && Crossed(next, previous, position)) CheckpointsPassed++;
            next = StartDistance + (CheckpointsPassed + 1) * CheckpointSpacing;
            if (next >= course.FinishDistance - 25 && Crossed(course.FinishDistance, previous, position))
                Complete();
        }
        previous = position;
        if (Finished)
        {
            if ((Keyboard.current?.enterKey.wasPressedThisFrame ?? false) ||
                (Gamepad.current?.buttonSouth.wasPressedThisFrame ?? false)) RestartRun();
        }
    }

    private bool Crossed(double distance, Vector3 a, Vector3 b)
    {
        var sample = course.SampleAtDistance(distance);
        float before = Vector3.Dot(a - sample.position, sample.forward);
        float after = Vector3.Dot(b - sample.position, sample.forward);
        if (before > 0 || after <= 0) return false;
        Vector3 p = Vector3.Lerp(a, b, Mathf.Clamp01(-before / Mathf.Max(.00001f, after - before)));
        float halfWidth = distance == course.FinishDistance || (course.sakuraPass && distance == StartDistance)
            ? 6f : course.roadHalfWidth + 1;
        return Mathf.Abs(Vector3.Dot(p - sample.position, sample.Right)) <= halfWidth &&
            Mathf.Abs(p.y - sample.position.y) < 3;
    }

    private void Complete()
    {
        Running = false; Finished = true;
        // No timer/result overlay and no unexplained frozen car at the finish.
        // The driver can roll into the runoff or use the normal pause menu.
    }

    public void RestartRun()
    {
        if (!course || !course.StartupReady || !course.driver) return;
        var sample = course.SampleAtDistance(7);
        course.driver.SetRecoveryPose(sample.position, Quaternion.LookRotation(sample.forward));
        course.driver.ResetCar();
        Running = Finished = false;
        CheckpointsPassed = 0;
        previous = course.driver.Body.position;
    }

}
