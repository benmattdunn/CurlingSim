using System;
using System.Collections;
using System.Collections.Generic;
using Unity.Burst.CompilerServices;
using UnityEngine;
using UnityEngine.SocialPlatforms.Impl;
using UnityEngine.UIElements;

[RequireComponent(typeof(Rigidbody))]

public class ThrustScript : MonoBehaviour
{

    [SerializeField] public bool enableSliceFriction = true;
    [SerializeField] public bool enableCurlAway = true;
    /// <summary>
    /// AI code section for full demo of the forces 
    /// </summary>
    [SerializeField] public bool gearOn = false; //gear in forces.
    [SerializeField] public bool rideOn = false; //goes full on mode. 



    public Rigidbody rb; //readable 
    private bool thrusting;

    //must be floats.
    float mass = 18.53f;         //kg
    float momentOfInteria = 0.15f;          // kg m^2, moment of inertia about the centre (questionable). 
    float radiusToRails = 0.065f;         // m, distance from centre to each rail

    public float Speed = 0;
    public float Spin = 0;

    //friction coefficents. 
    public bool useConstantMu = false;

    public float iceAlpha = 0.0087f; //function that changes with velocity covered in this area. 
    public float constantMu = 0;

    //the position of the thing in relation to it's distance to gravity. 
    private Vector3 fauxGravityPosition = new Vector3(0, 0, 0);

    float G_constant = 0.00000000006674f;
    [SerializeField] private Vector3 distanceToPlanetCore = new Vector3(0, -6.371e6f, 0); //whatever planet to exist on. 
    [SerializeField] private float massOfPlanet = 5.972e24f;

    float probeOffset = 0.1f;

    //trick this prevents static friction of the sim, technically the curling thing holds just above in reality. 
    float hoverGap = 0.1f;
    int ringProbeCount = 0;

    [SerializeField] private LayerMask groundMask = ~0;
    //this actually is the gravitation constant; I'm doing it this way as a factual laugh rather then the proper way that it's simplied too so you could factually change the worlds mass itself. 

    public float realGravityNewtons = 0f;          //as a force between the two objects. 
    public float realGravityAcceleration = 9.8f;   //ass an acceleration. Is calculated. 


    //private float kineticMu = 0.026f; 


    //current starting postions 
    private Vector3 startPos = new Vector3(0f, 0.1f, -11.2f);
    [SerializeField] private Vector3 startRot;


    private List<GroundProbe> probes = new List<GroundProbe>();

    private int sliceCounter = 2;
    private List<sliceHelper> sliceHelpers = new List<sliceHelper>(); //for orgnaizational or data shitting. Yay~! 


    private double launchSpeed = 0;

    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        rb = GetComponent<Rigidbody>();


    }


    // Update is called once per frame
    private void Awake()
    {

        rb = GetComponent<Rigidbody>();
        this.BuildProbes(); //attach 'sensors' that control friction, in the simpliest example we only deal with one. This is in this implimentation only used for gravity. 
        this.BuildSlices(); //attach the actual sections that control the proportional torque, they are 'fixed areas' of the thing. 
        this.realGravityNewtons = FauxGravity(this.fauxGravityPosition, this.distanceToPlanetCore, this.G_constant, this.massOfPlanet, this.mass); //gets the force. 
        this.realGravityAcceleration = this.realGravityNewtons / this.mass; //as acceleration. F=M*a
        //rb.isKinematic = true;
        rb.useGravity = false;
        rb.angularDamping = 0f;
        rb.mass = this.mass; // not crucial but can matter for collisions. 

    }


    //used for setup of the base probe, could be used for the scanner as well. This is just overdone coding here. 
    private void BuildProbes()
    {
        probes.Clear();

        // index 0: core, straight below the centre
        probes.Add(MakeProbe("Probe_Core", new Vector3(0f, -probeOffset, 0f)));

        // indices 1..N: evenly spaced around the core
        for (int i = 0; i < ringProbeCount; i++)
        {
            float angle = i * (2f * Mathf.PI / ringProbeCount);   // radians
            Vector3 local = new Vector3(Mathf.Cos(angle) * radiusToRails,
                                        -probeOffset,
                                        Mathf.Sin(angle) * radiusToRails);
            probes.Add(MakeProbe($"Probe_{i + 1}", local));
        }
    }
    private void BuildSlices()
    {
        sliceHelpers.Clear();                              // safe to call again if the count changes
        for (int k = 0; k < sliceCounter; k++)
        {
            sliceHelper s = new sliceHelper();
            s.width = SliceWidth(k, sliceCounter);         // fixed geometry, so set it once here
            sliceHelpers.Add(s);
            
        }
    }

    private GroundProbe MakeProbe(string name, Vector3 localPos)
    {
        GameObject obj = new GameObject(name);
        obj.transform.SetParent(transform, false);
        obj.transform.localPosition = localPos;

        GroundProbe p = obj.AddComponent<GroundProbe>();
        p.maxDistance = hoverGap;
        p.mask = groundMask;
        return p;
    }

    public void launch(float position, float velocity, float angle, float omega) {
        setStartingPos(position, 0f);                                   // lateral offset across the hack
        rb.rotation = Quaternion.identity;                              // square to the sheet

        Vector3 heading = Quaternion.Euler(0f, angle, 0f) * Vector3.forward;   // world +Z, angle in degrees
        rb.linearVelocity = heading * velocity;
        rb.angularVelocity = Vector3.up * omega;
        ledger.Reset(rb.linearVelocity, omega, rb.position); //ai inserted this line

    }

    public void setStartingPos(float xOffset, float yOffset) {
        this.rb.position = new Vector3(startPos.x + xOffset, startPos.y + yOffset, startPos.z);
    }

    // sweep selection (set by LaunchPanel)
    public float sweepSplit = 0f;   // -1 = back of stone, +1 = front, along heading
    public float sweepHigh = 0f;   // sweep offset for slices in front of the split
    public float sweepLow = 0f;   // sweep offset for slices behind the split


    //changed to get arround float roundig
    public void SetSweep(float split, float left, float right)                    
    {
        for (int s = 0; s < sliceHelpers.Count; s++)
        {
            float side = Mathf.Sin((s + 0.5f) * SliceWidth(s, sliceCounter));     
            sliceHelpers[s].MuLocalOffset = (side >= split) ? left : right;       
        }
    }




    public void resetPosition()
    {
        rb = GetComponent<Rigidbody>();          // safety if not set
        rb.linearVelocity = Vector3.zero;       // stop sliding
        rb.angularVelocity = Vector3.zero;       // stop spinning
        rb.position = startPos;                  // back to start
        rb.rotation = Quaternion.identity;       // square to the sheet

        transform.SetPositionAndRotation(startPos, Quaternion.identity);  // sync the visual immediately
    }


    private const float dt = 0.01f; //min uings 
    private double lastMajorSimTime = 0;
    private double currentTime = 0;
    long TimeStepsToRender = 0;




    private void Update()
    {
        currentTime = Time.timeAsDouble;
        if (lastMajorSimTime == 0) {
            lastMajorSimTime = currentTime; //set
        }

        //there's two things in this, one is the resoltion of the sim that is 10ms, and the other is the 
        if ((currentTime - lastMajorSimTime) >= (double)dt)
        {
            TimeStepsToRender = (long)((currentTime - lastMajorSimTime) / dt); // this turns this into a value. 
            lastMajorSimTime += TimeStepsToRender * dt; //incase of short times.
            float normal = getNormal(); //recaculate normal force every time for shiggles. 

            for (long k = 0; k < TimeStepsToRender; k++) {
                //do the rendering updates. 
                updateGravity(TimeStepsToRender * dt); //this method is mostly a trick. 

                //Vector3 vh = new Vector3(this.rb.linearVelocity.x, 0f, this.rb.linearVelocity.z); //gets magintude of horizontal only. 
                Vector2 vh = new Vector2(this.rb.linearVelocity.x, this.rb.linearVelocity.z); //unity has werid orintations don't ask. So Z is the horizontal. 
                //get the actual angular acceleration from the ridgid body;
                float Omega         = this.rb.angularVelocity.y; //our rotation from above; unity is werid. 
                float heading       = this.Heading(vh);

                //float sweep_k = 0; //placeholder. 

                Vector2 vNext = vh;
                float OmegaNext = Omega;
                ledger.Begin(vNext, OmegaNext); //ai inserted this line

         
                    for (int s = 0; s < this.sliceHelpers.Count; s++)
                    {
                        sliceHelper slice = sliceHelpers[s];
                        slice.angle = SliceAngle(heading, s, sliceCounter);                         //get the angle 
                        slice.normal = SliceNormal(normal, s, sliceCounter);                         //get the proportion of the normal force that this slice represents. 
                        slice.pointVelocity = PointVelocity(vh, Omega, slice.angle, this.radiusToRails);    //gets both the XY offsets. 
                        slice.speed = slice.pointVelocity.magnitude;                                //auto pulls the magnitude. 
                        slice.mu = MuAt(slice.speed, slice.MuLocalOffset);                                   //pull the friction for this specific slice. 
                        slice.mass = this.mass / (float)this.sliceHelpers.Count;

                        slice.VelocityChange = this.getFrictionDecelatation(slice.normal, slice.mu, this.realGravityAcceleration, slice.mass, dt); //get it in netwons.
                        slice.force = -slice.mu * slice.normal * slice.pointVelocity.normalized; //for werid unity rotations...
                        Vector2 r = this.radiusToRails * new Vector2(Mathf.Cos(slice.angle), Mathf.Sin(slice.angle));  // lever, from the centre
                        slice.torque = r.y * slice.force.x - r.x * slice.force.y;                                          // τ = F·d, (x, z) sign

                        if (enableSliceFriction)
                        {
                            vNext += (slice.force / this.mass) * dt;                     // push: total mass, not slice.mass
                            OmegaNext += (slice.torque / this.momentOfInteria) * dt;         // twist
                        }
                    }
                ledger.Tally(Force.Friction, vNext, OmegaNext); //ai inserted this line
                
                //neat part - side thrust - this is generally the part that I wanted to focus on but it's the smallest force in the thing, but the one I find most in



                //if(Omega == 0f || )
                //old two boundary method, a bad way of doing this. 
                //get the two point velocities based on the rotation. 
                //Vector2 vTop = PointVelocity(vh, Omega, heading, this.radiusToRails);
                //Vector2 vBottom = PointVelocity(vh, Omega, heading + Mathf.PI, this.radiusToRails);
                //Vector2 sideDirection = SideDirection(heading);

                //dot products of the top and bottom (standard matrix, it's magic). 
                //float sideTop = Vector2.Dot(vTop, sideDirection);   // + = moving left of heading
                //float sideBottom = Vector2.Dot(vBottom, sideDirection);

                //this simulates boundaries themselves for the thrust which is from low to high only. 
                if (enableCurlAway)
                {
                    if (Omega != 0f)                                   // no spin nothing to spin off off. 
                    {
                        int step = (Omega > 0f) ? -1 : +1;             // ω > 0 → clockwise → ahead is k-1
                        int n = sliceHelpers.Count;
                        for (int i = 0; i < n; i++)
                        {
                            int ahead = (i + step + n) % n;            // wraps direction for single sided 
                            float dMu = sliceHelpers[ahead].mu - sliceHelpers[i].mu;
                            if (dMu >= 0f)                      // uphill only against a higher friction
                            {

                                float angle = sliceHelpers[i].angle + step * SliceWidth(i, n) / 2; //this is just a lazymans trick of shifting the angle. 
                                Vector2 railDir = Mathf.Sign(Omega) * new Vector2(Mathf.Sin(angle), -Mathf.Cos(angle));
                                Vector2 F = -dMu * sliceHelpers[i].normal * railDir; //subtract the friction at the point difference that's already been calculated for this turn. 
                                Vector2 r = RingOffset(angle, radiusToRails); //suggestion to use the point off the rails to get this isntead. 
                                float torqueAtPoint = r.y * F.x - r.x * F.y; //sum the vectors, basically the pivot point from this of the boundary condition reduced to a single vector. 

                                vNext += (F / mass) * dt; //force for this period. 
                                OmegaNext += (torqueAtPoint / momentOfInteria) * dt; //should this change???? 

                            }
                            //no evaluation as no boundary condition 
                        }
                    }
                }
                ledger.Tally(Force.CurlAway, vNext, OmegaNext); //ai inserted this line

                ////////////////AI GENERATED CODE SECTION ///////////////////////////////////
                // Curl in (Murata 2022): gear-on / ride-on. Methods are at the bottom of the file.
                if (gearOn || rideOn) ApplyCurlIn(normal, ref vNext, ref OmegaNext);
                ////////////////AI GENERATED CODE SECTION END ///////////////////////////////////
                if (Vector2.Dot(vNext, vh) <= 0f) vNext = Vector2.zero;
                if (Omega != 0f && OmegaNext * Omega < 0f) OmegaNext = 0f;
                ledger.Tally(Force.Clamp, vNext, OmegaNext); //ai inserted this line

                rb.linearVelocity = new Vector3(vNext.x, rb.linearVelocity.y, vNext.y);
                rb.angularVelocity = Vector3.up * OmegaNext;
                ledger.Step(dt, rb.position); //ai inserted this line



            }

        }
    }


    Vector2 sideWaysThrust() {


        return new Vector2(0, 0); 
    }



    private float getNormal() { 
        GroundProbe core = probes[0]; //were just using the centroid as an aproximation of the full body, this is NOT the center of gravity. 
        core.Cast(out RaycastHit hit, 100f);
        float cosTheta = Vector3.Dot(hit.normal, Vector3.up); //this is a trick for programming for this engine, it's basically 'angle in 3d of how far you are off down' 
        return this.mass * (float)realGravityAcceleration * cosTheta;
    }


    private float getFrictionDecelatation(
        float NormalForce, 
        float kineticMu,
        float realGravityAcceleration,
        float mass,
        float timePeriod
        ) {
        
        float FrictionForce = kineticMu * NormalForce;             // friction force
        float dv = (FrictionForce / mass) * timePeriod;     //dirivitive of this period; basically how much in this section only. 
        return dv; 
    }


    //friction based on speed. meaning it changes. 
    private float MuAt(float speed, float sweepOffset)
    {
        float v = Mathf.Max(speed, 0.25f);      // clamps. 
        float mu = iceAlpha / Mathf.Sqrt(v);
        float muFinal = Mathf.Max(mu - sweepOffset, 0.001f);
        return muFinal;       // Yang et al. 2023, Eq. 9... ahhhh.... 
    }



    //use the central core to find what's below it. 
    public void updateGravity(double timePeriod) {
        GroundProbe core = probes[0];
        if (core.Cast(out RaycastHit hit, 100f))
        {
            //used to make sure that generally the distance is done. 
            //Debug.Log($"below: {hit.collider.name}  dist={hit.distance:F4}m  " +
             //         $"normal={hit.normal.ToString("F4")}  point={hit.point.ToString("F4")}");
            Debug.DrawLine(core.transform.position, hit.point, Color.green);

            if (hit.distance > this.hoverGap)
            {
                //simulate gravity based on our constants 
                //Debug.Log("real grav value equals in newtons" + this.realGravityNewtons);
                //Debug.Log("real grav value equals in Ms^2" + this.realGravityAcceleration);
                this.rb.linearVelocity += Vector3.down * (float)(this.realGravityAcceleration * timePeriod);
            }

            else {
                // stop falling, keep the horizontal slide
                Vector3 v = rb.linearVelocity;
                v.y = 0f;
                rb.linearVelocity = v;

                // "you are here": lift or lower so the gap is exactly hoverGap
                Vector3 p = rb.position;
                p.y += hoverGap - hit.distance;
                rb.position = p;
            }

        }
        else
        {
            //Debug.Log("below: nothing");
            //Debug.DrawRay(core.transform.position, Vector3.down * 100f, Color.red);
        }

    }




    public void setPlanet(float mass, float radius) {
        this.massOfPlanet = mass;
        this.distanceToPlanetCore = new Vector3(0, radius, 0);
        this.realGravityNewtons = this.realGravityNewtons = FauxGravity(this.fauxGravityPosition, this.distanceToPlanetCore, this.G_constant, this.massOfPlanet, this.mass); //gets the force. 
        this.realGravityAcceleration = this.realGravityNewtons / this.mass; //for acceleration. 

    }


    //assumes always down. This is because of unity. 
    private float FauxGravity(Vector3 posA, Vector3 posB, float G_constant, float M_planet, float M_this) {
        //F = G · m₁ · m₂ / r²
        Vector3 distance = posA - posB;
        float radius = distance.sqrMagnitude; //this is the actual r^2 as a note. 
        float ForceGravity = (G_constant * M_planet * M_this) / radius;
        return ForceGravity; 
    }


    //worker stuff.

    //returns the current heading as a total angle based on the world. 
    float Heading(Vector2 v) {
        return Mathf.Atan2(v.y, v.x);
    }

    //returns the slices size total. the slice's size total
    float SliceWidth(int k, int n) {
        return 2f * Mathf.PI / n;
    }


    //returns the reference angle of the mid point of the slice. uniform widths only. 
    float SliceAngle(float heading, int k, int n) { 
        return heading + (k + 0.5f) * SliceWidth(k, n); 
    }

    //returns it's representive section of the normal for friction calculation. 
    float SliceNormal(float normalTotal, int k, int n) { return normalTotal * SliceWidth(k, n) / (2f * Mathf.PI); }


    //turns a cos magnitdude vector into a point vector. 
    Vector2 RingOffset(float angle, float radius)
    {
        return radius * new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
    }


    Vector2 PointVelocity(Vector2 vBody, float omega, float angle, float radius)
    {
        Vector2 r = radius * new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)); // point relative to center
        Vector2 spin = omega * new Vector2(r.y, -r.x);                        // velocity from rotation alone (this is the opposite) 
        return vBody + spin;
    }


    Vector2 SideDirection(float heading)
    {
        return new Vector2(-Mathf.Sin(heading), Mathf.Cos(heading));
    }




    //////AI GENERATED CODE HERE /////////////
    //
    // Curl in, after Murata, J. (2022), Sci. Rep. 12, 15047. AI-written; disclosed in the report.
    //
    // Gear-on: the slow-side point of the running band grips the ice with static friction,
    //          which stops it slipping along the rail (v_L -> 0, i.e. v = ω·R_edge).
    // Ride-on: once a point grips, it stays fixed on the ice and the stone swings around it.
    //          The grip acts AT the pivot, so it has no lever about the pivot, and angular
    //          momentum about the pivot (L + S) is conserved without being coded in.
    //
    // Catch / release (our modelling choice, NOT Murata's): a point grips while the push needed
    // to hold it is at most μ₀·N_grip. If it needs more, it slips (gear-off) and the normal
    // slice friction above handles it.

    [Header("Curl in: tunables")]
    public float staticMu        = 0.20f;   // μ₀, Murata: 0.16–0.23
    public float radiusEdge      = 0.060f;  // m, R_edge, Murata: inner edge of the running band
    public float gripNormalShare = 0.5f;    // fraction of total N carried by the gripping point (modelling choice)

    [Header("Curl in: readouts")]
    public CurlPhase phase = CurlPhase.GearOff;
    public float slowSideSpeed;             // v_L: slow-side point speed along the heading (m/s). Murata's key variable.

    public enum CurlPhase { GearOff, GearOn, RideOn }

    public ForceLedger ledger = new ForceLedger();   // per-force contribution tracking (ForceLedger.cs)

    private bool    isPivoting = false;
    private Vector2 pivotOffset;            // pivot position relative to the stone's centre, (x, z)


    void ApplyCurlIn(float normalTotal, ref Vector2 vNext, ref float OmegaNext)
    {
        phase = CurlPhase.GearOff;

        // nothing to grip with if it isn't spinning, nowhere to go if it isn't moving
        if (OmegaNext == 0f || vNext.sqrMagnitude < 1e-8f) { isPivoting = false; return; }

        // the biggest push static friction can give in one step (N·s): f = μ₀·N, times dt
        float maxGrip = staticMu * gripNormalShare * normalTotal * dt;

        // ---- ride-on: hold the caught point still ----
        if (isPivoting && rideOn)
        {
            Vector2 holdPush = PushToStopPoint(pivotOffset, vNext, OmegaNext);
            if (holdPush.magnitude <= maxGrip)
            {
                ApplyPushAtPoint(holdPush, pivotOffset, ref vNext, ref OmegaNext);
                ledger.Tally(Force.RideOn, vNext, OmegaNext);
                // pivot stays put on the ice while the centre moves, so the offset shifts by -v·dt.
                // re-set to the edge radius so float error can't stretch the stone.
                pivotOffset = (pivotOffset - vNext * dt).normalized * radiusEdge;
                phase = CurlPhase.RideOn;
                return;
            }
            isPivoting = false;   // grip broke: release, then fall through to the gear-on check
        }

        // ---- gear-on: the slow-side point ----
        // the side spinning against the travel. ω > 0 (clockwise) → right of heading.
        float heading = Heading(vNext);
        Vector2 slowPoint = Mathf.Sign(OmegaNext) * radiusEdge * new Vector2(Mathf.Sin(heading), -Mathf.Cos(heading));

        Vector2 pointVel = vNext + OmegaNext * new Vector2(slowPoint.y, -slowPoint.x);   // same as PointVelocity
        slowSideSpeed = Vector2.Dot(pointVel, vNext.normalized);                          // = v − |ω|·R_edge

        // direction along the rail at that point, and how fast the point slips along it
        Vector2 rail = new Vector2(slowPoint.y, -slowPoint.x) / radiusEdge;
        float slip = Vector2.Dot(pointVel, rail);

        // push along the rail that brings the slip to zero this step.
        // a push here both slows the whole stone (1/m) and turns it (R²/I), so the point moves by both.
        float pushSize = -slip / (1f / mass + radiusEdge * radiusEdge / momentOfInteria);

        if (Mathf.Abs(pushSize) > maxGrip) return;   // static friction can't hold it: gear-off

        if (gearOn)
        {
            ApplyPushAtPoint(pushSize * rail, slowPoint, ref vNext, ref OmegaNext);
            ledger.Tally(Force.GearOn, vNext, OmegaNext);
            phase = CurlPhase.GearOn;
        }

        if (rideOn)
        {
            isPivoting = true;          // caught: from next step the stone swings around this point
            pivotOffset = slowPoint;
        }
    }


    // the push (N·s) at point r that brings that point's velocity to exactly zero, in both directions.
    // uses the inertia about the point itself (parallel-axis theorem: I_p = I + m·R²).
    Vector2 PushToStopPoint(Vector2 r, Vector2 v, float omega)
    {
        Vector2 spinDir  = new Vector2(r.y, -r.x);            // how the point moves per unit of spin
        Vector2 pointVel = v + omega * spinDir;
        float   iPivot   = momentOfInteria + mass * r.sqrMagnitude;
        return -mass * (pointVel - spinDir * (mass * Vector2.Dot(spinDir, pointVel) / iPivot));
    }


    // force at a point, same path as the slice loop. push is already force·dt, so no extra dt here.
    void ApplyPushAtPoint(Vector2 push, Vector2 r, ref Vector2 vNext, ref float OmegaNext)
    {
        float twist = r.y * push.x - r.x * push.y;            // same torque sign as the slice loop
        vNext     += push / mass;
        OmegaNext += twist / momentOfInteria;
    }

    //////AI GENERATED CODE END /////////////


}
