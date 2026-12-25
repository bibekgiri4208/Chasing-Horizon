using UnityEngine;

// Seat-space choreography for the one hand shared by the shifter and brake.
// The drivetrain responds immediately; the visible controls wait for contact.
internal sealed class DriverControls
{
    private enum Handle { Wheel, Stick, Brake }
    private readonly Transform stick, brake, knobGrip, brakeGrip;
    private readonly float side;
    private Handle destination;
    private Pose hand, departure;
    private float travel, duration, startReach, startOpen;
    private int selected, shiftingTo;
    private float shift, pull, dwell;
    private bool pullRequested;

    internal float Reach { get; private set; }
    internal float Open { get; private set; }

    internal DriverControls(Transform stick, Transform brake, float side)
    {
        this.stick = stick;
        this.brake = brake;
        this.side = side;
        knobGrip = Grip(stick, .098f, Quaternion.Euler(17, side * 40, 0));
        brakeGrip = Grip(brake, .138f, Quaternion.identity);
    }

    private static Transform Grip(Transform lever, float height, Quaternion rotation)
    {
        var grip = new GameObject("Grip").transform;
        grip.SetParent(lever, false);
        grip.SetLocalPositionAndRotation(Vector3.up * height, rotation);
        return grip;
    }

    private static Pose OnLever(Transform lever, Transform grip) =>
        new(lever.localPosition + lever.localRotation * grip.localPosition, lever.localRotation * grip.localRotation);

    internal Pose Animate(Pose rim, int gear, bool braking, float dt)
    {
        if (dt == 0)
        {
            // Camera cuts and resets start in the current pose, with no stale
            // shifts or taps from before the cut.
            destination = braking ? Handle.Brake : Handle.Wheel;
            selected = shiftingTo = gear;
            pull = braking ? 1 : 0;
            pullRequested = false;
            shift = dwell = 0;
            travel = 1;
        }
        else
        {
            // A drift kick can be shorter than the trip from the rim. Finish
            // a throw already in progress, then prioritise even a one-frame tap.
            if (braking && pull < 1) pullRequested = true;
            dwell = Mathf.Max(0, dwell - dt);
            Handle wanted = selected != shiftingTo ? Handle.Stick :
                pullRequested || braking || pull > 0 ? Handle.Brake :
                gear != selected || dwell > 0 ? Handle.Stick : Handle.Wheel;
            if (wanted != destination)
            {
                destination = wanted;
                departure = hand;
                startReach = Reach;
                startOpen = Open;
                travel = dwell = 0;
                duration = wanted == Handle.Wheel ? .21f : Mathf.Lerp(.165f, .11f, Reach);
            }

            if (travel < 1) travel = Mathf.Min(1, travel + dt / duration);
            else if (destination == Handle.Brake) MoveBrake(braking, dt);
            else if (destination == Handle.Stick) MoveStick(gear, dt);
        }

        stick.localRotation = GateRotation();
        // Draw the handle up and slightly inwards around its fixed base.
        // The wrist turns around the grip as the elbow comes back.
        float raised = Ease(pull);
        brake.localRotation = Quaternion.Euler(42 - 18 * raised, 0, side * 8 * raised);
        brakeGrip.localRotation = Quaternion.AngleAxis(side * (57 + 19 * raised), Vector3.up);
        Pose target = destination switch
        {
            Handle.Stick => OnLever(stick, knobGrip),
            Handle.Brake => OnLever(brake, brakeGrip),
            _ => rim
        };
        float t = Ease(travel);
        Reach = Mathf.Lerp(startReach, destination == Handle.Wheel ? 0 : 1, t);
        float spread = destination == Handle.Stick ? .26f : .04f;
        Open = Mathf.Lerp(startOpen, 1, Ease(travel * 3.5f));
        Open = Mathf.Lerp(Open, destination == Handle.Wheel ? 0 : spread, Ease((travel - .62f) / .38f));
        if (travel >= 1) return hand = target;

        // Lift over the knob and withdraw towards the driver to clear the
        // spokes. On return, intercept the *moving* rim, not the old grip.
        float arc = 4 * t * (1 - t) * (1 - .65f * startOpen);
        hand.position = Vector3.Lerp(departure.position, target.position, t)
            + new Vector3(0, .054f, Mathf.Lerp(-.094f, -.013f, Reach)) * arc;
        hand.rotation = Quaternion.Slerp(departure.rotation, target.rotation, t);
        return hand;
    }

    private void MoveBrake(bool braking, float dt)
    {
        if (pullRequested)
        {
            pull = Mathf.MoveTowards(pull, 1, dt / .09f);
            if (pull == 1)
            {
                pullRequested = false;
                dwell = .055f;
            }
        }
        else if (!braking && dwell == 0) pull = Mathf.MoveTowards(pull, 0, dt / .12f);
    }

    private void MoveStick(int gear, float dt)
    {
        if (selected == shiftingTo)
        {
            if (gear == selected) return;
            shiftingTo = gear;
            shift = 0;
        }
        shift = Mathf.Min(1, shift + dt / .12f);
        if (shift == 1)
        {
            selected = shiftingTo;
            dwell = .11f; // Stay on the knob for closely spaced changes.
        }
    }

    private Quaternion GateRotation()
    {
        static int Lane(int gear) => gear < 0 ? 1 : (gear - 1) / 2 - 1;
        static float Throw(int gear) => gear < 0 || gear % 2 == 0 ? -10 : 10;
        float lane = Lane(selected), pitch = Throw(selected);
        if (selected != shiftingTo)
        {
            // Cross the H gate only while passing through neutral.
            lane = Mathf.Lerp(lane, Lane(shiftingTo), Ease((shift - .3f) / .4f));
            pitch = Lane(selected) == Lane(shiftingTo)
                ? Mathf.Lerp(pitch, Throw(shiftingTo), Ease(shift))
                : pitch * (1 - Ease(shift / .34f)) + Throw(shiftingTo) * Ease((shift - .66f) / .34f);
        }
        return Quaternion.Euler(pitch, 0, -lane * 9);
    }

    private static float Ease(float t) => Mathf.SmoothStep(0, 1, t);
}
