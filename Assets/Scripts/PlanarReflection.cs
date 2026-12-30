using UnityEngine;

/// <summary>
/// Real-time WebGL-friendly planar reflection across the wet track plane (y = 0.03).
/// Renders a mirrored 512x256 RenderTexture (no post-processing recursion) and maps it
/// onto a glossy track overlay with Fresnel falloff.
/// </summary>
public class PlanarReflection : MonoBehaviour
{
    private const float PlaneY = 0.035f;

    private Camera mainCam;
    private Camera reflCam;
    private RenderTexture reflRT;
    private GameObject planeObj;
    private Material planeMat;
    private Transform playerTransform;

    private void Start()
    {
        mainCam = Camera.main;
        GameObject playerObj = GameObject.Find("Player");
        if (playerObj != null) playerTransform = playerObj.transform;
        if (mainCam == null) return;

        Shader s = null;
        var refs = Resources.Load<PostProcessRefs>("PostProcessRefs");
        if (refs != null && refs.wetReflectionShader != null)
            s = refs.wetReflectionShader;
        if (s == null)
            s = Shader.Find("Custom/WetTrackReflection");
        if (s == null) return;

        reflRT = new RenderTexture(512, 256, 16, RenderTextureFormat.ARGB32)
        {
            name = "WetTrackPlanarRT",
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear,
        };
        reflRT.Create();

        planeMat = new Material(s);
        planeMat.SetTexture("_ReflectionTex", reflRT);
        planeMat.SetFloat("_ReflectStrength", 0.48f);
        planeMat.SetFloat("_Alpha", 0.34f);

        planeObj = GameObject.CreatePrimitive(PrimitiveType.Quad);
        planeObj.name = "WetTrackReflectionPlane";
        DestroyImmediate(planeObj.GetComponent<Collider>());
        planeObj.transform.SetParent(transform, false);
        planeObj.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
        planeObj.transform.localScale = new Vector3(8.6f, 130f, 1f);
        planeObj.GetComponent<MeshRenderer>().sharedMaterial = planeMat;
        planeObj.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        planeObj.GetComponent<MeshRenderer>().receiveShadows = false;

        GameObject camGo = new GameObject("PlanarReflectionCamera");
        camGo.transform.SetParent(transform, false);
        reflCam = camGo.AddComponent<Camera>();
        reflCam.enabled = false;
        reflCam.allowHDR = false;
        reflCam.allowMSAA = false;
        reflCam.targetTexture = reflRT;
        reflCam.depth = mainCam.depth - 10f;
    }

    private void LateUpdate()
    {
        if (mainCam == null || reflCam == null || planeObj == null) return;

        float z = playerTransform != null ? playerTransform.position.z + 48f : mainCam.transform.position.z + 48f;
        planeObj.transform.position = new Vector3(0f, PlaneY, z);

        // Hide plane itself to avoid self-reflection recursion
        planeObj.SetActive(false);

        reflCam.CopyFrom(mainCam);
        reflCam.enabled = false;
        reflCam.allowHDR = false;
        reflCam.allowMSAA = false;
        reflCam.targetTexture = reflRT;
        reflCam.clearFlags = CameraClearFlags.Skybox;

        Vector3 cp = mainCam.transform.position;
        Vector3 reflectedPos = new Vector3(cp.x, PlaneY * 2f - cp.y, cp.z);
        Vector3 fwd = mainCam.transform.forward;
        Vector3 up = mainCam.transform.up;
        Vector3 reflFwd = new Vector3(fwd.x, -fwd.y, fwd.z);
        Vector3 reflUp = new Vector3(up.x, -up.y, up.z);

        reflCam.transform.position = reflectedPos;
        reflCam.transform.rotation = Quaternion.LookRotation(reflFwd, reflUp);
        reflCam.nearClipPlane = 0.3f;
        reflCam.farClipPlane = 160f;
        reflCam.Render();

        planeObj.SetActive(true);
    }

    private void OnDestroy()
    {
        if (reflRT != null)
        {
            reflRT.Release();
            Destroy(reflRT);
        }
        if (planeMat != null) Destroy(planeMat);
    }
}
