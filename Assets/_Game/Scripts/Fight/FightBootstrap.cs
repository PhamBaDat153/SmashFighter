using MemeFighter;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

// Bắt đầu trận đấu: tạo hai nhân vật đã chọn ở menu (GameSession + MenuRoster),
// gán cách điều khiển (P1 bàn phím, P2 bàn phím hoặc CPU) và đưa cả hai cho FightCamera.
// Esc để quay về menu chính. Mở thẳng scene map cũng chơi được (mặc định Croc đấu Dino).
public class FightBootstrap : MonoBehaviour
{
    // ----- Hằng số -----
    const int PlayerCount = 2;
    const int P1 = 0;
    const int P2 = 1;
    const float DefaultSpawnX = 3f;            // vị trí xuất hiện khi không có Stage
    const float DefaultSpawnY = 1f;

    // Huy hiệu P1 / P2 trên đầu nhân vật
    const float BadgeHeightAboveFighter = 2.2f; // đặt huy hiệu cao hơn chân nhân vật bao nhiêu mét
    const float BadgeWidthShort = 52f;          // độ rộng cho "P1", "P2"
    const float BadgeWidthLong = 64f;           // độ rộng cho "CPU"
    const float BadgeHeight = 32f;
    const float BadgeGap = 10f;                 // khoảng cách từ huy hiệu xuống đầu nhân vật
    const float BadgeBorder = 3f;               // viền tối quanh huy hiệu
    const float ShadowOffset = 2f;              // bóng chữ lệch 2 điểm ảnh
    const float ArrowHeight = 22f;
    const float ArrowOverlap = 4f;
    const int LabelFontSize = 22;
    const int ArrowFontSize = 16;
    const string Arrow = "▼";              // mũi tên ▼ chỉ xuống nhân vật

    static readonly Color P1Color = new Color(1f, 0.42f, 0.21f);        // cam
    static readonly Color P2Color = new Color(0.25f, 0.66f, 1f);        // xanh dương
    static readonly Color BorderColor = new Color(0.05f, 0.04f, 0.13f, 0.9f);
    static readonly Color ShadowColor = new Color(0f, 0f, 0f, 0.6f);

    public MenuRoster roster;              // danh sách nhân vật và map của menu
    public FightCamera fightCamera;        // camera đi theo hai nhân vật
    public string menuScene = "MainMenu";  // scene quay về khi bấm Esc

    readonly FighterController[] fighters = new FighterController[PlayerCount];
    GUIStyle tagStyle, arrowStyle;
    Texture2D white;

    void Start()
    {
        // Tạo hai nhân vật đã chọn
        int[] picks = { GameSession.P1Fighter, GameSession.P2Fighter };
        for (int i = 0; i < PlayerCount; i++)
        {
            GameObject prefab = PrefabFor(picks[i], i);
            if (prefab == null) { Debug.LogError("[SmashFighter] No fighter prefab for player " + (i + 1) + ". Check the Menu Roster."); continue; }

            Vector3 pos = Stage.Current ? Stage.Current.GetSpawnPoint(i)
                                        : new Vector3(i == P1 ? -DefaultSpawnX : DefaultSpawnX, DefaultSpawnY, 0f);
            GameObject go = Instantiate(prefab, pos, Quaternion.identity);
            go.name = (i == P1 ? "P1_" : GameSession.P2IsCpu ? "CPU_" : "P2_") + prefab.name;

            // Gán người điều khiển
            var input = go.GetComponent<PlayerInputHandler>();
            input.playerIndex = i;
            input.control = i == P1 ? PlayerInputHandler.Control.P1Keyboard
                          : GameSession.P2IsCpu ? PlayerInputHandler.Control.Cpu
                          : PlayerInputHandler.Control.P2Keyboard;
            fighters[i] = go.GetComponent<FighterController>();
        }

        // P2 nhìn về phía P1; CPU đuổi theo P1
        if (fighters[P2]) fighters[P2].SetFacing(-1);
        if (fighters[P1] && fighters[P2])
            fighters[P2].GetComponent<PlayerInputHandler>().cpuTarget = fighters[P1].transform;

        // Đưa hai nhân vật cho camera
        if (fightCamera == null && Camera.main) fightCamera = Camera.main.GetComponent<FightCamera>();
        if (fightCamera)
        {
            fightCamera.targets.Clear();
            foreach (var f in fighters) if (f) fightCamera.targets.Add(f.transform);
        }
    }

    // Prefab của nhân vật được chọn; nếu không dùng được thì lấy nhân vật mở khoá đầu tiên
    GameObject PrefabFor(int index, int player)
    {
        if (roster == null) return null;
        if (index >= 0 && index < roster.fighters.Count && roster.fighters[index].prefab && !roster.fighters[index].locked)
            return roster.fighters[index].prefab;
        int found = 0;
        foreach (var f in roster.fighters)
        {
            if (f.prefab == null || f.locked) continue;
            if (found == player) return f.prefab;
            found++;
        }
        foreach (var f in roster.fighters) if (f.prefab) return f.prefab;
        return null;
    }

    // Esc: về menu chính
    void Update()
    {
        var kb = Keyboard.current;
        if (kb != null && kb.escapeKey.wasPressedThisFrame && Application.CanStreamedLevelBeLoaded(menuScene))
            SceneManager.LoadScene(menuScene);
    }

    // Vẽ huy hiệu P1 / P2 (hoặc CPU) trên đầu mỗi nhân vật
    void OnGUI()
    {
        if (tagStyle == null)
        {
            tagStyle = new GUIStyle(GUI.skin.label) { fontSize = LabelFontSize, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            tagStyle.normal.textColor = Color.white;
            arrowStyle = new GUIStyle(tagStyle) { fontSize = ArrowFontSize };
            white = Texture2D.whiteTexture;
        }

        var cam = Camera.main;
        if (!cam) return;
        for (int i = 0; i < PlayerCount; i++)
        {
            if (!fighters[i]) continue;
            Vector3 sp = cam.WorldToScreenPoint(fighters[i].transform.position + Vector3.up * BadgeHeightAboveFighter);
            if (sp.z < 0f) continue;   // nằm sau camera

            string label = i == P1 ? "P1" : GameSession.P2IsCpu ? "CPU" : "P2";
            Color color = i == P1 ? P1Color : P2Color;
            float w = label.Length > 2 ? BadgeWidthLong : BadgeWidthShort, h = BadgeHeight;
            float x = sp.x - w * 0.5f, y = Screen.height - sp.y - h - BadgeGap;

            // viền tối, nền màu, chữ trắng có bóng, và mũi tên chỉ xuống nhân vật
            GUI.color = BorderColor;
            GUI.DrawTexture(new Rect(x - BadgeBorder, y - BadgeBorder, w + BadgeBorder * 2f, h + BadgeBorder * 2f), white);
            GUI.color = color;
            GUI.DrawTexture(new Rect(x, y, w, h), white);
            GUI.color = ShadowColor;
            GUI.Label(new Rect(x + ShadowOffset, y + ShadowOffset, w, h), label, tagStyle);
            GUI.color = Color.white;
            GUI.Label(new Rect(x, y, w, h), label, tagStyle);
            GUI.color = color;
            GUI.Label(new Rect(x, y + h - ArrowOverlap, w, ArrowHeight), Arrow, arrowStyle);
            GUI.color = Color.white;
        }
    }
}
