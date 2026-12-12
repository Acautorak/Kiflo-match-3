using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Scrolls the neon city map (Kiflo/UI/NeonCityMap on this Image) so the city rolls by as you
/// advance: one map row further = one row of city further, and it follows the map's open-drift
/// so the streets move together with the nodes. Eases between positions instead of jumping.
/// Uses its own material instance so the shared material asset is never modified.
/// </summary>
[RequireComponent(typeof(Image))]
public class MapNeonBackdrop : MonoBehaviour
{
    [SerializeField] private ScrollRect scrollRect;
    [Tooltip("Canvas units between map rows - match MapScreenUI's Layer Spacing.")]
    [SerializeField] private float layerSpacing = 260f;
    [SerializeField] private float easeSpeed = 4f;

    private static readonly int ScrollId = Shader.PropertyToID("_Scroll");
    private Image image;
    private Material instance;
    private MapManager mapManager;
    private RectTransform canvasRect;
    private float shown;
    private bool initialised;

    private void Awake()
    {
        image = GetComponent<Image>();
        if (image.material != null && image.material.HasProperty(ScrollId))
        {
            instance = new Material(image.material) { name = image.material.name + " (runtime)" };
            image.material = instance;
        }
        var canvas = GetComponentInParent<Canvas>();
        if (canvas != null) canvasRect = (RectTransform)canvas.rootCanvas.transform;
    }

    private void OnDestroy()
    {
        if (instance != null) Destroy(instance);
    }

    private void LateUpdate()
    {
        if (instance == null) return;
        if (mapManager == null) mapManager = FindFirstObjectByType<MapManager>();

        float height = canvasRect != null ? Mathf.Max(1f, canvasRect.rect.height) : 1920f;
        int layer = mapManager != null && mapManager.CurrentNode != null ? mapManager.CurrentNode.layer : 0;

        // The map's content root drifts upward as the map opens; scroll the city with it.
        float drift = 0f;
        if (scrollRect != null && scrollRect.content != null)
        {
            drift = scrollRect.content.anchoredPosition.y;
            if (scrollRect.content.childCount > 0 && scrollRect.content.GetChild(0) is RectTransform root)
                drift += root.anchoredPosition.y;
        }

        float target = (layer * layerSpacing - drift) / height;
        if (!initialised) { shown = target; initialised = true; }
        shown = Mathf.Lerp(shown, target, 1f - Mathf.Exp(-easeSpeed * Time.unscaledDeltaTime));
        instance.SetFloat(ScrollId, shown);
    }
}
