using UnityEngine;

// =====================================================================================
// ĐÁNH NHAU, NHẶT VÀ NÉM (FighterCombat)
// =====================================================================================
// ĐÁNH (P1: G, P2: Numpad 2, hoặc CPU):
//   1. Chờ một chút (hitDelay) cho tay / đầu vung tới - lúc này animation Attack đang chạy.
//   2. Tìm đối thủ đứng TRƯỚC MẶT trong tầm đánh.
//   3. Đối thủ trúng đòn: thanh choáng +1 ô (10%) và bị đẩy văng ra (StunMeter.TakeHit).
//   4. Phải chờ attackCooldown mới đánh lần nữa.
//
// NHẶT (P1: F, P2: Numpad 1): chỉ nhặt được đối thủ ĐANG GỤC ở gần.
//   Đối thủ được bê trên đầu, mình vẫn chạy / nhảy được (chậm hơn một chút).
//
// NÉM (đang bê thì bấm nhặt hoặc đánh lần nữa):
//   - Bình thường      : ném chéo lên về phía trước -> đứng gần mép sân thì đối thủ bay ra vực.
//   - Giữ phím xuống   : ném thẳng xuống (đang đứng trên vực thì đối thủ rơi luôn).
//   - Bê quá maxHoldTime giây thì tự ném.
//   - Đối thủ hết choáng khi đang bị bê thì tự vùng ra (StunMeter.BreakFree) -> phải ném cho kịp!
//   Bị ném thì đối thủ còn gục ít nhất minStunAfterThrow giây, không kịp nhảy về sân.
//
// Tầm đánh nhìn từ bên cạnh (nhân vật quay mặt sang phải):
//
//        rangeBack   rangeForward
//        |<-->|<------------>|
//        +----+--------------+  ^
//        |    |  NHÂN VẬT -> |  | rangeY (trên và dưới chân nhân vật)
//        +----+--------------+  v
//
// Script này tự được thêm vào nhân vật bởi FighterController.Awake().
// =====================================================================================
[DefaultExecutionOrder(-10)]   // chạy trước FighterAnimator để nó biết khung hình này có ném / nhặt không
[RequireComponent(typeof(FighterController), typeof(PlayerInputHandler), typeof(StunMeter))]
public class FighterCombat : MonoBehaviour
{
    // ----- Hằng số: đánh -----
    const float DefaultStunPerHit = 10f;       // +10% mỗi đòn = 1 ô -> thanh 10 ô, trúng 10 đòn là gục
    const float DefaultHitDelay = 0.15f;       // từ lúc bấm đến lúc đòn chạm (giây)
    const float DefaultAttackCooldown = 0.35f; // thời gian chờ giữa hai đòn (giây)
    const float DefaultRangeForward = 1.8f;    // tầm đánh phía trước (mét)
    const float DefaultRangeBack = 0.4f;       // đối thủ đứng sát / hơi lệch ra sau vẫn trúng
    const float DefaultRangeY = 1.4f;          // chênh lệch độ cao tối đa (mét)
    const float DefaultKnockbackX = 6f;        // vận tốc đẩy ngang (m/s)
    const float DefaultKnockbackY = 3f;        // vận tốc hất lên (m/s)
    const float NoPendingHit = -1f;            // không có đòn nào đang chờ chạm

    // ----- Hằng số: nhặt và ném -----
    const float DefaultGrabRangeX = 2f;        // nhặt được đối thủ cách mình tối đa 2 m (trước hoặc sau)
    const float DefaultGrabRangeY = 1.6f;
    const float DefaultHoldHeight = 1.9f;      // bê đối thủ cao hơn chân mình 1,9 m (trên đầu)
    const float DefaultMaxHoldTime = 3f;       // bê quá 3 giây thì tự ném
    const float DefaultThrowSpeedX = 18f;      // ném thường: bay ngang 18 m/s
    const float DefaultThrowSpeedY = 9f;       //             và hất lên 9 m/s
    const float DefaultSpikeSpeedX = 3f;       // ném xuống: hơi về trước
    const float DefaultSpikeSpeedY = -22f;     //            lao xuống 22 m/s
    const float DefaultMinStunAfterThrow = 2f; // bị ném thì còn gục ít nhất 2 giây
    const float DropSpeedY = 2f;               // thả ra (không phải ném): nhảy nhẹ lên
    const float DownThreshold = -0.7f;         // giữ phím xuống
    const float ThrowSpawnForward = 0.5f;      // lúc ném, đặt đối thủ lệch về trước 0,5 m

    [Header("Choáng")]
    [Tooltip("Lượng thanh choáng (%) cộng cho đối thủ mỗi đòn trúng. 10 = một ô.")]
    public float stunPerHit = DefaultStunPerHit;

    [Header("Thời gian")]
    public float hitDelay = DefaultHitDelay;
    public float attackCooldown = DefaultAttackCooldown;

    [Header("Tầm đánh")]
    public float rangeForward = DefaultRangeForward;
    public float rangeBack = DefaultRangeBack;
    public float rangeY = DefaultRangeY;

    [Header("Đẩy văng")]
    public float knockbackX = DefaultKnockbackX;
    public float knockbackY = DefaultKnockbackY;

    [Header("Nhặt và ném")]
    public float grabRangeX = DefaultGrabRangeX;
    public float grabRangeY = DefaultGrabRangeY;
    public float holdHeight = DefaultHoldHeight;
    public float maxHoldTime = DefaultMaxHoldTime;
    public float throwSpeedX = DefaultThrowSpeedX;
    public float throwSpeedY = DefaultThrowSpeedY;
    public float spikeSpeedX = DefaultSpikeSpeedX;
    public float spikeSpeedY = DefaultSpikeSpeedY;
    public float minStunAfterThrow = DefaultMinStunAfterThrow;

    // ----- Cho script khác đọc -----
    public bool IsHolding { get { return held != null; } }    // đang bê đối thủ?
    public int Facing { get { return controller ? controller.Facing : 1; } }   // hướng mình đang nhìn
    public StunMeter Held { get { return held; } }
    public float HoldTime { get; private set; }               // đã bê được bao lâu
    public bool GrabbedThisFrame { get; private set; }        // vừa nhặt (FighterAnimator chơi animation nhặt)
    public bool ThrewThisFrame { get; private set; }          // vừa ném (FighterAnimator chơi animation ném)

    FighterController controller;   // lấy hướng nhìn (Facing)
    PlayerInputHandler input;       // biết khi nào bấm đánh / nhặt
    StunMeter myStun;               // thanh choáng của chính mình (để bỏ qua bản thân)
    FighterWeapon weapon;           // [MỚI] vũ khí đang cầm (gậy bóng chày / chảo PUBG)
    StunMeter held;                 // đối thủ đang bê
    float cooldownTimer;            // còn bao lâu mới được đánh tiếp
    float pendingHitTimer = NoPendingHit;   // còn bao lâu đòn đang vung sẽ chạm

    void Awake()
    {
        controller = GetComponent<FighterController>();
        input = GetComponent<PlayerInputHandler>();
        myStun = GetComponent<StunMeter>();
        weapon = GetComponent<FighterWeapon>();   // [MỚI]
    }

    void OnDisable() { DropHeld(); }   // bị loại / bị tắt thì thả đối thủ ra

    void Update()
    {
        float dt = Time.deltaTime;
        GrabbedThisFrame = false;
        ThrewThisFrame = false;
        if (cooldownTimer > 0f) cooldownTimer -= dt;

        // Mình bị gục: thả đối thủ, huỷ đòn đang vung
        if (myStun.IsStunned)
        {
            DropHeld();
            pendingHitTimer = NoPendingHit;
            return;
        }

        // ----- Đang bê đối thủ: chỉ có thể ném -----
        if (held != null)
        {
            HoldTime += dt;
            if (!held.isActiveAndEnabled || held.HeldBy != this) { held = null; return; }
            bool wantThrow = input.PickUpPressed || input.AttackPressed;
            if (wantThrow || HoldTime >= maxHoldTime) Throw(input.Move.y < DownThreshold);
            return;
        }

        // ----- Bấm nhặt: thử nhặt đối thủ đang gục ở gần -----
        if (input.PickUpPressed && TryGrab()) return;

        // ----- Bấm đánh và đã hết thời gian chờ: bắt đầu vung -----
        if (input.AttackPressed && cooldownTimer <= 0f)
        {
            // [MỚI] Nếu đang cầm vũ khí thì ưu tiên vung vũ khí (1 lần rồi biến mất)
            if (!weapon) weapon = GetComponent<FighterWeapon>();
            if (weapon && weapon.HasWeapon)
            {
                pendingHitTimer = NoPendingHit;
                if (weapon.TrySwing())
                {
                    cooldownTimer = weapon.CurrentWeapon
                        ? Mathf.Max(attackCooldown, weapon.CurrentWeapon.swingDuration)
                        : attackCooldown;
                }
                return;
            }

            pendingHitTimer = hitDelay;
            cooldownTimer = attackCooldown;
        }

        // Đòn vung tới nơi: kiểm tra trúng
        if (pendingHitTimer >= 0f)
        {
            pendingHitTimer -= dt;
            if (pendingHitTimer < 0f) DoHit();
        }
    }

    // Giữ đối thủ trên đầu. LateUpdate chạy sau khi mọi thứ đã di chuyển xong trong khung hình.
    void LateUpdate()
    {
        // (Đối thủ vừa tỉnh và vùng ra thì HeldBy không còn là mình -> không giữ nữa)
        if (held != null && held.HeldBy == this) held.transform.position = transform.position + Vector3.up * holdHeight;
    }

    // Tìm mọi đối thủ trong tầm đánh trước mặt và gây đòn
    void DoHit()
    {
        int facing = controller.Facing;   // 1 = phải, -1 = trái
        Vector3 me = transform.position;

        foreach (StunMeter target in StunMeter.All)
        {
            if (target == myStun) continue;   // không tự đánh mình

            Vector3 d = target.transform.position - me;
            float forward = d.x * facing;     // > 0: đối thủ ở phía trước mặt
            bool inFront = forward > -rangeBack && forward < rangeForward;
            bool sameHeight = Mathf.Abs(d.y) < rangeY;
            if (!inFront || !sameHeight) continue;

            // Đẩy văng theo hướng mình đang nhìn
            target.TakeHit(stunPerHit, new Vector2(facing * knockbackX, knockbackY));
        }
    }

    // Nhặt đối thủ đang gục gần nhất (trước hay sau lưng đều được)
    bool TryGrab()
    {
        StunMeter best = null;
        float bestDist = float.MaxValue;
        Vector3 me = transform.position;
        foreach (StunMeter target in StunMeter.All)
        {
            if (target == myStun || !target.IsStunned || target.IsHeld) continue;
            Vector3 d = target.transform.position - me;
            if (Mathf.Abs(d.x) > grabRangeX || Mathf.Abs(d.y) > grabRangeY) continue;
            if (Mathf.Abs(d.x) < bestDist) { bestDist = Mathf.Abs(d.x); best = target; }
        }
        if (best == null || !best.TryGrab(this)) return false;

        held = best;
        HoldTime = 0f;
        pendingHitTimer = NoPendingHit;
        GrabbedThisFrame = true;
        return true;
    }

    // Ném đối thủ. down = true: ném thẳng xuống.
    void Throw(bool down)
    {
        if (held == null) return;
        int facing = controller.Facing;
        Vector2 v = down ? new Vector2(facing * spikeSpeedX, spikeSpeedY)
                         : new Vector2(facing * throwSpeedX, throwSpeedY);

        held.transform.position = transform.position + new Vector3(facing * ThrowSpawnForward, holdHeight, 0f);
        held.Release(v, minStunAfterThrow);
        held = null;
        cooldownTimer = attackCooldown;
        ThrewThisFrame = true;
    }

    // Thả đối thủ ra tại chỗ (khi mình bị gục hoặc mất mạng)
    public void DropHeld()
    {
        if (held == null) return;
        held.Release(new Vector2(0f, DropSpeedY), 0f);
        held = null;
    }

    // Vẽ tầm đánh (đỏ) và tầm nhặt (vàng) trong cửa sổ Scene khi chọn nhân vật
    void OnDrawGizmosSelected()
    {
        int facing = controller ? controller.Facing : 1;
        float xMin = -rangeBack, xMax = rangeForward;
        Vector3 center = transform.position + new Vector3((xMin + xMax) * 0.5f * facing, 0f, 0f);
        Gizmos.color = new Color(1f, 0.3f, 0.2f, 0.5f);
        Gizmos.DrawWireCube(center, new Vector3(xMax - xMin, rangeY * 2f, 1f));
        Gizmos.color = new Color(1f, 0.9f, 0.2f, 0.5f);
        Gizmos.DrawWireCube(transform.position, new Vector3(grabRangeX * 2f, grabRangeY * 2f, 1f));
    }
}