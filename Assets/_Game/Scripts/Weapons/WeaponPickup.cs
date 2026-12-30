using System.Collections.Generic;
using UnityEngine;

public class WeaponPickup : MonoBehaviour
{
    static readonly List<WeaponPickup> activePickups = new List<WeaponPickup>();
    public static int ActiveCount { get { return activePickups.Count; } }

    public WeaponData data;
    public float lifeTime = 15f;
    public float fallGravity = 22f;
    public float groundHoverHeight = 0.45f;
    public float bobAmplitude = 0.12f;
    public float bobSpeed = 3f;
    public float spinSpeed = 80f;
    public LayerMask groundMask = ~0;

    float age;
    float fallSpeed;
    bool grounded;
    float restY;
    bool claimed;
    bool isHeldVisual;

    void OnEnable()
    {
        if (!claimed && !isHeldVisual && !activePickups.Contains(this))
            activePickups.Add(this);
    }

    void OnDisable()
    {
        activePickups.Remove(this);
    }

    public void Setup(WeaponData weaponData, LayerMask mask)
    {
        data = weaponData;
        groundMask = mask;
        age = 0f;
        fallSpeed = 0f;
        grounded = false;
        claimed = false;
    }

    public void MarkAsHeldVisual()
    {
        isHeldVisual = true;
        activePickups.Remove(this);
    }

    public bool TryClaim()
    {
        if (claimed || isHeldVisual || !data) return false;
        claimed = true;
        activePickups.Remove(this);
        Destroy(gameObject);
        return true;
    }

    public static WeaponPickup FindNearest(Vector3 point, float maxDistance)
    {
        WeaponPickup best = null;
        float bestSqr = maxDistance * maxDistance;

        for (int i = activePickups.Count - 1; i >= 0; i--)
        {
            WeaponPickup p = activePickups[i];
            if (!p || p.claimed || p.isHeldVisual || !p.data)
            {
                activePickups.RemoveAt(i);
                continue;
            }

            Vector2 diff = new Vector2(p.transform.position.x - point.x, p.transform.position.y - point.y);
            float sqr = diff.sqrMagnitude;
            if (sqr <= bestSqr)
            {
                bestSqr = sqr;
                best = p;
            }
        }
        return best;
    }

    void Update()
    {
        if (isHeldVisual || claimed) return;

        float dt = Time.deltaTime;
        age += dt;

        if (age >= lifeTime || (Stage.Current && Stage.Current.IsOutsideBlastZone(transform.position)))
        {
            Destroy(gameObject);
            return;
        }

        if (!grounded)
        {
            fallSpeed += fallGravity * dt;
            float moveDist = fallSpeed * dt;

            if (TryFindGroundBelow(transform.position, moveDist + groundHoverHeight, out float groundY))
            {
                restY = groundY + groundHoverHeight;
                Vector3 pos = transform.position;
                pos.y = restY;
                transform.position = pos;
                grounded = true;
                fallSpeed = 0f;
            }
            else
            {
                transform.position += Vector3.down * moveDist;
            }
        }
        else
        {
            Vector3 pos = transform.position;
            pos.y = restY + Mathf.Sin(age * bobSpeed) * bobAmplitude;
            transform.position = pos;
        }

        transform.Rotate(0f, spinSpeed * dt, 0f, Space.World);
    }

    bool TryFindGroundBelow(Vector3 origin, float distance, out float hitY)
    {
        RaycastHit[] hits = Physics.RaycastAll(origin + Vector3.up * 0.2f, Vector3.down, distance + 0.2f, groundMask, QueryTriggerInteraction.Ignore);
        float closestDist = float.MaxValue;
        hitY = 0f;
        bool found = false;

        foreach (RaycastHit hit in hits)
        {
            if (hit.collider.GetComponentInParent<FighterController>() != null) continue;
            if (hit.distance < closestDist)
            {
                closestDist = hit.distance;
                hitY = hit.point.y;
                found = true;
            }
        }
        return found;
    }
}