using UnityEngine;

// Bệ nhún: nhân vật nào đứng lên sẽ bị bật thẳng lên trời.
public class BouncePad : MonoBehaviour
{
    // ----- Hằng số -----
    const float DefaultLaunchSpeed = 26f;     // vận tốc bật lên (m/s)
    const int MaxHits = 4;                     // tối đa 4 nhân vật cùng lúc
    const float Half = 0.5f;
    static readonly Vector3 DefaultSize = new Vector3(2f, 0.5f, 2f);
    static readonly Color GizmoColor = new Color(1f, 0.5f, 0f);   // cam

    public float launchSpeed = DefaultLaunchSpeed;
    public Vector3 size = DefaultSize;        // vùng kích hoạt
    public LayerMask fighterMask;             // đặt là layer Fighter

    readonly Collider[] hits = new Collider[MaxHits];

    void FixedUpdate()
    {
        // Tìm nhân vật trong vùng kích hoạt
        Vector3 center = transform.position + Vector3.up * size.y * Half;
        int n = Physics.OverlapBoxNonAlloc(center, size * Half, hits, Quaternion.identity,
                                           fighterMask, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
        {
            var motor = hits[i].GetComponentInParent<FighterMotor>();
            if (motor && motor.velocity.y <= 0f)      // chỉ bật khi đang đứng / rơi xuống
                motor.velocity.y = launchSpeed;
        }
    }

    // Vẽ vùng kích hoạt trong cửa sổ Scene
    void OnDrawGizmos()
    {
        Gizmos.color = GizmoColor;
        Gizmos.DrawWireCube(transform.position + Vector3.up * size.y * Half, size);
    }
}
