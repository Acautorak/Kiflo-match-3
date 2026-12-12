using DG.Tweening;
using TMPro;
using UnityEngine;

/// <summary>
/// Slot-machine energy for a TextMeshPro text. Mix and match:
///  - Entrance: letters drop in one after another with a bouncy overshoot whenever the text is
///    switched on (and, optionally, whenever its content changes).
///  - Wave: letters bob gently up and down in a travelling wave, forever.
///  - Pulse: the whole text breathes (scale), e.g. on a button you want tapped.
///  - Pop On Change: a quick scale punch every time the text's content changes.
///
/// All real-time (unscaled), so it keeps moving while the game is paused or slowed for popups.
/// Letter effects rewrite the text's mesh each frame only while they're actually animating.
/// Kiflo > Make It Pop adds this to the game's titles, goal text and call-to-action buttons.
/// </summary>
[RequireComponent(typeof(TMP_Text))]
public class TextJuice : MonoBehaviour
{
    [Header("Entrance (letters drop in)")]
    [SerializeField] private bool entrance = true;
    [SerializeField] private bool replayEntranceOnChange = false;
    [Min(0.01f)] [SerializeField] private float letterDuration = 0.45f;
    [Min(0f)] [SerializeField] private float letterStagger = 0.035f;
    [Tooltip("How far each letter drops from, as a fraction of the font size.")]
    [SerializeField] private float dropHeight = 0.9f;

    [Header("Wave (letters bob)")]
    [SerializeField] private bool wave = false;
    [Tooltip("Height of the bob, as a fraction of the font size.")]
    [SerializeField] private float waveHeight = 0.06f;
    [SerializeField] private float waveSpeed = 3f;
    [SerializeField] private float waveSpacing = 0.45f;

    [Header("Pulse (whole text breathes)")]
    [SerializeField] private bool pulse = false;
    [SerializeField] private float pulseAmount = 0.06f;
    [SerializeField] private float pulseSpeed = 3.2f;

    [Header("Pop On Change")]
    [SerializeField] private bool popOnChange = false;
    [SerializeField] private float popStrength = 0.15f;
    [Min(0.05f)] [SerializeField] private float popDuration = 0.3f;

    private TMP_Text text;
    private string lastText;
    private float entranceStart = -999f;
    private bool meshDirty;
    private Vector3 baseScale = Vector3.one;

    private void Awake()
    {
        text = GetComponent<TMP_Text>();
        baseScale = transform.localScale;
    }

    private void OnEnable()
    {
        lastText = text.text;
        if (entrance) entranceStart = Time.unscaledTime;
    }

    private void OnDisable()
    {
        transform.DOKill(true);
        transform.localScale = baseScale;
        if (meshDirty && text != null) { text.ForceMeshUpdate(); meshDirty = false; }
    }

    private void LateUpdate()
    {
        float now = Time.unscaledTime;

        if (text.text != lastText)
        {
            lastText = text.text;
            if (entrance && replayEntranceOnChange) entranceStart = now;
            if (popOnChange) Pop();
        }

        if (pulse)
        {
            float s = 1f + Mathf.Sin(now * pulseSpeed) * pulseAmount;
            transform.localScale = baseScale * s;
        }

        float entranceLength = letterDuration + letterStagger * Mathf.Max(0, text.textInfo.characterCount);
        bool entering = entrance && now - entranceStart < entranceLength;
        if (!entering && !wave)
        {
            if (meshDirty) { text.ForceMeshUpdate(); meshDirty = false; }
            return;
        }

        AnimateLetters(now, entering);
    }

    private void Pop()
    {
        if (pulse) return; // pulse owns the scale
        transform.DOKill(true);
        transform.localScale = baseScale;
        transform.DOPunchScale(baseScale * popStrength, popDuration, 6, 0.5f).SetUpdate(true);
    }

    private void AnimateLetters(float now, bool entering)
    {
        text.ForceMeshUpdate();
        var info = text.textInfo;
        if (info.characterCount == 0) return;
        float size = text.fontSize;

        int visibleIndex = 0;
        for (int i = 0; i < info.characterCount; i++)
        {
            var ch = info.characterInfo[i];
            if (!ch.isVisible) continue;

            int mi = ch.materialReferenceIndex;
            int vi = ch.vertexIndex;
            var verts = info.meshInfo[mi].vertices;
            var colors = info.meshInfo[mi].colors32;

            Vector3 center = (verts[vi] + verts[vi + 2]) * 0.5f;
            float yOffset = 0f;
            float scale = 1f;
            float alpha = 1f;

            if (entering)
            {
                float t = Mathf.Clamp01((now - entranceStart - visibleIndex * letterStagger) / letterDuration);
                float eased = EaseOutBack(t);
                yOffset += (1f - eased) * dropHeight * size;
                scale = Mathf.LerpUnclamped(0.4f, 1f, eased);
                alpha = Mathf.Clamp01(t * 3f);
            }
            if (wave)
                yOffset += Mathf.Sin(now * waveSpeed - visibleIndex * waveSpacing) * waveHeight * size;

            for (int v = 0; v < 4; v++)
            {
                verts[vi + v] = center + (verts[vi + v] - center) * scale + new Vector3(0f, yOffset, 0f);
                var c = colors[vi + v];
                c.a = (byte)(c.a * alpha);
                colors[vi + v] = c;
            }
            visibleIndex++;
        }

        for (int i = 0; i < info.meshInfo.Length; i++)
        {
            var mesh = info.meshInfo[i].mesh;
            if (mesh == null) continue;
            mesh.vertices = info.meshInfo[i].vertices;
            mesh.colors32 = info.meshInfo[i].colors32;
            text.UpdateGeometry(mesh, i);
        }
        meshDirty = true;
    }

    private static float EaseOutBack(float t)
    {
        const float c1 = 1.70158f, c3 = c1 + 1f;
        float x = t - 1f;
        return 1f + c3 * x * x * x + c1 * x * x;
    }
}
