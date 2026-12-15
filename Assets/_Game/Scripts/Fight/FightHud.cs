using UnityEngine;

// =====================================================================================
// HUD TRẬN ĐẤU (FightHud)
// =====================================================================================
// Vẽ hai phần cho mỗi người chơi:
//
//   1. THẺ NGƯỜI CHƠI ở góc dưới màn hình (P1 bên trái, P2 / CPU bên phải):
//        +---------------------------------------------+
//        | [ảnh]  P1  CROC                       70%   |
//        | [    ]  THANH CHOÁNG                        |
//        | [    ]  [██████████|█████     |          ]  |  <- vạch chia = mỗi đòn đánh
//        |         Giảm sau 3.2s                       |  <- trạng thái
//        +---------------------------------------------+
//      - Thanh vàng -> đỏ khi đầy dần; trên 70% thì thẻ phát sáng đỏ (nguy hiểm).
//      - Bị đánh: thẻ rung, thanh nháy trắng, phần vừa tăng hiện màu trắng rồi lấp đầy.
//      - Đang gục: thẻ nhấp nháy đỏ, ảnh tối lại, ghi "BỊ CHOÁNG 3.4s".
//      - Sau khi đứng dậy: ghi "Miễn choáng" màu xanh.
//      - Ngay trên thẻ: số mạng còn lại (3 trái tim). Hết mạng: thẻ xám "BỊ LOẠI".
//
//   2. THANH NHỎ TRÊN ĐẦU nhân vật (ngay trên huy hiệu P1/P2), chỉ hiện khi thanh > 0.
//      Lúc gục thì có chữ "CHOÁNG!" và sao xoay quanh đầu.
//
//   3. Thông báo khi mất mạng: chớp trắng + dải băng trượt ngang giữa màn hình:
//        ======================================================================
//              [ KO! ]   P2  MẤT 1 MẠNG
//                        DINO   ♥ ♥ ♡     MẠNG CUỐI!   <- chỉ hiện khi còn 1 mạng
//        ======================================================================
//      và màn hình kết thúc trận.
//
// Thẻ được vẽ theo màn hình chuẩn 1080p rồi tự co giãn theo độ cao màn hình thật.
// FightBootstrap gọi SetPlayer() sau khi tạo nhân vật.
// =====================================================================================
public class FightHud : MonoBehaviour
{
    // ----- Hằng số: thẻ người chơi (đơn vị: điểm ảnh ở màn hình 1080p) -----
    const int PlayerCount = 2;
    const float ReferenceHeight = 1080f;
    const float CardWidth = 420f;
    const float CardHeight = 130f;
    const float CardMarginX = 40f;            // cách mép trái / phải màn hình
    const float CardMarginBottom = 28f;       // cách mép dưới màn hình
    const float CardRadius = 18f;             // bo góc thẻ
    const float CardBorder = 2f;
    const float GlowSize = 8f;                // viền phát sáng khi nguy hiểm / đang gục
    const float AccentWidth = 6f;             // vạch màu người chơi ở cạnh trái thẻ
    const float AccentInset = 16f;
    const float PortraitSize = 100f;
    const float PortraitRadius = 14f;
    const float PortraitBorder = 3f;
    const float PortraitLeft = 22f;
    const float Pad = 14f;                    // khoảng cách bên trong thẻ
    const float HeaderTop = 10f;
    const float HeaderHeight = 32f;
    const float CaptionTop = 44f;
    const float CaptionHeight = 20f;
    const float BarTop = 68f;
    const float BarHeight = 22f;
    const float StatusTop = 96f;
    const float StatusHeight = 24f;
    const float NameGap = 10f;                // khoảng giữa chữ P1 và tên nhân vật
    const int TagFontSize = 26;
    const int NameFontSize = 24;
    const int PercentFontSize = 26;
    const int CaptionFontSize = 14;
    const int StatusFontSize = 17;
    // Trái tim (mạng) đặt trong một khung nhỏ nằm ngay trên thẻ
    const float HeartBox = 40f;               // mỗi trái tim chiếm ô 40 x 40
    const float HeartGap = 2f;
    const float HeartPad = 10f;               // lề trong khung trái tim
    const float HeartLift = 6f;               // khung cách mép trên thẻ 6 điểm ảnh
    const int HeartFontSize = 34;
    const float HeartBeatSpeed = 7f;          // còn 1 mạng: trái tim đập thình thịch
    const float HeartBeatAmount = 0.18f;
    const float HeartLostTime = 0.7f;         // trái tim vừa mất: phóng to rồi mờ đi
    const float HeartLostScale = 1.9f;
    const string Heart = "♥";
    const float EliminatedAlpha = 0.45f;      // thẻ mờ đi khi bị loại

    // ----- Hằng số: thông báo giữa màn hình (1080p) -----
    // Dải băng "KO!" khi mất mạng: trượt vào từ trái, dừng giữa màn hình, trượt ra bên phải
    const float BannerTime = 2.2f;            // tổng thời gian hiện (giây)
    const float BannerSlideIn = 0.22f;        // trượt vào
    const float BannerSlideOut = 0.25f;       // trượt ra
    const float BannerY = 330f;               // tâm dải băng (tính từ mép trên, màn hình 1080p)
    const float BannerHeight = 150f;
    const float BannerStripe = 6f;            // viền màu người chơi ở trên / dưới dải băng
    const float BannerGlow = 14f;             // quầng sáng mờ bên ngoài viền
    const float BannerContentWidth = 780f;    // khối nội dung (huy hiệu KO + chữ) căn giữa
    const float KoBadgeWidth = 170f;
    const float KoBadgeHeight = 104f;
    const float KoBadgeRadius = 22f;
    const float KoBadgeBorder = 4f;
    const float KoPopTime = 0.18f;            // huy hiệu KO phóng to rồi thu lại khi dải băng dừng
    const float KoPopScale = 1.35f;
    const float BannerTextGap = 28f;          // khoảng giữa huy hiệu và chữ
    const float BannerTitleTop = 18f;
    const float BannerTitleHeight = 64f;
    const float BannerSubTop = 88f;
    const float BannerSubHeight = 44f;
    const float BannerWordGap = 14f;
    const int BannerFontSize = 56;
    const int KoFontSize = 62;
    const int BannerSubFontSize = 26;
    const float FlashTime = 0.18f;            // chớp trắng toàn màn hình lúc KO
    const float FlashAlpha = 0.35f;
    const float BannerHeartScale = 0.9f;
    const float ResultPanelWidth = 760f;
    const float ResultPanelHeight = 330f;
    const float ResultPanelRadius = 28f;
    const int ResultTitleFontSize = 96;
    const int ResultSubFontSize = 34;
    const int ResultHintFontSize = 24;
    const float ResultTitleHeight = 120f;
    const float ResultSubHeight = 50f;
    const float ResultHintHeight = 40f;
    const float ResultFadeTime = 0.6f;

    // ----- Hằng số: thanh trên đầu (điểm ảnh thật, giống huy hiệu của FightBootstrap) -----
    const float OverheadAnchorHeight = 2.2f;  // cùng độ cao với huy hiệu P1/P2 (mét trên chân)
    const float OverheadLift = 52f;           // đặt thanh cao hơn điểm đó bao nhiêu điểm ảnh (trên huy hiệu)
    const float OverheadWidth = 84f;
    const float OverheadHeight = 12f;
    const float OverheadLabelHeight = 24f;
    const int OverheadFontSize = 18;
    const int StarCount = 3;                  // số ngôi sao xoay trên đầu khi gục
    const float StarOrbitX = 36f;             // bán kính quỹ đạo sao (ngang)
    const float StarOrbitY = 8f;              //                       (dọc - nhìn nghiêng)
    const float StarSpinSpeed = 5f;           // radian / giây
    const float StarSize = 22f;
    const int StarFontSize = 20;

    // ----- Hằng số: hiệu ứng -----
    const float BarBorder = 2f;
    const float TickWidth = 2f;               // vạch chia mỗi đòn
    const float HighlightHeight = 0.35f;      // dải sáng ở nửa trên thanh (tỉ lệ độ cao)
    const float HighlightInset = 3f;
    const float FillRiseSpeed = 220f;         // phần trắng "đang lấp đầy" tăng bao nhiêu % mỗi giây
    const float HitFlashTime = 0.12f;         // thanh nháy trắng bao lâu khi bị đánh
    const float ShakeTime = 0.25f;            // thẻ rung bao lâu khi bị đánh
    const float ShakeAmount = 6f;             // độ rung tối đa (điểm ảnh)
    const float PulseSpeed = 10f;             // tốc độ nhấp nháy khi gục / nguy hiểm
    const float DangerPercent = 0.7f;         // trên 70% thì thẻ phát sáng cảnh báo
    const float StunnedPortraitDim = 0.55f;   // ảnh tối đi bao nhiêu khi đang gục
    const string Star = "★";

    // ----- Màu -----
    static readonly Color PanelColor   = new Color(0.07f, 0.06f, 0.15f, 0.9f);
    static readonly Color BarBack      = new Color(0.16f, 0.14f, 0.28f, 1f);
    static readonly Color BarEdge      = new Color(0.02f, 0.02f, 0.06f, 0.95f);
    static readonly Color TickColor    = new Color(0.02f, 0.02f, 0.06f, 0.7f);
    static readonly Color Highlight    = new Color(1f, 1f, 1f, 0.28f);
    static readonly Color Incoming     = new Color(1f, 1f, 1f, 0.9f);
    static readonly Color StunLow      = new Color(1f, 0.86f, 0.2f);    // vàng khi thanh thấp
    static readonly Color StunHigh     = new Color(1f, 0.18f, 0.12f);   // đỏ khi sắp đầy
    static readonly Color StunFlash    = new Color(1f, 0.75f, 0.7f);
    static readonly Color CaptionColor = new Color(0.62f, 0.6f, 0.78f);
    static readonly Color CalmColor    = new Color(0.55f, 0.85f, 0.55f); // "Ổn định"
    static readonly Color DecayColor   = new Color(0.4f, 0.95f, 0.6f);   // "Đang hồi phục"
    static readonly Color WaitColor    = new Color(0.85f, 0.84f, 0.95f); // "Giảm sau ..."
    static readonly Color ImmuneColor  = new Color(0.35f, 0.85f, 1f);    // "Miễn choáng"
    static readonly Color StarColor    = new Color(1f, 0.9f, 0.3f);
    static readonly Color ShadowColor  = new Color(0f, 0f, 0f, 0.6f);
    static readonly Color LifeEmpty    = new Color(0.2f, 0.18f, 0.32f, 1f);
    static readonly Color HeartFull    = new Color(1f, 0.22f, 0.32f);    // tim đỏ = còn mạng
    static readonly Color HeartEmpty   = new Color(0.27f, 0.24f, 0.38f); // tim xám = đã mất
    static readonly Color HeldColor    = new Color(1f, 0.55f, 0.2f);     // "BỊ BÊ LÊN!"
    static readonly Color ScreenDim    = new Color(0f, 0f, 0f, 0.55f);
    static readonly Color HintColor    = new Color(0.85f, 0.84f, 0.95f);
    static readonly Color BannerBack   = new Color(0.06f, 0.05f, 0.13f, 0.93f);
    const float ShadowOffset = 2f;

    // Thông tin một người chơi
    class Slot
    {
        public string tag;            // "P1", "P2", "CPU"
        public string name;           // tên nhân vật
        public Sprite portrait;
        public Color color;           // màu người chơi
        public StunMeter stun;
        public FighterController fighter;   // số mạng
        public FighterCombat combat;        // đang bê đối thủ không
        public float stunPerHit;      // để vẽ vạch chia
        public float shown;           // phần thanh đã lấp đầy (chạy theo stun.Value)
        public Vector2 shake;         // độ lệch khi rung
        public int lastLives = -1;    // số mạng ở khung hình trước (để biết vừa mất mạng)
        public int lostHeart = -1;    // trái tim vừa mất (để chạy hiệu ứng)
        public float lostTime;
    }

    readonly Slot[] slots = new Slot[PlayerCount];
    GUIStyle tagStyle, nameStyle, percentStyle, captionStyle, statusStyle, overheadStyle, starStyle;
    GUIStyle bannerStyle, bannerSubStyle, koStyle, resultTitleStyle, resultSubStyle, resultHintStyle, heartStyle;

    // Thông báo mất mạng
    int bannerPlayer = -1;         // người vừa mất mạng (-1 = không có thông báo)
    float bannerStart = -999f;

    // Kết thúc trận
    int winner = -1;               // -1 = chưa kết thúc
    float resultStart;             // Time.unscaledTime lúc kết thúc (trò chơi bị dừng nên dùng giờ thật)
    Texture2D white;

    // FightBootstrap gọi sau khi tạo nhân vật
    public void SetPlayer(int index, string tag, string fighterName, Sprite portrait, Color color,
                          FighterController fighter)
    {
        if (index < 0 || index >= PlayerCount || fighter == null) return;
        StunMeter stun = fighter.GetComponent<StunMeter>();
        FighterCombat combat = fighter.GetComponent<FighterCombat>();
        if (stun == null) return;
        slots[index] = new Slot
        {
            tag = tag,
            name = string.IsNullOrEmpty(fighterName) ? "" : fighterName.ToUpper(),
            portrait = portrait,
            color = color,
            stun = stun,
            fighter = fighter,
            combat = combat,
            stunPerHit = combat ? combat.stunPerHit : 0f,
        };
    }

    // Hiện dải băng KO giữa màn hình (FightBootstrap gọi khi có người mất mạng)
    public void ShowKO(int playerIndex)
    {
        bannerPlayer = playerIndex;
        bannerStart = Time.unscaledTime;
    }

    // Hiện màn hình kết thúc trận
    public void ShowResult(int winnerIndex)
    {
        winner = winnerIndex;
        resultStart = Time.unscaledTime;
    }

    // Cập nhật hiệu ứng mỗi khung hình (OnGUI có thể chạy nhiều lần / khung hình nên không làm ở đó)
    void Update()
    {
        float dt = Time.deltaTime;
        foreach (Slot s in slots)
        {
            if (s == null || !s.stun) continue;

            // Vừa mất mạng: nhớ trái tim nào để chạy hiệu ứng vỡ
            if (s.fighter)
            {
                if (s.lastLives >= 0 && s.fighter.Lives < s.lastLives)
                {
                    s.lostHeart = s.fighter.Lives;
                    s.lostTime = Time.unscaledTime;
                }
                s.lastLives = s.fighter.Lives;
            }

            // Phần lấp đầy tăng từ từ tới giá trị thật; giảm thì theo ngay
            float target = s.stun.Value;
            s.shown = target > s.shown ? Mathf.MoveTowards(s.shown, target, FillRiseSpeed * dt) : target;

            // Rung khi vừa bị đánh, nhỏ dần theo thời gian
            float sinceHit = Time.time - s.stun.LastHitTime;
            s.shake = sinceHit < ShakeTime ? Random.insideUnitCircle * ShakeAmount * (1f - sinceHit / ShakeTime) : Vector2.zero;
        }
    }

    void OnGUI()
    {
        if (Event.current.type != EventType.Repaint) return;   // chỉ vẽ, không cần nhận chuột / phím
        InitStyles();

        // 1. Thanh nhỏ trên đầu (điểm ảnh thật)
        Camera cam = Camera.main;
        if (cam)
            foreach (Slot s in slots)
                if (s != null && s.stun && s.stun.isActiveAndEnabled) DrawOverhead(s, cam);

        // 2. Thẻ người chơi: vẽ theo màn hình 1080p rồi co giãn
        float scale = Screen.height / ReferenceHeight;
        Matrix4x4 oldMatrix = GUI.matrix;
        GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
        float screenW = Screen.width / scale;
        float y = ReferenceHeight - CardMarginBottom - CardHeight;
        if (slots[0] != null && slots[0].stun) DrawCard(slots[0], CardMarginX, y);
        if (slots[1] != null && slots[1].stun) DrawCard(slots[1], screenW - CardMarginX - CardWidth, y);

        // 3. Thông báo và màn hình kết thúc
        DrawBanner(screenW);
        DrawResult(screenW);
        GUI.matrix = oldMatrix;
        GUI.color = Color.white;
    }

    // ---------------------------------------------------------------- thẻ người chơi
    void DrawCard(Slot s, float x, float y)
    {
        StunMeter st = s.stun;
        bool eliminated = s.fighter == null || s.fighter.Eliminated;
        if (eliminated) { DrawEliminatedCard(s, x, y); return; }
        x += s.shake.x;
        y += s.shake.y;
        Rect card = new Rect(x, y, CardWidth, CardHeight);
        float pulse = Pulse();

        // Phát sáng đỏ: mạnh khi đang gục, nhẹ khi sắp đầy
        bool danger = !st.IsStunned && st.Percent >= DangerPercent;
        if (st.IsStunned || danger)
        {
            Color glow = StunHigh;
            glow.a = st.IsStunned ? 0.25f + 0.5f * pulse : 0.15f + 0.25f * pulse;
            Box(Grow(card, GlowSize), glow, CardRadius + GlowSize);
        }

        // Nền, viền, vạch màu người chơi
        Box(card, PanelColor, CardRadius);
        Outline(card, WithAlpha(s.color, 0.7f), CardBorder, CardRadius);
        Box(new Rect(x + AccentWidth, y + AccentInset, AccentWidth, CardHeight - AccentInset * 2f), s.color, AccentWidth * 0.5f);

        // Ảnh nhân vật
        Rect pr = new Rect(x + PortraitLeft, y + (CardHeight - PortraitSize) * 0.5f, PortraitSize, PortraitSize);
        Box(pr, s.color * 0.45f + new Color(0f, 0f, 0f, 0.55f), PortraitRadius);
        if (s.portrait) DrawSprite(s.portrait, pr, st.IsStunned ? StunnedPortraitDim : 1f);
        if (st.IsStunned) Box(pr, WithAlpha(StunHigh, 0.2f + 0.25f * pulse), PortraitRadius);
        Outline(pr, s.color, PortraitBorder, PortraitRadius);

        // Chữ: P1 + tên ở trên, phần trăm bên phải
        float tx = pr.xMax + Pad;
        float tw = x + CardWidth - Pad - tx;
        Vector2 tagSize = tagStyle.CalcSize(new GUIContent(s.tag));
        ShadowLabel(new Rect(tx, y + HeaderTop, tagSize.x, HeaderHeight), s.tag, tagStyle, s.color);
        ShadowLabel(new Rect(tx + tagSize.x + NameGap, y + HeaderTop, tw, HeaderHeight), s.name, nameStyle, Color.white);
        int percent = Mathf.CeilToInt(st.Value);
        ShadowLabel(new Rect(tx, y + HeaderTop, tw, HeaderHeight), percent + "%", percentStyle, FillColor(st));

        // Nhãn + thanh choáng
        GUI.color = CaptionColor;
        GUI.Label(new Rect(tx, y + CaptionTop, tw, CaptionHeight), "THANH CHOÁNG", captionStyle);
        GUI.color = Color.white;
        DrawBar(new Rect(tx, y + BarTop, tw, BarHeight), s, BarHeight * 0.5f);

        // Dòng trạng thái
        string status;
        Color statusColor;
        if (st.IsThrown)
        {
            status = "BỊ NÉM!";
            statusColor = Color.Lerp(HeldColor, Color.white, pulse);
        }
        else if (st.IsHeld)
        {
            status = "BỊ BÊ LÊN!  " + st.StunTimeLeft.ToString("0.0") + "s";   // còn bao lâu thì vùng ra
            statusColor = Color.Lerp(HeldColor, Color.white, pulse);
        }
        else if (st.IsInvincible)
        {
            status = "Bất tử  " + st.InvincibleLeft.ToString("0.0") + "s";
            statusColor = ImmuneColor;
        }
        else if (st.IsStunned)
        {
            status = "BỊ CHOÁNG  " + st.StunTimeLeft.ToString("0.0") + "s";
            statusColor = Color.Lerp(StunHigh, Color.white, pulse);
        }
        else if (st.IsImmune)
        {
            status = "Miễn choáng  " + st.ImmunityLeft.ToString("0.0") + "s";
            statusColor = ImmuneColor;
        }
        else if (st.Value <= 0f)
        {
            status = "Ổn định";
            statusColor = CalmColor;
        }
        else if (st.DecayIn > 0f)
        {
            status = "Giảm sau  " + st.DecayIn.ToString("0.0") + "s";
            statusColor = WaitColor;
        }
        else
        {
            status = "Đang hồi phục ▼";
            statusColor = DecayColor;
        }
        GUI.color = statusColor;
        GUI.Label(new Rect(tx, y + StatusTop, tw, StatusHeight), status, statusStyle);
        GUI.color = Color.white;

        DrawHearts(s, x, y);
    }

    // Số mạng: hàng trái tim trong khung nhỏ nằm ngay trên thẻ.
    //   Tim đỏ = còn mạng, tim xám = đã mất. Còn 1 mạng thì tim đập. Vừa mất thì tim phóng to rồi mờ đi.
    void DrawHearts(Slot s, float cardX, float cardY)
    {
        int total = s.fighter ? s.fighter.StartLives : FighterController.DefaultLives;
        int left = s.fighter ? s.fighter.Lives : 0;

        float w = total * HeartBox + (total - 1) * HeartGap + HeartPad * 2f;
        Rect pill = new Rect(cardX + PortraitLeft, cardY - HeartLift - HeartBox, w, HeartBox);
        Box(pill, PanelColor, HeartBox * 0.5f);
        Outline(pill, WithAlpha(s.color, 0.7f), CardBorder, HeartBox * 0.5f);

        float lostT = (Time.unscaledTime - s.lostTime) / HeartLostTime;   // 0..1 trong lúc hiệu ứng mất tim
        for (int i = 0; i < total; i++)
        {
            Rect r = new Rect(pill.x + HeartPad + i * (HeartBox + HeartGap), pill.y, HeartBox, HeartBox);
            bool alive = i < left;

            if (alive)
            {
                float scale = 1f;
                if (left == 1) scale += HeartBeatAmount * Mathf.Abs(Mathf.Sin(Time.unscaledTime * HeartBeatSpeed));
                DrawHeart(r, HeartFull, scale);
                continue;
            }

            DrawHeart(r, HeartEmpty, 1f);   // chỗ trống: tim xám
            if (i == s.lostHeart && lostT < 1f)
            {
                // Tim vừa mất: phóng to, chuyển trắng và mờ dần
                Color c = Color.Lerp(HeartFull, Color.white, lostT);
                c.a = 1f - lostT;
                DrawHeart(r, c, Mathf.Lerp(1f, HeartLostScale, lostT));
            }
        }
    }

    // Một trái tim (ký tự ♥) căn giữa ô r, có bóng
    void DrawHeart(Rect r, Color color, float scale)
    {
        heartStyle.fontSize = Mathf.RoundToInt(HeartFontSize * scale);
        float size = r.width * scale;
        Rect hr = new Rect(r.center.x - size * 0.5f, r.center.y - size * 0.5f, size, size);
        ShadowLabel(hr, Heart, heartStyle, color);
    }

    // Thẻ của người đã hết mạng: mờ, xám, ghi "BỊ LOẠI"
    void DrawEliminatedCard(Slot s, float x, float y)
    {
        Rect card = new Rect(x, y, CardWidth, CardHeight);
        Box(card, WithAlpha(PanelColor, PanelColor.a * EliminatedAlpha), CardRadius);
        Outline(card, WithAlpha(CaptionColor, EliminatedAlpha), CardBorder, CardRadius);
        Rect pr = new Rect(x + PortraitLeft, y + (CardHeight - PortraitSize) * 0.5f, PortraitSize, PortraitSize);
        Box(pr, WithAlpha(LifeEmpty, EliminatedAlpha), PortraitRadius);
        if (s.portrait) DrawSprite(s.portrait, pr, EliminatedAlpha);
        float tx = pr.xMax + Pad;
        float tw = x + CardWidth - Pad - tx;
        ShadowLabel(new Rect(tx, y + HeaderTop, tw, HeaderHeight), s.tag + "  " + s.name, nameStyle, WithAlpha(Color.white, EliminatedAlpha));
        ShadowLabel(new Rect(tx, y + BarTop - HeaderTop, tw, HeaderHeight), "BỊ LOẠI", tagStyle, StunHigh);
        DrawHearts(s, x, y);
    }

    // Thông báo mất mạng: chớp trắng, rồi dải băng trượt vào giữa màn hình, dừng một lúc, trượt ra
    void DrawBanner(float screenW)
    {
        if (bannerPlayer < 0 || bannerPlayer >= PlayerCount || winner >= 0) return;
        Slot s = slots[bannerPlayer];
        if (s == null) return;
        float t = Time.unscaledTime - bannerStart;
        if (t > BannerTime) return;

        // Chớp trắng toàn màn hình ngay lúc KO
        if (t < FlashTime)
            Box(new Rect(0f, 0f, screenW, ReferenceHeight), WithAlpha(Color.white, FlashAlpha * (1f - t / FlashTime)), 0f);

        // Vị trí ngang: trượt vào (chậm dần), đứng yên, rồi trượt ra (nhanh dần)
        float offset = 0f;
        if (t < BannerSlideIn)
        {
            float k = 1f - t / BannerSlideIn;
            offset = -screenW * k * k * k;
        }
        else if (t > BannerTime - BannerSlideOut)
        {
            float k = (t - (BannerTime - BannerSlideOut)) / BannerSlideOut;
            offset = screenW * k * k;
        }

        // Dải băng: nền tối, viền màu người chơi trên / dưới, quầng sáng mờ
        float y = BannerY - BannerHeight * 0.5f;
        Color glow = WithAlpha(s.color, 0.25f);
        Box(new Rect(offset, y - BannerStripe - BannerGlow, screenW, BannerGlow), glow, 0f);
        Box(new Rect(offset, y + BannerHeight + BannerStripe, screenW, BannerGlow), glow, 0f);
        Box(new Rect(offset, y, screenW, BannerHeight), BannerBack, 0f);
        Box(new Rect(offset, y - BannerStripe, screenW, BannerStripe), s.color, 0f);
        Box(new Rect(offset, y + BannerHeight, screenW, BannerStripe), s.color, 0f);

        // Huy hiệu "KO!": phóng to rồi thu lại ngay khi dải băng dừng
        float x = offset + (screenW - BannerContentWidth) * 0.5f;
        float popT = t - BannerSlideIn;
        float pop = popT >= 0f && popT < KoPopTime ? Mathf.Lerp(KoPopScale, 1f, popT / KoPopTime) : 1f;
        Rect badge = new Rect(x, y + (BannerHeight - KoBadgeHeight) * 0.5f, KoBadgeWidth, KoBadgeHeight);
        Rect badgeScaled = Grow(badge, 0f);
        badgeScaled.width *= pop; badgeScaled.height *= pop;
        badgeScaled.center = badge.center;
        Box(Grow(badgeScaled, KoBadgeBorder), BarEdge, KoBadgeRadius + KoBadgeBorder);
        Box(badgeScaled, s.color, KoBadgeRadius);
        koStyle.fontSize = Mathf.RoundToInt(KoFontSize * pop);
        ShadowLabel(badgeScaled, "KO!", koStyle, Color.white);

        // Dòng 1: "P2  MẤT 1 MẠNG" (P2 theo màu người chơi)
        float tx = badge.xMax + BannerTextGap;
        float tw = x + BannerContentWidth - tx;
        Vector2 tagSize = bannerStyle.CalcSize(new GUIContent(s.tag));
        ShadowLabel(new Rect(tx, y + BannerTitleTop, tagSize.x, BannerTitleHeight), s.tag, bannerStyle, s.color);
        ShadowLabel(new Rect(tx + tagSize.x + BannerWordGap, y + BannerTitleTop, tw, BannerTitleHeight), "MẤT 1 MẠNG", bannerStyle, Color.white);

        // Dòng 2: tên nhân vật + trái tim còn lại (+ "MẠNG CUỐI!" khi chỉ còn 1)
        float subY = y + BannerSubTop;
        Vector2 nameSize = bannerSubStyle.CalcSize(new GUIContent(s.name));
        ShadowLabel(new Rect(tx, subY, nameSize.x, BannerSubHeight), s.name, bannerSubStyle, CaptionColor);

        int total = s.fighter ? s.fighter.StartLives : FighterController.DefaultLives;
        int left = s.fighter ? s.fighter.Lives : 0;
        float heart = HeartBox * BannerHeartScale;
        float hx = tx + nameSize.x + BannerWordGap;
        float hy = subY + (BannerSubHeight - heart) * 0.5f;
        float lostT = (Time.unscaledTime - s.lostTime) / HeartLostTime;
        for (int i = 0; i < total; i++)
        {
            Rect r = new Rect(hx + i * (heart + HeartGap), hy, heart, heart);
            if (i < left) { DrawHeart(r, HeartFull, BannerHeartScale); continue; }
            DrawHeart(r, HeartEmpty, BannerHeartScale);
            if (i == s.lostHeart && lostT < 1f)
            {
                Color c = Color.Lerp(HeartFull, Color.white, lostT);
                c.a = 1f - lostT;
                DrawHeart(r, c, BannerHeartScale * Mathf.Lerp(1f, HeartLostScale, lostT));
            }
        }
        if (left == 1)
        {
            float wx = hx + total * (heart + HeartGap) + BannerWordGap;
            ShadowLabel(new Rect(wx, subY, tw, BannerSubHeight), "MẠNG CUỐI!", bannerSubStyle, Color.Lerp(StunHigh, Color.white, Pulse() * 0.5f));
        }
    }

    // Màn hình kết thúc: tối nền, bảng giữa màn hình "P1 THẮNG!"
    void DrawResult(float screenW)
    {
        if (winner < 0) return;
        float fade = Mathf.Clamp01((Time.unscaledTime - resultStart) / ResultFadeTime);
        Slot w = winner < PlayerCount ? slots[winner] : null;
        Color wc = w != null ? w.color : Color.white;

        Box(new Rect(0f, 0f, screenW, ReferenceHeight), WithAlpha(ScreenDim, ScreenDim.a * fade), 0f);

        Rect panel = new Rect((screenW - ResultPanelWidth) * 0.5f, (ReferenceHeight - ResultPanelHeight) * 0.5f,
                              ResultPanelWidth, ResultPanelHeight);
        Box(Grow(panel, GlowSize), WithAlpha(wc, 0.35f * fade), ResultPanelRadius + GlowSize);
        Box(panel, WithAlpha(PanelColor, fade), ResultPanelRadius);
        Outline(panel, WithAlpha(wc, fade), CardBorder * 2f, ResultPanelRadius);

        float y = panel.y + Pad * 2f;
        string title = w != null ? w.tag + " THẮNG!" : "HOÀ!";
        ShadowLabel(new Rect(panel.x, y, panel.width, ResultTitleHeight), title, resultTitleStyle, WithAlpha(wc, fade));
        y += ResultTitleHeight;
        if (w != null)
            ShadowLabel(new Rect(panel.x, y, panel.width, ResultSubHeight), w.name + "  •  còn " + (w.fighter ? w.fighter.Lives : 0) + " mạng",
                        resultSubStyle, WithAlpha(Color.white, fade));
        y += ResultSubHeight + Pad * 2f;
        ShadowLabel(new Rect(panel.x, y, panel.width, ResultHintHeight), "Enter: Chơi lại     •     Esc: Về menu",
                    resultHintStyle, WithAlpha(HintColor, fade * (0.6f + 0.4f * Pulse())));
    }

    // ---------------------------------------------------------------- thanh trên đầu
    void DrawOverhead(Slot s, Camera cam)
    {
        StunMeter st = s.stun;
        if (st.Value <= 0f && !st.IsStunned) return;   // thanh trống thì ẩn cho gọn

        Vector3 sp = cam.WorldToScreenPoint(st.transform.position + Vector3.up * OverheadAnchorHeight);
        if (sp.z < 0f) return;   // nằm sau camera
        float cx = sp.x + s.shake.x * 0.5f;
        float bottom = Screen.height - sp.y - OverheadLift;
        Rect bar = new Rect(cx - OverheadWidth * 0.5f, bottom - OverheadHeight, OverheadWidth, OverheadHeight);
        DrawBar(bar, s, OverheadHeight * 0.5f);

        if (!st.IsStunned) return;
        if (st.IsHeld) return;   // đang bị bê: không vẽ chữ / sao đè lên người đang bê

        // Chữ CHOÁNG! nhấp nháy
        Rect label = new Rect(cx - OverheadWidth, bar.y - OverheadLabelHeight - BarBorder, OverheadWidth * 2f, OverheadLabelHeight);
        ShadowLabel(label, "CHOÁNG!", overheadStyle, Color.Lerp(StunHigh, Color.white, Pulse() * 0.5f));

        // Sao xoay thành vòng elip phía trên chữ
        float cy = label.y - StarSize * 0.5f;
        GUI.color = StarColor;
        for (int i = 0; i < StarCount; i++)
        {
            float a = Time.time * StarSpinSpeed + i * Mathf.PI * 2f / StarCount;
            float sx = cx + Mathf.Cos(a) * StarOrbitX;
            float sy = cy + Mathf.Sin(a) * StarOrbitY;
            GUI.Label(new Rect(sx - StarSize * 0.5f, sy - StarSize * 0.5f, StarSize, StarSize), Star, starStyle);
        }
        GUI.color = Color.white;
    }

    // ---------------------------------------------------------------- thanh choáng (dùng chung)
    void DrawBar(Rect r, Slot s, float radius)
    {
        StunMeter st = s.stun;

        // viền tối + nền
        Box(Grow(r, BarBorder), BarEdge, radius + BarBorder);
        Box(r, BarBack, radius);

        // phần trắng: lượng choáng vừa nhận, đang được lấp đầy
        float shownPct = s.shown / StunMeter.MaxStun;
        if (!st.IsStunned && st.Percent > shownPct) FillPart(r, st.Percent, Incoming, radius);

        // phần đã đầy
        float pct = st.IsStunned ? st.Percent : shownPct;
        Color fill = FillColor(st);
        if (Time.time - st.LastHitTime < HitFlashTime) fill = Color.white;
        FillPart(r, pct, fill, radius);

        // dải sáng nửa trên cho có khối
        Rect hl = new Rect(r.x + HighlightInset, r.y + BarBorder, r.width - HighlightInset * 2f, r.height * HighlightHeight);
        FillPart(hl, pct, Highlight, hl.height * 0.5f);

        // vạch chia: mỗi đoạn = một đòn đánh
        if (s.stunPerHit > 0f)
            for (float v = s.stunPerHit; v < StunMeter.MaxStun - 0.5f; v += s.stunPerHit)
            {
                float lx = r.x + r.width * v / StunMeter.MaxStun;
                Box(new Rect(lx - TickWidth * 0.5f, r.y, TickWidth, r.height), TickColor, 0f);
            }
    }

    // ---------------------------------------------------------------- tiện ích vẽ
    static Color FillColor(StunMeter st)
    {
        if (st.IsStunned) return Color.Lerp(StunHigh, StunFlash, Pulse());
        return Color.Lerp(StunLow, StunHigh, st.Percent);
    }

    static float Pulse() { return (Mathf.Sin(Time.time * PulseSpeed) + 1f) * 0.5f; }   // 0..1

    void FillPart(Rect r, float pct, Color c, float radius)
    {
        float w = r.width * Mathf.Clamp01(pct);
        if (w <= 0.5f) return;
        Box(new Rect(r.x, r.y, w, r.height), c, Mathf.Min(radius, w * 0.5f));
    }

    // Hình chữ nhật bo góc tô kín
    void Box(Rect r, Color c, float radius)
    {
        GUI.DrawTexture(r, white, ScaleMode.StretchToFill, true, 0f, c, 0f, radius);
    }

    // Chỉ vẽ viền
    void Outline(Rect r, Color c, float width, float radius)
    {
        GUI.DrawTexture(r, white, ScaleMode.StretchToFill, true, 0f, c, width, radius);
    }

    static Rect Grow(Rect r, float by) { return new Rect(r.x - by, r.y - by, r.width + by * 2f, r.height + by * 2f); }
    static Color WithAlpha(Color c, float a) { c.a = a; return c; }

    void ShadowLabel(Rect r, string text, GUIStyle style, Color color)
    {
        GUI.color = ShadowColor;
        GUI.Label(new Rect(r.x + ShadowOffset, r.y + ShadowOffset, r.width, r.height), text, style);
        GUI.color = color;
        GUI.Label(r, text, style);
        GUI.color = Color.white;
    }

    // Vẽ sprite vừa khung, giữ đúng tỉ lệ
    void DrawSprite(Sprite sprite, Rect box, float brightness)
    {
        Texture2D tex = sprite.texture;
        Rect tr = sprite.textureRect;
        Rect uv = new Rect(tr.x / tex.width, tr.y / tex.height, tr.width / tex.width, tr.height / tex.height);
        float aspect = tr.width / tr.height;
        Rect dst = box;
        if (aspect > 1f) { dst.height = box.width / aspect; dst.y += (box.height - dst.height) * 0.5f; }
        else { dst.width = box.height * aspect; dst.x += (box.width - dst.width) * 0.5f; }
        GUI.color = new Color(brightness, brightness, brightness, 1f);
        GUI.DrawTextureWithTexCoords(dst, tex, uv);
        GUI.color = Color.white;
    }

    void InitStyles()
    {
        if (tagStyle != null) return;
        white = Texture2D.whiteTexture;
        GUIStyle baseStyle = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft, clipping = TextClipping.Overflow };
        baseStyle.normal.textColor = Color.white;
        tagStyle      = new GUIStyle(baseStyle) { fontSize = TagFontSize };
        nameStyle     = new GUIStyle(baseStyle) { fontSize = NameFontSize };
        percentStyle  = new GUIStyle(baseStyle) { fontSize = PercentFontSize, alignment = TextAnchor.MiddleRight };
        captionStyle  = new GUIStyle(baseStyle) { fontSize = CaptionFontSize };
        statusStyle   = new GUIStyle(baseStyle) { fontSize = StatusFontSize };
        overheadStyle = new GUIStyle(baseStyle) { fontSize = OverheadFontSize, alignment = TextAnchor.MiddleCenter };
        starStyle     = new GUIStyle(baseStyle) { fontSize = StarFontSize, alignment = TextAnchor.MiddleCenter };
        bannerStyle      = new GUIStyle(baseStyle) { fontSize = BannerFontSize };
        bannerSubStyle   = new GUIStyle(baseStyle) { fontSize = BannerSubFontSize };
        koStyle          = new GUIStyle(baseStyle) { fontSize = KoFontSize, alignment = TextAnchor.MiddleCenter };
        resultTitleStyle = new GUIStyle(baseStyle) { fontSize = ResultTitleFontSize, alignment = TextAnchor.MiddleCenter };
        resultSubStyle   = new GUIStyle(baseStyle) { fontSize = ResultSubFontSize, alignment = TextAnchor.MiddleCenter };
        resultHintStyle  = new GUIStyle(baseStyle) { fontSize = ResultHintFontSize, alignment = TextAnchor.MiddleCenter };
        heartStyle       = new GUIStyle(baseStyle) { fontSize = HeartFontSize, alignment = TextAnchor.MiddleCenter };
    }
}
