using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

// ai generated - UI Toolkit control panel. This is the menu, not the underlying physics.
[RequireComponent(typeof(UIDocument))]
[RequireComponent(typeof(ThrustScript))]
public class LaunchPanel : MonoBehaviour
{
    // Ice presets: mu = alpha * v^-0.5 (Yang et al., Lubricants 2023, Eq. 9). Last entry = constant mu.
    private static readonly string[] IceNames = { "Olympic (Beijing 2022)", "World Champs", "Frosted", "Constant μ (table)" };
    private static readonly float[] IceAlphas = { 0.0087f, 0.0119f, 0.0091f, 0f };
    private const int ConstantIceIndex = 3;

    // Planet presets (approximate reference values).
    private static readonly string[] PlanetNames = { "Earth", "Moon", "Mars" };
    private static readonly float[] PlanetMasses = { 5.972e24f, 7.342e22f, 6.417e23f };  // kg
    private static readonly float[] PlanetRadii = { 6.371e6f, 1.7374e6f, 3.3895e6f };   // m

    // Example throws. Angle and offset are always 0 so any sideways drift comes from the physics.
    // Toggle order: slice friction, curl away, gear-on, ride-on.
    private static readonly string[] ExampleNames = {
        "1. Sanity: no spin",
        "2. Spin check: +1 rad/s",
        "3. Spin check: -1 rad/s",
        "4. Realistic draw",
        "5. Curl-away showcase (ωR ≈ v)",
        "6. Gear-on showcase (Murata medium)",
        "7. Ride-on showcase",
        "8. Hook to the button (all forces)"
    };
    private static readonly float[] ExampleSpeeds = { 2.0f, 2.0f, 2.0f, 2.0f, 2.0f, 0.5f, 0.5f, 2.035f };
    private static readonly float[] ExampleSpins  = { 0f,   1f,  -1f,   1f,  30f,   5f,   5f,   2.0f   };
    // #8 starts right of centre, aims slightly further right (out), and curls back left onto the button.
    // Found by simulating the model in Python: peaks ~0.42 m right at t ≈ 7 s, ends at x ≈ 0, z ≈ 17.41 m.
    // Very sensitive: 0.05° of angle moves the finish ~25 mm.
    private static readonly float[] ExampleAngles  = { 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0.9f };
    private static readonly float[] ExampleOffsets = { 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0.3f };
    // sweep: split, left, right (left/right of heading)
    private static readonly float[,] ExampleSweeps = {
        { 0f, 0f, 0f }, { 0f, 0f, 0f }, { 0f, 0f, 0f }, { 0f, 0f, 0f },
        { 0f, 0f, 0f }, { 0f, 0f, 0f }, { 0f, 0f, 0f }, { 0f, 0.0004f, 0.0001f },
    };
    private static readonly bool[,] ExampleForces = {
        { true, true, true,  true  },
        { true, true, false, false },
        { true, true, false, false },
        { true, true, true,  true  },
        { true, true, false, false },
        { true, true, true,  false },
        { true, true, true,  true  },
        { true, true, true,  true  },
    };

    [SerializeField] private StyleSheet panelStyle;   // drag LaunchPanel.uss here in the Inspector

    private ThrustScript thrust;

    private Slider speed, angle, spin, release;
    private Button launchBtn, resetBtn;
    private DropdownField icePreset, planetPreset;
    private Label readout, iceInfo, gravityInfo;
    private Slider sweepSplit;
    private FloatField sweepLeft, sweepRight;
    private DropdownField examplePreset;
    private DropdownField cameraPick;

    // force chart window (built in code, sits on the right of the screen)
    private VisualElement chartWindow, chartBody;
    private ForceChart chart;
    private Button[] viewButtons;
    private Toggle[] legend;
    private Label exportInfo;
    private static readonly string[] ViewTabNames = { "Path", "Sideways", "Along", "World x", "World z", "Spin" };
    private CameraSwitcher cams;
    private Toggle tglFriction, tglCurlAway, tglGearOn, tglRideOn;

    private bool thrown = false;
    private float releaseX = 0f;   // stone x at launch, so the readout shows drift, not the offset

    private void Awake()
    {
        thrust = GetComponent<ThrustScript>();
    }

    // OnEnable, not Awake: the UIDocument's visual tree is built by now.
    private void OnEnable()
    {
        VisualElement root = GetComponent<UIDocument>().rootVisualElement;

        // The panel container from the UXML. Layout is forced in code so it can't fail to apply.
        VisualElement panel = Find<VisualElement>(root, "panel");
        if (panel == null) { enabled = false; return; }
        ApplyPanelLayout(panel);

        // controls scroll when the panel is taller than the screen; title and readout stay pinned
        ScrollView scroll = Find<ScrollView>(root, "scroll");
        if (scroll != null)
        {
            scroll.style.flexShrink = 1f;
            scroll.style.flexGrow = 1f;
            scroll.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            scroll.verticalScrollerVisibility = ScrollerVisibility.Auto;
        }

        // Stylesheet (colours, buttons, fonts) attached to the panel itself, not the root.
        if (panelStyle != null && !panel.styleSheets.Contains(panelStyle))
            panel.styleSheets.Add(panelStyle);
        Debug.Log($"LaunchPanel: style={(panelStyle != null)}, sheets on panel={panel.styleSheets.count}");

        speed = Find<Slider>(root, "speed");
        angle = Find<Slider>(root, "angle");
        spin = Find<Slider>(root, "spin");
        release = Find<Slider>(root, "release");
        launchBtn = Find<Button>(root, "launch");
        resetBtn = Find<Button>(root, "reset");
        icePreset = Find<DropdownField>(root, "icePreset");
        planetPreset = Find<DropdownField>(root, "planetPreset");
        readout = Find<Label>(root, "readout");
        iceInfo = Find<Label>(root, "iceInfo");
        gravityInfo = Find<Label>(root, "gravityInfo");
        sweepSplit = Find<Slider>(root, "sweepSplit");
        sweepLeft = Find<FloatField>(root, "sweepLeft");
        sweepRight = Find<FloatField>(root, "sweepRight");
        examplePreset = Find<DropdownField>(root, "examplePreset");
        tglFriction = Find<Toggle>(root, "tglFriction");
        tglCurlAway = Find<Toggle>(root, "tglCurlAway");
        tglGearOn   = Find<Toggle>(root, "tglGearOn");
        tglRideOn   = Find<Toggle>(root, "tglRideOn");

        if (speed == null || angle == null || spin == null || release == null ||
            launchBtn == null || resetBtn == null || icePreset == null || planetPreset == null ||
            readout == null || iceInfo == null || gravityInfo == null ||
            sweepSplit == null || sweepLeft == null || sweepRight == null ||
            examplePreset == null || tglFriction == null || tglCurlAway == null ||
            tglGearOn == null || tglRideOn == null)
        {
            enabled = false;   // a name didn't match the UXML; errors already logged
            return;
        }

        launchBtn.clicked += OnLaunch;
        resetBtn.clicked += OnReset;

        icePreset.choices = new List<string>(IceNames);
        icePreset.index = 0;
        icePreset.RegisterValueChangedCallback(OnIceChanged);

        planetPreset.choices = new List<string>(PlanetNames);
        planetPreset.index = 0;
        planetPreset.RegisterValueChangedCallback(OnPlanetChanged);

        // camera dropdown: optional, hidden if there's no CameraSwitcher in the scene
        cameraPick = root.Q<DropdownField>("cameraPick");
        cams = FindFirstObjectByType<CameraSwitcher>();
        if (cameraPick != null)
        {
            if (cams != null && cams.cameras != null && cams.cameras.Length > 0)
            {
                var camNames = new List<string>();
                for (int i = 0; i < cams.cameras.Length; i++) camNames.Add(cams.NameOf(i));
                cameraPick.choices = camNames;
                cameraPick.index = 0;
                cameraPick.RegisterValueChangedCallback(_ => cams.Switch(cameraPick.index));
            }
            else
            {
                cameraPick.style.display = DisplayStyle.None;
                Debug.LogWarning(cams == null
                    ? "LaunchPanel: no CameraSwitcher in the scene, camera dropdown hidden."
                    : "LaunchPanel: CameraSwitcher has no cameras assigned, camera dropdown hidden.");
            }
        }

        examplePreset.choices = new List<string>(ExampleNames);
        examplePreset.SetValueWithoutNotify("(pick one)");   // don't overwrite the sliders on start
        examplePreset.RegisterValueChangedCallback(OnExampleChanged);

        // force toggles start from whatever ThrustScript has in the Inspector, then write back live
        tglFriction.SetValueWithoutNotify(thrust.enableSliceFriction);
        tglCurlAway.SetValueWithoutNotify(thrust.enableCurlAway);
        tglGearOn.SetValueWithoutNotify(thrust.gearOn);
        tglRideOn.SetValueWithoutNotify(thrust.rideOn);
        tglFriction.RegisterValueChangedCallback(e => thrust.enableSliceFriction = e.newValue);
        tglCurlAway.RegisterValueChangedCallback(e => thrust.enableCurlAway = e.newValue);
        tglGearOn.RegisterValueChangedCallback(e => thrust.gearOn = e.newValue);
        tglRideOn.RegisterValueChangedCallback(e => thrust.rideOn = e.newValue);

        BuildChartWindow(root);

        ApplyIce();
        ApplyPlanet();
        SetInputsEnabled(true);
    }

    private void OnDisable()
    {
        if (launchBtn != null) launchBtn.clicked -= OnLaunch;
        if (resetBtn != null) resetBtn.clicked -= OnReset;
        if (icePreset != null) icePreset.UnregisterValueChangedCallback(OnIceChanged);
        if (planetPreset != null) planetPreset.UnregisterValueChangedCallback(OnPlanetChanged);
        if (examplePreset != null) examplePreset.UnregisterValueChangedCallback(OnExampleChanged);
    }

    private void Update()
    {
        if (!thrown)
        {
            thrust.setStartingPos(release.value, 0f);   // preview the release offset before launch
            releaseX = thrust.rb.position.x;            // drift reads 0 until launch
        }

        // sweep is live: not locked during a throw, so it can be changed mid-slide (pushed below)

        // read straight from the Rigidbody (ThrustScript.Speed / Spin are never set)
        Vector3 vel = thrust.rb.linearVelocity;
        float vFlat = new Vector2(vel.x, vel.z).magnitude;
        readout.text = $"v = {vFlat:F3} m/s\n" +
                       $"ω = {thrust.rb.angularVelocity.y:F2} rad/s\n" +
                       $"drift = {(thrust.rb.position.x - releaseX) * 1000f:F1} mm   (x from release)\n" +
                       $"z = {thrust.rb.position.z:F2} m\n" +
                       $"phase = {thrust.phase}   v_L = {thrust.slowSideSpeed:F3} m/s";

        // pushed every frame: cheap, and it can't miss the slices being built after OnEnable
        PushSweep();

        UpdateChart();

        // keep the dropdown in sync if the camera was changed with the keyboard
        if (cams != null && cameraPick != null && cameraPick.index != cams.Current)
            cameraPick.SetValueWithoutNotify(cams.NameOf(cams.Current));
    }
    private void PushSweep() => thrust.SetSweep(sweepSplit.value, sweepLeft.value, sweepRight.value);   // split, left, right


    // ---- buttons ----

    private void OnLaunch()
    {
        thrust.launch(release.value, speed.value, angle.value, spin.value);
        releaseX = thrust.rb.position.x;
        thrown = true;
        SetInputsEnabled(false);
    }

    private void OnReset()
    {
        thrust.resetPosition();
        thrust.ledger.Clear();
        releaseX = 0f;
        thrown = false;
        SetInputsEnabled(true);
    }

    // Everything except Reset is locked while a stone is in play.
    private void SetInputsEnabled(bool on)
    {
        launchBtn.SetEnabled(on);
        speed.SetEnabled(on);
        angle.SetEnabled(on);
        spin.SetEnabled(on);
        release.SetEnabled(on);
        icePreset.SetEnabled(on);
        planetPreset.SetEnabled(on);
        examplePreset.SetEnabled(on);
    }

    // fills the sliders and force toggles from an example throw. Launch is still manual.
    private void OnExampleChanged(ChangeEvent<string> e)
    {
        int i = examplePreset.index;
        if (i < 0) return;

        speed.value = ExampleSpeeds[i];
        spin.value = ExampleSpins[i];
        angle.value = ExampleAngles[i];
        release.value = ExampleOffsets[i];
        sweepSplit.value = ExampleSweeps[i, 0];
        sweepLeft.value = ExampleSweeps[i, 1];
        sweepRight.value = ExampleSweeps[i, 2];

        tglFriction.value = ExampleForces[i, 0];   // .value (not WithoutNotify) so ThrustScript gets it too
        tglCurlAway.value = ExampleForces[i, 1];
        tglGearOn.value   = ExampleForces[i, 2];
        tglRideOn.value   = ExampleForces[i, 3];
    }

    // ---- presets ----

    private void OnIceChanged(ChangeEvent<string> _) => ApplyIce();
    private void OnPlanetChanged(ChangeEvent<string> _) => ApplyPlanet();

    private void ApplyIce()
    {
        int i = icePreset.index;
        thrust.useConstantMu = (i == ConstantIceIndex);

        if (i == ConstantIceIndex)
        {
            iceInfo.text = $"μ = {thrust.constantMu:F3} constant (suffer mode)";
        }
        else
        {
            thrust.iceAlpha = IceAlphas[i];
            iceInfo.text = $"μ = {IceAlphas[i]:F4} · v^-0.5";
        }
    }

    private void ApplyPlanet()
    {
        int i = planetPreset.index;
        thrust.setPlanet(PlanetMasses[i], PlanetRadii[i]);
        gravityInfo.text = $"g = {thrust.realGravityAcceleration:F3} m/s²";
    }

    // ---- force chart ----

    private void BuildChartWindow(VisualElement root)
    {
        chartWindow = new VisualElement();
        chartWindow.style.position = Position.Absolute;
        chartWindow.style.right = 10f;
        chartWindow.style.top = 10f;
        chartWindow.style.width = 560f;
        chartWindow.style.paddingLeft = 8f;
        chartWindow.style.paddingRight = 8f;
        chartWindow.style.paddingTop = 6f;
        chartWindow.style.paddingBottom = 6f;
        chartWindow.style.backgroundColor = new Color(0.08f, 0.10f, 0.14f, 0.88f);
        Color border = new Color(0.30f, 0.75f, 1.00f, 1.00f);
        chartWindow.style.borderLeftWidth = 2f;
        chartWindow.style.borderRightWidth = 2f;
        chartWindow.style.borderTopWidth = 2f;
        chartWindow.style.borderBottomWidth = 2f;
        chartWindow.style.borderLeftColor = border;
        chartWindow.style.borderRightColor = border;
        chartWindow.style.borderTopColor = border;
        chartWindow.style.borderBottomColor = border;
        chartWindow.style.borderTopLeftRadius = 6f;
        chartWindow.style.borderTopRightRadius = 6f;
        chartWindow.style.borderBottomLeftRadius = 6f;
        chartWindow.style.borderBottomRightRadius = 6f;

        // header: title + hide/show
        VisualElement header = new VisualElement();
        header.style.flexDirection = FlexDirection.Row;
        header.style.justifyContent = Justify.SpaceBetween;
        Label title = new Label("Force contributions");
        title.style.fontSize = 14f;
        title.style.unityFontStyleAndWeight = FontStyle.Bold;
        title.style.color = border;
        Button hide = new Button { text = "Hide" };
        hide.clicked += () =>
        {
            bool showing = chartBody.style.display != DisplayStyle.None;
            chartBody.style.display = showing ? DisplayStyle.None : DisplayStyle.Flex;
            hide.text = showing ? "Show" : "Hide";
        };
        Button export = new Button(ExportCsv) { text = "Export CSV" };
        exportInfo = new Label("");
        exportInfo.style.fontSize = 10f;
        exportInfo.style.color = new Color(0.63f, 0.75f, 0.82f);
        exportInfo.style.whiteSpace = WhiteSpace.Normal;

        VisualElement headerButtons = new VisualElement();
        headerButtons.style.flexDirection = FlexDirection.Row;
        headerButtons.Add(export);
        headerButtons.Add(hide);

        header.Add(title);
        header.Add(headerButtons);
        chartWindow.Add(header);

        chartWindow.Add(exportInfo);

        chartBody = new VisualElement();
        chartWindow.Add(chartBody);

        // tabs
        VisualElement tabs = new VisualElement();
        tabs.style.flexDirection = FlexDirection.Row;
        viewButtons = new Button[ViewTabNames.Length];
        for (int i = 0; i < ViewTabNames.Length; i++)
        {
            int v = i;
            viewButtons[i] = new Button(() => SelectView(v)) { text = ViewTabNames[i] };
            viewButtons[i].style.flexGrow = 1f;
            tabs.Add(viewButtons[i]);
        }
        chartBody.Add(tabs);

        // chart
        chart = new ForceChart { ledger = thrust.ledger };
        chartBody.Add(chart);

        // legend: one toggle per series, coloured to match its line, shows the current value
        VisualElement legendBox = new VisualElement();
        legendBox.style.flexDirection = FlexDirection.Row;
        legendBox.style.flexWrap = Wrap.Wrap;
        legend = new Toggle[ForceLedger.SeriesCount];
        for (int k = 0; k < ForceLedger.SeriesCount; k++)
        {
            int series = k;
            legend[k] = new Toggle(ForceLedger.SeriesNames[k]) { value = chart.seriesVisible[k] };
            legend[k].style.width = new Length(50f, LengthUnit.Percent);
            legend[k].style.marginTop = 0f;
            legend[k].style.marginBottom = 0f;
            legend[k].labelElement.style.color = ForceChart.Colors[k];
            legend[k].labelElement.style.minWidth = 200f;
            legend[k].labelElement.style.fontSize = 11f;
            legend[k].RegisterValueChangedCallback(e => chart.seriesVisible[series] = e.newValue);
            legendBox.Add(legend[k]);
        }
        chartBody.Add(legendBox);

        root.Add(chartWindow);
        SelectView(0);
        Debug.Log("LaunchPanel: force chart window built (top right).");
    }

    // tab 0 = Path (top-down position plot); tabs 1.. = the ledger views.
    // In Path mode the legend shows sideways contributions: who pushed the stone off the line.
    // writes the last throw to <program folder>/CurlingRuns/run_<date>_<time>.csv (opens in Excel)
    private void ExportCsv()
    {
        if (thrust.ledger.samples.Count == 0) { exportInfo.text = "Nothing to export: launch a stone first."; return; }

        System.Globalization.CultureInfo inv = System.Globalization.CultureInfo.InvariantCulture;
        var meta = new List<string> {
            "# Curling sim run (Ben Dunn + Claude)",
            "# exported," + System.DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", inv),
            "# speed_m_s," + speed.value.ToString(inv),
            "# angle_deg," + angle.value.ToString(inv),
            "# spin_rad_s," + spin.value.ToString(inv),
            "# offset_m," + release.value.ToString(inv),
            "# sweep_split," + sweepSplit.value.ToString(inv),
            "# sweep_left," + sweepLeft.value.ToString(inv),
            "# sweep_right," + sweepRight.value.ToString(inv),
            "# ice," + icePreset.value,
            "# planet," + planetPreset.value,
            "# g_m_s2," + thrust.realGravityAcceleration.ToString(inv),
            "# slice_friction," + thrust.enableSliceFriction,
            "# curl_away," + thrust.enableCurlAway,
            "# gear_on," + thrust.gearOn,
            "# ride_on," + thrust.rideOn,
            "# frames,sideways/along = launch heading frame (+ sideways = left of launch line); worldX/worldZ = Unity axes",
        };

        string csv = thrust.ledger.ToCsv(meta);
        string name = $"run_{System.DateTime.Now:yyyyMMdd_HHmmss}.csv";

        // 1st choice: next to the program. Application.dataPath is "<exe folder>/Curling Sim_Data" in a build
        // and "<project>/Assets" in the editor, so its parent is the exe folder / project folder.
        string local = System.IO.Path.Combine(
            System.IO.Directory.GetParent(Application.dataPath).FullName, "CurlingRuns");
        // fallback: Documents, always writable (e.g. if the build sits in Program Files)
        string documents = System.IO.Path.Combine(
            System.Environment.GetFolderPath(System.Environment.SpecialFolder.MyDocuments), "CurlingRuns");

        if (TryWrite(local, name, csv, out string file, out string error))
        {
            exportInfo.text = "Saved: " + file;
        }
        else if (TryWrite(documents, name, csv, out file, out string error2))
        {
            exportInfo.text = "Saved (program folder not writable, used Documents): " + file;
        }
        else
        {
            exportInfo.text = "Export failed: " + error2;
            Debug.LogError("LaunchPanel: export failed: " + error + " / " + error2);
            return;
        }
        Debug.Log("LaunchPanel: exported " + file);
    }

    private static bool TryWrite(string folder, string name, string text, out string file, out string error)
    {
        file = System.IO.Path.Combine(folder, name);
        try
        {
            System.IO.Directory.CreateDirectory(folder);
            System.IO.File.WriteAllText(file, text);
            error = null;
            return true;
        }
        catch (System.Exception e)
        {
            error = e.Message;
            return false;
        }
    }

    private void SelectView(int v)
    {
        chart.pathMode = (v == 0);
        chart.view = (v == 0) ? ForceLedger.View.Sideways : (ForceLedger.View)(v - 1);
        Color on = new Color(0.30f, 0.75f, 1.00f);
        Color off = new Color(0.35f, 0.38f, 0.42f);
        for (int i = 0; i < viewButtons.Length; i++)
        {
            viewButtons[i].style.backgroundColor = (i == v) ? on : off;
            viewButtons[i].style.color = (i == v) ? new Color(0.04f, 0.08f, 0.12f) : new Color(0.85f, 0.90f, 0.95f);
        }
    }

    private void UpdateChart()
    {
        if (chart == null) return;
        chart.Refresh();

        // legend shows each series' latest value in the current view's units
        int v = (int)chart.view;
        for (int k = 0; k < ForceLedger.SeriesCount; k++)
        {
            float value = thrust.ledger.Latest(chart.view, k) * ForceChart.Scale[v];
            legend[k].label = $"{ForceLedger.SeriesNames[k]}: {value:F2} {ForceChart.Units[v]}";
        }
    }

    // ---- helpers ----

    // Corner, size, background and border set directly on the element (inline style).
    // Inline styles always win, so this works even if the .uss never loads.
    private static void ApplyPanelLayout(VisualElement panel)
    {
        panel.style.position = Position.Absolute;
        panel.style.left = 10f;
        panel.style.top = 10f;
        panel.style.width = 330f;
        panel.style.maxHeight = new Length(95f, LengthUnit.Percent);   // never taller than the screen

        panel.style.paddingLeft = 10f;
        panel.style.paddingRight = 10f;
        panel.style.paddingTop = 10f;
        panel.style.paddingBottom = 10f;

        panel.style.backgroundColor = new Color(0.08f, 0.10f, 0.14f, 0.88f);

        Color border = new Color(0.30f, 0.75f, 1.00f, 1.00f);
        panel.style.borderLeftWidth = 2f;
        panel.style.borderRightWidth = 2f;
        panel.style.borderTopWidth = 2f;
        panel.style.borderBottomWidth = 2f;
        panel.style.borderLeftColor = border;
        panel.style.borderRightColor = border;
        panel.style.borderTopColor = border;
        panel.style.borderBottomColor = border;

        panel.style.borderTopLeftRadius = 6f;
        panel.style.borderTopRightRadius = 6f;
        panel.style.borderBottomLeftRadius = 6f;
        panel.style.borderBottomRightRadius = 6f;
    }

    private static T Find<T>(VisualElement root, string name) where T : VisualElement
    {
        T e = root.Q<T>(name);
        if (e == null)
            Debug.LogError($"LaunchPanel: no {typeof(T).Name} named '{name}' in the UXML.");
        return e;
    }
}