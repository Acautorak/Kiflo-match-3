using System.Collections;
using System.Collections.Generic;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Slot-style juice for the powerup procs, layered on top of their existing visualizers
/// (ChainLightning / Meteor / Magnet / Vacuum / TensionSpin visualizers keep drawing their bolt,
/// rock, streak, UFO and strip - this adds the glow, sparks, rings, shake and a callout):
///
/// - Chain Lightning: charge-up burst at the origin, plasma beads and sparks along every hop,
///   a crackling hit on each target, a big finale on the last hop.
/// - Meteor Shower: a trail of embers behind the rock, then a fiery explosion with a double
///   shockwave and a hard screen shake.
/// - Magnet Pulse: a glowing magnetic streak along each pulled tile's flight, a pop where it lands.
/// - UFO (Vacuum): green tractor-beam sparkles spiralling into each tile it sucks up, a trail as it
///   moves, a burst as it leaves.
/// - Tension Spin: gold sparkles racing along the spinning row/column, then a gold blast across it.
/// - Ignite: a flame burst with embers rising off the tile.
/// - Combine: sparks converging into the surviving tile, then a gold pop.
/// The bigger procs also get a callout ("CHAIN LIGHTNING!", "METEOR SHOWER!"...) that slams in
/// over the board in the gold title style. Everything runs on unscaled time.
/// </summary>
public partial class MatchFX
{
    [Header("Powerup procs")]
    [SerializeField] private bool powerupCallouts = true;
    [SerializeField] private Color lightningColor = new Color(0.55f, 0.85f, 1f);
    [SerializeField] private Color fireColor = new Color(1f, 0.5f, 0.12f);
    [SerializeField] private Color magnetColor = new Color(0.9f, 0.4f, 1f);
    [SerializeField] private Color ufoColor = new Color(0.4f, 1f, 0.55f);
    [SerializeField] private string chainLightningText = "CHAIN LIGHTNING!";
    [SerializeField] private string meteorText = "METEOR SHOWER!";
    [SerializeField] private string magnetText = "MAGNET!";
    [SerializeField] private string ufoText = "UFO ATTACK!";
    [SerializeField] private string tensionSpinText = "TENSION SPIN!";
    [Tooltip("Where callouts slam in, as a fraction of the screen height (0 = bottom).")]
    [Range(0f, 1f)] [SerializeField] private float calloutHeight = 0.62f;

    private RectTransform calloutLayer;
    private Material calloutMaterial;
    private TMP_FontAsset calloutFont;
    private bool calloutLookedUp;
    private readonly Queue<(string text, Color color)> calloutQueue = new Queue<(string, Color)>();
    private bool calloutBusy;
    private readonly Dictionary<string, float> calloutLastShown = new Dictionary<string, float>();
    [Tooltip("The same callout won't show again within this many seconds (frequent procs stay calm).")]
    [Min(0f)] [SerializeField] private float calloutCooldown = 4f;

    // ------------------------------------------------------------------ wiring

    private void EnablePowerupFX()
    {
        EventBus.Subscribe<ChainLightningStartedEvent>(OnLightningStarted);
        EventBus.Subscribe<ChainLightningArcEvent>(OnLightningArc);
        EventBus.Subscribe<MeteorShowerStartedEvent>(OnMeteorStarted);
        EventBus.Subscribe<MeteorShowerImpactEvent>(OnMeteorImpact);
        EventBus.Subscribe<MagnetPulseStartedEvent>(OnMagnetStarted);
        EventBus.Subscribe<MagnetPulseFlightEvent>(OnMagnetFlight);
        EventBus.Subscribe<VacuumStartedEvent>(OnUfoStarted);
        EventBus.Subscribe<VacuumMoveEvent>(OnUfoMove);
        EventBus.Subscribe<VacuumSuckEvent>(OnUfoSuck);
        EventBus.Subscribe<VacuumFinishedEvent>(OnUfoFinished);
        EventBus.Subscribe<TensionSpinStartedEvent>(OnTensionStarted);
        EventBus.Subscribe<TensionSpinLandedEvent>(OnTensionLanded);
        EventBus.Subscribe<TileIgnitedEvent>(OnIgnited);
        EventBus.Subscribe<CombineTriggeredEvent>(OnCombine);
    }

    private void DisablePowerupFX()
    {
        EventBus.Unsubscribe<ChainLightningStartedEvent>(OnLightningStarted);
        EventBus.Unsubscribe<ChainLightningArcEvent>(OnLightningArc);
        EventBus.Unsubscribe<MeteorShowerStartedEvent>(OnMeteorStarted);
        EventBus.Unsubscribe<MeteorShowerImpactEvent>(OnMeteorImpact);
        EventBus.Unsubscribe<MagnetPulseStartedEvent>(OnMagnetStarted);
        EventBus.Unsubscribe<MagnetPulseFlightEvent>(OnMagnetFlight);
        EventBus.Unsubscribe<VacuumStartedEvent>(OnUfoStarted);
        EventBus.Unsubscribe<VacuumMoveEvent>(OnUfoMove);
        EventBus.Unsubscribe<VacuumSuckEvent>(OnUfoSuck);
        EventBus.Unsubscribe<VacuumFinishedEvent>(OnUfoFinished);
        EventBus.Unsubscribe<TensionSpinStartedEvent>(OnTensionStarted);
        EventBus.Unsubscribe<TensionSpinLandedEvent>(OnTensionLanded);
        EventBus.Unsubscribe<TileIgnitedEvent>(OnIgnited);
        EventBus.Unsubscribe<CombineTriggeredEvent>(OnCombine);
        calloutQueue.Clear();
        calloutBusy = false;
    }

    // ------------------------------------------------------------------ Chain Lightning

    private void OnLightningStarted(ChainLightningStartedEvent evt)
    {
        var p = Cell(evt.Origin);
        Emit(glow, p, 2, Color.Lerp(lightningColor, Color.white, 0.4f), 0f, 0f, 1.6f, 2.2f, 0.3f, 0.4f);
        Emit(rings, p, 1, lightningColor, 0f, 0f, 1.6f, 1.6f, 0.35f, 0.35f);
        Emit(sparks, p, 14, Color.white, 2f, 5f, 0.12f, 0.24f, 0.25f, 0.45f);
        Callout(chainLightningText, lightningColor);
    }

    private void OnLightningArc(ChainLightningArcEvent evt)
    {
        Vector3 a = evt.FromWorld, b = evt.ToWorld;
        bool last = evt.HopIndex >= evt.TotalPlannedHits - 1;

        // Plasma beads along the bolt (the visualizer's line stays as the core).
        int beads = Mathf.Max(3, Mathf.RoundToInt(Vector3.Distance(a, b) * 3f));
        for (int i = 0; i <= beads; i++)
        {
            var p = Vector3.Lerp(a, b, i / (float)beads) + (Vector3)(Random.insideUnitCircle * 0.12f);
            Emit(glow, p, 1, lightningColor, 0f, 0.3f, 0.35f, 0.55f, 0.12f, 0.2f);
            if (Random.value < 0.5f) Emit(sparks, p, 1, Color.white, 1f, 3f, 0.08f, 0.16f, 0.15f, 0.3f);
        }

        // Crackling hit on the target.
        Emit(glow, b, 1, Color.white, 0f, 0f, 1.2f, 1.4f, 0.2f, 0.25f);
        Emit(rings, b, 1, lightningColor, 0f, 0f, last ? 2.2f : 1.2f, last ? 2.2f : 1.2f, 0.3f, 0.3f);
        Emit(sparks, b, last ? 22 : 10, lightningColor, 2f, last ? 6f : 4f, 0.1f, 0.22f, 0.25f, 0.5f);
        Shake(last ? 0.22f : 0.08f, last ? 0.14f : 0.05f);
    }

    // ------------------------------------------------------------------ Meteor Shower

    private void OnMeteorStarted(MeteorShowerStartedEvent evt)
    {
        Callout(meteorText, fireColor);
        StartCoroutine(Trail(evt.FromWorld, evt.ToWorld, evt.FlightDuration, (p, k) =>
        {
            Emit(glow, p, 1, Color.Lerp(new Color(1f, 0.85f, 0.4f), fireColor, k), 0f, 0.2f, 0.5f, 0.8f, 0.2f, 0.35f);
            EmitOne(sparks, p, Random.value < 0.5f ? fireColor : new Color(1f, 0.85f, 0.4f), 0.5f, 1.5f, 0.1f, 0.2f, 0.3f, 0.6f, new Vector2(0f, 0.6f));
        }));
    }

    private void OnMeteorImpact(MeteorShowerImpactEvent evt)
    {
        var p = evt.Position;
        Emit(glow, p, 2, new Color(1f, 0.85f, 0.45f), 0f, 0f, 2.4f, 3f, 0.3f, 0.45f);
        Emit(rings, p, 1, fireColor, 0f, 0f, 2.8f, 2.8f, 0.4f, 0.4f);
        Emit(rings, p, 1, new Color(1f, 0.85f, 0.4f), 0f, 0f, 1.6f, 1.6f, 0.3f, 0.3f);
        Emit(sparks, p, 34, fireColor, 3f, 8f, 0.12f, 0.3f, 0.4f, 0.8f, new Vector2(0f, 0.5f));
        Emit(sparks, p, 12, Color.white, 2f, 5f, 0.1f, 0.2f, 0.3f, 0.5f);
        Shake(0.3f, 0.22f);
    }

    // ------------------------------------------------------------------ Magnet Pulse

    private void OnMagnetStarted(MagnetPulseStartedEvent evt) => Callout(magnetText, magnetColor);

    private void OnMagnetFlight(MagnetPulseFlightEvent evt)
    {
        var to = evt.ToWorld;
        StartCoroutine(Trail(evt.FromWorld, to, evt.Duration, (p, k) =>
        {
            Emit(glow, p, 1, magnetColor, 0f, 0.1f, 0.45f, 0.6f, 0.15f, 0.25f);
            if (Random.value < 0.4f) Emit(sparks, p, 1, Color.white, 0.5f, 1.5f, 0.08f, 0.14f, 0.2f, 0.35f);
        }, () =>
        {
            Emit(rings, to, 1, magnetColor, 0f, 0f, 1.3f, 1.3f, 0.3f, 0.3f);
            Emit(sparks, to, 10, magnetColor, 1.5f, 3.5f, 0.1f, 0.2f, 0.3f, 0.5f);
        }));
    }

    // ------------------------------------------------------------------ UFO (Vacuum)

    private void OnUfoStarted(VacuumStartedEvent evt)
    {
        Callout(ufoText, ufoColor);
        Emit(glow, evt.EntryWorld, 1, ufoColor, 0f, 0f, 1.6f, 1.8f, 0.3f, 0.3f);
        Emit(sparks, evt.EntryWorld, 10, ufoColor, 1f, 3f, 0.1f, 0.2f, 0.3f, 0.5f);
    }

    private void OnUfoMove(VacuumMoveEvent evt) =>
        StartCoroutine(Trail(evt.FromWorld, evt.ToWorld, evt.Duration, (p, k) =>
            Emit(glow, p, 1, ufoColor * 0.8f, 0f, 0.1f, 0.35f, 0.5f, 0.15f, 0.25f)));

    private void OnUfoSuck(VacuumSuckEvent evt)
    {
        var p = evt.TileWorld;
        Emit(rings, p, 1, ufoColor, 0f, 0f, 1.1f, 1.1f, 0.3f, 0.3f);
        // Tractor beam: sparkles start around the tile and spiral in.
        int n = Mathf.Max(1, Mathf.RoundToInt(12 * density));
        for (int i = 0; i < n; i++)
        {
            float a = Random.Range(0f, Mathf.PI * 2f);
            var dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            float r = Random.Range(0.7f, 1.1f);
            var tangent = new Vector2(-dir.y, dir.x);
            float life = Mathf.Max(0.15f, evt.Duration);
            sparks.Emit(new ParticleSystem.EmitParams
            {
                position = p + (Vector3)(dir * r),
                velocity = (Vector3)((-dir * r / life) + tangent * 1.2f),
                startColor = Random.value < 0.6f ? ufoColor : Color.white,
                startSize = Random.Range(0.1f, 0.2f),
                startLifetime = life,
                rotation = Random.Range(0f, 360f),
                angularVelocity = Random.Range(-300f, 300f)
            }, 1);
        }
    }

    private void OnUfoFinished(VacuumFinishedEvent evt)
    {
        Emit(glow, evt.FromWorld, 1, ufoColor, 0f, 0f, 1.4f, 1.6f, 0.25f, 0.3f);
        Emit(sparks, evt.FromWorld, 16, ufoColor, 2f, 5f, 0.1f, 0.22f, 0.3f, 0.55f);
        Shake(0.12f, 0.06f);
    }

    // ------------------------------------------------------------------ Tension Spin

    private void OnTensionStarted(TensionSpinStartedEvent evt)
    {
        Callout(tensionSpinText, Gold);
        StartCoroutine(TensionSparkle(evt.FromWorld, evt.ToWorld, evt.Duration));
    }

    private IEnumerator TensionSparkle(Vector3 a, Vector3 b, float duration)
    {
        float end = Time.unscaledTime + Mathf.Max(0.1f, duration);
        while (Time.unscaledTime < end)
        {
            var p = Vector3.Lerp(a, b, Random.value);
            Emit(sparks, p, 1, Random.value < 0.7f ? Gold : Color.white, 0.5f, 2f, 0.12f, 0.24f, 0.3f, 0.5f);
            Emit(glow, p, 1, Gold * 0.9f, 0f, 0f, 0.4f, 0.6f, 0.15f, 0.25f);
            yield return new WaitForSecondsRealtime(0.035f);
        }
    }

    private void OnTensionLanded(TensionSpinLandedEvent evt)
    {
        if (board == null) return;
        int len = evt.IsColumn ? board.Height : board.Width;
        for (int i = 0; i < len; i++)
        {
            var cell = evt.IsColumn ? new Vector2Int(evt.Index, i) : new Vector2Int(i, evt.Index);
            if (!board.PlayArea.Contains(cell)) continue;
            var p = Cell(cell);
            Emit(glow, p, 1, Gold, 0f, 0f, 0.9f, 1.1f, 0.25f, 0.3f);
            Emit(sparks, p, 4, Gold, 1.5f, 4f, 0.1f, 0.22f, 0.3f, 0.55f);
        }
        Shake(0.15f, 0.08f);
    }

    // ------------------------------------------------------------------ Ignite / Combine

    private void OnIgnited(TileIgnitedEvent evt)
    {
        var p = Cell(evt.Position);
        Emit(glow, p, 1, fireColor, 0f, 0f, 1.2f, 1.4f, 0.25f, 0.3f);
        Emit(rings, p, 1, fireColor, 0f, 0f, 1f, 1f, 0.25f, 0.25f);
        Emit(sparks, p, 12, Random.value < 0.5f ? fireColor : new Color(1f, 0.85f, 0.4f), 1f, 3f, 0.1f, 0.2f, 0.4f, 0.8f, new Vector2(0f, 1.2f));
    }

    private void OnCombine(CombineTriggeredEvent evt)
    {
        var p = Cell(evt.SurvivorPosition);
        int n = Mathf.Max(1, Mathf.RoundToInt((8 + evt.CellsCombined * 2) * density));
        for (int i = 0; i < n; i++)
        {
            float a = Random.Range(0f, Mathf.PI * 2f);
            var dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            float r = Random.Range(1f, 1.8f), life = 0.3f;
            sparks.Emit(new ParticleSystem.EmitParams
            {
                position = p + (Vector3)(dir * r),
                velocity = (Vector3)(-dir * r / life),
                startColor = Random.value < 0.7f ? Gold : Color.white,
                startSize = Random.Range(0.12f, 0.24f),
                startLifetime = life,
                rotation = Random.Range(0f, 360f),
                angularVelocity = Random.Range(-300f, 300f)
            }, 1);
        }
        StartCoroutine(Delayed(0.28f, () =>
        {
            Emit(glow, p, 1, Gold, 0f, 0f, 1.6f, 1.9f, 0.3f, 0.35f);
            Emit(rings, p, 1, Gold, 0f, 0f, 1.4f + evt.CellsCombined * 0.1f, 1.4f + evt.CellsCombined * 0.1f, 0.35f, 0.35f);
            Emit(sparks, p, 14, Gold, 2f, 4.5f, 0.12f, 0.24f, 0.3f, 0.55f);
        }));
    }

    // ------------------------------------------------------------------ helpers

    /// <summary>Calls `each(position, 0..1)` along a straight a->b path over `duration`, then `done`.</summary>
    private IEnumerator Trail(Vector3 a, Vector3 b, float duration, System.Action<Vector3, float> each, System.Action done = null)
    {
        float t = 0f, d = Mathf.Max(0.05f, duration);
        while (t < d)
        {
            float k = t / d;
            each(Vector3.Lerp(a, b, k), k);
            yield return new WaitForSecondsRealtime(0.025f);
            t += Mathf.Max(0.025f, Time.unscaledDeltaTime);
        }
        done?.Invoke();
    }

    private IEnumerator Delayed(float seconds, System.Action action)
    {
        yield return new WaitForSecondsRealtime(seconds);
        action?.Invoke();
    }

    // ------------------------------------------------------------------ callouts

    private void Callout(string text, Color color)
    {
        if (!powerupCallouts || string.IsNullOrEmpty(text)) return;
        if (calloutQueue.Count >= 2) return; // a storm of procs: don't pile up a backlog
        if (calloutLastShown.TryGetValue(text, out float last) && Time.unscaledTime - last < calloutCooldown) return;
        calloutLastShown[text] = Time.unscaledTime;
        calloutQueue.Enqueue((text, color));
        if (!calloutBusy) StartCoroutine(RunCallouts());
    }

    private IEnumerator RunCallouts()
    {
        calloutBusy = true;
        while (calloutQueue.Count > 0)
        {
            var (text, color) = calloutQueue.Dequeue();
            if (EnsureCalloutLayer()) yield return CalloutSlam(text, color);
        }
        calloutBusy = false;
    }

    private IEnumerator CalloutSlam(string text, Color color)
    {
        var go = new GameObject("Callout", typeof(RectTransform)) { layer = 5 };
        var rt = (RectTransform)go.transform;
        rt.SetParent(calloutLayer, false);
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, calloutHeight);
        rt.sizeDelta = new Vector2(1000f, 200f);
        var tmp = go.AddComponent<TextMeshProUGUI>();
        tmp.font = calloutFont != null ? calloutFont : TMP_Settings.defaultFontAsset;
        if (calloutMaterial != null) tmp.fontSharedMaterial = calloutMaterial;
        tmp.text = text;
        tmp.fontSize = 104f;
        tmp.fontStyle = FontStyles.Bold;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.textWrappingMode = TextWrappingModes.NoWrap;
        tmp.enableAutoSizing = true;
        tmp.fontSizeMin = 50f;
        tmp.fontSizeMax = 104f;
        tmp.raycastTarget = false;
        tmp.enableVertexGradient = true;
        tmp.colorGradient = new VertexGradient(Color.white, Color.white, color, Color.Lerp(color, Color.black, 0.25f));
        var cg = go.AddComponent<CanvasGroup>();

        rt.localScale = Vector3.one * 2.6f;
        rt.localRotation = Quaternion.Euler(0f, 0f, Random.value < 0.5f ? -7f : 7f);
        var seq = DOTween.Sequence().SetUpdate(true).SetLink(go);
        seq.Append(rt.DOScale(1f, 0.28f).SetEase(Ease.OutBack, 2.2f));
        seq.Join(rt.DOLocalRotate(Vector3.zero, 0.28f).SetEase(Ease.OutBack));
        seq.Join(cg.DOFade(1f, 0.08f).From(0f));
        seq.Append(rt.DOPunchScale(Vector3.one * 0.07f, 0.45f, 6, 0.5f));
        seq.Append(rt.DOAnchorPosY(70f, 0.22f).SetRelative().SetEase(Ease.InQuad));
        seq.Join(cg.DOFade(0f, 0.22f));
        yield return seq.WaitForCompletion();
        Destroy(go);
    }

    private bool EnsureCalloutLayer()
    {
        if (calloutLayer != null) return true;
        Canvas root = null;
        foreach (var c in FindObjectsByType<Canvas>(FindObjectsSortMode.None))
            if (c.isRootCanvas && c.renderMode == RenderMode.ScreenSpaceOverlay) { root = c; if (c.transform.Find("HUD_Top") != null) break; }
        if (root == null) return false;

        var go = new GameObject("CalloutLayer", typeof(RectTransform)) { layer = 5 };
        calloutLayer = (RectTransform)go.transform;
        calloutLayer.SetParent(root.transform, false);
        calloutLayer.anchorMin = Vector2.zero;
        calloutLayer.anchorMax = Vector2.one;
        calloutLayer.offsetMin = calloutLayer.offsetMax = Vector2.zero;
        var canvas = go.AddComponent<Canvas>();
        canvas.overrideSorting = true;
        canvas.sortingOrder = 65; // above the HUD and meter FX, below popups
        var g = go.AddComponent<CanvasGroup>();
        g.blocksRaycasts = false;
        g.interactable = false;

        if (!calloutLookedUp)
        {
            // Borrow the gold title material from any title already in the scene ("<font> - Title").
            calloutLookedUp = true;
            foreach (var t in FindObjectsByType<TMP_Text>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                var m = t.fontSharedMaterial;
                if (m != null && m.name.EndsWith(" - Title")) { calloutMaterial = m; calloutFont = t.font; break; }
                if (calloutFont == null && t.font != null && t.font.name.Contains("MPLUS")) calloutFont = t.font;
            }
        }
        return true;
    }
}
