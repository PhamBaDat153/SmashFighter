using UnityEngine;

// Gửi chuyển động và phím bấm của nhân vật sang Animator mỗi khung hình,
// cho đòn đánh / nhặt đồ chạy nhanh hơn, và giữ chân model chạm đất.
[RequireComponent(typeof(FighterMotor), typeof(PlayerInputHandler))]
public class FighterAnimator : MonoBehaviour
{
    // ----- Hằng số -----
    const float NormalSpeed = 1f;              // tốc độ animation bình thường
    const float MinAnimSpeed = 0.5f;
    const float MaxAnimSpeed = 6f;
    const float DefaultActionSpeed = 2f;       // đánh chạy gấp đôi
    const float DefaultPickUpSpeed = 4f;       // nhặt chạy gấp 4 lần (nhặt đối thủ nhanh, gọn)
    const float DefaultSoleOffset = 0.03f;     // khoảng từ xương ngón chân xuống đế bàn chân (mét)
    const float DefaultGroundFollow = 18f;
    const float MaxFootOffset = 2f;            // chỉnh chân lên/xuống tối đa 2 mét
    const float JumpMinUpSpeed = 1f;           // tốc độ đi lên tối thiểu để coi là đang nhảy
    const float JumpSpeedIncrease = 5f;        // vận tốc tăng đột ngột hơn mức này = vừa nhảy
    const int BaseLayer = 0;

    // Gục khi choáng (animation "Launched" = Mixamo "Knocked Out").
    // Đã đo clip của Croc và Dino: bắt đầu ngã ở ~38-46% clip, nằm hẳn xuống đất trước ~72%.
    const float KnockStart = 0.4f;     // bỏ qua đoạn đứng lảo đảo, bắt đầu từ lúc ngã
    const float KnockHold = 0.74f;     // tới đây thì dừng clip để nằm im (trước 0.8 - lúc Animator tự chuyển sang Fall)
    const float KnockFallSpeed = 1.6f; // ngã nhanh hơn bình thường cho "lập tức gục"
    const float KnockBlend = 0.08f;    // thời gian chuyển sang animation ngã (giây)
    const float GetUpBlend = 0.45f;    // thời gian chuyển từ nằm sang đứng khi hết choáng (giây)
    const string KnockClipName = "Launched";
    const float Frozen = 0f;
    const float ActionBlend = 0.05f;   // thời gian chuyển sang animation ném (giây)           // animator.speed = 0: đứng hình

    public Animator animator;   // Animator trên model con vật (object con)

    [Header("Animation speed (1 = normal)")]
    [Range(MinAnimSpeed, MaxAnimSpeed)] public float attackSpeed = DefaultActionSpeed;   // G / Numpad 2
    [Range(MinAnimSpeed, MaxAnimSpeed)] public float pickUpSpeed = DefaultPickUpSpeed;   // F / Numpad 1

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
    static readonly int ThrowState  = Animator.StringToHash("Base Layer.Throw");   // thêm bởi Build Game
    static readonly int LaunchedId  = Animator.StringToHash("Launched");
    static readonly int KnockState  = Animator.StringToHash("Base Layer.Launched");
    static readonly int LocoState   = Animator.StringToHash("Base Layer.Locomotion");

    FighterMotor motor;
    PlayerInputHandler input;
    StunMeter stun;            // thanh choáng (FighterController tự thêm vào)
    FighterCombat combat;      // biết khi nào vừa nhặt / ném đối thủ
    bool knockedDown;          // đang chơi / giữ animation gục
    float knockClipLength;     // độ dài clip gục (giây), 0 = không tìm thấy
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

        // Tìm độ dài clip gục (tên clip là "Launched", với Override Controller cũng vậy)
        if (animator.runtimeAnimatorController)
            foreach (AnimationClip clip in animator.runtimeAnimatorController.animationClips)
                if (clip && clip.name == KnockClipName) knockClipLength = clip.length;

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

        // ----- Đang choáng: gục xuống và nằm im, bỏ qua mọi thứ bên dưới -----
        if (stun == null) stun = GetComponent<StunMeter>();
        if (combat == null) combat = GetComponent<FighterCombat>();
        if (stun && stun.IsStunned)
        {
            UpdateKnockedDown();
            lastVerticalSpeed = v.y;
            return;
        }
        if (knockedDown) GetUp();

        // Gửi trạng thái di chuyển cho Animator
        animator.SetFloat(SpeedId, Mathf.Abs(v.x));
        animator.SetBool(GroundedId, motor.Grounded);
        animator.SetFloat(VSpeedId, v.y);

        // Vừa nhảy (nhảy, nhảy đôi hoặc bị bệ nhún bật lên): vận tốc đi lên tăng đột ngột
        if (v.y > JumpMinUpSpeed && v.y - lastVerticalSpeed > JumpSpeedIncrease) animator.SetTrigger(JumpId);
        lastVerticalSpeed = v.y;

        // Đòn đánh / nhặt / ném. FighterCombat chạy trước script này nên đã biết khung hình này có gì.
        bool holding = combat && combat.IsHolding;
        bool threw = combat && combat.ThrewThisFrame;
        bool grabbed = combat && combat.GrabbedThisFrame;
        if (threw)
        {
            // Ném: dùng animation Throw nếu Animator có (chạy SmashFighter > Build Game để thêm), không thì dùng đòn đánh
            if (animator.HasState(BaseLayer, ThrowState)) animator.CrossFadeInFixedTime(ThrowState, ActionBlend, BaseLayer);
            else animator.SetTrigger(AttackId);
        }
        else
        {
            if (input.AttackPressed && !holding) animator.SetTrigger(AttackId);                          // G / Numpad 2
            if (input.PickUpPressed && hasPickUp && (!holding || grabbed)) animator.SetTrigger(PickUpId); // F / Numpad 1
        }

        // Đánh và nhặt đồ chạy nhanh hơn (kể cả lúc đang chuyển sang hai animation này)
        AnimatorStateInfo state = animator.IsInTransition(BaseLayer)
            ? animator.GetNextAnimatorStateInfo(BaseLayer)
            : animator.GetCurrentAnimatorStateInfo(BaseLayer);
        animator.speed = state.fullPathHash == AttackState || state.fullPathHash == ThrowState ? attackSpeed
                       : state.fullPathHash == PickUpState ? pickUpSpeed
                       : NormalSpeed;
    }

    // Thanh choáng vừa đầy: chơi animation ngã ngay; ngã xong thì đứng hình ở tư thế nằm
    void UpdateKnockedDown()
    {
        if (!knockedDown)
        {
            knockedDown = true;
            // Xoá các lệnh đang chờ để Animator không tự nhảy sang Jump / Attack / PickUp
            animator.ResetTrigger(JumpId);
            animator.ResetTrigger(AttackId);
            animator.ResetTrigger(LaunchedId);
            if (hasPickUp) animator.ResetTrigger(PickUpId);

            if (animator.HasState(BaseLayer, KnockState))
            {
                animator.speed = KnockFallSpeed;
                if (knockClipLength > 0f)   // chuyển mượt, bắt đầu từ giây "KnockStart" của clip
                    animator.CrossFadeInFixedTime(KnockState, KnockBlend, BaseLayer, KnockStart * knockClipLength);
                else                        // không biết độ dài clip: nhảy thẳng vào
                    animator.Play(KnockState, BaseLayer, KnockStart);
            }
            return;
        }

        // Ngã tới tư thế nằm thì dừng clip lại (đứng hình cho tới khi hết choáng)
        if (animator.IsInTransition(BaseLayer)) return;
        AnimatorStateInfo state = animator.GetCurrentAnimatorStateInfo(BaseLayer);
        if (state.fullPathHash == KnockState && state.normalizedTime >= KnockHold) animator.speed = Frozen;
    }

    // Hết choáng: chạy tiếp animation và chuyển mượt về đứng / chạy
    void GetUp()
    {
        knockedDown = false;
        animator.speed = NormalSpeed;
        if (animator.HasState(BaseLayer, LocoState)) animator.CrossFadeInFixedTime(LocoState, GetUpBlend, BaseLayer);
    }

    // Chạy sau khi animation đã đặt tư thế: chỉnh model để chân chạm đất
    void LateUpdate()
    {
        if (!groundFeet || feet == null || modelRoot == null) return;

        // Chỉ chỉnh khi đang đứng; khi ở trên không giữ nguyên lần chỉnh cuối
        // (Lúc nằm gục thì giữ nguyên, vì khi nằm chân không còn là điểm thấp nhất)
        if (motor.Grounded && !knockedDown)
        {
            float lowest = Mathf.Min(feet[0].position.y, feet[1].position.y) - soleOffset;
            float error = transform.position.y - lowest;   // > 0: chân lún xuống đất, < 0: đang lơ lửng
            footOffset += error * (1f - Mathf.Exp(-groundFollow * Time.deltaTime));
            footOffset = Mathf.Clamp(footOffset, -MaxFootOffset, MaxFootOffset);
        }
        modelRoot.localPosition = modelBasePos + Vector3.up * footOffset;
    }
}
