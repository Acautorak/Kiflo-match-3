using System;
using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;

/// <summary>
/// Enter/exit animation for a UI panel. Add it to any panel and:
///  - ENTER plays automatically whenever the panel is switched on (OnEnable).
///  - EXIT plays when the panel is hidden through UIAnim.SetActive(panel, false) / UIAnim.Hide(panel):
///    the panel stays on until the animation finishes, then switches off. A plain
///    panel.SetActive(false) still hides it instantly (used for start-up hides).
///
/// Uses unscaled time, so it animates while the game is paused or in popup slow-mo.
/// Clicks are blocked while the panel is animating out, so nothing can be pressed twice.
///
/// Styles:
///  - Overlay:         background fades in, then each direct child rises into place one after
///                     another (titles, buttons, rows). For full-screen panels.
///  - Pop:             fades in while scaling up with a little overshoot. For cards/popups.
///  - SlideFromTop:    slides down from above while fading in. For top banners.
///  - SlideFromBottom: slides up from below while fading in. For bottom bars.
///  - Fade:            plain fade.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(RectTransform))]
public class UIPanelTween : MonoBehaviour
{
    public enum Style { Overlay, Pop, SlideFromTop, SlideFromBottom, Fade }

    [SerializeField] private Style style = Style.Overlay;
    [Min(0.01f)] [SerializeField] private float enterDuration = 0.32f;
    [Min(0.01f)] [SerializeField] private float exitDuration = 0.18f;

    [Header("Overlay")]
    [Tooltip("Delay between each child starting its rise.")]
    [Min(0f)] [SerializeField] private float childStagger = 0.06f;
    [Tooltip("How far (canvas units) each child rises from.")]
    [SerializeField] private float childRise = 60f;

    [Header("Slide")]
    [SerializeField] private float slideDistance = 220f;

    [Header("Pop")]
    [Range(0.5f, 1f)] [SerializeField] private float popFromScale = 0.88f;

    private struct Child
    {
        public RectTransform rt;
        public CanvasGroup group; // null when the child already had its own CanvasGroup (left alone)
        public Vector2 restPos;
    }

    private RectTransform rt;
    private CanvasGroup group;
    private Sequence seq;
    private bool exiting;
    private Vector2 restPos;
    private readonly List<Child> children = new List<Child>();
    private readonly HashSet<CanvasGroup> addedGroups = new HashSet<CanvasGroup>();

    public bool IsExiting => exiting;

    private void Awake()
    {
        rt = (RectTransform)transform;
        group = GetComponent<CanvasGroup>();
        if (group == null) group = gameObject.AddComponent<CanvasGroup>();
    }

    private void OnEnable()
    {
        if (!Application.isPlaying) return;
        PlayEnter();
    }

    private void OnDisable()
    {
        seq?.Kill();
        seq = null;
        exiting = false;
        RestoreRest();
    }

    /// <summary>Plays the enter animation (also cancels an exit that's in progress).</summary>
    public void PlayEnter()
    {
        if (rt == null) Awake();
        bool interrupted = seq != null;
        seq?.Kill();
        if (!interrupted) CaptureRest(); // mid-animation positions aren't the real resting ones
        exiting = false;
        group.blocksRaycasts = true;

        float d = enterDuration;
        var s = DOTween.Sequence().SetUpdate(true);

        switch (style)
        {
            case Style.Overlay:
                group.alpha = 0f;
                s.Insert(0f, Fade(group, 0f, 1f, d * 0.6f, Ease.OutQuad));
                for (int i = 0; i < children.Count; i++)
                {
                    var c = children[i];
                    if (c.rt == null) continue;
                    c.rt.anchoredPosition = c.restPos - new Vector2(0f, childRise);
                    if (c.group != null) c.group.alpha = 0f;
                    float at = 0.05f + i * childStagger;
                    s.Insert(at, Move(c.rt, c.restPos - new Vector2(0f, childRise), c.restPos, d, Ease.OutBack));
                    if (c.group != null) s.Insert(at, Fade(c.group, 0f, 1f, d * 0.7f, Ease.OutQuad));
                }
                break;

            case Style.Pop:
                group.alpha = 0f;
                rt.localScale = Vector3.one * popFromScale;
                s.Insert(0f, Fade(group, 0f, 1f, d * 0.6f, Ease.OutQuad));
                s.Insert(0f, Scale(rt, popFromScale, 1f, d, Ease.OutBack));
                break;

            case Style.SlideFromTop:
            case Style.SlideFromBottom:
                var from = restPos + new Vector2(0f, style == Style.SlideFromTop ? slideDistance : -slideDistance);
                rt.anchoredPosition = from;
                group.alpha = 0f;
                s.Insert(0f, Move(rt, from, restPos, d, Ease.OutCubic));
                s.Insert(0f, Fade(group, 0f, 1f, d * 0.7f, Ease.OutQuad));
                break;

            default:
                group.alpha = 0f;
                s.Insert(0f, Fade(group, 0f, 1f, d, Ease.OutQuad));
                break;
        }

        s.OnComplete(() => { seq = null; RestoreRest(); });
        seq = s;
    }

    /// <summary>Plays the exit animation, then calls onDone (UIAnim switches the panel off there).</summary>
    public void PlayExit(Action onDone)
    {
        if (rt == null) Awake();
        if (seq == null) CaptureRest();
        seq?.Kill();
        exiting = true;
        group.blocksRaycasts = false;

        float d = exitDuration;
        float a0 = group.alpha;
        var s = DOTween.Sequence().SetUpdate(true);

        switch (style)
        {
            case Style.Overlay:
                s.Insert(0f, Fade(group, a0, 0f, d, Ease.InQuad));
                foreach (var c in children)
                    if (c.rt != null)
                        s.Insert(0f, Move(c.rt, c.rt.anchoredPosition, c.restPos - new Vector2(0f, childRise * 0.4f), d, Ease.InQuad));
                break;

            case Style.Pop:
                s.Insert(0f, Fade(group, a0, 0f, d, Ease.InQuad));
                s.Insert(0f, Scale(rt, rt.localScale.x, 0.94f, d, Ease.InQuad));
                break;

            case Style.SlideFromTop:
            case Style.SlideFromBottom:
                var to = restPos + new Vector2(0f, (style == Style.SlideFromTop ? slideDistance : -slideDistance) * 0.6f);
                s.Insert(0f, Move(rt, rt.anchoredPosition, to, d, Ease.InCubic));
                s.Insert(0f, Fade(group, a0, 0f, d, Ease.InQuad));
                break;

            default:
                s.Insert(0f, Fade(group, a0, 0f, d, Ease.InQuad));
                break;
        }

        s.OnComplete(() =>
        {
            seq = null;
            exiting = false;
            onDone?.Invoke(); // usually SetActive(false) -> OnDisable puts everything back at rest
        });
        seq = s;
    }

    private void CaptureRest()
    {
        restPos = rt.anchoredPosition;
        children.Clear();
        if (style != Style.Overlay) return;

        foreach (Transform t in transform)
        {
            var crt = t as RectTransform;
            if (crt == null || !t.gameObject.activeSelf) continue;
            var cg = t.GetComponent<CanvasGroup>();
            if (cg == null)
            {
                cg = t.gameObject.AddComponent<CanvasGroup>();
                addedGroups.Add(cg);
            }
            else if (!addedGroups.Contains(cg))
            {
                cg = null; // someone else's CanvasGroup - only move this child, don't touch its alpha
            }
            children.Add(new Child { rt = crt, group = cg, restPos = crt.anchoredPosition });
        }
    }

    private void RestoreRest()
    {
        if (rt == null) return;
        if (group != null)
        {
            group.alpha = 1f;
            group.blocksRaycasts = true;
        }
        rt.localScale = Vector3.one;
        if (style == Style.SlideFromTop || style == Style.SlideFromBottom) rt.anchoredPosition = restPos;
        foreach (var c in children)
        {
            if (c.rt == null) continue;
            c.rt.anchoredPosition = c.restPos;
            if (c.group != null) c.group.alpha = 1f;
        }
    }

    // DOVirtual-based helpers - no dependency on DOTween's optional UI module.
    private static Tween Fade(CanvasGroup g, float from, float to, float d, Ease ease) =>
        DOVirtual.Float(from, to, d, v => { if (g != null) g.alpha = v; }).SetEase(ease);

    private static Tween Move(RectTransform t, Vector2 from, Vector2 to, float d, Ease ease) =>
        DOVirtual.Float(0f, 1f, d, k => { if (t != null) t.anchoredPosition = Vector2.LerpUnclamped(from, to, k); }).SetEase(ease);

    private static Tween Scale(RectTransform t, float from, float to, float d, Ease ease) =>
        DOVirtual.Float(from, to, d, v => { if (t != null) t.localScale = Vector3.one * v; }).SetEase(ease);
}

/// <summary>
/// Use instead of GameObject.SetActive for panels that should animate in and out. If the object has
/// a UIPanelTween, hiding plays its exit first; otherwise this is exactly SetActive.
/// </summary>
public static class UIAnim
{
    /// <param name="onDone">Called once the object is actually shown / hidden (after the exit animation).</param>
    public static void SetActive(GameObject go, bool active, Action onDone = null)
    {
        if (go == null) { onDone?.Invoke(); return; }

        var tween = go.GetComponent<UIPanelTween>();
        if (tween == null || !Application.isPlaying)
        {
            go.SetActive(active);
            onDone?.Invoke();
            return;
        }

        if (active)
        {
            if (!go.activeSelf) go.SetActive(true);      // OnEnable plays the enter animation
            else if (tween.IsExiting) tween.PlayEnter(); // re-shown mid-exit: turn around
            onDone?.Invoke();
            return;
        }

        if (!go.activeInHierarchy)
        {
            go.SetActive(false);
            onDone?.Invoke();
            return;
        }
        tween.PlayExit(() =>
        {
            if (go != null) go.SetActive(false);
            onDone?.Invoke();
        });
    }

    public static void Show(GameObject go) => SetActive(go, true);
    public static void Hide(GameObject go, Action onHidden = null) => SetActive(go, false, onHidden);
}
