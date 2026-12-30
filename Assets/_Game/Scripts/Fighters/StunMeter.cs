using System.Collections.Generic;
using UnityEngine;

// =====================================================================================
// THANH CHOÁNG (StunMeter)
// =====================================================================================
// Mỗi nhân vật có một thanh choáng từ 0% đến 100%.
//
//   1. Bị đánh trúng  -> thanh tăng 1 ô (10%, xem FighterCombat.stunPerHit).
//      Thanh có 10 ô: trúng 10 đòn mà chưa kịp hồi là gục.
//   2. Không bị đánh trong 5 giây -> thanh bắt đầu GIẢM DẦN (mặc định 20% mỗi giây).
//      Bị đánh tiếp trước khi hết 5 giây thì đếm lại 5 giây từ đầu.
//   3. Thanh đạt 100% -> nhân vật LẬP TỨC GỤC XUỐNG và nằm im 5 giây:
//        - không di chuyển, nhảy, đánh hay nhặt đồ được (PlayerInputHandler khoá phím),
//        - FighterAnimator chơi animation ngã (Knocked Out) rồi giữ tư thế nằm,
//        - thanh tụt dần từ 100% về 0% theo thời gian choáng còn lại.
//   4. Đang gục thì đối thủ có thể NHẶT lên (F / Numpad 1) và NÉM đi (xem FighterCombat).
//      - Đang bị bê: đồng hồ choáng VẪN CHẠY. Hết choáng khi còn trên đầu đối thủ
//        thì TỰ VÙNG RA: bật nhảy ra sau lưng người bê (người bê phải ném kịp trước đó).
//      - Bị ném / thả ra: CHƯA CHẠM ĐẤT thì CHƯA ĐƯỢC TỈNH (đồng hồ chưa chạy),
//        nên bị ném ra vực là rơi luôn, không thể nhảy về sân.
//   5. Hết choáng -> đứng dậy, được miễn choáng 2 giây để không bị choáng liên tục.
//   6. Vừa hồi sinh -> bất tử 2 giây: không bị đánh, không bị đẩy văng.
//
// Script này tự được thêm vào nhân vật bởi FighterController.Awake(), không cần sửa prefab.
// FightHud đọc các giá trị bên dưới để vẽ thanh choáng.
// =====================================================================================
[RequireComponent(typeof(FighterMotor))]
public class StunMeter : MonoBehaviour
{
    // ----- Hằng số -----
    public const float MaxStun = 100f;              // thanh đầy = 100%
    const float DefaultDecayDelay = 5f;             // chờ 5 giây không bị đánh rồi mới giảm
    const float DefaultDecayRate = 20f;             // giảm 20% mỗi giây (từ đầy về 0 mất 5 giây)
    const float DefaultStunDuration = 5f;           // nằm gục 5 giây
    const float DefaultImmunityAfterStun = 2f;      // miễn choáng sau khi đứng dậy (giây)
    const float StunnedKnockbackMultiplier = 1.5f;  // đang gục mà bị đánh thì văng xa hơn
    const float NeverHit = -999f;                   // giá trị "chưa bị đánh lần nào"
    const float EscapeSpeedX = 5f;                  // vùng ra: bật ra sau lưng người bê 5 m/s
    const float EscapeSpeedY = 9f;                  //          và nhảy lên 9 m/s
    const float ThrownMaxAirTime = 6f;              // an toàn: bị ném mà kẹt không rơi được thì sau 6 giây vẫn đếm tiếp

    // Danh sách mọi thanh choáng đang có trong trận (FighterCombat dùng để tìm đối thủ)
    public static readonly List<StunMeter> All = new List<StunMeter>();

    [Header("Giảm dần")]
    [Tooltip("Số giây không bị đánh trước khi thanh bắt đầu giảm.")]
    public float decayDelay = DefaultDecayDelay;
    [Tooltip("Tốc độ giảm (% mỗi giây).")]
    public float decayRate = DefaultDecayRate;

    [Header("Choáng")]
    [Tooltip("Thời gian nằm gục khi thanh đầy (giây).")]
    public float stunDuration = DefaultStunDuration;
    [Tooltip("Sau khi đứng dậy, bao lâu không bị cộng thanh (giây).")]
    public float immunityAfterStun = DefaultImmunityAfterStun;

    // ----- Giá trị cho script khác đọc -----
    public float Value { get; private set; }                      // 0 .. 100
    public float Percent { get { return Value / MaxStun; } }      // 0 .. 1 (dùng để vẽ thanh)
    public bool IsStunned { get { return stunTimer > 0f; } }      // đang nằm gục?
    public bool IsImmune { get { return immunityTimer > 0f; } }   // đang được miễn choáng?
    public float StunTimeLeft { get { return stunTimer; } }       // còn gục bao lâu (giây)
    public float ImmunityLeft { get { return immunityTimer; } }   // còn miễn choáng bao lâu (giây)
    public float LastHitTime { get; private set; } = NeverHit;    // thời điểm bị đánh gần nhất
    public FighterCombat HeldBy { get; private set; }              // ai đang bê mình (null = không ai)
    public bool IsHeld { get { return HeldBy != null; } }
    public bool IsThrown { get { return thrown; } }                // vừa bị ném, đang bay, chưa chạm đất
    public bool IsInvincible { get { return invincibleTimer > 0f; } }   // bất tử sau hồi sinh
    public float InvincibleLeft { get { return invincibleTimer; } }

    // Còn bao nhiêu giây nữa thì thanh bắt đầu giảm (0 = đang giảm hoặc thanh trống)
    public float DecayIn
    {
        get
        {
            if (Value <= 0f || IsStunned) return 0f;
            return Mathf.Max(0f, decayDelay - (Time.time - LastHitTime));
        }
    }

    float stunTimer;       // thời gian gục còn lại
    float immunityTimer;   // thời gian miễn choáng còn lại
    float invincibleTimer; // thời gian bất tử còn lại
    bool thrown;           // vừa bị ném / thả: chưa chạm đất thì chưa đếm giờ tỉnh
    bool leftGround;       // sau khi bị ném đã thực sự rời mặt đất chưa
    float thrownTime;      // đã bay bao lâu
    FighterMotor motor;

    void Awake()
    {
        motor = GetComponent<FighterMotor>();
    }

    void OnEnable()  { All.Add(this); }
    void OnDisable() { All.Remove(this); }

    // Gọi khi bị một đòn đánh trúng.
    //   stun      : lượng choáng cộng thêm (%)
    //   knockback : vận tốc bị đẩy văng (m/s), x là hướng đòn đánh
    public void TakeHit(float stun, Vector2 knockback)
    {
        if (IsInvincible || IsHeld) return;   // bất tử / đang bị bê: đòn đánh không có tác dụng
        LastHitTime = Time.time;   // dù không cộng thanh vẫn reset mốc 5 giây và làm HUD nháy

        // Bị đẩy văng: đang gục thì văng xa hơn (phần thưởng cho người đánh)
        motor.velocity = IsStunned ? knockback * StunnedKnockbackMultiplier : knockback;

        // Đang gục hoặc đang được miễn: không cộng thêm
        if (IsStunned || IsImmune || stun <= 0f) return;

        Value = Mathf.Min(MaxStun, Value + stun);
        if (Value >= MaxStun) BeginStun();
    }

    // Thanh đầy: bắt đầu gục. FighterAnimator thấy IsStunned = true sẽ chơi animation ngã ngay.
    void BeginStun()
    {
        stunTimer = stunDuration;
        Value = MaxStun;
    }

    // ----- Bị nhặt lên / bị ném (FighterCombat gọi) -----

    // Bị bê lên: chỉ được khi đang gục và chưa ai bê
    public bool TryGrab(FighterCombat by)
    {
        if (!IsStunned || IsHeld || by == null) return false;
        HeldBy = by;
        thrown = false;
        return true;
    }

    // Được thả ra / bị ném: bay với vận tốc `velocity`, còn gục ít nhất `minStun` giây nữa
    public void Release(Vector2 velocity, float minStun)
    {
        HeldBy = null;
        motor.velocity = velocity;
        if (IsStunned)
        {
            stunTimer = Mathf.Max(stunTimer, Mathf.Min(minStun, stunDuration));
            thrown = true;          // chưa chạm đất thì chưa đếm giờ
            leftGround = false;
            thrownTime = 0f;
        }
    }

    // Tỉnh dậy trên đầu đối thủ: thoát khỏi trạng thái bị bê, bật ra sau lưng người bê.
    // FighterCombat của người bê thấy HeldBy không còn là mình nữa thì tự buông.
    void BreakFree()
    {
        int behind = HeldBy ? -HeldBy.Facing : 1;   // ngược hướng người bê đang nhìn
        HeldBy = null;
        thrown = false;
        motor.velocity = new Vector2(behind * EscapeSpeedX, EscapeSpeedY);
    }

    // Bất tử một lúc (sau khi hồi sinh)
    public void MakeInvincible(float seconds) { invincibleTimer = seconds; }

    void Update()
    {
        float dt = Time.deltaTime;
        if (invincibleTimer > 0f) invincibleTimer = Mathf.Max(0f, invincibleTimer - dt);

        // --- Đang gục: đếm ngược, thanh tụt theo thời gian còn lại ---
        if (IsStunned)
        {
            // (Đang bị bê thì đồng hồ vẫn chạy bình thường, hết giờ thì vùng ra - xem bên dưới)

            // Vừa bị ném: đang bay thì chưa đếm. Chạm đất (sau khi đã rời đất) mới đếm tiếp.
            // Rơi xuống vực thì không bao giờ chạm đất -> gục tới khi mất mạng.
            if (thrown)
            {
                thrownTime += dt;
                if (!motor.Grounded) leftGround = true;
                bool landed = leftGround && motor.Grounded;
                if (!landed && thrownTime < ThrownMaxAirTime) return;
                thrown = false;
            }

            stunTimer -= dt;
            Value = MaxStun * Mathf.Clamp01(stunTimer / stunDuration);
            if (stunTimer <= 0f)
            {
                stunTimer = 0f;
                Value = 0f;
                if (IsHeld) BreakFree();             // tỉnh dậy khi đang bị bê: vùng ra
                immunityTimer = immunityAfterStun;   // đứng dậy: miễn choáng một lúc
            }
            return;
        }

        if (immunityTimer > 0f) immunityTimer = Mathf.Max(0f, immunityTimer - dt);

        // --- Không bị đánh đủ 5 giây: giảm dần ---
        if (Value > 0f && Time.time - LastHitTime >= decayDelay)
            Value = Mathf.Max(0f, Value - decayRate * dt);
    }

    // Về 0 hoàn toàn (khi hồi sinh)
    public void ResetMeter()
    {
        Value = 0f;
        stunTimer = 0f;
        immunityTimer = 0f;
        invincibleTimer = 0f;
        LastHitTime = NeverHit;
        HeldBy = null;
        thrown = false;
    }


    public void ForceStun(float duration)
    {
        if (IsInvincible) return;
        // Gán thẳng thời gian choáng >= duration theo tên biến trong file StunMeter.cs của bạn
        // Ví dụ: stunLeft = Mathf.Max(stunLeft, duration);
    }
}
