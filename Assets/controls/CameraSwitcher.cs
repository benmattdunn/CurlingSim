using UnityEngine;

// ai generated - display only, no physics.
// Keeps exactly one camera (and one AudioListener) active at a time.
// Keys: 1 / 2 / 3 pick a camera, C cycles. LaunchPanel also shows a dropdown for it.
public class CameraSwitcher : MonoBehaviour
{
    [Tooltip("Drag the cameras in here, any order. The dropdown uses each camera's GameObject name.")]
    public Camera[] cameras;

    public int Current { get; private set; }

    private void Start()
    {
        Switch(0);
    }

    // keyboard shortcuts only exist with the old Input Manager; the panel dropdown always works
#if ENABLE_LEGACY_INPUT_MANAGER
    private void Update()
    {
        if (Input.GetKeyDown(KeyCode.Alpha1)) Switch(0);
        if (Input.GetKeyDown(KeyCode.Alpha2)) Switch(1);
        if (Input.GetKeyDown(KeyCode.Alpha3)) Switch(2);
        if (Input.GetKeyDown(KeyCode.C) && cameras.Length > 0) Switch((Current + 1) % cameras.Length);
    }
#endif

    public void Switch(int index)
    {
        if (cameras == null || index < 0 || index >= cameras.Length) return;
        Current = index;

        for (int i = 0; i < cameras.Length; i++)
        {
            if (cameras[i] == null) continue;
            bool on = (i == index);
            cameras[i].enabled = on;

            // Unity complains if more than one AudioListener is active
            AudioListener listener = cameras[i].GetComponent<AudioListener>();
            if (listener != null) listener.enabled = on;
        }
    }

    public string NameOf(int i) => (cameras != null && i < cameras.Length && cameras[i] != null)
        ? cameras[i].gameObject.name
        : $"Camera {i + 1}";
}
