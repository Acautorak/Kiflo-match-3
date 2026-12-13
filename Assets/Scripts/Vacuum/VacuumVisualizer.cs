using System.Collections;
using DG.Tweening;
using UnityEngine;

/// <summary>
/// The Vacuum powerup as a wonky cartoon UFO. A hot-pink, cartoon-shaded saucer with a glass dome
/// (a blinking little green pilot inside) and chasing casino-marquee rim bulbs swoops in from the
/// side, banks into each move, bobs while it hovers, and fires a flickering green tractor beam
/// from its belly emitter down onto each tile - spotlight pool on the tile, bright beam core,
/// rings travelling up - while the tile shrinks into it (MatchResolver.TriggerVacuum does the
/// actual tile). When it's done it winds up and zips off the board. Listens to the Vacuum*
/// events over EventBus; the class name is kept from the old placeholder so scene references hold.
/// </summary>
public class VacuumVisualizer : MonoBehaviour
{
    [Header("Custom art (optional - leave empty to use the painted UFO in Resources/KifloFX/Powerups)")]
    [Tooltip("Replaces the drawn saucer, dome and pilot. Beam, glows, bob/bank animation and particles stay.")]
    [SerializeField] private Sprite ufoSprite;
    [Tooltip("Width of the custom sprite as a multiple of Saucer Size.")]
    [SerializeField] private float customSpriteWidth = 1.25f;

    [Header("Saucer")]
    [SerializeField] private Color saucerColor = new Color(1f, 0.3f, 0.68f, 1f);
    [SerializeField] private Color saucerShade = new Color(0.5f, 0.06f, 0.38f, 0.9f);
    [SerializeField] private Color saucerBand = new Color(0.36f, 0.1f, 0.45f, 1f);
    [SerializeField] private Color outlineColor = new Color(0.12f, 0.04f, 0.17f, 1f);
    [SerializeField] private Color domeColor = new Color(0.45f, 0.92f, 1f, 1f);
    [SerializeField] private Color domeShade = new Color(0.1f, 0.45f, 0.7f, 0.85f);
    [SerializeField] private Color pilotColor = new Color(0.45f, 1f, 0.3f, 1f);
    [SerializeField] private Color[] bulbColors =
    {
        new Color(1f, 0.85f, 0.25f), new Color(0.35f, 1f, 1f), new Color(1f, 1f, 1f)
    };
    [Min(0.2f)] [SerializeField] private float saucerSize = 1.35f;
    [Tooltip("How far above the tile the saucer hovers while beaming it up (world units).")]
    [SerializeField] private float hoverHeight = 0.75f;
    [Min(3)] [SerializeField] private int rimBulbs = 7;
    [Min(0.02f)] [SerializeField] private float bulbChaseStep = 0.06f;

    [Header("Tractor beam")]
    [SerializeField] private Color beamColor = new Color(0.45f, 1f, 0.55f, 0.85f);
    [Range(0f, 0.6f)] [SerializeField] private float suckSquash = 0.24f;

    [Header("Sorting")]
    [SortingLayer] [SerializeField] private string sortingLayerName = "Default";
    [SerializeField] private int sortingOrder = 120;

    private Transform ufo, body;
    private SpriteRenderer beam, beamCore, spotlight, emitter;
    private SpriteRenderer[] bulbs;
    private Transform eyes;
    private SpriteRenderer paintedBody;
    private Sprite paintedOpen, paintedBlink;
    private Coroutine idleRoutine;

    private ParticleSystem motes, exhaust;

    private ParticleSystem Motes => motes != null ? motes :
        motes = KifloVFXKit.MakeParticles(transform, "BeamMotes", KifloVFXKit.Bulb, true, sortingLayerName, sortingOrder + 1);

    private Material BeamScan => KifloVFXKit.Energy(EnergyMode.Scan, 3.2f, new Vector2(1f, 4f), 2.5f, 0f, 2f, new Color(0.85f, 1f, 0.85f));
    private Material Shimmer => KifloVFXKit.Energy(EnergyMode.Shimmer, 3f, new Vector2(3f, 3f), 2f, 0f, 1.8f);

    private void OnEnable()
    {
        EventBus.Subscribe<VacuumStartedEvent>(OnStarted);
        EventBus.Subscribe<VacuumMoveEvent>(OnMove);
        EventBus.Subscribe<VacuumSuckEvent>(OnSuck);
        EventBus.Subscribe<VacuumFinishedEvent>(OnFinished);
    }

    private void OnDisable()
    {
        EventBus.Unsubscribe<VacuumStartedEvent>(OnStarted);
        EventBus.Unsubscribe<VacuumMoveEvent>(OnMove);
        EventBus.Unsubscribe<VacuumSuckEvent>(OnSuck);
        EventBus.Unsubscribe<VacuumFinishedEvent>(OnFinished);
    }

    private Vector3 Hover(Vector3 tile) => tile + Vector3.up * hoverHeight;

    // ------------------------------------------------------------------ build

    private void OnStarted(VacuumStartedEvent evt)
    {
        if (ufo != null) Destroy(ufo.gameObject); // a previous exit may still be flying

        ufo = new GameObject("UFO").transform;
        ufo.SetParent(transform, false);
        ufo.position = Hover(evt.EntryWorld);

        float s = saucerSize;
        int o = sortingOrder;
        string L = sortingLayerName;
        var clear = KifloVFXKit.WithAlpha(beamColor, 0f);

        // Beam parts hang on the root (they don't bob). Spotlight pool sits on the tile.
        spotlight = KifloVFXKit.MakeSprite(ufo, "Spotlight", KifloVFXKit.Glow, clear, new Vector3(0f, -hoverHeight, 0f), new Vector2(s * 1.05f, s * 0.42f), L, o - 1, true, Shimmer);
        beam = KifloVFXKit.MakeSprite(ufo, "Beam", KifloVFXKit.Beam, clear, new Vector3(0f, -hoverHeight * 0.5f - 0.05f, 0f), new Vector2(s * 0.95f, hoverHeight + 0.5f), L, o, true, BeamScan);
        beamCore = KifloVFXKit.MakeSprite(ufo, "BeamCore", KifloVFXKit.Beam, clear, new Vector3(0f, -hoverHeight * 0.5f, 0f), new Vector2(s * 0.42f, hoverHeight + 0.4f), L, o, true, BeamScan);

        body = new GameObject("Body").transform;
        body.SetParent(ufo, false);

        // Soft pink aura - kept dim so it frames the saucer instead of washing it out.
        KifloVFXKit.MakeSprite(body, "Aura", KifloVFXKit.Glow, KifloVFXKit.WithAlpha(saucerColor, 0.35f), Vector3.zero, new Vector2(s * 1.9f, s * 1.15f), L, o + 1, true, Shimmer);

        // Sparkle exhaust trailing the saucer as it flies.
        exhaust = KifloVFXKit.MakeParticles(ufo, "Exhaust", KifloVFXKit.Spark, true, L, o - 2, gravity: 0.2f);
        {
            var m = exhaust.main;
            m.startLifetime = new ParticleSystem.MinMaxCurve(0.25f, 0.45f);
            m.startSpeed = new ParticleSystem.MinMaxCurve(0.2f, 0.8f);
            m.startSize = new ParticleSystem.MinMaxCurve(0.1f, 0.24f);
            m.startColor = new ParticleSystem.MinMaxGradient(bulbColors.Length > 0 ? bulbColors[0] : Color.yellow, saucerColor);
            var e = exhaust.emission; e.rateOverDistance = 9f;
            var sh = exhaust.shape; sh.enabled = true; sh.shapeType = ParticleSystemShapeType.Circle; sh.radius = s * 0.3f;
        }

        var painted = ufoSprite == null ? KifloVFXKit.Art("ufo") : null;
        paintedBody = null;
        if (painted != null)
        {
            // Painted UFO (same style as the symbols). Its rim has sockets exactly where the chase bulbs sit.
            paintedOpen = painted;
            paintedBlink = KifloVFXKit.Art("ufo_blink");
            paintedBody = KifloVFXKit.MakeSprite(body, "PaintedUFO", painted, Color.white, Vector3.zero, Vector2.one * s * 1.25f, L, o + 11, false);
            emitter = KifloVFXKit.MakeSprite(body, "Emitter", KifloVFXKit.Bulb, KifloVFXKit.WithAlpha(beamColor, 0.5f), new Vector3(0, -0.16f * s, 0), new Vector2(s * 0.3f, s * 0.14f), L, o + 12, true);
            bulbs = new SpriteRenderer[rimBulbs];
            for (int i = 0; i < rimBulbs; i++)
            {
                float u = (i + 0.5f) / rimBulbs;
                float a = Mathf.Lerp(Mathf.PI * 0.94f, Mathf.PI * 0.06f, u);
                var pos = new Vector3(Mathf.Cos(a) * s * 0.5f, -Mathf.Sin(a) * s * 0.05f - 0.045f * s, 0f);
                bulbs[i] = KifloVFXKit.MakeSprite(body, "Bulb", KifloVFXKit.Bulb, Color.white, pos, Vector2.one * s * 0.13f, L, o + 14, true);
            }
            eyes = null;
        }
        else if (ufoSprite != null)
        {
            // Custom art: one sprite replaces the drawn saucer; beam, emitter and motion stay.
            KifloVFXKit.MakeSprite(body, "CustomUFO", ufoSprite, Color.white, Vector3.zero,
                Vector2.one * s * customSpriteWidth * KifloVFXKit.UnitScale(ufoSprite), L, o + 11, false);
            emitter = KifloVFXKit.MakeSprite(body, "Emitter", KifloVFXKit.Bulb, KifloVFXKit.WithAlpha(beamColor, 0.5f), new Vector3(0, -0.16f * s, 0), new Vector2(s * 0.3f, s * 0.14f), L, o + 12, true);
            bulbs = new SpriteRenderer[0];
            eyes = null;
        }
        else
        {

        // Dome: outline, glass, shading at the bottom, the pilot, then the glass shine on top.
        var domePos = new Vector3(0, 0.17f * s, 0);
        KifloVFXKit.MakeSprite(body, "DomeOutline", KifloVFXKit.Circle, outlineColor, domePos, Vector2.one * s * 0.71f, L, o + 2, false);
        KifloVFXKit.MakeSprite(body, "Dome", KifloVFXKit.Circle, domeColor, domePos, Vector2.one * s * 0.62f, L, o + 3, false);
        KifloVFXKit.MakeSprite(body, "DomeShade", KifloVFXKit.UnderShade, domeShade, domePos, Vector2.one * s * 0.62f, L, o + 4, false);

        var pilot = new GameObject("Pilot").transform;
        pilot.SetParent(body, false);
        pilot.localPosition = new Vector3(0, 0.2f * s, 0);
        KifloVFXKit.MakeSprite(pilot, "Antenna", KifloVFXKit.Circle, outlineColor, new Vector3(0, 0.19f * s, 0), new Vector2(s * 0.025f, s * 0.14f), L, o + 4, false);
        KifloVFXKit.MakeSprite(pilot, "AntennaTip", KifloVFXKit.Bulb, pilotColor, new Vector3(0, 0.27f * s, 0), Vector2.one * s * 0.12f, L, o + 5, true);
        KifloVFXKit.MakeOutlined(pilot, "Head", KifloVFXKit.Circle, pilotColor, outlineColor, 1.14f, new Vector3(0, 0.03f * s, 0), new Vector2(s * 0.34f, s * 0.3f), L, o + 6);
        eyes = new GameObject("Eyes").transform;
        eyes.SetParent(pilot, false);
        eyes.localPosition = new Vector3(0, 0.05f * s, 0);
        foreach (float ex in new[] { -0.07f, 0.07f })
        {
            KifloVFXKit.MakeSprite(eyes, "Eye", KifloVFXKit.Circle, outlineColor, new Vector3(ex * s, 0, 0), new Vector2(s * 0.09f, s * 0.12f), L, o + 7, false);
            KifloVFXKit.MakeSprite(eyes, "Glint", KifloVFXKit.Circle, Color.white, new Vector3((ex + 0.015f) * s, 0.025f * s, 0), Vector2.one * s * 0.03f, L, o + 8, false);
        }
        var shine = KifloVFXKit.MakeSprite(body, "DomeShine", KifloVFXKit.UnderShade, new Color(1f, 1f, 1f, 0.55f), domePos + new Vector3(-0.04f * s, 0.02f * s, 0), new Vector2(s * 0.5f, -s * 0.5f), L, o + 9, false);
        shine.transform.localRotation = Quaternion.Euler(0, 0, 25f);

        // Saucer: outline, body, underside shading, top highlight, band.
        KifloVFXKit.MakeSprite(body, "SaucerOutline", KifloVFXKit.Circle, outlineColor, Vector3.zero, new Vector2(s * 1.24f, s * 0.46f), L, o + 10, false);
        KifloVFXKit.MakeSprite(body, "Saucer", KifloVFXKit.Circle, saucerColor, Vector3.zero, new Vector2(s * 1.15f, s * 0.37f), L, o + 11, false);
        KifloVFXKit.MakeSprite(body, "SaucerShade", KifloVFXKit.UnderShade, saucerShade, Vector3.zero, new Vector2(s * 1.15f, s * 0.37f), L, o + 12, false);
        KifloVFXKit.MakeSprite(body, "SaucerShine", KifloVFXKit.UnderShade, new Color(1f, 1f, 1f, 0.5f), new Vector3(-0.08f * s, 0.06f * s, 0), new Vector2(s * 0.8f, -s * 0.2f), L, o + 13, false);
        KifloVFXKit.MakeSprite(body, "Band", KifloVFXKit.Circle, saucerBand, new Vector3(0, -0.045f * s, 0), new Vector2(s * 1.0f, s * 0.12f), L, o + 13, false);

        // Belly emitter the beam comes out of.
        KifloVFXKit.MakeSprite(body, "Belly", KifloVFXKit.Circle, outlineColor, new Vector3(0, -0.15f * s, 0), new Vector2(s * 0.36f, s * 0.12f), L, o + 9, false);
        emitter = KifloVFXKit.MakeSprite(body, "Emitter", KifloVFXKit.Bulb, KifloVFXKit.WithAlpha(beamColor, 0.5f), new Vector3(0, -0.16f * s, 0), new Vector2(s * 0.3f, s * 0.14f), L, o + 10, true);

        bulbs = new SpriteRenderer[rimBulbs];
        for (int i = 0; i < rimBulbs; i++)
        {
            float u = (i + 0.5f) / rimBulbs;
            float a = Mathf.Lerp(Mathf.PI * 0.94f, Mathf.PI * 0.06f, u); // across the front of the rim
            var pos = new Vector3(Mathf.Cos(a) * s * 0.5f, -Mathf.Sin(a) * s * 0.05f - 0.045f * s, 0f);
            bulbs[i] = KifloVFXKit.MakeSprite(body, "Bulb", KifloVFXKit.Bulb, Color.white, pos, Vector2.one * s * 0.13f, L, o + 14, true);
        }
        }

        // Swoop in with a squash-and-stretch pop.
        ufo.localScale = new Vector3(0.3f, 0.5f, 1f);
        ufo.DOScale(1f, 0.28f).SetEase(Ease.OutBack, 3f).SetLink(ufo.gameObject);
        if (idleRoutine != null) StopCoroutine(idleRoutine);
        idleRoutine = StartCoroutine(Idle(ufo, body, bulbs, eyes, paintedBody, paintedOpen, paintedBlink));
    }

    private IEnumerator Idle(Transform root, Transform b, SpriteRenderer[] lights, Transform eyeRow,
        SpriteRenderer painted = null, Sprite open = null, Sprite blink = null)
    {
        float t = 0f, nextStep = 0f, nextBlink = Random.Range(0.4f, 0.9f);
        int step = 0;
        while (root != null)
        {
            b.localPosition = new Vector3(0f, Mathf.Sin(t * 8f) * 0.045f, 0f);
            if (t >= nextStep)
            {
                nextStep = t + bulbChaseStep;
                step++;
                for (int i = 0; i < lights.Length; i++)
                {
                    bool lit = (i + step) % 3 == 0;
                    var c = bulbColors.Length > 0 ? bulbColors[(i + step / 3) % bulbColors.Length] : Color.white;
                    lights[i].color = lit ? c : KifloVFXKit.WithAlpha(c, 0.22f);
                    lights[i].transform.localScale = Vector3.one * saucerSize * (lit ? 0.17f : 0.1f);
                }
            }
            if (t >= nextBlink) nextBlink = t + Random.Range(0.6f, 1.4f);
            bool blinking = nextBlink - t < 0.09f;
            if (eyeRow != null) eyeRow.localScale = new Vector3(1f, blinking ? 0.15f : 1f, 1f);
            if (painted != null && open != null && blink != null) painted.sprite = blinking ? blink : open;
            t += Time.deltaTime;
            yield return null;
        }
    }

    // ------------------------------------------------------------------ move / suck

    private void OnMove(VacuumMoveEvent evt)
    {
        if (ufo == null) return;
        float d = Mathf.Max(0.02f, evt.Duration);
        Vector3 target = Hover(evt.ToWorld);
        float dx = target.x - ufo.position.x;
        ufo.DOKill();
        ufo.localScale = Vector3.one;
        ufo.DOMove(target, d).SetEase(Ease.InOutBack, 1.4f).SetLink(ufo.gameObject);

        // Bank into the move, then wobble level.
        if (body != null)
        {
            body.DOKill();
            float bank = Mathf.Clamp(-dx * 16f, -26f, 26f);
            var seq = DOTween.Sequence().SetLink(body.gameObject);
            seq.Append(body.DOLocalRotate(new Vector3(0, 0, bank), d * 0.4f).SetEase(Ease.OutQuad));
            seq.Append(body.DOLocalRotate(Vector3.zero, d * 0.9f).SetEase(Ease.OutElastic));
        }
        BeamOff();
    }

    private void BeamOff()
    {
        foreach (var sr in new[] { beam, beamCore, spotlight })
            if (sr != null) { sr.DOKill(); sr.DOFade(0f, 0.05f); }
    }

    private void OnSuck(VacuumSuckEvent evt)
    {
        if (ufo == null) return;
        float d = Mathf.Max(0.05f, evt.Duration);
        ufo.DOKill();
        ufo.position = Hover(evt.TileWorld);
        StartCoroutine(BeamUp(evt.TileWorld, d));

        if (body != null)
        {
            body.DOKill();
            body.localRotation = Quaternion.identity;
            body.localScale = Vector3.one;
            body.DOPunchScale(new Vector3(suckSquash, -suckSquash * 0.8f, 0f), d, 7, 0.55f).SetLink(body.gameObject);
        }
    }

    private IEnumerator BeamUp(Vector3 tile, float duration)
    {
        if (beam == null) yield break;
        SpriteRenderer b = beam, core = beamCore, spot = spotlight, emit = emitter;
        b.DOKill(); core.DOKill(); spot.DOKill();

        // Rings travelling up the beam, staggered.
        var holder = new GameObject("BeamRings").transform;
        holder.SetParent(transform, false);
        const int count = 3;
        var rings = new SpriteRenderer[count];
        for (int i = 0; i < count; i++)
            rings[i] = KifloVFXKit.MakeSprite(holder, "Ring", KifloVFXKit.Ring, beamColor, tile, Vector2.one, sortingLayerName, sortingOrder + 1, true);

        float t = 0f;
        var mote = Motes;
        while (t < duration && b != null)
        {
            float k = t / duration;
            float on = Mathf.Clamp01(k * 8f) * Mathf.Clamp01((1f - k) * 6f); // snaps on, snaps off
            float flick = Random.Range(0.8f, 1f);
            b.color = KifloVFXKit.WithAlpha(beamColor, beamColor.a * on * flick);
            core.color = KifloVFXKit.WithAlpha(Color.Lerp(beamColor, Color.white, 0.6f), 0.7f * on * flick);
            spot.color = KifloVFXKit.WithAlpha(beamColor, on * (0.75f + 0.25f * Mathf.Sin(t * 50f)));
            if (emit != null) emit.color = KifloVFXKit.WithAlpha(Color.Lerp(beamColor, Color.white, on * 0.6f), 0.5f + 0.5f * on);
            // Motes floating up the beam into the belly.
            if (on > 0.3f && Random.value < 0.8f)
            {
                float life = Random.Range(0.25f, 0.4f);
                var start = tile + new Vector3(Random.Range(-0.4f, 0.4f) * saucerSize, Random.Range(-0.3f, 0.1f), 0f);
                var vel = (tile + Vector3.up * hoverHeight - start) / life;
                KifloVFXKit.EmitOne(mote, start, vel, Random.value < 0.6f ? beamColor : Color.white, Random.Range(0.06f, 0.14f), life);
            }
            float wob = 1f + 0.07f * Mathf.Sin(t * 45f);
            b.transform.localScale = new Vector3(saucerSize * 0.95f * wob, hoverHeight + 0.5f, 1f);
            core.transform.localScale = new Vector3(saucerSize * 0.42f / wob, hoverHeight + 0.4f, 1f);
            for (int i = 0; i < count; i++)
            {
                float p = Mathf.Repeat(k * 2f + i / (float)count, 1f);
                rings[i].transform.position = Vector3.Lerp(tile, tile + Vector3.up * hoverHeight, p);
                float w = Mathf.Lerp(0.95f, 0.35f, p) * saucerSize;
                rings[i].transform.localScale = new Vector3(w, w * 0.3f, 1f);
                rings[i].color = KifloVFXKit.WithAlpha(beamColor, on * Mathf.Sin(p * Mathf.PI));
            }
            t += Time.deltaTime;
            yield return null;
        }
        if (b != null) b.color = KifloVFXKit.WithAlpha(beamColor, 0f);
        if (core != null) core.color = KifloVFXKit.WithAlpha(beamColor, 0f);
        if (spot != null) spot.color = KifloVFXKit.WithAlpha(beamColor, 0f);
        if (emit != null) emit.color = KifloVFXKit.WithAlpha(beamColor, 0.5f);
        Destroy(holder.gameObject);
    }

    // ------------------------------------------------------------------ exit

    private void OnFinished(VacuumFinishedEvent evt)
    {
        if (ufo == null) return;
        var leaving = ufo;
        var leavingBody = body;
        var leavingExhaust = exhaust;
        exhaust = null;
        ufo = null;
        body = null;
        beam = beamCore = spotlight = emitter = null;
        eyes = null;

        float d = Mathf.Max(0.05f, evt.Duration);
        Vector3 exit = Hover(evt.ExitWorld) + Vector3.up * 0.8f;
        float dir = Mathf.Sign(exit.x - leaving.position.x);
        leaving.DOKill();

        var seq = DOTween.Sequence().SetLink(leaving.gameObject);
        // Wind up backwards a touch, then ZIP off with a stretch.
        seq.Append(leaving.DOMove(leaving.position - new Vector3(dir * 0.25f, -0.1f, 0f), d * 0.3f).SetEase(Ease.OutQuad));
        seq.Join(leaving.DOScale(new Vector3(0.85f, 1.15f, 1f), d * 0.3f).SetEase(Ease.OutQuad));
        if (leavingBody != null)
            seq.Join(leavingBody.DOLocalRotate(new Vector3(0, 0, dir * 12f), d * 0.3f));
        seq.Append(leaving.DOMove(exit, d * 0.8f).SetEase(Ease.InQuad));
        seq.Join(leaving.DOScale(new Vector3(1.6f, 0.55f, 1f), d * 0.8f).SetEase(Ease.InQuad));
        if (leavingBody != null)
            seq.Join(leavingBody.DOLocalRotate(new Vector3(0, 0, -dir * 18f), d * 0.45f));
        seq.OnComplete(() =>
        {
            if (leavingExhaust != null) KifloVFXKit.Release(leavingExhaust, 0.6f);
            if (leaving != null) Destroy(leaving.gameObject);
        });
    }
}
