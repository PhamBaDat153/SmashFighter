using UnityEngine;

// Bục di động (ví dụ thang máy ở Sky Ruins): chạy qua lại giữa hai điểm, dừng một chút ở mỗi đầu,
// và báo quãng đường vừa đi để nhân vật đứng trên đó đi theo.
[DefaultExecutionOrder(-100)]   // chạy trước nhân vật trong mỗi tick vật lý
public class MovingPlatform : MonoBehaviour
{
    // ----- Hằng số -----
    const float DefaultSpeed = 2f;          // mét mỗi giây
    const float DefaultWaitTime = 0.75f;    // giây dừng ở mỗi đầu
    const float MinPathLength = 0.01f;      // tránh chia cho 0 khi hai điểm trùng nhau
    const float PathStart = 0f;                // tiến trình 0 = ở điểm A
    const float PathEnd = 1f;                // tiến trình 1 = ở điểm B
    const int Forward = 1;
    const int Backward = -1;

    public Vector3 pointA = Vector3.zero;              // điểm A (lệch so với vị trí ban đầu)
    public Vector3 pointB = new Vector3(0f, 4f, 0f);   // điểm B (lệch so với vị trí ban đầu)
    public float speed = DefaultSpeed;
    public float waitTime = DefaultWaitTime;

    public Vector3 Delta { get; private set; }   // quãng đường đi được trong tick này

    Vector3 origin;      // vị trí ban đầu
    float t, wait;       // t: tiến trình từ A (0) tới B (1); wait: thời gian chờ còn lại
    int dir = Forward;   // đang đi về B (1) hay về A (-1)

    void Awake()
    {
        origin = transform.position;
        transform.position = origin + pointA;
    }

    void FixedUpdate()
    {
        Vector3 before = transform.position;
        float dt = Time.fixedDeltaTime;

        if (wait > 0f) wait -= dt;
        else
        {
            float length = Mathf.Max(Vector3.Distance(pointA, pointB), MinPathLength);
            t += dir * speed * dt / length;
            if (t >= PathEnd) { t = PathEnd; dir = Backward; wait = waitTime; }
            else if (t <= PathStart) { t = PathStart; dir = Forward; wait = waitTime; }
        }

        // SmoothStep: chậm lại khi gần tới mỗi đầu cho mượt
        transform.position = origin + Vector3.Lerp(pointA, pointB, Mathf.SmoothStep(PathStart, PathEnd, t));
        Delta = transform.position - before;
        Physics.SyncTransforms();   // để phép quét va chạm của nhân vật thấy vị trí mới ngay
    }

    // Vẽ đường đi trong cửa sổ Scene (màu vàng)
    void OnDrawGizmos()
    {
        Vector3 o = Application.isPlaying ? origin : transform.position;
        Gizmos.color = Color.yellow;
        Gizmos.DrawLine(o + pointA, o + pointB);
        Gizmos.DrawWireCube(o + pointB, transform.lossyScale);
    }
}
