using UnityEngine;

// Di chuyển hộp va chạm của nhân vật bằng cách "quét" trước đường đi (BoxCast):
// chặn tường và mặt đất, xuyên qua bục một chiều khi nhảy lên, và đứng được trên bục di động.
[RequireComponent(typeof(BoxCollider))]
public class FighterMotor : MonoBehaviour
{
    // ----- Hằng số -----
    const float Skin = 0.02f;            // khoảng hở nhỏ để hộp không bị kẹt vào tường / sàn
    const int DropThroughTicks = 10;     // số tick vật lý bỏ qua bục khi người chơi bấm xuống (10 tick = 1/6 giây)
    const float HalfSize = 0.5f;         // dùng để lấy nửa kích thước hộp

    public LayerMask solidMask;     // layer Ground: mặt đất và tường đặc
    public LayerMask platformMask;  // layer Platform: bục có thể nhảy xuyên lên

    [HideInInspector] public Vector2 velocity;        // vận tốc hiện tại (m/s)
    public bool Grounded { get; private set; }        // đang đứng trên mặt đất hoặc bục
    public bool OnPlatform { get; private set; }      // đang đứng trên bục một chiều

    BoxCollider box;
    int dropThroughTicks;              // còn bao nhiêu tick thì bục lại chặn nhân vật
    MovingPlatform groundPlatform;     // bục di động đang đứng (nếu có)

    void Awake() { box = GetComponent<BoxCollider>(); }

    // Gọi khi người chơi muốn xuống khỏi bục
    public void DropThrough()
    {
        dropThroughTicks = DropThroughTicks;
        Grounded = false;
    }

    // Di chuyển nhân vật theo vận tốc trong thời gian dt, xử lý va chạm
    public void Move(float dt)
    {
        // Đứng trên bục di động: đi theo bục
        if (Grounded && groundPlatform) transform.position += groundPlatform.Delta;
        groundPlatform = null;

        Vector2 delta = velocity * dt;

        // Chiều ngang: chỉ tường (Ground) chặn lại
        if (delta.x != 0f)
        {
            Vector3 dir = delta.x > 0 ? Vector3.right : Vector3.left;
            RaycastHit hit;
            if (Cast(dir, Mathf.Abs(delta.x), solidMask, out hit))
            {
                delta.x = Mathf.Max(hit.distance - Skin, 0f) * dir.x;
                velocity.x = 0f;
            }
            transform.position += new Vector3(delta.x, 0f, 0f);
        }

        // Chiều dọc: bục chỉ chặn khi đang rơi xuống từ phía trên
        bool goingDown = delta.y <= 0f;
        LayerMask mask = solidMask;
        if (goingDown && dropThroughTicks <= 0) mask |= platformMask;

        Grounded = false;
        OnPlatform = false;
        Vector3 vDir = goingDown ? Vector3.down : Vector3.up;

        RaycastHit vHit;
        if (Cast(vDir, Mathf.Abs(delta.y), mask, out vHit))
        {
            delta.y = Mathf.Max(vHit.distance - Skin, 0f) * vDir.y;
            velocity.y = 0f;
            if (goingDown)
            {
                Grounded = true;
                OnPlatform = (platformMask.value & (1 << vHit.collider.gameObject.layer)) != 0;
                groundPlatform = vHit.collider.GetComponentInParent<MovingPlatform>();
            }
        }
        transform.position += new Vector3(0f, delta.y, 0f);

        if (dropThroughTicks > 0) dropThroughTicks--;
    }

    // Quét hộp va chạm theo hướng dir; trả về true nếu chạm vật cản trong khoảng distance
    bool Cast(Vector3 dir, float distance, LayerMask mask, out RaycastHit hit)
    {
        Vector3 center = transform.TransformPoint(box.center);
        Vector3 half = Vector3.Scale(box.size, transform.lossyScale) * HalfSize - Vector3.one * Skin;
        return Physics.BoxCast(center, half, dir, out hit, Quaternion.identity,
                               distance + Skin, mask, QueryTriggerInteraction.Ignore);
    }
}
