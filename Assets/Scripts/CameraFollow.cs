using UnityEngine;

public class CameraFollow : MonoBehaviour
{
    [Header("Camera Follow Settings")]
    [SerializeField] private Transform target;
    [SerializeField] private float speedOffset = 8f;
    [SerializeField] private float maxDistance = 5f;
    [SerializeField] private float horizontalSmooth = 7.5f;
    [SerializeField] private float tiltAmount = 2.4f;
    [SerializeField] private float fovBoostMax = 10f;

    private static CameraFollow instance;

    private Transform selfTransform;
    private Camera cam;
    private Vector3 cameraOffset;
    private Vector3 followPosition;
    private Quaternion baseRotation;

    private RaycastHit hitInfo;
    private float y;
    private float currentX;
    private float currentTilt;
    private float baseFov = 60f;
    private float lastTargetX;

    private float shakeTimer;
    private float shakeDuration;
    private float shakeIntensity;

    private PlayerController playerController;

    private void Awake()
    {
        instance = this;
        selfTransform = GetComponent<Transform>();
        cam = GetComponent<Camera>();
        if (cam != null)
            baseFov = cam.fieldOfView;
    }

    private void Start()
    {
        cameraOffset = selfTransform.position;
        baseRotation = selfTransform.rotation;
        if (target != null)
        {
            currentX = target.position.x + cameraOffset.x;
            lastTargetX = target.position.x;
            playerController = target.GetComponent<PlayerController>();
        }
    }

    public static void Shake(float intensity = 0.22f, float duration = 0.22f)
    {
        if (instance == null) return;
        instance.shakeIntensity = Mathf.Max(instance.shakeIntensity, intensity);
        instance.shakeDuration = Mathf.Max(0.01f, duration);
        instance.shakeTimer = duration;
    }

    private void LateUpdate()
    {
        if (target == null) return;

        float dt = Time.deltaTime;
        float desiredX = target.position.x + cameraOffset.x;
        currentX = Mathf.Lerp(currentX, desiredX, 1f - Mathf.Exp(-horizontalSmooth * dt));

        // Subtle banking tilt when switching lanes
        float horizVel = dt > 0.0001f ? (target.position.x - lastTargetX) / dt : 0f;
        lastTargetX = target.position.x;
        float targetTilt = Mathf.Clamp(-horizVel * 0.35f, -tiltAmount, tiltAmount);
        currentTilt = Mathf.Lerp(currentTilt, targetTilt, 1f - Mathf.Exp(-10f * dt));

        followPosition = new Vector3(currentX, cameraOffset.y + y, target.position.z + cameraOffset.z);
        UpdateCameraOffset(dt);

        // Impact screen shake
        Vector3 shakeOffset = Vector3.zero;
        if (shakeTimer > 0f)
        {
            shakeTimer -= dt;
            float damper = Mathf.Clamp01(shakeTimer / shakeDuration);
            shakeOffset = Random.insideUnitSphere * (shakeIntensity * damper);
            if (shakeTimer <= 0f)
                shakeIntensity = 0f;
        }

        selfTransform.position = followPosition + shakeOffset;
        selfTransform.rotation = baseRotation * Quaternion.Euler(0f, 0f, currentTilt);

        // Dynamic FOV kick with player speed
        if (cam != null && playerController != null)
        {
            float speedRatio = Mathf.InverseLerp(8f, 18f, playerController.CurrentForwardSpeed);
            float targetFov = baseFov + fovBoostMax * speedRatio;
            cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, targetFov, 1f - Mathf.Exp(-4f * dt));
        }
    }

    // Keep exact same runner framing on ground, climbing ramps, and running on train roofs
    private void UpdateCameraOffset(float dt)
    {
        float rayDist = Mathf.Max(maxDistance, 10f);
        RaycastHit[] hits = Physics.RaycastAll(target.position + Vector3.up * 0.6f, Vector3.down, rayDist);
        float bestY = float.NegativeInfinity;
        bool onRampOrTrain = false;

        foreach (var h in hits)
        {
            if (h.transform.IsChildOf(target) || h.collider.isTrigger)
                continue;
            if (h.collider.CompareTag("Coin") || h.collider.CompareTag("Obstacle"))
                continue;
            // Never snap upward onto something sitting above the player's feet
            if (h.point.y > target.position.y + 0.55f)
                continue;

            if (h.point.y > bestY)
            {
                bestY = h.point.y;
                onRampOrTrain = h.collider.CompareTag("Ramp") ||
                                h.collider.CompareTag("Train") ||
                                h.collider.CompareTag("MovingTrain");
            }
        }

        float surfaceY = bestY > float.NegativeInfinity ? bestY : 0f;

        // When climbing a ramp or running on a train roof, track player height tightly
        // so the camera NEVER lags behind below the train roof and keeps the exact same view.
        if (onRampOrTrain && target.position.y > surfaceY - 0.1f)
            surfaceY = Mathf.Max(surfaceY, target.position.y);

        float followRate = surfaceY > y ? (onRampOrTrain ? 20f : 12f) : 9f;
        y = Mathf.Lerp(y, surfaceY, 1f - Mathf.Exp(-followRate * dt));

        // Hard floor guard while on ramp/train so steep climbs never hide the runner
        if (onRampOrTrain && y < target.position.y - 0.25f)
            y = target.position.y - 0.25f;

        followPosition.y = cameraOffset.y + y;
    }
}
