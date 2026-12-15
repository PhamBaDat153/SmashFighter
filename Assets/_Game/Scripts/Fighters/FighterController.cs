using UnityEngine;

// =====================================================================================
// FIGHTER CONTROLLER - BỘ ĐIỀU KHIỂN CHUYỂN ĐỘNG CỦA NHÂN VẬT
// =====================================================================================
// Nhiệm vụ: biến phím bấm thành chuyển động (chạy, nhảy, nhảy đôi, rơi nhanh, xuống bục),
// và quản lý số mạng: rơi khỏi map thì trừ mạng, hồi sinh, hết mạng thì bị loại.
//
// Ba script phối hợp với nhau:
//   1. PlayerInputHandler : đọc phím (hoặc CPU) -> cho biết người chơi MUỐN làm gì.
//   2. FighterController  : (file này) tính ra VẬN TỐC mới từ ý muốn đó + chỉ số nhân vật.
//   3. FighterMotor       : dùng vận tốc để DỜI nhân vật, chặn tường / sàn / bục.
//
// Vì sao dùng FixedUpdate thay cho Update?
//   - Update chạy theo số khung hình của máy (30, 60, 144 FPS...) nên mỗi máy chạy khác nhau.
//   - FixedUpdate chạy đúng 60 lần mỗi giây (Project Settings > Time > Fixed Timestep = 1/60),
//     nên nhân vật nhảy cao, chạy nhanh như nhau trên mọi máy. Game đối kháng cần điều này.
//
// Mọi con số "cảm giác" (tốc độ chạy, độ cao nhảy, trọng lực...) KHÔNG nằm ở đây
// mà nằm trong file dữ liệu FighterData (Croc_Data, Dino_Data). Muốn chỉnh nhân vật
// nhanh hơn, nặng hơn... chỉ cần đổi số trong file đó, không cần sửa code.
// =====================================================================================
[RequireComponent(typeof(FighterMotor), typeof(PlayerInputHandler))]   // tự thêm 2 script cần thiết
public class FighterController : MonoBehaviour
{
    // ----- Hằng số -----

    // Bộ đệm nhảy: người chơi thường bấm nhảy hơi SỚM, ngay trước khi chạm đất.
    // Nếu chỉ nhận phím đúng lúc chạm đất thì cú bấm đó bị mất -> cảm giác "bấm mà không nhảy".
    // Giữ lần bấm trong 0,1 giây giúp điều khiển nhạy và dễ chịu hơn.
    const float JumpBuffer = 0.1f;

    // Vùng chết của phím ngang: |stick.x| nhỏ hơn 0,2 coi như không bấm
    // (có ích khi sau này dùng tay cầm, cần analog hơi lệch cũng không làm nhân vật trôi).
    const float StickDeadZone = 0.2f;

    // Ngưỡng "giữ xuống": stick.y nhỏ hơn -0,7 nghĩa là người chơi đang giữ phím xuống
    // (S hoặc mũi tên xuống). Dùng cho: xuống khỏi bục và rơi nhanh.
    const float DownThreshold = -0.7f;

    // Góc xoay model quanh trục Y (độ). Model Mixamo mặc định nhìn về phía +Z (vào màn hình),
    // xoay 90 độ thì nhìn sang phải (+X), -90 độ thì nhìn sang trái (-X).
    const float RightYaw = 90f;
    const float LeftYaw = -90f;

    // Giới hạn và giá trị mặc định của góc quay mặt về phía camera
    const float MaxTurnTowardCamera = 45f;
    const float DefaultTurnTowardCamera = 20f;

    // Hướng nhìn: 1 = phải, -1 = trái
    const int FacingRight = 1;
    const int FacingLeft = -1;

    // Mạng (stock) và hồi sinh
    public const int DefaultLives = 3;       // mỗi người 3 mạng
    const float RespawnInvincibility = 2f;   // vừa hồi sinh thì bất tử 2 giây (nhấp nháy)
    const float BlinkInterval = 0.1f;        // nhấp nháy: bật / tắt hình mỗi 0,1 giây

    // Bị choáng và bị ném: trên không gần như giữ nguyên đà bay (không bị "phanh" như khi tự điều khiển),
    // nhờ vậy cú ném mới đẩy được đối thủ ra khỏi sân.
    const float StunnedAirDrag = 4f;

    // Đang bê đối thủ thì chạy chậm lại một chút
    const float HoldingSpeedMultiplier = 0.8f;

    // ----- Biến chỉnh trong Inspector -----

    public FighterData data;     // chỉ số nhân vật: tốc độ, độ cao nhảy, trọng lực...
    public Transform model;      // object chứa phần hình (model con vật), được xoay trái / phải

    // Xoay mặt hướng về camera thêm vài độ để người chơi thấy mặt nhân vật (giống Smash).
    // 0 = nhìn ngang hoàn toàn, 20 = hơi quay về camera.
    [Range(0f, MaxTurnTowardCamera)]
    public float turnTowardCamera = DefaultTurnTowardCamera;

    // Hướng nhìn hiện tại. Các script khác chỉ được đọc (private set), chỉ file này được đổi.
    public int Facing { get; private set; } = FacingRight;

    // Số mạng còn lại. Rơi ra khỏi vùng chết (xuống vực, văng ra ngoài) thì trừ 1.
    public int Lives { get; private set; } = DefaultLives;
    public int StartLives { get; private set; } = DefaultLives;   // số mạng lúc bắt đầu trận (HUD vẽ số chấm)
    public bool Eliminated { get { return Lives <= 0; } }   // hết mạng = thua

    // Báo cho FightBootstrap mỗi khi mất một mạng (để hiện thông báo / kết thúc trận)
    public event System.Action<FighterController> LostLife;

    // ----- Biến nội bộ -----

    FighterMotor motor;          // phần di chuyển + va chạm
    PlayerInputHandler input;    // phần đọc phím
    int jumpsLeft;               // số lần nhảy trên không còn lại (nhảy đôi)
    bool fastFalling;            // đang rơi nhanh hay không
    StunMeter stun;              // thanh choáng (xoá về 0 khi hồi sinh)
    FighterCombat combat;        // đánh, bê và ném đối thủ
    Renderer[] renderers;        // phần hình, để nhấp nháy khi bất tử
    Vector3 spawnPoint;          // nơi hồi sinh khi rơi khỏi map

    // Awake: chạy 1 lần khi object được tạo. Lấy sẵn các component để khỏi tìm lại mỗi khung hình.
    void Awake()
    {
        motor = GetComponent<FighterMotor>();
        input = GetComponent<PlayerInputHandler>();
        spawnPoint = transform.position;   // tạm lấy vị trí hiện tại làm điểm hồi sinh

        // Tự thêm phần đánh nhau và thanh choáng nếu prefab chưa có
        // (StunMeter phải có trước vì FighterCombat cần nó)
        stun = GetComponent<StunMeter>();
        if (!stun) stun = gameObject.AddComponent<StunMeter>();
        combat = GetComponent<FighterCombat>();
        if (!combat) combat = gameObject.AddComponent<FighterCombat>();

        renderers = GetComponentsInChildren<Renderer>();
    }

    // FightBootstrap gọi để đặt số mạng lúc bắt đầu trận
    public void SetLives(int lives) { Lives = StartLives = Mathf.Max(1, lives); }

    // Update: nhấp nháy hình khi đang bất tử sau hồi sinh
    void Update()
    {
        bool visible = true;
        if (stun && stun.IsInvincible)
            visible = Mathf.FloorToInt(stun.InvincibleLeft / BlinkInterval) % 2 == 0;
        foreach (Renderer r in renderers)
            if (r && r.enabled != visible) r.enabled = visible;
    }

    // Start: chạy 1 lần sau Awake, khi mọi object trong scene đã sẵn sàng.
    // Lúc này FightBootstrap đã gán playerIndex (0 = P1, 1 = P2), nên lấy đúng điểm xuất hiện của mình.
    void Start()
    {
        if (Stage.Current)
        {
            spawnPoint = Stage.Current.GetSpawnPoint(input.playerIndex);
            transform.position = spawnPoint;
        }
    }

    // FixedUpdate: chạy 60 lần mỗi giây. Mỗi lần là một "tick" vật lý.
    void FixedUpdate()
    {
        // dt = thời gian của 1 tick = 1/60 giây. Mọi phép tính tốc độ đều nhân với dt
        // để ra quãng đường / lượng thay đổi trong đúng một tick.
        float dt = Time.fixedDeltaTime;

        // Đang bị đối thủ bê trên đầu: đối thủ (FighterCombat) giữ vị trí cho mình,
        // ở đây không làm gì cả (không trọng lực, không va chạm, không tính rơi khỏi map).
        if (stun && stun.IsHeld)
        {
            motor.velocity = Vector2.zero;
            return;
        }

        // ---------------------------------------------------------------
        // BƯỚC 1: LẤY TRẠNG THÁI HIỆN TẠI
        // ---------------------------------------------------------------
        Vector2 v = motor.velocity;   // vận tốc hiện tại (m/s): x = ngang, y = dọc
        Vector2 stick = input.Move;   // phím đang giữ: x = -1 (trái) .. 1 (phải), y = -1 (xuống) .. 1 (lên)
        bool grounded = motor.Grounded;   // tick trước có đứng trên mặt đất / bục không

        // Vừa chạm đất: nạp lại số lần nhảy trên không và tắt rơi nhanh
        if (grounded) { jumpsLeft = data.extraJumps; fastFalling = false; }

        // ---------------------------------------------------------------
        // BƯỚC 2: DI CHUYỂN NGANG (chạy trái / phải)
        // ---------------------------------------------------------------
        // Có đang giữ phím trái / phải không (bỏ qua giá trị quá nhỏ)
        bool holdingX = Mathf.Abs(stick.x) > StickDeadZone;

        // Tốc độ mục tiêu: muốn chạy nhanh tới đâu.
        //   Giữ phải: +walkSpeed, giữ trái: -walkSpeed, không giữ: 0 (muốn dừng).
        //   Trên không dùng airSpeed (thường chậm hơn một chút).
        float targetX = stick.x * (grounded ? data.walkSpeed : data.airSpeed);
        if (combat && combat.IsHolding) targetX *= HoldingSpeedMultiplier;   // bê nặng thì chạy chậm

        // Gia tốc: tiến tới tốc độ mục tiêu nhanh hay chậm.
        //   - Trên đất + đang giữ phím  : groundAccel    (tăng tốc khi bắt đầu chạy)
        //   - Trên đất + thả phím       : groundFriction (ma sát, phanh lại)
        //   - Trên không                : airAccel       (nhỏ hơn -> khó đổi hướng giữa không trung)
        float accel = grounded ? (holdingX ? data.groundAccel : data.groundFriction) : data.airAccel;
        //   - Đang choáng + trên không  : StunnedAirDrag (rất nhỏ -> bị ném thì bay xa theo đà)
        if (!grounded && stun && stun.IsStunned) accel = StunnedAirDrag;

        // MoveTowards: đẩy v.x lại gần targetX, mỗi tick tối đa accel * dt.
        // Ví dụ groundAccel = 70: mỗi tick tăng 70/60 ≈ 1,17 m/s -> từ đứng yên lên 7 m/s mất 0,1 giây.
        // Nhờ vậy nhân vật có quán tính nhẹ, không giật cục như khi đổi vận tốc ngay lập tức.
        v.x = Mathf.MoveTowards(v.x, targetX, accel * dt);

        // Đổi hướng nhìn theo phím, chỉ khi đang đứng trên đất
        // (trên không giữ nguyên hướng, để có thể lùi lại mà vẫn nhìn về đối thủ, giống Smash).
        if (grounded && holdingX) Facing = stick.x > 0 ? FacingRight : FacingLeft;

        // ---------------------------------------------------------------
        // BƯỚC 3: XUỐNG KHỎI BỤC
        // ---------------------------------------------------------------
        // Đang đứng trên bục một chiều (layer Platform) mà giữ phím xuống:
        // báo cho Motor bỏ qua bục trong vài tick -> nhân vật rơi xuyên qua.
        // (Sàn đặc layer Ground thì không xuyên được.)
        if (grounded && motor.OnPlatform && stick.y < DownThreshold)
        {
            motor.DropThrough();
            grounded = false;   // từ giờ tính như đang ở trên không
        }

        // ---------------------------------------------------------------
        // BƯỚC 4: NHẢY VÀ NHẢY ĐÔI
        // ---------------------------------------------------------------
        // Được nhảy khi: đang đứng trên đất, HOẶC ở trên không nhưng vẫn còn lượt nhảy.
        // ConsumeJump: có lần bấm nhảy trong 0,1 giây vừa qua không (rồi xoá lần bấm đó,
        // để một lần bấm chỉ nhảy một lần).
        if ((grounded || jumpsLeft > 0) && input.ConsumeJump(JumpBuffer))
        {
            // Độ cao muốn đạt: nhảy thường hay nhảy đôi
            float h = grounded ? data.jumpHeight : data.doubleJumpHeight;
            if (!grounded) jumpsLeft--;   // nhảy trên không thì trừ một lượt

            // Công thức vật lý: muốn lên cao h mét với trọng lực g thì vận tốc ban đầu v = căn(2 * g * h).
            // Nhờ vậy ta chỉnh "nhảy cao 3,5 mét" thay vì đoán một vận tốc, dễ hiểu và dễ cân bằng hơn.
            // Ví dụ g = 55, h = 3,5 -> v = căn(385) ≈ 19,6 m/s.
            v.y = Mathf.Sqrt(2f * data.gravity * h);
            fastFalling = false;   // nhảy lên thì huỷ rơi nhanh
        }

        // ---------------------------------------------------------------
        // BƯỚC 5: TRỌNG LỰC VÀ RƠI NHANH
        // ---------------------------------------------------------------
        // Trọng lực kéo vận tốc dọc xuống mỗi tick một lượng gravity * dt.
        // (Khi đứng trên đất, Motor sẽ chặn lại và đặt v.y = 0, nên không bị lún.)
        v.y -= data.gravity * dt;

        // Bật rơi nhanh: đang ở trên không, đã qua đỉnh cú nhảy (bắt đầu rơi, v.y <= 0)
        // và người chơi giữ phím xuống. Giống Smash: rơi nhanh để xuống đất sớm hơn.
        if (!grounded && v.y <= 0f && stick.y < DownThreshold) fastFalling = true;

        // Giới hạn tốc độ rơi:
        //   - Rơi nhanh: rơi ngay với fastFallSpeed (vd 22 m/s).
        //   - Bình thường: không rơi nhanh hơn maxFallSpeed (vd 14 m/s). Mathf.Max vì v.y âm khi rơi.
        v.y = fastFalling ? -data.fastFallSpeed : Mathf.Max(v.y, -data.maxFallSpeed);

        // ---------------------------------------------------------------
        // BƯỚC 6: GIAO CHO MOTOR DI CHUYỂN
        // ---------------------------------------------------------------
        // Motor sẽ: dời nhân vật một đoạn v * dt, chặn tường / sàn / bục,
        // cập nhật Grounded / OnPlatform cho tick sau, và đặt vận tốc về 0 theo chiều bị chặn.
        motor.velocity = v;
        motor.Move(dt);

        // ---------------------------------------------------------------
        // BƯỚC 7: XOAY MODEL THEO HƯỚNG NHÌN
        // ---------------------------------------------------------------
        // Chỉ xoay phần hình (model), không xoay object gốc (hộp va chạm luôn thẳng).
        // Nhìn phải: 90 + 20 = 110 độ; nhìn trái: -90 - 20 = -110 độ (đều hơi quay mặt về camera).
        if (model)
        {
            float yaw = Facing == FacingRight ? RightYaw + turnTowardCamera : LeftYaw - turnTowardCamera;
            model.localRotation = Quaternion.Euler(0f, yaw, 0f);
        }

        // ---------------------------------------------------------------
        // BƯỚC 8: MẤT MẠNG KHI RA KHỎI MAP
        // ---------------------------------------------------------------
        // Bay ra ngoài vùng chết (khung đỏ của Stage: rơi xuống vực, bị ném / đánh văng ra ngoài)
        // thì trừ 1 mạng. Còn mạng: hồi sinh. Hết mạng: bị loại (thua).
        if (Stage.Current && Stage.Current.IsOutsideBlastZone(transform.position)) LoseLife();
    }

    void LoseLife()
    {
        if (combat) combat.DropHeld();   // đang bê ai thì thả ra (người đó rơi theo luôn)
        Lives = Mathf.Max(0, Lives - 1);
        if (LostLife != null) LostLife(this);

        if (Lives > 0) Respawn();
        else gameObject.SetActive(false);   // hết mạng: biến mất khỏi trận
    }

    // Quay mặt sang trái (-1) hoặc phải (1).
    // FightBootstrap gọi hàm này để P2 lúc bắt đầu trận nhìn về phía P1.
    public void SetFacing(int dir) { Facing = dir >= 0 ? FacingRight : FacingLeft; }

    // Đưa nhân vật về điểm xuất hiện và dừng hẳn lại (vận tốc = 0)
    void Respawn()
    {
        transform.position = spawnPoint;
        motor.velocity = Vector2.zero;
        fastFalling = false;
        if (stun)
        {
            stun.ResetMeter();                              // hồi sinh thì hết choáng
            stun.MakeInvincible(RespawnInvincibility);      // và bất tử 2 giây
        }
    }
}
