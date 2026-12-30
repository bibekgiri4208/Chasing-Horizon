using ChasingHorizon.Drag;
using UnityEngine;
using static UnityEngine.Mathf;

// Arcade racing for the island. The garage chassis owns input, suspension,
// collisions, visuals and assisted drifting.
[DisallowMultipleComponent]
[RequireComponent(typeof(TrackCarSelection))]
public sealed class FreeRoamCarController : MonoBehaviour
{
    [Header("Arcade racing")]
    [SerializeField, Range(1, 6)] private float acceleration = 3.25f;
    [SerializeField, Range(1, 8)] private float reverseAcceleration = 4.6f;
    [Tooltip("Fraction of uphill gravity offset under power on driveable slopes.")]
    [SerializeField, Range(0, 1)] private float hillAssist = .82f;
    [SerializeField, Range(5, 16)] private float braking = 11;
    [SerializeField, Range(3, 12)] private float steeringResponse = 6;
    [SerializeField, Range(25, 50)] private float highSpeedTurnRate = 37;

    internal FreeRoamPowertrain Powertrain { get; private set; }
    internal float TopSpeedKmh => Powertrain.TopSpeedKmh;
    internal float ForwardSpeed { get; private set; }
    internal float WheelAngle { get; private set; }
    internal float Steering { get; private set; }
    internal Vector3 RoadNormal { get; private set; } = Vector3.up;
    private ArcadeCarController car;
    private DragEngineAudio sound;
    private float handbrake;

    internal void Bind(ArcadeCarController driver, GarageCar vehicle)
    {
        car = driver;
        Powertrain = new FreeRoamPowertrain(vehicle);
        car.FreeRoam = this;
    }

    internal void CreateAudio(AudioClip scrub, AudioClip squeal)
    {
        var emitter = new GameObject("Free Roam engine");
        emitter.SetActive(false);
        emitter.transform.SetParent(car.transform, false);
        var source = emitter.AddComponent<AudioSource>();
        source.loop = source.playOnAwake = source.bypassReverbZones = true;
        source.dopplerLevel = 0;
        sound = emitter.AddComponent<DragEngineAudio>();
        if (Powertrain.Spec.IsTwinTurboSix) sound.flutter = true;
        sound.SelectEngine(Powertrain.Spec, scrub, squeal);
    }

    internal void ResetHandling(bool driving)
    {
        Steering = WheelAngle = ForwardSpeed = handbrake = 0;
        RoadNormal = Vector3.up;
        if (!sound) return;
        sound.gameObject.SetActive(driving);
        if (driving) UpdateAudio(0, 0, 0);
    }

    private void UpdateAudio(float speed, float tread, float scrub)
    {
        var p = Powertrain;
        sound.Follow(p.Rpm, p.SoundThrottle, p.SoundLoad, p.Spec.Boost, p.Spec.Shaft, p.IsShifting,
            p.IsRevLimiterActive, speed, tread, p.Spec.tyreRadius, scrub,
            benchTwinTurboThrottle: p.Spec.IsTwinTurboSix ? p.TurboThrottle : null);
    }

    internal void Step(Vector3 normal, Vector3 surfaceVelocity, float dt, bool drifting, float rearSlipSpeed)
    {
        var body = car.Body;
        RoadNormal = car.GroundedFraction >= .5f ? normal : Vector3.up;
        Vector3 forward = Vector3.ProjectOnPlane(body.rotation * Vector3.forward, normal).normalized;
        Vector3 velocity = Vector3.ProjectOnPlane(body.linearVelocity - surfaceVelocity, normal);
        ForwardSpeed = Vector3.Dot(velocity, forward);
        float speed = velocity.magnitude;
        float steer = car.SteeringInput;
        float rate = Abs(steer) < .01f || steer * Steering < 0 ? 10 :
            steeringResponse * Lerp(1.4f,1,InverseLerp(4,16,speed));
        Steering = MoveTowards(Steering, steer, rate * dt * (car.Water?.Steering ?? 1));
        handbrake = MoveTowards(handbrake, car.IsHandbraking ? 1 : 0, dt * (car.IsHandbraking ? 10 : 4));
        WheelAngle = Steering * Lerp(37, 7, InverseLerp(0, 30, speed));
        Powertrain.Step(dt, ForwardSpeed, rearSlipSpeed, car.AcceleratorPedal, car.BrakePedal,
            car.GroundedFraction == 0 || car.IsHandbraking, acceleration, reverseAcceleration, car.EnginePowerMultiplier);

        float loose = 0;
        for (int i = 0; i < 4; ++i)
            if (car.TryGetWheelContact(i, out var contact) &&
                TireEffectSurface.Resolve(contact.surface) != TireEffectSurface.Kind.Road)
                loose += .25f;

        // The shared arcade controller owns both steering and pace during a slide.
        if (!drifting && car.GroundedFraction >= .5f)
            Drive(normal, forward, velocity, speed, loose, dt);
        if (sound)
        {
            if (!sound.gameObject.activeSelf) sound.gameObject.SetActive(true);
            float scrub = Max(handbrake * speed, Max(rearSlipSpeed,
                Abs(Vector3.Dot(velocity, Vector3.Cross(normal, forward))) - 1.4f));
            UpdateAudio(speed, speed * car.GroundedFraction, scrub * (car.GroundedFraction - loose));
        }
    }

    private void Drive(Vector3 normal, Vector3 forward, Vector3 velocity, float speed, float loose, float dt)
    {
        var body = car.Body;
        // Steer independently of throttle. Retain a useful turn rate at
        // highway speed and blend it out near rest so the car can't pivot.
        float direction = Sign(ForwardSpeed);
        float turnRate = Lerp(84, highSpeedTurnRate, InverseLerp(5, 29, speed));
        float targetYaw = Steering * direction * turnRate * Deg2Rad * Clamp01(Abs(ForwardSpeed) / 4)
            * (1 + handbrake * .32f) * (car.Water?.Steering ?? 1);
        float yaw = Vector3.Dot(body.angularVelocity, normal);
        body.AddTorque(normal * ((targetYaw - yaw) * (1 - Exp(-18 * dt)) / dt), ForceMode.Acceleration);

        // Rotate road momentum with the chassis. Leaving the normal component
        // to the suspension keeps steering and gas from launching the car.
        float error = Vector3.SignedAngle(velocity, forward * direction, normal) * Deg2Rad;
        float wetGrip = car.Water?.Grip ?? 1;
        float grip = Lerp(14, 2, handbrake) * (1 - .35f * loose) * wetGrip;
        float angle = error * (1 - Exp(-grip * dt)) + yaw * dt * .55f * (1 - handbrake);
        float maxAngle = Lerp(26, 16, loose) * dt / Max(1, speed) * wetGrip;
        Vector3 turned = Quaternion.AngleAxis(Clamp(angle, -maxAngle, maxAngle) * Rad2Deg, normal) * velocity;
        Vector3 along = speed > .1f ? turned.normalized : forward * direction;

        // Ease off in a committed high-speed turn. Small course corrections
        // cost no speed, and braking always takes priority over the throttle.
        float corner = InverseLerp(.32f, 1, Abs(Steering)) * InverseLerp(15, 26, speed);
        float drive = Powertrain.DriveAcceleration * (1 - corner) * (1 - loose * .14f) * (car.Water?.Drive ?? 1);
        float coast = (1 - Abs(Powertrain.Pedal)) * Lerp(.18f, 1.2f, speed / 9);
        // Rolling losses build with speed so loose ground cannot swallow
        // the first part of a pedal press, especially under water.
        float resistance = coast + loose * .35f * Clamp01(speed / 4) + corner * 4;
        float slow = Max(resistance, Max(braking * Powertrain.Brake, handbrake * 6));
        float limit = Powertrain.Gear < 0 ? FreeRoamPowertrain.ReverseKmh : TopSpeedKmh;
        slow = Max(slow, Clamp((speed - limit / 3.6f) * 2, 0, braking));
        // Launch along the wheels even if gravity or a bump started a slide.
        // At speed retain the familiar arcade steering along the travel path.
        Vector3 driveAxis = Vector3.Lerp(forward, along * direction, InverseLerp(.5f, 3, speed));
        Vector3 gravity = body.useGravity ? Physics.gravity : Vector3.zero;
        float grade = Vector3.Dot(gravity, forward);
        float support = InverseLerp(.65f,.8f,normal.y);
        float pedal = Powertrain.Gear < 0 ? car.BrakePedal : car.AcceleratorPedal;
        float launch = 1 - InverseLerp(.1f, 2, speed);
        float assist = 0;
        if (Powertrain.Brake > .01f)
            assist = launch * Clamp01(Powertrain.Brake * 5);
        else if (grade * Powertrain.Gear < 0 && !car.IsHandbraking)
            assist = Lerp(hillAssist * Abs(Powertrain.Pedal), Clamp01(pedal * 5), launch);
        Vector3 uphill = -forward * (grade * support * assist);
        float stop = Max(0, speed / dt + Vector3.Dot(gravity + uphill, along));
        Vector3 force = (turned - velocity) / dt + driveAxis * drive + uphill - along * Min(slow, stop);
        body.AddForce(force, ForceMode.Acceleration);
    }
}
