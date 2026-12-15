using MemeFighter;
using UnityEngine;
using UnityEngine.InputSystem;

// Đọc phím điều khiển của một nhân vật trực tiếp từ bàn phím
// (không cần component PlayerInput, nên hai người chơi dùng chung một bàn phím được),
// hoặc cho máy (CPU) tự điều khiển.
//   P1: A/D di chuyển, W nhảy, S xuống bục / rơi nhanh, F nhặt đồ, G đánh
//   P2: Trái/Phải di chuyển, Lên nhảy, Xuống xuống bục / rơi nhanh, Numpad 1 nhặt đồ, Numpad 2 đánh
[DefaultExecutionOrder(-50)]   // chạy trước các script khác để phím đã được đọc khi chúng dùng tới
public class PlayerInputHandler : MonoBehaviour
{
    // Ai điều khiển nhân vật này
    public enum Control { P1Keyboard, P2Keyboard, Cpu, None }

    // ----- Hằng số -----
    const float Pressed = 1f;                 // giá trị trục khi giữ phím
    const float Released = 0f;                // giá trị trục khi không giữ phím

    // CPU: khoảng cách và thời gian chờ
    const float CpuEdgeMargin = 1f;           // cách mép khung camera bao nhiêu thì coi là "ra ngoài sân"
    const float CpuRecoveryJumpDelay = 0.35f; // thời gian chờ giữa hai lần nhảy khi đang quay lại sân
    const float CpuChaseDistance = 1.3f;      // xa hơn khoảng này thì CPU chạy lại gần mục tiêu
    const float CpuJumpUpHeight = 1.6f;       // mục tiêu cao hơn khoảng này thì CPU nhảy lên
    const float CpuJumpDelay = 0.8f;          // thời gian chờ giữa hai lần nhảy khi đuổi theo
    const float CpuDropHeight = 1.5f;         // mục tiêu thấp hơn khoảng này thì CPU xuống bục
    const float CpuAttackRangeX = 1.6f;       // khoảng cách ngang đủ gần để đánh
    const float CpuAttackRangeY = 1.2f;       // khoảng cách dọc đủ gần để đánh
    const float CpuAttackDelayEasy = 1.4f;    // thời gian giữa hai cú đánh: Dễ
    const float CpuAttackDelayNormal = 0.9f;  //                               Thường
    const float CpuAttackDelayHard = 0.5f;    //                               Khó
    const float CpuGrabRange = 1.5f;          // đủ gần để nhặt người chơi đang gục
    const float CpuThrowEdgeDistance = 9f;    // cách mép khung camera bao nhiêu thì ném
    const float CpuMaxCarryTime = 1.6f;       // bê tối đa bao lâu rồi ném luôn
    static readonly Rect DefaultSafeArea = new Rect(-8f, -1f, 16f, 10f);   // vùng sân khi không có Stage

    public Control control = Control.P1Keyboard;
    public int playerIndex;          // 0 = P1, 1 = P2 (dùng để chọn điểm xuất hiện)
    public Transform cpuTarget;      // người mà CPU đuổi theo

    // Kết quả đọc phím, các script khác dùng
    public Vector2 Move { get; private set; }         // hướng di chuyển: x trái/phải, y lên/xuống
    public bool AttackPressed { get; private set; }   // vừa bấm đánh (chỉ đúng trong 1 khung hình)
    public bool PickUpPressed { get; private set; }   // vừa bấm nhặt đồ (chỉ đúng trong 1 khung hình)

    float jumpPressedTime = -1f;     // thời điểm bấm nhảy gần nhất (-1 = chưa bấm)
    FighterMotor motor;
    StunMeter stun;                  // đang bị choáng thì khoá hết phím
    float cpuJumpCooldown, cpuAttackCooldown;
    FighterCombat combat;            // CPU: biết mình đang bê người chơi không
    StunMeter targetStun;            // CPU: biết người chơi có đang gục không

    void Awake()
    {
        motor = GetComponent<FighterMotor>();
    }

    // Mỗi khung hình: đọc phím theo người điều khiển
    void Update()
    {
        Vector2 move = Vector2.zero;
        bool jump = false, attack = false, pickUp = false;
        var kb = Keyboard.current;

        switch (control)
        {
            case Control.P1Keyboard:
                if (kb == null) break;
                move.x = Axis(kb.dKey.isPressed) - Axis(kb.aKey.isPressed);
                move.y = Axis(kb.wKey.isPressed) - Axis(kb.sKey.isPressed);
                jump = kb.wKey.wasPressedThisFrame;
                pickUp = kb.fKey.wasPressedThisFrame;
                attack = kb.gKey.wasPressedThisFrame;
                break;

            case Control.P2Keyboard:
                if (kb == null) break;
                move.x = Axis(kb.rightArrowKey.isPressed) - Axis(kb.leftArrowKey.isPressed);
                move.y = Axis(kb.upArrowKey.isPressed) - Axis(kb.downArrowKey.isPressed);
                jump = kb.upArrowKey.wasPressedThisFrame;
                pickUp = kb.numpad1Key.wasPressedThisFrame;
                attack = kb.numpad2Key.wasPressedThisFrame;
                break;

            case Control.Cpu:
                CpuThink(ref move, ref jump, ref attack, ref pickUp);
                break;
        }

        // Đang bị choáng: không di chuyển, nhảy, đánh hay nhặt đồ được
        if (stun == null) stun = GetComponent<StunMeter>();
        if (stun && stun.IsStunned)
        {
            move = Vector2.zero;
            jump = attack = pickUp = false;
        }

        Move = move;
        AttackPressed = attack;
        PickUpPressed = pickUp;
        if (jump) jumpPressedTime = Time.time;
    }

    static float Axis(bool held) { return held ? Pressed : Released; }

    // Trả về true nếu phím nhảy được bấm trong `window` giây vừa qua (rồi xoá lần bấm đó).
    // Nhờ vậy bấm nhảy hơi sớm trước khi chạm đất vẫn nhảy được.
    public bool ConsumeJump(float window)
    {
        if (jumpPressedTime >= 0f && Time.time - jumpPressedTime <= window)
        {
            jumpPressedTime = -1f;
            return true;
        }
        return false;
    }

    // CPU đơn giản: quay lại sân nếu bị rơi ra ngoài, đuổi theo mục tiêu,
    // nhảy lên hoặc xuống bục theo mục tiêu, đánh khi đủ gần.
    void CpuThink(ref Vector2 move, ref bool jump, ref bool attack, ref bool pickUp)
    {
        float dt = Time.deltaTime;
        cpuJumpCooldown -= dt;
        cpuAttackCooldown -= dt;
        Vector3 p = transform.position;
        Rect safe = Stage.Current ? Stage.Current.cameraBounds : DefaultSafeArea;
        float vy = motor ? motor.velocity.y : 0f;
        bool grounded = motor && motor.Grounded;

        // Đang bê người chơi: chạy về phía mép sân gần nhất rồi ném ra vực
        if (combat == null) combat = GetComponent<FighterCombat>();
        if (combat && combat.IsHolding)
        {
            float dir = p.x < safe.center.x ? -1f : 1f;               // mép gần hơn
            float edgeX = dir < 0f ? safe.xMin : safe.xMax;
            move.x = dir;
            if (Mathf.Abs(edgeX - p.x) < CpuThrowEdgeDistance || combat.HoldTime > CpuMaxCarryTime) pickUp = true;
            return;
        }

        // Ra ngoài sân: chạy về giữa và nhảy khi đang rơi
        if (p.x < safe.xMin + CpuEdgeMargin || p.x > safe.xMax - CpuEdgeMargin || p.y < safe.yMin)
        {
            move.x = Mathf.Sign(safe.center.x - p.x);
            if (vy < 0f && cpuJumpCooldown <= 0f) { jump = true; cpuJumpCooldown = CpuRecoveryJumpDelay; }
            return;
        }
        if (cpuTarget == null) return;

        // Người chơi đang gục ở gần: nhặt lên
        if (targetStun == null || targetStun.transform != cpuTarget) targetStun = cpuTarget.GetComponent<StunMeter>();
        if (targetStun && targetStun.IsStunned && !targetStun.IsHeld)
        {
            float gx = cpuTarget.position.x - p.x;
            if (Mathf.Abs(gx) < CpuGrabRange && Mathf.Abs(cpuTarget.position.y - p.y) < CpuAttackRangeY) pickUp = true;
            else move.x = Mathf.Sign(gx);   // chạy lại gần
            return;
        }

        float dx = cpuTarget.position.x - p.x;
        float dy = cpuTarget.position.y - p.y;
        if (Mathf.Abs(dx) > CpuChaseDistance) move.x = Mathf.Sign(dx);
        if (dy > CpuJumpUpHeight && grounded && cpuJumpCooldown <= 0f) { jump = true; cpuJumpCooldown = CpuJumpDelay; }
        if (dy < -CpuDropHeight && grounded && motor.OnPlatform) move.y = -Pressed;   // xuống bục để đuổi theo

        // Độ khó quyết định CPU đánh nhanh hay chậm
        float attackDelay = GameSession.CpuLevel == CpuLevel.Easy ? CpuAttackDelayEasy
                          : GameSession.CpuLevel == CpuLevel.Normal ? CpuAttackDelayNormal
                          : CpuAttackDelayHard;
        if (Mathf.Abs(dx) < CpuAttackRangeX && Mathf.Abs(dy) < CpuAttackRangeY && cpuAttackCooldown <= 0f)
        {
            attack = true;
            cpuAttackCooldown = attackDelay;
        }
    }
}
