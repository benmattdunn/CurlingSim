using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;

// ai generated - bookkeeping only. Changes no physics.
//
// Tracks what each force section contributed to the stone's motion.
// Each substep, ThrustScript marks vNext / OmegaNext before and after every section;
// whatever changed in between belongs to that section.
//
// Velocity:     v(t) = v0 + sum of each section's running Δv
// Displacement: integrate each section's running Δv over time, so
//               total offset = v0·t (launch) + sum of each section's offset.  (adds up exactly)
// Spin:         ω(t) = ω0 + sum of each section's running Δω
public enum Force { Friction = 0, CurlAway = 1, GearOn = 2, RideOn = 3, Clamp = 4 }

public class ForceLedger
{
    public const int ForceCount = 5;
    public const int Launch = 5, Total = 6, Actual = 7, SeriesCount = 8;

    public static readonly string[] SeriesNames = {
        "Slice friction", "Curl away", "Gear-on", "Ride-on", "Stop clamps",
        "Launch (v₀t, ω₀)", "Total (sum)", "Actual (Rigidbody)"
    };

    public enum View { Sideways = 0, Along = 1, WorldX = 2, WorldZ = 3, Spin = 4 }
    public const int ViewCount = 5;

    public class Sample
    {
        public float t;
        public float[,] value = new float[ViewCount, SeriesCount];
    }

    public readonly List<Sample> samples = new List<Sample>();
    public float sampleInterval = 0.01f;   // s, every substep: full resolution for the CSV export
    public bool Active { get; private set; }
    public float Time { get; private set; }

    // marker: vNext / OmegaNext at the last Begin or Tally
    private Vector2 lastV;
    private float lastW;

    // per force section
    private readonly Vector2[] vel  = new Vector2[ForceCount];   // running Δv (world x, z)
    private readonly Vector2[] disp = new Vector2[ForceCount];   // offset this section is responsible for
    private readonly float[]   spin = new float[ForceCount];     // running Δω

    private Vector2 v0, launchDisp, startPos, actualDisp;
    private Vector2 fwd = Vector2.up, side = Vector2.left;      // launch heading frame
    private float w0, actualW, nextSample;

    // ---- called from ThrustScript ----

    // at launch: zero everything and fix the heading frame to the launch direction
    public void Reset(Vector3 launchVelocity, float launchOmega, Vector3 launchPosition)
    {
        Clear();
        v0 = new Vector2(launchVelocity.x, launchVelocity.z);
        w0 = launchOmega;
        startPos = new Vector2(launchPosition.x, launchPosition.z);
        fwd = v0.sqrMagnitude > 0f ? v0.normalized : Vector2.up;  // world +z if launched with no speed
        side = new Vector2(-fwd.y, fwd.x);                         // left of heading, same as SideDirection
        actualW = w0;
        Active = true;
        Record();
        nextSample = sampleInterval;
    }

    public void Clear()
    {
        samples.Clear();
        for (int i = 0; i < ForceCount; i++) { vel[i] = Vector2.zero; disp[i] = Vector2.zero; spin[i] = 0f; }
        v0 = launchDisp = actualDisp = Vector2.zero;
        w0 = actualW = 0f;
        Time = 0f;
        Active = false;
    }

    // start of a substep
    public void Begin(Vector2 v, float w)
    {
        lastV = v;
        lastW = w;
    }

    // end of a section: everything that changed since the last mark belongs to this section
    public void Tally(Force f, Vector2 v, float w)
    {
        int i = (int)f;
        vel[i]  += v - lastV;
        spin[i] += w - lastW;
        lastV = v;
        lastW = w;
    }

    // end of a substep: integrate velocities into offsets, sample for the chart
    public void Step(float dt, Vector3 rbPosition)
    {
        if (!Active) return;

        for (int i = 0; i < ForceCount; i++) disp[i] += vel[i] * dt;
        launchDisp += v0 * dt;
        Time += dt;

        // the Rigidbody moves on Unity's physics tick, not on our substeps, so this lags slightly
        actualDisp = new Vector2(rbPosition.x, rbPosition.z) - startPos;
        actualW = TotalSpin();

        if (Time >= nextSample)
        {
            Record();
            nextSample += sampleInterval;
        }

        // stone has stopped sliding and spinning: take a final sample and stop
        if (TotalVelocity().sqrMagnitude < 1e-12f && Mathf.Abs(TotalSpin()) < 1e-6f)
        {
            Record();
            Active = false;
        }
    }

    // ---- read by the chart / readout ----

    public float Latest(View view, int series)
    {
        return samples.Count == 0 ? 0f : samples[samples.Count - 1].value[(int)view, series];
    }

    public Vector2 TotalVelocity()
    {
        Vector2 v = v0;
        for (int i = 0; i < ForceCount; i++) v += vel[i];
        return v;
    }

    public float TotalSpin()
    {
        float w = w0;
        for (int i = 0; i < ForceCount; i++) w += spin[i];
        return w;
    }

    // ---- CSV export (opens in Excel) ----
    // One row per sample. Columns: t, then every view x every series, in SI units (m, rad/s).
    // metadata: optional "key,value" lines written above the table (launch settings etc.)
    public static readonly string[] ViewNames = { "sideways_m", "along_m", "worldX_m", "worldZ_m", "spin_rad_s" };
    private static readonly string[] SeriesKeys = {
        "friction", "curlAway", "gearOn", "rideOn", "clamps", "launch", "total", "actual"
    };

    public string ToCsv(IList<string> metadata = null)
    {
        CultureInfo inv = CultureInfo.InvariantCulture;   // always '.' decimals, whatever the PC's locale
        StringBuilder sb = new StringBuilder();

        if (metadata != null)
        {
            foreach (string line in metadata) sb.AppendLine(line);
            sb.AppendLine();
        }

        sb.Append("t_s");
        for (int v = 0; v < ViewCount; v++)
            for (int k = 0; k < SeriesCount; k++)
                sb.Append(',').Append(ViewNames[v]).Append('_').Append(SeriesKeys[k]);
        sb.AppendLine();

        foreach (Sample smp in samples)
        {
            sb.Append(smp.t.ToString("F2", inv));
            for (int v = 0; v < ViewCount; v++)
                for (int k = 0; k < SeriesCount; k++)
                    sb.Append(',').Append(smp.value[v, k].ToString("G7", inv));
            sb.AppendLine();
        }
        return sb.ToString();
    }

    // ---- internals ----

    private void Record()
    {
        Sample s = new Sample { t = Time };

        Vector2 totalDisp = launchDisp;
        for (int i = 0; i < ForceCount; i++)
        {
            Put(s, i, disp[i], spin[i]);
            totalDisp += disp[i];
        }
        Put(s, Launch, launchDisp, w0);
        Put(s, Total, totalDisp, TotalSpin());
        Put(s, Actual, actualDisp, actualW);

        samples.Add(s);
    }

    private void Put(Sample s, int series, Vector2 d, float w)
    {
        s.value[(int)View.Sideways, series] = Vector2.Dot(d, side);   // scalar projection onto "left"
        s.value[(int)View.Along,    series] = Vector2.Dot(d, fwd);    // scalar projection onto launch heading
        s.value[(int)View.WorldX,   series] = d.x;
        s.value[(int)View.WorldZ,   series] = d.y;                    // Vector2.y holds world z
        s.value[(int)View.Spin,     series] = w;
    }
}
