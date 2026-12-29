using UnityEngine;

public class CameraFollow : MonoBehaviour
{
    [Header("Camera Follow Settings")]
    [SerializeField] private Transform target;
    [SerializeField] private float speedOffset = 14f;
    [SerializeField] private float maxDistance = 1f;
    [SerializeField] private float horizontalSmooth = 10f;
    [SerializeField] private float tiltAmount = 1.0f;
    [SerializeField] private float fovBoostMax = 5f;

    private static CameraFollow instance;

    private Transform selfTransform;
    private Camera cam;
    private Vector3 cameraOffset;
    private Vector3 followPosition;
    private Quaternion baseRotation;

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
        // Pull back slightly so runner feet always stay cleanly in frame on ground and trains
        cameraOffset.z -= 0.5f;
        cameraOffset.y += 0.25f;
        baseRotation = selfTransform.rotation;
        if (target != null)
        {
            currentX = target.position.x + cameraOffset.x;
            lastTargetX = target.position.x;
            y = target.position.y;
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

        // Gentle banking tilt only when switching lanes (keeps horizon steady)
        float horizVel = dt > 0.0001f ? (target.position.x - lastTargetX) / dt : 0f;
        lastTargetX = target.position.x;
        float targetTilt = Mathf.Clamp(-horizVel * 0.14f, -tiltAmount, tiltAmount);
        currentTilt = Mathf.Lerp(currentTilt, targetTilt, 1f - Mathf.Exp(-12f * dt));

        // Smooth, raycast-free vertical follow — exact same camera view on ground, ramps, and train roofs
        bool grounded = playerController != null && playerController.IsGroundedNow;
        float desiredY = grounded ? target.position.y : Mathf.Max(y, target.position.y * 0.85f);
        float followRate = grounded ? speedOffset : 6f;
        // On ground/ramp/train, follow tightly with zero sudden snap or raycast flicker
        if (!grounded && target.position.y < y - 0.1f)
            desiredY = Mathf.Max(0f, target.position.y);

        y = Mathf.Lerp(y, desiredY, 1f - Mathf.Exp(-followRate * dt));

        followPosition = new Vector3(currentX, cameraOffset.y + y, target.position.z + cameraOffset.z);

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

        // Subtle dynamic FOV kick with player speed
        if (cam != null && playerController != null)
        {
            float speedRatio = Mathf.InverseLerp(8f, 24f, playerController.CurrentForwardSpeed);
            float targetFov = baseFov + fovBoostMax * speedRatio;
            cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, targetFov, 1f - Mathf.Exp(-4f * dt));
        }
    }
}
