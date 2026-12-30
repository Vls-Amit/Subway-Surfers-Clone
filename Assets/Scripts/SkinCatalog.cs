using UnityEngine;

/// <summary>
/// Holds references to all character avatar skin materials (built automatically by WebGLBuilder).
/// </summary>
public class SkinCatalog : ScriptableObject
{
    public string[] names;
    public Material[] materials;
}
