using UnityEngine;

// Runs only while the Animator is in its default idle state.
public sealed class RacerIdleVariations : StateMachineBehaviour
{
    [SerializeField, Min(0.1f)] private float minWait = 3f;
    [SerializeField, Min(0.1f)] private float maxWait = 6f;
    [SerializeField, Min(0f)] private float blendSeconds = .9f;

    internal static readonly int OriginalIdle = Animator.StringToHash("Base Layer.Original Idle");
    internal static readonly int DwarfIdle = Animator.StringToHash("Base Layer.Dwarf Idle");
    private float playAt;
    private bool waiting;
    private bool queued;

    public override void OnStateEnter(Animator animator, AnimatorStateInfo stateInfo, int layerIndex)
    {
        waiting = false;
        queued = false;
    }

    public override void OnStateUpdate(Animator animator, AnimatorStateInfo stateInfo, int layerIndex)
    {
        if (queued || animator.IsInTransition(layerIndex)) return;
        if (!waiting)
        {
            // Don't count the blend back to Neutral Idle as part of its wait.
            float wait = Random.Range(minWait, Mathf.Max(minWait, maxWait));
            playAt = stateInfo.normalizedTime + wait / Mathf.Max(.01f, stateInfo.length);
            waiting = true;
        }
        if (stateInfo.normalizedTime < playAt) return;

        queued = true;
        int next = Random.Range(0, 2) == 0 ? OriginalIdle : DwarfIdle;
        // Start at the variation's quiet lead-in so the weight shift grows out
        // of the current stance instead of joining a gesture mid-motion.
        animator.CrossFadeInFixedTime(next, blendSeconds, layerIndex, 0f);
    }
}
