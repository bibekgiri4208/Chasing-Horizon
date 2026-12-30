using UnityEngine;
using static UnityEngine.Mathf;

[System.Serializable]
public sealed class VehicleWaterSettings
{
    public bool enabled = true;
    [Header("Immersion (metres, seconds)")]
    [Min(.1f)] public float fullDepth = .95f;
    [Min(0)] public float floorClearance = .17f;
    [Min(.2f)] public float roofHeight = 1.55f;
    [Min(.01f)] public float enterTime = .13f, exitTime = .24f;
    [Header("Resistance and remaining control at full depth")]
    [Min(0)] public float forwardDrag = .065f, sideDrag = .36f, verticalDrag = .55f;
    [Min(0)] public float speedDrag = .005f;
    [Min(0)] public float maxDeceleration = 5.5f;
    [Range(0,1)] public float acceleration = .8f, traction = .8f, steering = .87f;
    [Header("Entry and side spray")]
    [Min(1)] public float fullSpraySpeed = 18, fullImpactSpeed = 7;
    [Range(0,1)] public float turnBoost = .48f;
    [Range(0,60)] public int entryDrops = 24;
    [Range(0,200)] public float dropsPerWheelPerSecond = 108;
    [Min(0)] public float sprayHeight = .95f, sprayWidth = 3.8f;
    [Range(.02f,.5f)] public float dropSize = .075f;
    [Range(.1f,1.8f)] public float splashSize = .73f;
    [Range(32,2048)] public int particleBudget = 480;
    [Header("Local surface")]
    [Range(128,1024)] public int resolution = 512;
    [Range(12,64)] public float patchMetres = 36;
    [Range(0,.4f)] public float displacement = .16f;
    [Range(0,3)] public float normalStrength = 1;
    [Range(0,2)] public float foam = 1;
    [Range(0,1)] public float foamBreakup = .85f;
    [Range(.1f,2)] public float rippleInterval = .65f;
    [Range(.3f,4)] public float rippleLife = 1.55f;
    [Min(.1f)] public float rippleSpeed = 1.7f;
    [Range(0,2)] public float bowStrength = 1;
    [Range(.3f,6)] public float wakeLife = 2.9f;
    [Range(.05f,.75f)] public float wakeSpread = .28f;
    [Range(.1f,1)] public float wakeWidth = .45f;
    [Header("Amphibious (opt in)")]
    public bool amphibious;
    [Min(.1f)] public float draft = .38f;
    [Min(0)] public float buoyancy = 1.45f, floatDamping = 3.5f;
    [Min(0)] public float propulsion = 5, rudder = 1.2f;
}

// One instance per active driver. Tick after suspension resolves, before
// either handling model submits road forces. No changes to engine inputs.
internal sealed class VehicleWater
{
    private readonly ArcadeCarController car;
    private readonly FreeRoamWorld surface;
    private readonly VehicleWaterSettings s;
    private readonly WaterTrail trail;
    private readonly WaterSpray spray;
    private struct Probe
    {
        internal Vector3 point;
        internal float depth, ripple, drops, cooldown;
        internal bool entered;
    }
    private readonly Probe[] wheels = new Probe[4];
    private float hullRipple;
    internal float Immersion { get; private set; }
    internal float Drive => Lerp(1,s.acceleration,Immersion);
    internal float Grip => Lerp(1,s.traction,Immersion);
    internal float Steering => Lerp(1,s.steering,Immersion);
    internal bool Submerged(int i) => wheels[i].depth > .025f;

    internal VehicleWater(ArcadeCarController driver, FreeRoamWorld water)
    {
        car = driver;
        surface = water;
        s = water.vehicleWater;
        trail = new WaterTrail(s);
        spray = new WaterSpray(driver.transform,s,water.WaterNoise);
    }

    internal void Step(float dt)
    {
        var body = car.Body;
        if (!surface || !s.enabled || body.isKinematic)
        {
            Clear();
            return;
        }
        trail.BeginStep();
        bool nearby = surface.NearWater(body.position);
        if (!nearby && Immersion == 0) return;

        Vector3 centre = default;
        float wet = 0, hull = 0;
        for (int i=0; i<4; i++)
        {
            ref var w = ref wheels[i];
            Vector3 bottom = car.WaterProbe(i, out Vector3 rest);
            centre += rest * .25f;
            w.point = bottom;
            w.depth = 0;
            if (!nearby || !surface.WaterLevel(bottom,out float y)) continue;
            w.point.y = y;
            w.depth = Max(0,y-bottom.y);
            float submerged = Clamp01((y-rest.y-s.floorClearance)/s.draft);
            wet += Clamp01(w.depth/s.fullDepth) * .25f;
            hull += submerged*.25f;
            if (s.amphibious && submerged > 0)
            {
                float lift = -Physics.gravity.y*s.buoyancy - body.GetPointVelocity(rest).y*s.floatDamping;
                body.AddForceAtPosition(Vector3.up * (.25f*submerged*Max(0,lift)),
                    rest, ForceMode.Acceleration);
            }
        }
        float belly = 0;
        if (nearby && surface.WaterLevel(centre,out float level))
        {
            belly = Max(0,level-centre.y-s.floorClearance);
            centre.y = level;
        }
        float target = .8f*wet + .2f*Clamp01(belly/s.fullDepth);
        if (target == 0 && Immersion == 0 && hull == 0) return;
        float tau = target > Immersion ? s.enterTime : s.exitTime;
        Immersion = Lerp(Immersion,target,1-Exp(-dt/tau));
        if (target == 0 && Immersion < .0001f) Immersion = 0;

        Vector3 forward = Vector3.ProjectOnPlane(body.rotation*Vector3.forward,Vector3.up).normalized;
        Vector3 right = Vector3.Cross(Vector3.up,forward);
        Vector3 v = body.linearVelocity;
        Vector3 planar = new(v.x,0,v.z);
        float speed = planar.magnitude;
        float Damping(float drag) => (1-Exp(-Immersion*drag*dt))/dt;
        float longitudinal = Vector3.Dot(planar,forward), lateral = Vector3.Dot(planar,right);
        Vector3 drag = forward*(longitudinal*Damping(s.forwardDrag+s.speedDrag*speed))
            + right*(lateral*Damping(s.sideDrag+s.speedDrag*speed))
            + Vector3.up*(v.y*Damping(s.verticalDrag));
        if (Immersion > 0)
            body.AddForce(-Vector3.ClampMagnitude(drag,s.maxDeceleration),ForceMode.Acceleration);
        if (s.amphibious && hull > 0)
        {
            float throttle = car.AcceleratorPedal-car.BrakePedal;
            body.AddForce(forward*(s.propulsion*throttle*hull),ForceMode.Acceleration);
            float yaw = car.SteeringInput*s.rudder*Clamp(longitudinal/3,-1,1);
            body.AddTorque(Vector3.up*((yaw-body.angularVelocity.y)*2*hull),ForceMode.Acceleration);
        }

        float motion = InverseLerp(.35f,s.fullSpraySpeed,speed);
        float turn = Clamp(car.SteeringInput + lateral/8,-1,1);
        float skin = 1-InverseLerp(s.roofHeight*.6f,s.roofHeight,belly+s.floorClearance);
        hullRipple -= dt;
        if (belly > 0 && hullRipple <= 0 && skin > 0)
        {
            trail.Ring(centre,forward,.36f*skin*(1-motion),1.48f);
            hullRipple = s.rippleInterval*1.35f;
        }
        for (int i=0; i<4; i++)
        {
            ref var w = ref wheels[i];
            w.cooldown -= dt;
            w.ripple -= dt;
            if (w.depth < .005f) { w.entered = false; w.drops = 0; continue; }
            float side = (i&1)==0 ? -1 : 1;
            Vector3 outward = right*side;
            float contact = Clamp01(w.depth/.28f)*(1-InverseLerp(.6f*s.roofHeight,s.roofHeight,w.depth));
            float intensity = Clamp01(motion*contact*(1+s.turnBoost*(.5f*Abs(turn)-side*turn)));
            float impact = 0;
            if (!w.entered && w.depth > .02f)
            {
                w.entered = true;
                if (w.cooldown <= 0)
                {
                    float fall = Max(0,-body.GetPointVelocity(w.point).y);
                    impact = Clamp01(.8f*motion+fall/s.fullImpactSpeed);
                    w.cooldown = .35f;
                }
            }
            if ((w.ripple <= 0 && contact > 0) || impact > 0)
            {
                // At speed the four spreading wave fronts merge into the
                // bow and wake. Avoid stamping rows of full circles aft.
                float ripple = .44f*Sqrt(contact)*(1-InverseLerp(1.5f,9,speed));
                trail.Ring(w.point,forward,Max(impact,ripple),.18f);
                w.ripple = s.rippleInterval*(.94f+.11f*i);
            }
            w.drops += dt*s.dropsPerWheelPerSecond*intensity;
            int count = (int)w.drops;
            w.drops -= count;
            spray.Emit(w.point,planar,outward,intensity,count,dt);
            spray.Emit(w.point,planar,outward,impact,RoundToInt(impact*s.entryDrops),0);
            if (intensity > 0)
            {
                bool leading = (i<2) == (longitudinal>=0);
                if (leading) trail.Bow(w.point,forward*Sign(longitudinal),outward,intensity);
                else trail.Wake(i&1,w.point,planar,side*Sign(longitudinal),intensity,dt);
            }
        }
    }

    internal void Render() => trail.Render(car.transform.position);
    internal void Clear()
    {
        System.Array.Clear(wheels,0,4);
        Immersion = hullRipple = 0;
        trail.Clear();
        spray.Clear();
    }
    internal void Dispose() { trail.Dispose(); spray.Dispose(); }
}
