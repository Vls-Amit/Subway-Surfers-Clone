using UnityEngine;
using UnityEngine.Rendering.PostProcessing;

/// <summary>
/// Holds the PostProcessResources asset reference so WebGL builds always include
/// Post-Processing v2 shaders (populated automatically by WebGLBuilder).
/// </summary>
public class PostProcessRefs : ScriptableObject
{
    public PostProcessResources resources;
    public PostProcessProfile profile;
    public Shader clearCoatShader;
    public Shader wetReflectionShader;
    public Shader godRayShader;
}
