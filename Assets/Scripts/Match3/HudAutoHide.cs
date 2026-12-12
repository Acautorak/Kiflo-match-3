using UnityEngine;

/// <summary>
/// Moves a HUD area out of the way while any of the listed panels is showing (feature intros, the
/// Free Spins bar, the map, the shop, Game Over...), and brings it back when they're all gone - so
/// feature-mode UI never sits on top of, or peeks out from under, the HUD. It fades and slides off
/// towards its screen edge (slideOffset), then slides back in with a soft ease.
///
/// The panels are only watched, never changed: whatever already shows/hides them keeps doing so.
/// Put it on a HUD container (HUD_Top / HUD_Bottom). Kiflo > Arrange UI adds and fills it.
/// </summary>
[RequireComponent(typeof(CanvasGroup))]
public class HudAutoHide : MonoBehaviour
{
    [Tooltip("While any of these is active in the hierarchy, this HUD area hides.")]
    [SerializeField] private GameObject[] hideWhileActive = System.Array.Empty<GameObject>();
    [Tooltip("Where the area slides to while hidden (canvas units) - up for the top HUD, down for the bottom.")]
    [SerializeField] private Vector2 slideOffset = new Vector2(0f, 60f);
    [Tooltip("Seconds to hide.")]
    [Min(0.01f)] [SerializeField] private float hideTime = 0.18f;
    [Tooltip("Seconds to come back.")]
    [Min(0.01f)] [SerializeField] private float showTime = 0.35f;

    private CanvasGroup group;
    private RectTransform rt;
    private Vector2 restPos;
    private float shown = 1f; // 1 = fully visible, 0 = fully hidden

    private void Awake()
    {
        group = GetComponent<CanvasGroup>();
        rt = (RectTransform)transform;
        restPos = rt.anchoredPosition;
        group.blocksRaycasts = false; // the HUD never needs clicks; never block the board or panels
        group.interactable = false;
        shown = IsCovered() ? 0f : 1f;
        Apply();
    }

    private void OnDisable()
    {
        if (rt != null) rt.anchoredPosition = restPos;
    }

    private void LateUpdate()
    {
        float target = IsCovered() ? 0f : 1f;
        if (Mathf.Approximately(shown, target)) return;
        float speed = 1f / (target > shown ? showTime : hideTime);
        shown = Mathf.MoveTowards(shown, target, Time.unscaledDeltaTime * speed);
        Apply();
    }

    private void Apply()
    {
        // Ease-out cubic on the way in, ease-in on the way out (same curve, mirrored).
        float k = 1f - Mathf.Pow(1f - shown, 3f);
        group.alpha = k;
        rt.anchoredPosition = restPos + slideOffset * (1f - k);
    }

    private bool IsCovered()
    {
        foreach (var go in hideWhileActive)
            if (go != null && go.activeInHierarchy) return true;
        return false;
    }
}
