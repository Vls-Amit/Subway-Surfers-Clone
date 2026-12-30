using System.Collections;
using UnityEngine;

public enum Side { Left = -2, Middle = 0, Right = 2 }
public enum LayerAnimator { Base, StumbleCorner }

public class PlayerController : MonoBehaviour
{
    [Header("Player Settings")]
    [SerializeField] private float forwardSpeed = 10f;
    [SerializeField] private float maxForwardSpeed = 24f;
    [SerializeField] private float speedRampPerSecond = 0.28f;
    [SerializeField] private float dodgeSpeed = 8f;
    [SerializeField] private float jumpPower = 10f;
    [SerializeField] private Side position;
    [SerializeField] private Side previuosPosition;

    private float baseForwardSpeed;
    private float baseDodgeSpeed;
    public float CurrentForwardSpeed => forwardSpeed;
    public float SpeedMultiplier => baseForwardSpeed > 0.01f ? forwardSpeed / baseForwardSpeed : 1f;
    public bool IsGroundedNow => selfCharacterController != null && selfCharacterController.isGrounded;
    public bool IsOnTrainRoof => IsGroundedNow && selfTransform != null && selfTransform.position.y > 1.8f;

    private float coyoteTimer;
    private const float CoyoteTimeDuration = 0.18f;

    private Transform selfTransform;
    private Transform visualTransform;
    private Quaternion visualBaseRotation = Quaternion.identity;
    private Vector3 visualBaseScale = Vector3.one;
    private Vector3 targetVisualScale = Vector3.one;
    private float currentLean;
    private bool wasGroundedLastFrame = true;

    // Variable de movimientos
    private bool swipeLeft, swipeRight, swipeUp, swipeDown;
    private bool isJumping;
    private bool _isRolling;
    public bool IsRolling { get => _isRolling; }
    private float rollTimer;
    private Vector3 motion;

    // Variable de posicion del player
    private float xPosition, newXPosition;
    private float yPosition;
    private Vector3 standCharacterCenter;
    private float standCharacterHeight;
    private float standStepOffset;
    private Vector3 rollCharacterCenter;
    private float rollCharacterHeight;
    private CapsuleCollider bodyCapsuleCollider;
    private Vector3 standCapsuleCenter;
    private float standCapsuleHeight;
    private float standCapsuleRadius;
    private Vector3 rollCapsuleCenter;
    private float rollCapsuleHeight;
    private float rollCapsuleRadius;

    // Animaciones
    private Animator selfAnimator;
    private int IdDodgeLeft = Animator.StringToHash("DodgeLeft");
    private int IdDodgeRight = Animator.StringToHash("DodgeRight");
    private int IdRun = Animator.StringToHash("Run");
    private int IdJump = Animator.StringToHash("Jump");
    private int IdFall = Animator.StringToHash("Fall");
    private int IdLanding = Animator.StringToHash("Landing");
    private int IdRoll = Animator.StringToHash("Roll");
    private int _IdStumbleLow = Animator.StringToHash("StumbleLow");
    private int _IdStumbleCornerLeft = Animator.StringToHash("StumbleCornerLeft");
    private int _IdStumbleCornerRight = Animator.StringToHash("StumbleCornerRight");
    private int _IdStumbleFall = Animator.StringToHash("StumbleFall");
    private int _IdStumbleOffLeft = Animator.StringToHash("StumbleOffLeft");
    private int _IdStumbleOffRight = Animator.StringToHash("StumbleOffRight");
    private int _IdStumbleSideLeft = Animator.StringToHash("StumbleSideLeft");
    private int _IdStumbleSideRight = Animator.StringToHash("StumbleSideRight");
    private int _IdDeathBounce = Animator.StringToHash("DeathBounce");
    private int _IdDeathLower = Animator.StringToHash("DeathLower");
    private int _IdDeathMovingTrain = Animator.StringToHash("DeathMovingTrain");
    private int _IdDeathUpper = Animator.StringToHash("DeathUpper");
    public int IdStumbleLow { get => _IdStumbleLow; }
    public int IdStumbleCornerLeft { get => _IdStumbleCornerLeft; }
    public int IdStumbleCornerRight { get => _IdStumbleCornerRight; }
    public int IdStumbleFall { get => _IdStumbleFall; }
    public int IdStumbleOffLeft { get => _IdStumbleOffLeft; }
    public int IdStumbleOffRight { get => _IdStumbleOffRight; }
    public int IdStumbleSideLeft { get => _IdStumbleSideLeft; }
    public int IdStumbleSideRight { get => _IdStumbleSideRight; }
    public int IdDeathBounce { get => _IdDeathBounce; }
    public int IdDeathLower { get => _IdDeathLower; }
    public int IdDeathMovingTrain { get => _IdDeathMovingTrain; }
    public int IdDeathUpper { get => _IdDeathUpper; }

    private PlayerCollision playerCollision;
    private CharacterController selfCharacterController;

    private GameManager _gameManager;
    public GameManager GameManager { get => _gameManager; }

    private void Awake()
    {
        selfTransform = GetComponent<Transform>();
        selfAnimator = GetComponent<Animator>();
        selfCharacterController = GetComponent<CharacterController>();
        playerCollision = GetComponent<PlayerCollision>();
        PlayerCollider bodyCollider = GetComponentInChildren<PlayerCollider>();
        if (bodyCollider != null)
            bodyCapsuleCollider = bodyCollider.GetComponent<CapsuleCollider>();
    }

    void Start()
    {
        position = Side.Middle;
        // Fix: para asegurarnos de no tener la animacion de falling al inicio del juego 
        yPosition = -7f;
        standCharacterCenter = selfCharacterController.center;
        standCharacterHeight = selfCharacterController.height;
        standStepOffset = Mathf.Max(selfCharacterController.stepOffset, 0.45f);
        selfCharacterController.stepOffset = standStepOffset;
        rollCharacterCenter = new Vector3(0, 0.2f, 0);
        rollCharacterHeight = 0.4f;
        if (bodyCapsuleCollider != null)
        {
            standCapsuleCenter = bodyCapsuleCollider.center;
            standCapsuleHeight = bodyCapsuleCollider.height;
            standCapsuleRadius = bodyCapsuleCollider.radius;
            rollCapsuleCenter = new Vector3(standCapsuleCenter.x, 0.2f, standCapsuleCenter.z);
            rollCapsuleHeight = 0.4f;
            rollCapsuleRadius = 0.2f;
        }
        _gameManager = GameObject.Find("GameManager").GetComponent<GameManager>();
        baseForwardSpeed = forwardSpeed;
        baseDodgeSpeed = dodgeSpeed;
        Transform avatars = transform.Find("avatars") ?? transform.Find("avatar_prefab");
        if (avatars != null)
        {
            visualTransform = avatars;
            visualBaseRotation = avatars.localRotation;
            visualBaseScale = avatars.localScale;
            targetVisualScale = visualBaseScale;
        }
        if (GetComponent<PoseInputReceiver>() == null)
            gameObject.AddComponent<PoseInputReceiver>();
    }
    
    void Update()
    {
        if (!_gameManager.GameOver && _gameManager.Go)
        {
            forwardSpeed = Mathf.Min(maxForwardSpeed, forwardSpeed + speedRampPerSecond * Time.deltaTime);
            float speedRatio = Mathf.Max(1f, forwardSpeed / Mathf.Max(1f, baseForwardSpeed));
            dodgeSpeed = baseDodgeSpeed * Mathf.Lerp(1f, 1.45f, Mathf.InverseLerp(1f, 3f, speedRatio));
            selfAnimator.speed = Mathf.Clamp(speedRatio, 1f, 1.65f);
            GetSwipe();
            SetPlayerPosition();
            MovePlayer();
            BlouncePlayer();
            Jump();
            Roll();
            UpdateProceduralMotion();
        }
        else if (visualTransform != null && _gameManager.GameOver)
        {
            visualTransform.localRotation = Quaternion.Slerp(visualTransform.localRotation, visualBaseRotation, Time.deltaTime * 10f);
            visualTransform.localScale = Vector3.Lerp(visualTransform.localScale, visualBaseScale, Time.deltaTime * 10f);
        }
    }

    private void UpdateProceduralMotion()
    {
        if (visualTransform == null) return;

        float dt = Time.deltaTime;
        float lateralError = newXPosition - xPosition;
        float desiredLean = Mathf.Clamp(lateralError * -12f, -14f, 14f);
        currentLean = Mathf.Lerp(currentLean, desiredLean, 1f - Mathf.Exp(-14f * dt));
        float yaw = Mathf.Clamp(lateralError * 7f, -10f, 10f);
        // Subtle forward heroic sprint pitch as speed ramps up
        float sprintPitch = Mathf.Lerp(0f, 6.5f, Mathf.InverseLerp(1f, 2.5f, SpeedMultiplier));

        visualTransform.localRotation = visualBaseRotation * Quaternion.Euler(sprintPitch, yaw, currentLean);
        targetVisualScale = Vector3.Lerp(targetVisualScale, visualBaseScale, 1f - Mathf.Exp(-12f * dt));
        visualTransform.localScale = Vector3.Lerp(visualTransform.localScale, targetVisualScale, 1f - Mathf.Exp(-18f * dt));
    }

    private void PulseScale(float xMul, float yMul, float zMul)
    {
        if (visualTransform == null) return;
        targetVisualScale = Vector3.Scale(visualBaseScale, new Vector3(xMul, yMul, zMul));
        visualTransform.localScale = targetVisualScale;
    }

    // Cuando el player muere
    public void Die()
    {
        selfAnimator.speed = 1f;
        _ = StartCoroutine(FallRoutine());
    }

    // Corrutina que verifica si el player esta en el aire para que caiga hasta el piso
    private IEnumerator FallRoutine()
    {
        while (!selfCharacterController.isGrounded)
        {
            Fall();
            MovePlayer();
            yield return null;
        }

        yield return null;

        StopAnimations();
        selfCharacterController.enabled = false;
    }

    // Paramos todas las animaciones
    public void StopAnimations()
    {
        selfAnimator.StopPlayback();
    }

    // Para activar o desactivar las animaciones
    public void SetActiveAnimator(bool activate)
    {
        selfAnimator.enabled = activate;
    }

    // Obtenemos la direccion del comando (teclado + pose)
    private void GetSwipe()
    {
        swipeLeft = Input.GetKeyDown(KeyCode.LeftArrow) || PoseInput.ConsumeLeft();
        swipeRight = Input.GetKeyDown(KeyCode.RightArrow) || PoseInput.ConsumeRight();
        swipeUp = Input.GetKeyDown(KeyCode.UpArrow) || PoseInput.ConsumeUp();
        swipeDown = Input.GetKeyDown(KeyCode.DownArrow) || PoseInput.ConsumeDown();
    }

    // Establecemos la posicion del player para el movimiento
    private void SetPlayerPosition()
    {
        if (swipeLeft)
        {
            if (position == Side.Middle)
            {
                previuosPosition = position;
                UpdatePlayerXPosition(Side.Left);
                SoundManager.PlayDodge();
                if (!_isRolling) SetPlayerAnimator(IdDodgeLeft, true, 0.06f);
            }
            else if (position == Side.Right)
            {
                previuosPosition = position;
                UpdatePlayerXPosition(Side.Middle);
                SoundManager.PlayDodge();
                if (!_isRolling) SetPlayerAnimator(IdDodgeLeft, true, 0.06f);
            }
        }
        else if (swipeRight)
        {
            if (position == Side.Left)
            {
                previuosPosition = position;
                UpdatePlayerXPosition(Side.Middle);
                SoundManager.PlayDodge();
                if (!_isRolling) SetPlayerAnimator(IdDodgeRight, true, 0.06f);
            }
            else if (position == Side.Middle)
            {
                previuosPosition = position;
                UpdatePlayerXPosition(Side.Right);
                SoundManager.PlayDodge();
                if (!_isRolling) SetPlayerAnimator(IdDodgeRight, true, 0.06f);
            }
        }
    }

    private void UpdatePlayerXPosition(Side playerPos)
    {
        newXPosition = (int)playerPos;
        position = playerPos;
    }

    public void SetPlayerAnimator(int id, bool isCrossFade, float fadeFixedTime = 0.1f)
    {
        selfAnimator.SetLayerWeight((int) LayerAnimator.Base, 1);

        if (isCrossFade)
        {
            selfAnimator.CrossFadeInFixedTime(id, fadeFixedTime);
        }
        else
        {
            selfAnimator.Play(id);
        }

        ResetPlayerCollisions();
    }

    public void SetPlayerAnimatorWithLayer(int id)
    {
        selfAnimator.SetLayerWeight((int) LayerAnimator.StumbleCorner, 1);
        selfAnimator.Play(id);
        ResetPlayerCollisions();
    }

    private void ResetPlayerCollisions()
    {
        playerCollision.CollisionX = CollisionX.None;
        playerCollision.CollisionY = CollisionY.None;
        playerCollision.CollisionZ = CollisionZ.None;
    }

    private void MovePlayer()
    {
        if (selfCharacterController.enabled)
        {
            xPosition = Mathf.Lerp(xPosition, newXPosition, dodgeSpeed * Time.deltaTime);
            motion = new Vector3(xPosition - selfTransform.position.x, yPosition * Time.deltaTime, forwardSpeed * Time.deltaTime);
            selfCharacterController.Move(motion);
        }
    }

    // En caso de colision al costado del objeto, rebota el player a la posicion anterior
    private void BlouncePlayer()
    {
        if (playerCollision.SideCollision)
        {
            //_ = StartCoroutine(WaitToBackPosition(GetTimeToBack()));
            UpdatePlayerXPosition(previuosPosition);
            MovePlayer();

            playerCollision.SideCollision = false;
        }
    }

    private void Jump()
    {
        if (selfCharacterController.isGrounded)
        {
            if (!wasGroundedLastFrame)
            {
                PulseScale(1.16f, 0.82f, 1.16f);
                VisualFX.SpawnLandingPuff(selfTransform.position, true);
            }
            bool justLanded = !wasGroundedLastFrame;
            wasGroundedLastFrame = true;
            isJumping = false;
            coyoteTimer = CoyoteTimeDuration;

            // Prevent accumulated downward velocity from slamming into ramp/train edges
            if (yPosition < -2f)
                yPosition = -2f;

            var baseState = selfAnimator.GetCurrentAnimatorStateInfo((int) LayerAnimator.Base);
            if (!_isRolling && !selfAnimator.IsInTransition((int) LayerAnimator.Base))
            {
                if (baseState.IsName("Fall") || (baseState.IsName("Jump") && (justLanded || baseState.normalizedTime > 0.3f)))
                {
                    SetPlayerAnimator(IdLanding, true, 0.08f);
                }
                else if (justLanded && !baseState.IsName("Run") && !baseState.IsName("Landing"))
                {
                    SetPlayerAnimator(IdRun, true, 0.08f);
                }
            }
        }
        else
        {
            wasGroundedLastFrame = false;
            coyoteTimer = Mathf.Max(0f, coyoteTimer - Time.deltaTime);
            Fall();
        }

        // Allow responsive jumping while grounded OR briefly after running off a train roof (coyote time)
        if (swipeUp && !_isRolling && coyoteTimer > 0f)
        {
            coyoteTimer = 0f;
            isJumping = true;
            yPosition = jumpPower;
            PulseScale(0.88f, 1.18f, 0.88f);
            SoundManager.PlayJump();
            SetPlayerAnimator(IdJump, true);
        }
    }

    private bool IsGroundNear(float distance)
    {
        RaycastHit[] hits = Physics.RaycastAll(selfTransform.position + Vector3.up * 0.25f, Vector3.down, distance);
        foreach (var h in hits)
        {
            if (h.transform.IsChildOf(selfTransform) || h.collider.isTrigger) continue;
            return true;
        }
        return false;
    }

    private void Fall()
    {
        yPosition -= jumpPower * 2 * Time.deltaTime;

        // Transition cleanly into Fall on real downward jumps, without flickering on ramp lips
        bool realDrop = isJumping ? selfCharacterController.velocity.y < -1.0f
                                  : (selfCharacterController.velocity.y < -2.2f && !IsGroundNear(0.65f));
        if (realDrop && !_gameManager.GameOver && !_isRolling)
            SetPlayerAnimator(IdFall, true);
    }

    private void Roll()
    {
        if (selfCharacterController.isGrounded)
        {
            rollTimer -= Time.deltaTime;

            if (rollTimer <= 0)
            {
                _isRolling = false;
                rollTimer = 0;
                selfCharacterController.center = standCharacterCenter;
                selfCharacterController.height = standCharacterHeight;
                selfCharacterController.stepOffset = standStepOffset;
                if (bodyCapsuleCollider != null)
                {
                    bodyCapsuleCollider.center = standCapsuleCenter;
                    bodyCapsuleCollider.height = standCapsuleHeight;
                    bodyCapsuleCollider.radius = standCapsuleRadius;
                }
            }

            if (swipeDown && !isJumping)
            {
                _isRolling = true;
                rollTimer = 0.85f;
                selfCharacterController.center = rollCharacterCenter;
                selfCharacterController.height = rollCharacterHeight;
                selfCharacterController.stepOffset = 0.15f;
                if (bodyCapsuleCollider != null)
                {
                    bodyCapsuleCollider.radius = rollCapsuleRadius;
                    bodyCapsuleCollider.height = rollCapsuleHeight;
                    bodyCapsuleCollider.center = rollCapsuleCenter;
                }
                SetPlayerAnimator(IdRoll, true, 0.08f);
                PulseScale(1.18f, 0.72f, 1.12f);
                VisualFX.SpawnLandingPuff(selfTransform.position, false);
                SoundManager.PlayRoll();
            }
        }
        else if (swipeDown && !_isRolling)
        {
            // Fast-fall from jump directly into a roll
            yPosition = -jumpPower * 2f;
            isJumping = false;
            _isRolling = true;
            rollTimer = 0.85f;
            selfCharacterController.center = rollCharacterCenter;
            selfCharacterController.height = rollCharacterHeight;
            selfCharacterController.stepOffset = 0.15f;
            if (bodyCapsuleCollider != null)
            {
                bodyCapsuleCollider.radius = rollCapsuleRadius;
                bodyCapsuleCollider.height = rollCapsuleHeight;
                bodyCapsuleCollider.center = rollCapsuleCenter;
            }
            SetPlayerAnimator(IdRoll, true, 0.08f);
            PulseScale(1.18f, 0.72f, 1.12f);
            SoundManager.PlayRoll();
        }
    }
}
