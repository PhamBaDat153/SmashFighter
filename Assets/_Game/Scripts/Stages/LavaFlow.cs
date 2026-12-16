using UnityEngine;

// Scrolls a lava texture without instantiating a separate material for every renderer.
public class LavaFlow : MonoBehaviour
{
    public Vector2 scrollSpeed = new Vector2(0f, -0.12f);

    static readonly int BaseMapSt = Shader.PropertyToID("_BaseMap_ST");
    static readonly int EmissionMapSt = Shader.PropertyToID("_EmissionMap_ST");

    Renderer targetRenderer;
    MaterialPropertyBlock properties;
    Vector2 baseScale = Vector2.one;
    Vector2 emissionScale = Vector2.one;
    Vector2 offset;

    void Awake()
    {
        targetRenderer = GetComponent<Renderer>();
        if (!targetRenderer) return;
        var mat = targetRenderer.sharedMaterial;
        if (!mat) return;
        if (mat.HasProperty("_BaseMap"))
        {
            baseScale = mat.GetTextureScale("_BaseMap");
            offset = mat.GetTextureOffset("_BaseMap");
        }
        if (mat.HasProperty("_EmissionMap")) emissionScale = mat.GetTextureScale("_EmissionMap");
        properties = new MaterialPropertyBlock();
    }

    void Update()
    {
        if (!targetRenderer) return;
        offset += scrollSpeed * Time.deltaTime;
        offset.x = Mathf.Repeat(offset.x, 1f);
        offset.y = Mathf.Repeat(offset.y, 1f);
        targetRenderer.GetPropertyBlock(properties);
        properties.SetVector(BaseMapSt, new Vector4(baseScale.x, baseScale.y, offset.x, offset.y));
        properties.SetVector(EmissionMapSt, new Vector4(emissionScale.x, emissionScale.y, offset.x, offset.y));
        targetRenderer.SetPropertyBlock(properties);
    }
}
