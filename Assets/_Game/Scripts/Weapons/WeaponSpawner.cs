using UnityEngine;

public class WeaponSpawner : MonoBehaviour
{
    public WeaponData[] weaponPool;
    public Transform[] customSpawnPoints;
    public LayerMask groundMask = ~0;

    [Header("Tần suất & giới hạn")]
    public float initialDelay = 3f;
    public float minSpawnInterval = 6f;
    public float maxSpawnInterval = 11f;
    public int maxWeaponsOnStage = 2;

    [Header("Thông số thả vũ khí")]
    public float boundsMarginX = 2.5f;
    public float dropHeightAboveGround = 2.2f;
    public int maxPositionAttempts = 10;

    float timer;

    void Start()
    {
        timer = initialDelay;
    }

    void Update()
    {
        if (weaponPool == null || weaponPool.Length == 0) return;

        timer -= Time.deltaTime;
        if (timer > 0f) return;

        if (WeaponPickup.ActiveCount < maxWeaponsOnStage)
            TrySpawnRandomWeapon();

        timer = Random.Range(minSpawnInterval, maxSpawnInterval);
    }

    void TrySpawnRandomWeapon()
    {
        WeaponData data = weaponPool[Random.Range(0, weaponPool.Length)];
        if (!data || !data.prefab) return;

        if (!TryPickSpawnPosition(out Vector3 spawnPos)) return;

        GameObject go = Instantiate(data.prefab, spawnPos, Quaternion.identity);
        WeaponPickup pickup = go.GetComponent<WeaponPickup>();
        if (!pickup) pickup = go.AddComponent<WeaponPickup>();
        pickup.Setup(data, groundMask);
    }

    bool TryPickSpawnPosition(out Vector3 pos)
    {
        if (customSpawnPoints != null && customSpawnPoints.Length > 0)
        {
            Transform sp = customSpawnPoints[Random.Range(0, customSpawnPoints.Length)];
            if (sp)
            {
                pos = sp.position;
                return true;
            }
        }

        if (!Stage.Current)
        {
            pos = transform.position;
            return true;
        }

        Rect bounds = Stage.Current.cameraBounds;
        float minX = bounds.xMin + boundsMarginX;
        float maxX = bounds.xMax - boundsMarginX;
        if (minX > maxX)
        {
            minX = bounds.center.x;
            maxX = bounds.center.x;
        }

        float rayStartY = bounds.yMax - 0.5f;
        float rayLen = bounds.height + 10f;

        for (int attempt = 0; attempt < maxPositionAttempts; attempt++)
        {
            float x = Random.Range(minX, maxX);
            RaycastHit[] hits = Physics.RaycastAll(new Vector3(x, rayStartY, 0f), Vector3.down, rayLen, groundMask, QueryTriggerInteraction.Ignore);

            float closestDist = float.MaxValue;
            Vector3 bestPoint = Vector3.zero;
            bool found = false;

            foreach (RaycastHit hit in hits)
            {
                if (hit.collider.GetComponentInParent<FighterController>() != null) continue;
                if (hit.normal.y < 0.5f) continue;
                if (hit.distance < closestDist)
                {
                    closestDist = hit.distance;
                    bestPoint = hit.point;
                    found = true;
                }
            }

            if (found)
            {
                Vector3 candidate = new Vector3(x, bestPoint.y + dropHeightAboveGround, 0f);
                if (!Stage.Current.IsOutsideBlastZone(candidate))
                {
                    pos = candidate;
                    return true;
                }
            }
        }

        pos = Vector3.zero;
        return false;
    }
}