using UnityEngine;
using UnityEngine.UIElements;

// ai generated - display only. Line chart of ForceLedger samples, drawn with UI Toolkit's
// built-in Painter2D (no external library, works in a standalone build).
public class ForceChart : VisualElement
{
    public ForceLedger ledger;
    public ForceLedger.View view = ForceLedger.View.Sideways;

    // Path mode: top-down position plot of the stone, turned so travel runs left to right.
    // horizontal = world z offset (down the sheet, m), vertical = -x offset (left of travel up, mm).
    // Dots every PathDotEvery seconds, so dot spacing shows speed; big dots every PathBigDotEvery s.
    public bool pathMode = false;
    public const float PathDotEvery = 0.5f, PathBigDotEvery = 5f;
    private float hMin = 0f, hMax = 1f;
    public readonly bool[] seriesVisible = new bool[ForceLedger.SeriesCount];

    public static readonly Color[] Colors = {
        new Color(0.55f, 0.70f, 0.95f),   // slice friction
        new Color(1.00f, 0.60f, 0.20f),   // curl away
        new Color(0.35f, 0.85f, 0.45f),   // gear-on
        new Color(0.80f, 0.50f, 1.00f),   // ride-on
        new Color(1.00f, 0.35f, 0.35f),   // stop clamps
        new Color(0.60f, 0.60f, 0.60f),   // launch
        new Color(1.00f, 1.00f, 1.00f),   // total
        new Color(1.00f, 0.90f, 0.30f),   // actual
    };

    // per view: unit scale and label
    public static readonly float[]  Scale  = { 1000f, 1f, 1000f, 1f, 1f };
    public static readonly string[] Units  = { "mm", "m", "mm", "m", "rad/s" };
    public static readonly string[] Titles = {
        "Sideways offset  (+ = left of launch line)",
        "Along-track offset  (along launch line)",
        "World x offset",
        "World z offset",
        "Spin ω contribution",
    };

    private const float PadL = 52f, PadR = 8f, PadT = 20f, PadB = 16f;

    private readonly Label title, yMaxLabel, yMinLabel, zeroLabel, tLabel;
    private float yMin = -1f, yMax = 1f, tMax = 1f;

    public ForceChart()
    {
        style.height = 240f;
        style.backgroundColor = new Color(0.05f, 0.06f, 0.09f, 0.9f);
        style.marginTop = 4f;
        style.marginBottom = 4f;

        title     = MakeLabel(4f, null, 2f, null, 11);
        yMaxLabel = MakeLabel(2f, null, PadT - 6f, null, 10);
        yMinLabel = MakeLabel(2f, null, null, PadB - 2f, 10);
        zeroLabel = MakeLabel(2f, null, 0f, null, 10);
        tLabel    = MakeLabel(null, PadR, null, 0f, 10);

        for (int i = 0; i < seriesVisible.Length; i++) seriesVisible[i] = true;
        seriesVisible[ForceLedger.Actual] = false;     // check line, off by default

        generateVisualContent += Draw;
    }

    private Label MakeLabel(float? left, float? right, float? top, float? bottom, int size)
    {
        Label l = new Label();
        l.style.position = Position.Absolute;
        if (left.HasValue) l.style.left = left.Value;
        if (right.HasValue) l.style.right = right.Value;
        if (top.HasValue) l.style.top = top.Value;
        if (bottom.HasValue) l.style.bottom = bottom.Value;
        l.style.fontSize = size;
        l.style.color = new Color(0.75f, 0.85f, 0.95f);
        l.pickingMode = PickingMode.Ignore;
        Add(l);
        return l;
    }

    // call once per frame: works out the axis range, updates labels, asks for a redraw
    public void Refresh()
    {
        if (pathMode) { RefreshPath(); return; }
        int v = (int)view;
        float s = Scale[v];
        yMin = 0f; yMax = 0f; tMax = 1f;

        if (ledger != null && ledger.samples.Count > 0)
        {
            tMax = Mathf.Max(ledger.samples[ledger.samples.Count - 1].t, 0.5f);
            foreach (ForceLedger.Sample smp in ledger.samples)
                for (int k = 0; k < ForceLedger.SeriesCount; k++)
                {
                    if (!seriesVisible[k]) continue;
                    float y = smp.value[v, k] * s;
                    if (y < yMin) yMin = y;
                    if (y > yMax) yMax = y;
                }
        }

        if (yMax - yMin < 1e-6f) { yMax += 1f; yMin -= 1f; }     // flat: give it some room
        float margin = 0.05f * (yMax - yMin);
        yMax += margin;
        yMin -= margin;

        title.text = $"{Titles[v]}   [{Units[v]}]";
        yMaxLabel.text = Format(yMax);
        yMinLabel.text = Format(yMin);
        tLabel.text = $"t = {tMax:F1} s";

        // label the zero line where it actually sits
        float plotH = Mathf.Max(resolvedStyle.height - PadT - PadB, 1f);
        zeroLabel.text = "0";
        zeroLabel.style.top = PadT + (yMax / (yMax - yMin)) * plotH - 7f;

        MarkDirtyRepaint();
    }

    private void RefreshPath()
    {
        int vx = (int)ForceLedger.View.WorldX, vz = (int)ForceLedger.View.WorldZ;
        yMin = 0f; yMax = 0f; hMin = 0f; hMax = 1f;

        if (ledger != null)
            foreach (ForceLedger.Sample smp in ledger.samples)
                for (int k = ForceLedger.Total; k <= ForceLedger.Actual; k++)
                {
                    if (k == ForceLedger.Actual && !seriesVisible[k]) continue;
                    float h = smp.value[vz, k];
                    float y = -smp.value[vx, k] * 1000f;          // left of travel = up
                    if (h < hMin) hMin = h;
                    if (h > hMax) hMax = h;
                    if (y < yMin) yMin = y;
                    if (y > yMax) yMax = y;
                }

        if (yMax - yMin < 1e-6f) { yMax += 1f; yMin -= 1f; }
        float margin = 0.05f * (yMax - yMin);
        yMax += margin;
        yMin -= margin;
        if (hMax - hMin < 1e-6f) hMax = hMin + 1f;

        float tEnd = (ledger != null && ledger.samples.Count > 0) ? ledger.samples[ledger.samples.Count - 1].t : 0f;
        title.text = $"Path, top-down  (↑ = left of travel, −x)   dots every {PathDotEvery} s, big every {PathBigDotEvery} s";
        yMaxLabel.text = Format(yMax) + " mm";
        yMinLabel.text = Format(yMin) + " mm";
        tLabel.text = $"→ down sheet (z): {hMax:F2} m    t = {tEnd:F1} s";

        float plotH = Mathf.Max(resolvedStyle.height - PadT - PadB, 1f);
        zeroLabel.text = "0";
        zeroLabel.style.top = PadT + (yMax / (yMax - yMin)) * plotH - 7f;

        MarkDirtyRepaint();
    }

    private static string Format(float y) => Mathf.Abs(y) >= 100f ? y.ToString("F0") : y.ToString("F2");

    private void Draw(MeshGenerationContext mgc)
    {
        Rect r = contentRect;
        Rect plot = new Rect(r.xMin + PadL, r.yMin + PadT, r.width - PadL - PadR, r.height - PadT - PadB);
        if (plot.width <= 1f || plot.height <= 1f) return;

        Painter2D p = mgc.painter2D;

        // frame
        p.lineWidth = 1f;
        p.strokeColor = new Color(1f, 1f, 1f, 0.25f);
        p.BeginPath();
        p.MoveTo(new Vector2(plot.xMin, plot.yMin));
        p.LineTo(new Vector2(plot.xMin, plot.yMax));
        p.LineTo(new Vector2(plot.xMax, plot.yMax));
        p.Stroke();

        // zero line
        float zeroY = MapY(0f, plot);
        p.strokeColor = new Color(1f, 1f, 1f, 0.5f);
        p.BeginPath();
        p.MoveTo(new Vector2(plot.xMin, zeroY));
        p.LineTo(new Vector2(plot.xMax, zeroY));
        p.Stroke();

        if (ledger == null || ledger.samples.Count < 2) return;

        if (pathMode) { DrawPath(p, plot); return; }

        int v = (int)view;
        float s = Scale[v];
        int n = ledger.samples.Count;
        int stride = Mathf.Max(1, n / Mathf.Max(1, (int)plot.width));   // no more than ~1 point per pixel

        for (int k = 0; k < ForceLedger.SeriesCount; k++)
        {
            if (!seriesVisible[k]) continue;

            p.strokeColor = Colors[k];
            p.lineWidth = (k == ForceLedger.Total) ? 2.5f : 1.5f;
            p.lineJoin = LineJoin.Round;
            p.BeginPath();
            for (int i = 0; i < n; i += stride)
            {
                ForceLedger.Sample smp = ledger.samples[i];
                Vector2 pt = new Vector2(MapX(smp.t, plot), MapY(smp.value[v, k] * s, plot));
                if (i == 0) p.MoveTo(pt); else p.LineTo(pt);
            }
            ForceLedger.Sample last = ledger.samples[n - 1];               // always end on the latest point
            p.LineTo(new Vector2(MapX(last.t, plot), MapY(last.value[v, k] * s, plot)));
            p.Stroke();
        }
    }

    private void DrawPath(Painter2D p, Rect plot)
    {
        int vx = (int)ForceLedger.View.WorldX, vz = (int)ForceLedger.View.WorldZ;
        int n = ledger.samples.Count;

        // optional check line: where the Rigidbody actually was
        if (seriesVisible[ForceLedger.Actual])
        {
            p.strokeColor = Colors[ForceLedger.Actual];
            p.lineWidth = 1f;
            p.BeginPath();
            for (int i = 0; i < n; i++)
            {
                ForceLedger.Sample smp = ledger.samples[i];
                Vector2 pt = PathPoint(smp.value[vz, ForceLedger.Actual], smp.value[vx, ForceLedger.Actual], plot);
                if (i == 0) p.MoveTo(pt); else p.LineTo(pt);
            }
            p.Stroke();
        }

        // the path itself, as a thin line
        p.strokeColor = new Color(1f, 1f, 1f, 0.35f);
        p.lineWidth = 1f;
        p.BeginPath();
        for (int i = 0; i < n; i++)
        {
            ForceLedger.Sample smp = ledger.samples[i];
            Vector2 pt = PathPoint(smp.value[vz, ForceLedger.Total], smp.value[vx, ForceLedger.Total], plot);
            if (i == 0) p.MoveTo(pt); else p.LineTo(pt);
        }
        p.Stroke();

        // time dots: blue at launch → red at the end. Closer dots = slower stone.
        float tEnd = Mathf.Max(ledger.samples[n - 1].t, 0.01f);
        float nextDot = 0f;
        for (int i = 0; i < n; i++)
        {
            ForceLedger.Sample smp = ledger.samples[i];
            bool last = (i == n - 1);
            if (smp.t + 1e-4f < nextDot && !last) continue;

            // within half a sample of a multiple of PathBigDotEvery (sample times drift by float error)
            bool big = Mathf.Abs(smp.t - Mathf.Round(smp.t / PathBigDotEvery) * PathBigDotEvery) < 0.026f || last;
            p.fillColor = Color.Lerp(new Color(0.3f, 0.7f, 1f), new Color(1f, 0.35f, 0.3f), smp.t / tEnd);
            p.BeginPath();
            p.Arc(PathPoint(smp.value[vz, ForceLedger.Total], smp.value[vx, ForceLedger.Total], plot),
                  big ? 4f : 2f, 0f, 360f);
            p.Fill();

            nextDot += PathDotEvery;
            while (nextDot <= smp.t) nextDot += PathDotEvery;
        }
    }

    // world (z, x) offset → plot point. z runs right, -x runs up, so the stone travels left to right.
    private Vector2 PathPoint(float z, float x, Rect plot)
    {
        float px = plot.xMin + ((z - hMin) / (hMax - hMin)) * plot.width;
        return new Vector2(px, MapY(-x * 1000f, plot));
    }

    private float MapX(float t, Rect plot) => plot.xMin + (t / tMax) * plot.width;
    private float MapY(float y, Rect plot) => plot.yMin + ((yMax - y) / (yMax - yMin)) * plot.height;
}
