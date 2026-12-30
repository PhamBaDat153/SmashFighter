using UnityEngine;

public enum WeaponType
{
    BaseballBat,
    PubgPan
}

[CreateAssetMenu(fileName = "NewWeapon_Data", menuName = "SmashFighter/Weapon Data")]
public class WeaponData : ScriptableObject
{
    public string weaponName = "Baseball Bat";
    public WeaponType weaponType = WeaponType.BaseballBat;
    public GameObject prefab;

    [Header("Vị trí cầm (local theo FighterController.model)")]
    public Vector3 heldLocalPosition = new Vector3(0.35f, 0.9f, 0.3f);
    public Vector3 heldLocalRotation = new Vector3(-20f, 0f, -10f);
    public Vector3 heldLocalScale = Vector3.one;

    [Header("Thông số cú vung (1 lần dùng, 1 hit choáng ngay)")]
    public float swingDuration = 0.28f;
    public float hitActiveStart = 0.06f;
    public float hitActiveEnd = 0.19f;
    public Vector2 hitOffset = new Vector2(1.15f, 0.9f);   // x theo hướng mặt nhân vật
    public float hitRadius = 0.95f;
    public float stunDuration = 2.0f;
    public Vector2 knockback = new Vector2(11f, 5.5f);     // x theo hướng mặt, y hất lên

    [Header("Âm thanh (tuỳ chọn)")]
    public AudioClip swingSfx;
    public AudioClip hitSfx;
}