using UnityEngine;

// Gửi chuyển động và phím bấm của nhân vật sang Animator mỗi khung hình,
// cho đòn đánh / nhặt đồ chạy nhanh hơn, và giữ chân model chạm đất.
[RequireComponent(typeof(FighterMotor), typeof(PlayerInputHandler))]
public class FighterAnimator : MonoBehaviour
{
    // ----- Hằng số -----
    const float NormalSpeed = 1f;              // tốc độ animation bình thường
    const float MinAnimSpeed = 0.5f;
    const float MaxAnimSpeed = 4f;
    const float DefaultActionSpeed = 2f;       // đánh và nhặt đồ chạy gấp đôi
    const float DefaultSoleOffset = 0.03f;     // khoảng từ xương ngón chân xuống đế bàn chân (mét)
    const float DefaultGroundFollow = 18f;
    const float MaxFootOffset = 2f;            // chỉnh chân lên/xuống tối đa 2 mét
    const float JumpMinUpSpeed = 1f;           // tốc độ đi lên tối thiểu để coi là đang nhảy
    const float JumpSpeedIncrease = 5f;        // vận tốc tăng đột ngột hơn mức này = vừa nhảy
    const int BaseLayer = 0;

    public Animator animator;   // Animator trên model con vật (object con)

    [Header("Animation speed (1 = normal)")]
    [Range(MinAnimSpeed, MaxAnimSpeed)] public float attackSpeed = DefaultActionSpeed;   // G / Numpad 2
    [Range(MinAnimSpeed, MaxAnimSpeed)] public float pickUpSpeed = DefaultActionSpeed;   // F / Numpad 1

    [Header("Feet on the ground")]
    [Tooltip("Nâng / hạ model để bàn chân thấp nhất chạm đất khi đang đứng.")]
    public bool groundFeet = true;
    [Tooltip("Khoảng từ xương ngón chân xuống đế (mét). Tăng lên nếu chân bị lún.")]
    public float soleOffset = DefaultSoleOffset;
    [Tooltip("Tốc độ bám theo animation của phần chỉnh chân.")]
    public float groundFollow = DefaultGroundFollow;

    // Tên tham số và trạng thái trong Animator (đổi sang mã số để chạy nhanh hơn)
    static readonly int SpeedId     = Animator.StringToHash("Speed");
    static readonly int GroundedId  = Animator.StringToHash("Grounded");
    static readonly int VSpeedId    = Animator.StringToHash("VerticalSpeed");
    static readonly int JumpId      = Animator.StringToHash("Jump");
    static readonly int AttackId    = Animator.StringToHash("Attack");
    static readonly int PickUpId    = Animator.StringToHash("PickUp");
    static readonly int AttackState = Animator.StringToHash("Base Layer.Attack");
    static readonly int PickUpState = Animator.StringToHash("Base Layer.PickUp");

    FighterMotor motor;
    PlayerInputHandler input;
    float lastVerticalSpeed;   // vận tốc dọc ở khung hình trước
    bool hasPickUp;            // Animator có animation nhặt đồ không

    Transform modelRoot;       // object chứa Animator (được nâng / hạ để chạm đất)
    Vector3 modelBasePos;      // vị trí gốc của nó trong prefab
    float footOffset;          // phần đang nâng / hạ hiện tại
    Transform[] feet;          // xương chân trái và phải

    void Awake()
    {
        motor = GetComponent<FighterMotor>();
        input = GetComponent<PlayerInputHandler>();
        if (!animator) animator = GetComponentInChildren<Animator>();
        if (!animator) return;

        foreach (var p in animator.parameters)
            if (p.nameHash == PickUpId) hasPickUp = true;

        modelRoot = animator.transform;
        modelBasePos = modelRoot.localPosition;

        // Tìm xương ngón chân (nếu không có thì dùng xương bàn chân)
        if (animator.isHuman)
        {
            Transform lt = animator.GetBoneTransform(HumanBodyBones.LeftToes);
            if (lt == null) lt = animator.GetBoneTransform(HumanBodyBones.LeftFoot);
            Transform rt = animator.GetBoneTransform(HumanBodyBones.RightToes);
            if (rt == null) rt = animator.GetBoneTransform(HumanBodyBones.RightFoot);
            if (lt && rt) feet = new[] { lt, rt };
        }
    }

    void Update()
    {
        if (!animator) return;
        Vector2 v = motor.velocity;

        // Gửi trạng thái di chuyển cho Animator
        animator.SetFloat(SpeedId, Mathf.Abs(v.x));
        animator.SetBool(GroundedId, motor.Grounded);
        animator.SetFloat(VSpeedId, v.y);

        // Vừa nhảy (nhảy, nhảy đôi hoặc bị bệ nhún bật lên): vận tốc đi lên tăng đột ngột
        if (v.y > JumpMinUpSpeed && v.y - lastVerticalSpeed > JumpSpeedIncrease) animator.SetTrigger(JumpId);
        lastVerticalSpeed = v.y;

        if (input.AttackPressed) animator.SetTrigger(AttackId);                 // G / Numpad 2
        if (input.PickUpPressed && hasPickUp) animator.SetTrigger(PickUpId);    // F / Numpad 1

        // Đánh và nhặt đồ chạy nhanh hơn (kể cả lúc đang chuyển sang hai animation này)
        AnimatorStateInfo state = animator.IsInTransition(BaseLayer)
            ? animator.GetNextAnimatorStateInfo(BaseLayer)
            : animator.GetCurrentAnimatorStateInfo(BaseLayer);
        animator.speed = state.fullPathHash == AttackState ? attackSpeed
                       : state.fullPathHash == PickUpState ? pickUpSpeed
                       : NormalSpeed;
    }

    // Chạy sau khi animation đã đặt tư thế: chỉnh model để chân chạm đất
    void LateUpdate()
    {
        if (!groundFeet || feet == null || modelRoot == null) return;

        // Chỉ chỉnh khi đang đứng; khi ở trên không giữ nguyên lần chỉnh cuối
        if (motor.Grounded)
        {
            float lowest = Mathf.Min(feet[0].position.y, feet[1].position.y) - soleOffset;
            float error = transform.position.y - lowest;   // > 0: chân lún xuống đất, < 0: đang lơ lửng
            footOffset += error * (1f - Mathf.Exp(-groundFollow * Time.deltaTime));
            footOffset = Mathf.Clamp(footOffset, -MaxFootOffset, MaxFootOffset);
        }
        modelRoot.localPosition = modelBasePos + Vector3.up * footOffset;
    }
}
