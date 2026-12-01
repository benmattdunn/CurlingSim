using System.Runtime.CompilerServices;
using UnityEngine;

public class sliceHelper
{
    //notation by claude so this is easier for other people to follow. I'd personally do it another notation way, but this is for rapid standardization. 
    public float angle;             // θ_k, radians
    public float width;             // Δθ_k
    public float normal;            // N_k
    public float speed;             // |v_k|
    public float mu;                // μ_k

    public float MuLocalOffset;     // for difference. 
    public float mass;              // kg

    public float VelocityChange;    // m/s

    public Vector2 force;           // F_k

    public float torque;            // τ_k

    public Vector2 pointVelocity;               //the points unique velocity. 
    public Vector2 positionRelativeToCenter;    //fortrig calculations.

}
