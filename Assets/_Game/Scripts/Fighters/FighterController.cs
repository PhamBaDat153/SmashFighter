using UnityEngine;

[RequireComponent(typeof(FighterMotor), typeof(PlayerInputHandler))]
public class FighterController : MonoBehaviour
{
    const float JumpBuffer = 0.1f;
    const float StickDeadZone = 0.2f;
    const float DownThreshold = -0.7f;
    const float RightYaw = 90f;
    const float LeftYaw = -90f;
    const float MaxTurnTowardCamera = 45f;
    const float DefaultTurnTowardCamera = 20f;
    const int FacingRight = 1;
    const int FacingLeft = -1;

    public const int DefaultLives = 3;
    const float RespawnInvincibility = 2f;
    const float BlinkInterval = 0.1f;
    const float StunnedAirDrag = 4f;
    const float HoldingSpeedMultiplier = 0.8f;

    public FighterData data;
    public Transform model;

    [Range(0f, MaxTurnTowardCamera)]
    public float turnTowardCamera = DefaultTurnTowardCamera;

    public int Facing { get; private set; } = FacingRight;
    public int Lives { get; private set; } = DefaultLives;
    public int StartLives { get; private set; } = DefaultLives;
    public bool Eliminated { get { return Lives <= 0; } }

    public event System.Action<FighterController> LostLife;

    FighterMotor motor;
    PlayerInputHandler input;
    int jumpsLeft;
    bool fastFalling;
    StunMeter stun;
    FighterCombat combat;
    FighterWeapon weapon;
    Renderer[] renderers;
    Vector3 spawnPoint;

    void Awake()
    {
        motor = GetComponent<FighterMotor>();
        input = GetComponent<PlayerInputHandler>();
        spawnPoint = transform.position;

        stun = GetComponent<StunMeter>();
        if (!stun) stun = gameObject.AddComponent<StunMeter>();
        combat = GetComponent<FighterCombat>();
        if (!combat) combat = gameObject.AddComponent<FighterCombat>();
        weapon = GetComponent<FighterWeapon>();
if (!weapon) weapon = gameObject.AddComponent<FighterWeapon>();

        renderers = GetComponentsInChildren<Renderer>();
    }

    public void SetLives(int lives) { Lives = StartLives = Mathf.Max(1, lives); }

    void Update()
    {
        bool visible = true;
        if (stun && stun.IsInvincible)
            visible = Mathf.FloorToInt(stun.InvincibleLeft / BlinkInterval) % 2 == 0;
        foreach (Renderer r in renderers)
            if (r && r.enabled != visible) r.enabled = visible;
    }

    void Start()
    {
        if (Stage.Current)
        {
            spawnPoint = Stage.Current.GetSpawnPoint(input.playerIndex);
            transform.position = spawnPoint;
        }
    }

    void FixedUpdate()
    {
        float dt = Time.fixedDeltaTime;

        if (stun && stun.IsHeld)
        {
            motor.velocity = Vector2.zero;
            return;
        }

        Vector2 v = motor.velocity;
        Vector2 stick = input.Move;
        bool grounded = motor.Grounded;

        if (grounded) { jumpsLeft = data.extraJumps; fastFalling = false; }

        bool holdingX = Mathf.Abs(stick.x) > StickDeadZone;
        float targetX = stick.x * (grounded ? data.walkSpeed : data.airSpeed);
        if (combat && combat.IsHolding) targetX *= HoldingSpeedMultiplier;

        float accel = grounded ? (holdingX ? data.groundAccel : data.groundFriction) : data.airAccel;
        if (grounded && Stage.Current)
        {
            bool reversing = holdingX && Mathf.Abs(v.x) > 0.2f && Mathf.Sign(stick.x) != Mathf.Sign(v.x);
            accel *= (holdingX && !reversing) ? Stage.Current.groundAccelMultiplier : Stage.Current.groundFrictionMultiplier;
        }
        if (!grounded && stun && stun.IsStunned) accel = StunnedAirDrag;

        v.x = Mathf.MoveTowards(v.x, targetX, accel * dt);

        if (grounded && holdingX) Facing = stick.x > 0 ? FacingRight : FacingLeft;

        if (grounded && motor.OnPlatform && stick.y < DownThreshold)
        {
            motor.DropThrough();
            grounded = false;
        }

        if ((grounded || jumpsLeft > 0) && input.ConsumeJump(JumpBuffer))
        {
            float h = grounded ? data.jumpHeight : data.doubleJumpHeight;
            if (!grounded) jumpsLeft--;
            v.y = Mathf.Sqrt(2f * data.gravity * h);
            fastFalling = false;
        }

        v.y -= data.gravity * dt;

        if (!grounded && v.y <= 0f && stick.y < DownThreshold) fastFalling = true;
        v.y = fastFalling ? -data.fastFallSpeed : Mathf.Max(v.y, -data.maxFallSpeed);

        motor.velocity = v;
        motor.Move(dt);

        if (model)
        {
            float yaw = Facing == FacingRight ? RightYaw + turnTowardCamera : LeftYaw - turnTowardCamera;
            model.localRotation = Quaternion.Euler(0f, yaw, 0f);
        }

        if (Stage.Current && Stage.Current.IsOutsideBlastZone(transform.position)) LoseLife();
    }

    void LoseLife()
    {
        if (combat) combat.DropHeld();
        if (weapon) weapon.ClearWeapon();
        Lives = Mathf.Max(0, Lives - 1);
        if (LostLife != null) LostLife(this);

        if (Lives > 0) Respawn();
        else gameObject.SetActive(false);
    }

    public void SetFacing(int dir) { Facing = dir >= 0 ? FacingRight : FacingLeft; }

    void Respawn()
    {
        transform.position = spawnPoint;
        motor.velocity = Vector2.zero;
        fastFalling = false;
        if (stun)
        {
            stun.ResetMeter();
            stun.MakeInvincible(RespawnInvincibility);
        }
    }
}