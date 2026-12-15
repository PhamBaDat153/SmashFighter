using UnityEngine;

// Gắn vào object gốc của mỗi map: điểm xuất hiện, vùng chết (blast zone) và giới hạn camera.
// Trong cửa sổ Scene: khung đỏ = vùng chết, khung xanh lơ = giới hạn camera, vòng xanh lá = điểm xuất hiện.
public class Stage : MonoBehaviour
{
    // ----- Hằng số -----
    const float SpawnGizmoHeight = 0.9f;     // vẽ vòng tròn ở giữa thân nhân vật
    const float SpawnGizmoRadius = 0.5f;
    const float GizmoDepth = 0.1f;
    static readonly Vector3 FallbackSpawn = Vector3.up;   // điểm xuất hiện khi chưa đặt Spawn Points

    // Map đang chơi (chỉ có một map trong scene)
    public static Stage Current { get; private set; }

    public StageData data;                // dữ liệu map (tên, ảnh...)
    public Transform[] spawnPoints;       // điểm xuất hiện của P1, P2, P3, P4

    [Header("Blast zone (x, y = bottom-left corner; w, h = size)")]
    public Rect blastZone = new Rect(-24f, -14f, 48f, 36f);      // ra khỏi khung này là bị loại / hồi sinh

    [Header("Camera bounds")]
    public Rect cameraBounds = new Rect(-14f, -4f, 28f, 16f);    // camera không đi ra ngoài khung này

    [Header("Surface physics (1 = bình thường, < 1 = trơn trượt như băng)")]
    public float groundAccelMultiplier = 1f;     // hệ số lấy đà & đổi hướng trên mặt đất
    public float groundFrictionMultiplier = 1f;  // hệ số phanh khi thả phím trên mặt đất

    void Awake() { Current = this; }
    void OnDestroy() { if (Current == this) Current = null; }

    // Điểm xuất hiện của người chơi thứ playerIndex (0 = P1)
    public Vector3 GetSpawnPoint(int playerIndex)
    {
        if (spawnPoints == null || spawnPoints.Length == 0) return FallbackSpawn;
        var sp = spawnPoints[Mathf.Abs(playerIndex) % spawnPoints.Length];
        return sp ? sp.position : FallbackSpawn;
    }

    // true nếu vị trí đã ra ngoài vùng chết
    public bool IsOutsideBlastZone(Vector3 pos) { return !blastZone.Contains(new Vector2(pos.x, pos.y)); }

    // Vẽ các khung trong cửa sổ Scene để dễ chỉnh
    void OnDrawGizmos()
    {
        DrawRect(blastZone, Color.red);
        DrawRect(cameraBounds, Color.cyan);
        Gizmos.color = Color.green;
        if (spawnPoints != null)
            foreach (var sp in spawnPoints)
                if (sp) Gizmos.DrawWireSphere(sp.position + Vector3.up * SpawnGizmoHeight, SpawnGizmoRadius);
    }

    static void DrawRect(Rect r, Color c)
    {
        Gizmos.color = c;
        Gizmos.DrawWireCube(new Vector3(r.center.x, r.center.y, 0f), new Vector3(r.width, r.height, GizmoDepth));
    }
}