using System.Runtime.CompilerServices;
using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
[RequireComponent(typeof(ThrustScript))]
public class Controls : MonoBehaviour
{
    //ai generated - this is just a shoddy 10 second menu for the controls, it's not the underlying physics. 


    private GUIStyle panelStyle, labelStyle;
    private Texture2D panelTex, borderTex;

    private float launchSpeed       = 0;
    private float launchAngle       = 0;
    private float launchRotation    = 0;
    private float launchPosition    = 0;

    private bool stonethrown = false; 
    private ThrustScript thrustScript; 


    private void Awake()
    {
        this.thrustScript = GetComponent<ThrustScript>(); 
    }


    private Texture2D MakeTex(Color c)
    {
        Texture2D t = new Texture2D(1, 1);
        t.SetPixel(0, 0, c);
        t.Apply();
        return t;
    }

    private void InitStyles()
    {
        if (panelStyle != null) return;   // build once, not every OnGUI call

        panelTex = MakeTex(new Color(0.08f, 0.10f, 0.14f, 0.85f));   // dark, slightly see-through
        borderTex = MakeTex(new Color(0.30f, 0.75f, 1.00f, 1.00f));   // cyan

        panelStyle = new GUIStyle(GUI.skin.box);
        panelStyle.normal.background = panelTex;
        panelStyle.padding = new RectOffset(10, 10, 8, 8);

        labelStyle = new GUIStyle(GUI.skin.label);
        labelStyle.fontSize = 14;
        labelStyle.normal.textColor = new Color(0.85f, 0.95f, 1f);
    }

    private void OnGUI()
    {
        InitStyles();

        Rect r = new Rect(10, 10, 260, 500);
        GUI.DrawTexture(new Rect(r.x - 2, r.y - 2, r.width + 4, r.height + 4), borderTex); // border
        GUILayout.BeginArea(r, panelStyle);                                                 // panel

        GUILayout.Label($"velocity: {launchSpeed:F2} m/s", labelStyle);
        launchSpeed = GUILayout.HorizontalSlider(launchSpeed, 0f, 4f);

        GUILayout.Label($"launch angle: {launchAngle:F2} degrees", labelStyle);
        launchAngle = GUILayout.HorizontalSlider(launchAngle, -5f, 5f);

        GUILayout.Label($"launch rotation: {launchRotation:F2} rad/s", labelStyle);
        launchRotation = GUILayout.HorizontalSlider(launchRotation, -3f, 3f);

        GUILayout.Label($"release point: {launchPosition:F2} across the hack in meters", labelStyle);
        launchPosition = GUILayout.HorizontalSlider(launchPosition, -2.0f, 2.0f);


        GUI.backgroundColor = new Color(0.30f, 0.75f, 1f);   // tints the next controls
        GUI.enabled = !stonethrown;
        if (GUILayout.Button("Launch"))
        {
            thrustScript.launch(launchPosition, launchSpeed, launchAngle, launchRotation);
            stonethrown = true;
        }
        if (!stonethrown) {
            //set starting position.
            thrustScript.setStartingPos(this.launchPosition, 0);
        }

        GUI.enabled = true;

        if (GUILayout.Button("Reset"))
        {
            thrustScript.resetPosition(); 
            // your reset call here
            stonethrown = false;
        }



        GUI.backgroundColor = Color.white;                   // reset or everything after gets tinted

        GUILayout.Label($"v = {thrustScript.rb.linearVelocity.magnitude:F3} m/s", labelStyle);
        GUILayout.EndArea();
    }
}
