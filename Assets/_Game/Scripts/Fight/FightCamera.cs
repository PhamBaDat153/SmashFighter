using System.Collections.Generic;
using UnityEngine;

// Camera kiểu Smash: luôn thấy được mọi nhân vật.
// Hai nhân vật đứng gần thì camera phóng to (lại gần), đứng xa thì lùi ra vừa đủ để thấy cả hai
// (cộng thêm khoảng trống). Camera không bao giờ đi ra ngoài giới hạn Camera Bounds của map.
// Lùi ra nhanh hơn lại gần, để nhân vật bị đánh bay không ra khỏi khung hình,
// và camera không bị giật khi hai người lại gần nhau.
[RequireComponent(typeof(Camera))]
public class FightCamera : MonoBehaviour
{
    // ----- Hằng số (giá trị mặc định) -----
    const float DefaultClosest = 9f;
    const float DefaultFarthest = 36f;
    const float DefaultMarginX = 4f;
    const float DefaultMarginY = 3f;
    const float DefaultZoomOutTime = 0.25f;
    const float DefaultZoomInTime = 0.6f;
    const float DefaultFighterHeight = 1.8f;
    const float DefaultPitch = 8f;
    const float DefaultFollowTime = 0.2f;
    const float Half = 0.5f;

    public List<Transform> targets = new List<Transform>();   // các nhân vật cần giữ trong khung hình

    [Header("Zoom")]
    [Tooltip("Khoảng cách gần nhất (hai nhân vật đứng sát nhau).")]
    public float closestDistance = DefaultClosest;
    [Tooltip("Khoảng cách xa nhất (hai nhân vật ở hai đầu map).")]
    public float farthestDistance = DefaultFarthest;
    [Tooltip("Khoảng trống chừa quanh nhân vật: x = trái/phải, y = trên/dưới (mét).")]
    public Vector2 margin = new Vector2(DefaultMarginX, DefaultMarginY);
    [Tooltip("Số giây để lùi ra (nhỏ = nhanh).")]
    public float zoomOutTime = DefaultZoomOutTime;
    [Tooltip("Số giây để lại gần (lớn = êm hơn).")]
    public float zoomInTime = DefaultZoomInTime;

    [Header("Framing")]
    [Tooltip("Chiều cao nhân vật: khung hình chứa cả đầu.")]
    public float fighterHeight = DefaultFighterHeight;
    public float pitch = DefaultPitch;                  // góc camera nhìn xuống (độ)
    [Tooltip("Số giây để camera bám theo nhân vật sang ngang / lên xuống.")]
    public float followTime = DefaultFollowTime;
    public bool useStageBounds = true;                  // dùng giới hạn camera của Stage
    public Vector2 limitX = new Vector2(-8f, 8f);       // giới hạn khi không có Stage
    public Vector2 limitY = new Vector2(-1f, 8f);

    Camera cam;
    Vector3 focus, focusVelocity;      // điểm camera nhìn vào
    float distance, distanceVelocity;  // khoảng cách hiện tại
    bool started;

    void Awake() { cam = GetComponent<Camera>(); }

    // Lấy giới hạn camera từ map
    void Start()
    {
        if (useStageBounds && Stage.Current)
        {
            Rect r = Stage.Current.cameraBounds;
            limitX = new Vector2(r.xMin, r.xMax);
            limitY = new Vector2(r.yMin, r.yMax);
        }
    }

    void LateUpdate()
    {
        targets.RemoveAll(t => t == null);
        if (targets.Count == 0) return;

        // Hộp bao quanh tất cả nhân vật, từ chân tới đỉnh đầu
        Vector3 p0 = targets[0].position;
        var box = new Bounds(p0 + Vector3.up * fighterHeight * Half, new Vector3(0f, fighterHeight, 0f));
        foreach (var t in targets)
        {
            box.Encapsulate(t.position);
            box.Encapsulate(t.position + Vector3.up * fighterHeight);
        }

        // Khoảng cách cần thiết để hộp + khoảng trống vừa màn hình, cả chiều ngang lẫn chiều dọc
        float tan = Mathf.Tan(cam.fieldOfView * Half * Mathf.Deg2Rad);
        float needW = (box.extents.x + margin.x) / (tan * cam.aspect);
        float needH = (box.extents.y + margin.y) / tan;
        float targetDistance = Mathf.Clamp(Mathf.Max(needW, needH), closestDistance, farthestDistance);

        // Điểm nhìn: giữa các nhân vật, không vượt giới hạn map
        Vector3 targetFocus = new Vector3(
            Mathf.Clamp(box.center.x, limitX.x, limitX.y),
            Mathf.Clamp(box.center.y, limitY.x, limitY.y), 0f);

        if (!started)
        {
            // Khung hình đầu tiên: đặt ngay vào chỗ, không trượt
            focus = targetFocus;
            distance = targetDistance;
            started = true;
        }
        else
        {
            float zoomTime = targetDistance > distance ? zoomOutTime : zoomInTime;
            distance = Mathf.SmoothDamp(distance, targetDistance, ref distanceVelocity, zoomTime);
            focus = Vector3.SmoothDamp(focus, targetFocus, ref focusVelocity, followTime);
        }

        // Đặt camera lùi ra sau điểm nhìn, hơi chúc xuống
        transform.position = focus + Quaternion.Euler(pitch, 0f, 0f) * new Vector3(0f, 0f, -distance);
        transform.rotation = Quaternion.LookRotation(focus - transform.position, Vector3.up);
    }
}
