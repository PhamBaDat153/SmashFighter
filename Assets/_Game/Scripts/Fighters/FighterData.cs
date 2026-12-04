using UnityEngine;

// Dữ liệu chỉ số của một nhân vật (ScriptableObject).
// Mỗi nhân vật có một file riêng (ví dụ Croc_Data, Dino_Data) trong Assets/_Game/Data/Fighters,
// nên cùng một đoạn code có thể tạo ra nhân vật nặng, nhẹ, nhanh hay chậm chỉ bằng cách đổi số.
[CreateAssetMenu(menuName = "SmashFighter/Fighter Data")]
public class FighterData : ScriptableObject
{
    // Giá trị mặc định khi tạo một file dữ liệu mới
    const float DefaultWalkSpeed = 7f;
    const float DefaultGroundAccel = 70f;
    const float DefaultGroundFriction = 60f;
    const float DefaultAirSpeed = 5.5f;
    const float DefaultAirAccel = 35f;
    const float DefaultJumpHeight = 3.5f;
    const float DefaultDoubleJumpHeight = 2.8f;
    const int DefaultExtraJumps = 1;
    const float DefaultGravity = 55f;
    const float DefaultMaxFallSpeed = 14f;
    const float DefaultFastFallSpeed = 22f;
    const float DefaultWeight = 100f;

    // Tên hiển thị của nhân vật
    public string fighterName = "Test Fighter";

    [Header("Ground")]
    public float walkSpeed = DefaultWalkSpeed;            // tốc độ chạy tối đa trên mặt đất (m/s)
    public float groundAccel = DefaultGroundAccel;        // tăng tốc khi giữ phím di chuyển
    public float groundFriction = DefaultGroundFriction;  // giảm tốc khi thả phím (ma sát)

    [Header("Air")]
    public float airSpeed = DefaultAirSpeed;              // tốc độ ngang tối đa khi ở trên không
    public float airAccel = DefaultAirAccel;              // khả năng đổi hướng khi ở trên không

    [Header("Jump")]
    public float jumpHeight = DefaultJumpHeight;              // độ cao lần nhảy đầu (mét)
    public float doubleJumpHeight = DefaultDoubleJumpHeight;  // độ cao lần nhảy đôi (mét)
    public int extraJumps = DefaultExtraJumps;                // số lần nhảy thêm trên không

    [Header("Gravity")]
    public float gravity = DefaultGravity;                // trọng lực: càng lớn rơi càng nhanh
    public float maxFallSpeed = DefaultMaxFallSpeed;      // tốc độ rơi tối đa bình thường
    public float fastFallSpeed = DefaultFastFallSpeed;    // tốc độ rơi khi giữ phím xuống (rơi nhanh)

    [Header("Combat (used later)")]
    public float weight = DefaultWeight;                  // cân nặng: sau này dùng để giảm lực đánh văng
}
