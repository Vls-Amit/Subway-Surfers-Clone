using UnityEngine;
using UnityEngine.Rendering.PostProcessing;

/// <summary>
/// Applies sleek WebGL-friendly cinematic Post-Processing v2:
/// ACES Filmic Tonemapping, Color Grading, Fast Bloom, Vignette, and FXAA.
/// </summary>
public class CinematicPostProcess : MonoBehaviour
{
    private void Start()
    {
        Camera cam = Camera.main;
        if (cam == null) return;

        var refs = Resources.Load<PostProcessRefs>("PostProcessRefs");
        if (refs == null || refs.resources == null || refs.profile == null)
            return;

        // Allow camera HDR + Motion Vectors so Neon Bloom, ACES & Motion Blur shine cleanly
        cam.allowHDR = true;
        cam.depthTextureMode |= DepthTextureMode.Depth | DepthTextureMode.MotionVectors;

        var layer = cam.GetComponent<PostProcessLayer>();
        if (layer == null)
            layer = cam.gameObject.AddComponent<PostProcessLayer>();

        layer.volumeTrigger = cam.transform;
        layer.volumeLayer = LayerMask.GetMask("Default");
        layer.antialiasingMode = PostProcessLayer.Antialiasing.FastApproximateAntialiasing;
        layer.fastApproximateAntialiasing.fastMode = true;
        layer.Init(refs.resources);

        var volume = cam.GetComponent<PostProcessVolume>();
        if (volume == null)
            volume = cam.gameObject.AddComponent<PostProcessVolume>();

        volume.isGlobal = true;
        volume.priority = 10f;
        volume.sharedProfile = refs.profile;
    }
}
