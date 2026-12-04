using UnityEngine;

// 2.5D camera: follows the fighters from the front, stays inside the stage's camera bounds,
// and pulls back when the fighters spread apart.
public class FighterCamera : MonoBehaviour
{
    public Transform[] targets;      // leave empty to follow every FighterController in the scene
    public float minDistance = 16f;  // closest the camera gets
    public float maxDistance = 30f;  // furthest it pulls back
    public float padding = 6f;       // extra space around the fighters
    public float height = 1.5f;      // look slightly above the fighters
    public float smooth = 4f;

    Camera cam;

    void Awake()
    {
        cam = GetComponent<Camera>();
        if (targets == null || targets.Length == 0)
        {
            var fighters = FindObjectsByType<FighterController>();
            targets = new Transform[fighters.Length];
            for (int i = 0; i < fighters.Length; i++) targets[i] = fighters[i].transform;
        }
    }

    void LateUpdate()
    {
        if (targets == null || targets.Length == 0) return;

        Vector3 min = new Vector3(float.MaxValue, float.MaxValue, 0f);
        Vector3 max = new Vector3(float.MinValue, float.MinValue, 0f);
        int n = 0;
        foreach (var t in targets)
        {
            if (!t) continue;
            min = Vector3.Min(min, t.position);
            max = Vector3.Max(max, t.position);
            n++;
        }
        if (n == 0) return;

        Vector3 c = (min + max) * 0.5f;
        if (Stage.Current)
        {
            Rect r = Stage.Current.cameraBounds;
            c.x = Mathf.Clamp(c.x, r.xMin, r.xMax);
            c.y = Mathf.Clamp(c.y, r.yMin, r.yMax);
        }

        // distance needed to fit the spread of the fighters on screen
        float spread = Mathf.Max(max.x - min.x, (max.y - min.y) * (cam ? cam.aspect : 1.78f)) + padding * 2f;
        float fov = cam ? cam.fieldOfView : 35f;
        float aspect = cam ? cam.aspect : 1.78f;
        float needed = spread * 0.5f / (Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad) * aspect);
        float distance = Mathf.Clamp(needed, minDistance, maxDistance);

        Vector3 goal = new Vector3(c.x, c.y + height, -distance);
        float k = 1f - Mathf.Exp(-smooth * Time.deltaTime);
        transform.position = Vector3.Lerp(transform.position, goal, k);
    }
}
