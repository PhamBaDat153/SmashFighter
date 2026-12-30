using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(FighterController))]
public class FighterWeapon : MonoBehaviour
{
    static readonly List<FighterWeapon> allFighters = new List<FighterWeapon>();
    const float TargetCenterHeight = 0.9f;
    const float TargetBodyRadius = 0.55f;

    [Header("Nhặt vũ khí")]
    public bool autoPickup = true;
    public float pickupRadius = 1.05f;
    public Transform weaponSocket;       // bỏ trống sẽ tự bám theo FighterController.model

    [Header("Animation (tuỳ chọn)")]
    public string swingAnimTrigger = ""; // điền nếu Fighter_Animator có Trigger tương ứng

    public WeaponData CurrentWeapon { get; private set; }
    public bool HasWeapon { get { return CurrentWeapon != null; } }
    public bool IsSwinging { get; private set; }

    FighterController controller;
    FighterMotor motor;
    StunMeter stun;
    FighterCombat combat;
    Animator animator;

    GameObject heldInstance;
    float swingTimer;
    readonly HashSet<FighterWeapon> hitTargets = new HashSet<FighterWeapon>();

    void Awake()
    {
        controller = GetComponent<FighterController>();
        motor = GetComponent<FighterMotor>();
        stun = GetComponent<StunMeter>();
        combat = GetComponent<FighterCombat>();
        animator = GetComponentInChildren<Animator>();
    }

    void OnEnable()
    {
        if (!allFighters.Contains(this)) allFighters.Add(this);
    }

    void OnDisable()
    {
        allFighters.Remove(this);
        ClearWeapon();
    }

    void Update()
    {
        if (controller.Eliminated)
        {
            if (HasWeapon) ClearWeapon();
            return;
        }

        if (stun && (stun.IsStunned || stun.IsHeld))
        {
            if (IsSwinging) ClearWeapon();
            return;
        }

        if (!HasWeapon && autoPickup && !(combat && combat.IsHolding))
        {
            TryPickupNearest();
        }

        if (IsSwinging)
        {
            UpdateSwing(Time.deltaTime);
        }
    }

    void LateUpdate()
    {
        if (!heldInstance || !CurrentWeapon) return;

        Vector3 rot = CurrentWeapon.heldLocalRotation;
        if (IsSwinging)
        {
            float t = Mathf.Clamp01(swingTimer / Mathf.Max(0.01f, CurrentWeapon.swingDuration));
            if (t < 0.25f)
                rot.x = Mathf.Lerp(rot.x, -75f, t / 0.25f);
            else if (t < 0.72f)
                rot.x = Mathf.Lerp(-75f, 95f, (t - 0.25f) / 0.47f);
            else
                rot.x = 95f;
        }

        heldInstance.transform.localRotation = Quaternion.Euler(rot);
    }

    public bool TryPickupNearest()
    {
        if (HasWeapon || (combat && combat.IsHolding)) return false;

        Vector3 checkPos = transform.position + Vector3.up * TargetCenterHeight;
        WeaponPickup pickup = WeaponPickup.FindNearest(checkPos, pickupRadius);
        if (!pickup) return false;

        WeaponData pickedData = pickup.data;
        if (!pickup.TryClaim()) return false;

        Equip(pickedData);
        return true;
    }

    public void Equip(WeaponData data)
    {
        ClearWeapon();
        if (!data || !data.prefab) return;

        CurrentWeapon = data;
        Transform parent = weaponSocket ? weaponSocket : (controller.model ? controller.model : transform);

        heldInstance = Instantiate(data.prefab, parent);
        WeaponPickup pickupComp = heldInstance.GetComponent<WeaponPickup>();
        if (pickupComp)
        {
            pickupComp.MarkAsHeldVisual();
            Destroy(pickupComp);
        }

        foreach (Collider col in heldInstance.GetComponentsInChildren<Collider>())
            col.enabled = false;

        heldInstance.transform.localPosition = data.heldLocalPosition;
        heldInstance.transform.localRotation = Quaternion.Euler(data.heldLocalRotation);
        heldInstance.transform.localScale = data.heldLocalScale;
    }

    public bool TrySwing()
    {
        if (!HasWeapon || IsSwinging) return false;
        if (controller.Eliminated) return false;
        if (stun && (stun.IsStunned || stun.IsHeld)) return false;
        if (combat && combat.IsHolding) return false;

        IsSwinging = true;
        swingTimer = 0f;
        hitTargets.Clear();

        if (animator && !string.IsNullOrEmpty(swingAnimTrigger))
            animator.SetTrigger(swingAnimTrigger);

        if (CurrentWeapon.swingSfx)
            AudioSource.PlayClipAtPoint(CurrentWeapon.swingSfx, transform.position);

        return true;
    }

    void UpdateSwing(float dt)
    {
        swingTimer += dt;

        if (swingTimer >= CurrentWeapon.hitActiveStart && swingTimer <= CurrentWeapon.hitActiveEnd)
        {
            CheckHitTargets();
        }

        if (swingTimer >= CurrentWeapon.swingDuration)
        {
            ClearWeapon();
        }
    }

    void CheckHitTargets()
    {
        Vector2 hitCenter = new Vector2(
            transform.position.x + CurrentWeapon.hitOffset.x * controller.Facing,
            transform.position.y + CurrentWeapon.hitOffset.y
        );
        float maxDist = CurrentWeapon.hitRadius + TargetBodyRadius;

        foreach (FighterWeapon other in allFighters)
        {
            if (!other || other == this || hitTargets.Contains(other)) continue;
            if (!other.controller || other.controller.Eliminated) continue;
            if (other.stun && other.stun.IsInvincible) continue;

            Vector2 targetCenter = new Vector2(
                other.transform.position.x,
                other.transform.position.y + TargetCenterHeight
            );

            if (Vector2.Distance(hitCenter, targetCenter) <= maxDist)
            {
                hitTargets.Add(other);
                ApplyInstantStunHit(other, CurrentWeapon);
            }
        }
    }

    void ApplyInstantStunHit(FighterWeapon target, WeaponData weapon)
    {
        if (target.combat) target.combat.DropHeld();

        Vector2 kb = new Vector2(controller.Facing * weapon.knockback.x, weapon.knockback.y);

        if (target.stun)
        {
            // Gọi thẳng cơ chế gốc TakeHit() với 100% thanh choáng để ép gục ngay ở 1 hit
            target.stun.TakeHit(100f, kb);
            Debug.Log($"[Weapon] Hit {target.name} | IsStunned = {target.stun.IsStunned}");
        }
        else if (target.motor)
        {
            target.motor.velocity = kb;
            Debug.LogWarning($"[Weapon] {target.name} không có StunMeter!");
        }

        if (weapon.hitSfx)
            AudioSource.PlayClipAtPoint(weapon.hitSfx, target.transform.position);
    }

    public void ClearWeapon()
    {
        if (heldInstance)
        {
            Destroy(heldInstance);
            heldInstance = null;
        }
        CurrentWeapon = null;
        IsSwinging = false;
        hitTargets.Clear();
    }

    void OnDrawGizmosSelected()
    {
        if (!CurrentWeapon) return;
        int dir = controller ? controller.Facing : 1;
        Vector3 center = new Vector3(
            transform.position.x + CurrentWeapon.hitOffset.x * dir,
            transform.position.y + CurrentWeapon.hitOffset.y,
            0f
        );
        Gizmos.color = new Color(1f, 0.5f, 0f, 0.8f);
        Gizmos.DrawWireSphere(center, CurrentWeapon.hitRadius);
    }
}