using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Neon tube glow that breathes and now and then flickers (on an Image using the neon_edge sprite).
/// Alternates hot pink / cyan by its parent's position in a list, so neighbouring shop cards differ.
/// </summary>
[RequireComponent(typeof(Image))]
public class NeonPulse : MonoBehaviour
{
    [SerializeField] private Color colorA = new Color(1f, 0.25f, 0.75f);
    [SerializeField] private Color colorB = new Color(0.2f, 0.9f, 1f);
    [Tooltip("Alternate A/B by the parent's sibling index (for list items). Off = always A.")]
    [SerializeField] private bool alternateByParentIndex = true;
    [SerializeField, Range(0f, 1f)] private float intensity = 0.9f;
    [SerializeField] private float pulseSpeed = 1.4f;
    [SerializeField] private Vector2 flickerEvery = new Vector2(4f, 9f);

    private Image img;
    private Color baseColor;
    private float phase, nextFlicker, flickerT = -1f;

    private void Awake() => img = GetComponent<Image>();

    /// <summary>Locks the glow to one color (e.g. a powerup family color), turning off the A/B
    /// alternation. Safe to call before or after OnEnable.</summary>
    public void SetColor(Color color)
    {
        color.a = 1f;
        colorA = color;
        alternateByParentIndex = false;
        baseColor = color;
    }

    private void OnEnable()
    {
        bool b = alternateByParentIndex && transform.parent != null && transform.parent.GetSiblingIndex() % 2 == 1;
        baseColor = b ? colorB : colorA;
        phase = Random.value * 10f;
        nextFlicker = Time.unscaledTime + Random.Range(flickerEvery.x, flickerEvery.y);
    }

    private void Update()
    {
        float t = Time.unscaledTime;
        float a = intensity * (0.75f + 0.25f * Mathf.Sin((t + phase) * pulseSpeed * Mathf.PI * 2f));
        if (flickerT < 0f && t >= nextFlicker) flickerT = 0f;
        if (flickerT >= 0f)
        {
            flickerT += Time.unscaledDeltaTime;
            a *= flickerT < 0.04f ? 0.3f : flickerT < 0.08f ? 1f : flickerT < 0.13f ? 0.45f : 1f;
            if (flickerT > 0.2f) { flickerT = -1f; nextFlicker = t + Random.Range(flickerEvery.x, flickerEvery.y); }
        }
        var c = baseColor; c.a = a;
        img.color = c;
    }
}
