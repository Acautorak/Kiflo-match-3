using System.Collections;
using DG.Tweening;
using UnityEngine;

/// <summary>
/// Meteor Shower, slot-machine style. A target reticle locks onto the 2x2 square and tightens as
/// a chunky cartoon fireball (outlined lumpy rock, glowing cracks, flame halo, double fire trail)
/// tumbles in, stretched along its fall. On impact: a white flash, a spiky orange/yellow
/// "KA-BOOM" starburst that pops with overshoot, two shockwave rings and rock chunks flying out.
/// The impact runs on real time so it explodes right through the resolver's hit-pause.
/// Listens to MeteorShowerStartedEvent / MeteorShowerImpactEvent over EventBus.
/// </summary>
public class MeteorShowerVisualizer : MonoBehaviour
{
    [Header("Custom art (optional - leave empty to use the painted art in Resources/KifloFX/Powerups)")]
    [Tooltip("Replaces the drawn rock. Glows, fire, trails and particles stay.")]
    [SerializeField] private Sprite meteorSprite;
    [Tooltip("Replaces the drawn KA-BOOM starburst. Flash, rings, smoke and particles stay.")]
    [SerializeField] private Sprite boomSprite;

    [Header("Fireball")]
    [SerializeField] private Color rockOutline = new Color(0.2f, 0.07f, 0.12f, 1f);
    [SerializeField] private Color rockBody = new Color(0.78f, 0.36f, 0.2f, 1f);
    [SerializeField] private Color rockHot = new Color(1f, 0.82f, 0.3f, 1f);
    [SerializeField] private Color flameColor = new Color(1f, 0.45f, 0.1f, 1f);
    [Min(0.1f)] [SerializeField] private float fireballSize = 0.85f;
    [Tooltip("Stretch along the direction of travel while falling (cartoon smear).")]
    [Range(1f, 2f)] [SerializeField] private float fallStretch = 1.3f;
    [SerializeField] private float tumbleSpeed = 600f;
    [Min(0.05f)] [SerializeField] private float flameTrailTime = 0.32f;

    [Header("Impact")]
    [SerializeField] private Color boomOuter = new Color(1f, 0.42f, 0.08f, 1f);
    [SerializeField] private Color boomInner = new Color(1f, 0.88f, 0.3f, 1f);
    [Min(0.1f)] [SerializeField] private float boomSize = 2.6f;
    [SerializeField] private Color boomOutline = new Color(0.32f, 0.05f, 0.2f, 1f);
    [SerializeField] private Color smokeColor = new Color(0.66f, 0.54f, 0.74f, 1f);
    [SerializeField] private Color smokeOutline = new Color(0.3f, 0.14f, 0.36f, 1f);
    [Min(0)] [SerializeField] private int debrisCount = 7;
    [Min(0)] [SerializeField] private int smokePuffs = 7;

    [Header("Sorting")]
    [SortingLayer] [SerializeField] private string sortingLayerName = "Default";
    [SerializeField] private int sortingOrder = 100;

    private ParticleSystem boomEmbers, boomSparks;

    private Material FireHalo => KifloVFXKit.Energy(EnergyMode.Flame, 3.5f, new Vector2(3f, 3f), 2.5f, 0.08f, 2.6f, new Color(1f, 0.95f, 0.6f));
    private Material FireTrailHot => KifloVFXKit.EnergyLine(EnergyMode.Flow, 7f, new Vector2(5f, 1.5f), 2f, 0.05f, 2.2f, new Color(1f, 0.95f, 0.7f));
    private Material FireTrailWide => KifloVFXKit.EnergyLine(EnergyMode.Flow, 4.5f, new Vector2(4f, 2f), 3f, 0.25f, 1.8f, new Color(1f, 0.7f, 0.3f));

    private void EnsureBoomParticles()
    {
        if (boomEmbers == null)
            boomEmbers = KifloVFXKit.MakeParticles(transform, "BoomEmbers", KifloVFXKit.Bulb, true, sortingLayerName, sortingOrder + 11, gravity: 1.1f, unscaled: true);
        if (boomSparks == null)
            boomSparks = KifloVFXKit.MakeParticles(transform, "BoomSparks", KifloVFXKit.Spark, true, sortingLayerName, sortingOrder + 11, gravity: 0.4f, unscaled: true);
    }

    private void OnEnable()
    {
        EventBus.Subscribe<MeteorShowerStartedEvent>(OnStarted);
        EventBus.Subscribe<MeteorShowerImpactEvent>(OnImpact);
    }

    private void OnDisable()
    {
        EventBus.Unsubscribe<MeteorShowerStartedEvent>(OnStarted);
        EventBus.Unsubscribe<MeteorShowerImpactEvent>(OnImpact);
    }

    private void OnStarted(MeteorShowerStartedEvent evt)
    {
        float d = Mathf.Max(0.05f, evt.FlightDuration);
        StartCoroutine(Reticle(evt.ToWorld, d));
        StartCoroutine(Fall(evt.FromWorld, evt.ToWorld, d));
    }

    private void OnImpact(MeteorShowerImpactEvent evt) => Boom(evt.Position);

    // ------------------------------------------------------------------ anticipation

    private IEnumerator Reticle(Vector3 at, float duration)
    {
        var root = new GameObject("MeteorReticle").transform;
        root.SetParent(transform, false);
        root.position = at;
        var ring = KifloVFXKit.MakeSprite(root, "Ring", KifloVFXKit.Ring, boomOuter, Vector3.zero, Vector2.one * 3.2f, sortingLayerName, sortingOrder - 2, true);
        var spikes = KifloVFXKit.MakeSprite(root, "Ticks", KifloVFXKit.Star(4, 0.04f, 60f), KifloVFXKit.WithAlpha(boomInner, 0.8f), Vector3.zero, Vector2.one * 2.6f, sortingLayerName, sortingOrder - 2, true);
        var fill = KifloVFXKit.MakeSprite(root, "Fill", KifloVFXKit.Glow, KifloVFXKit.WithAlpha(boomOuter, 0f), Vector3.zero, Vector2.one * 2.4f, sortingLayerName, sortingOrder - 3, true);

        float t = 0f;
        while (t < duration && root != null)
        {
            float k = t / duration;
            float blink = 0.55f + 0.45f * Mathf.Sin(t * Mathf.Lerp(14f, 40f, k));
            ring.transform.localScale = Vector3.one * Mathf.Lerp(3.2f, 2.1f, k * k);
            spikes.transform.localScale = Vector3.one * Mathf.Lerp(2.8f, 2.2f, k);
            spikes.transform.localRotation = Quaternion.Euler(0, 0, 45f + k * 90f);
            ring.color = KifloVFXKit.WithAlpha(boomOuter, blink);
            spikes.color = KifloVFXKit.WithAlpha(boomInner, blink * 0.8f);
            fill.color = KifloVFXKit.WithAlpha(boomOuter, k * 0.35f);
            t += Time.deltaTime;
            yield return null;
        }
        if (root != null) Destroy(root.gameObject);
    }

    // ------------------------------------------------------------------ the fall

    private IEnumerator Fall(Vector3 from, Vector3 to, float duration)
    {
        var root = new GameObject("Meteor").transform;
        root.SetParent(transform, false);
        root.position = from;

        // Orient the root along the fall so the stretch reads as motion smear.
        Vector3 dir = (to - from).sqrMagnitude > 0.0001f ? (to - from).normalized : Vector3.down;
        float ang = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
        root.rotation = Quaternion.Euler(0, 0, ang);
        root.localScale = new Vector3(fallStretch, 1f / Mathf.Sqrt(fallStretch), 1f);

        float s = fireballSize;
        KifloVFXKit.MakeSprite(root, "Halo", KifloVFXKit.Glow, KifloVFXKit.WithAlpha(flameColor, 1f), Vector3.zero, Vector2.one * s * 2.8f, sortingLayerName, sortingOrder, true, FireHalo);
        var flames = KifloVFXKit.MakeSprite(root, "Flames", KifloVFXKit.Star(9, 0.62f), KifloVFXKit.WithAlpha(boomInner, 0.9f), Vector3.zero, Vector2.one * s * 1.55f, sortingLayerName, sortingOrder + 1, true, FireHalo);

        var spin = new GameObject("Spin").transform;
        spin.SetParent(root, false);
        var rockArt = meteorSprite != null ? meteorSprite : KifloVFXKit.Art("meteor_rock");
        if (rockArt != null)
            KifloVFXKit.MakeSprite(spin, "Rock", rockArt, Color.white, Vector3.zero, Vector2.one * s * 1.15f * KifloVFXKit.UnitScale(rockArt), sortingLayerName, sortingOrder + 3, false);
        else
        {
        KifloVFXKit.MakeSprite(spin, "Outline", KifloVFXKit.Rock, rockOutline, Vector3.zero, Vector2.one * s * 1.14f, sortingLayerName, sortingOrder + 2, false);
        KifloVFXKit.MakeSprite(spin, "Body", KifloVFXKit.Rock, rockBody, Vector3.zero, Vector2.one * s, sortingLayerName, sortingOrder + 3, false);
        KifloVFXKit.MakeSprite(spin, "Crater", KifloVFXKit.Circle, KifloVFXKit.WithAlpha(rockOutline, 0.55f), new Vector3(-0.14f, 0.12f, 0) * s, Vector2.one * s * 0.22f, sortingLayerName, sortingOrder + 4, false);
        KifloVFXKit.MakeSprite(spin, "Crater2", KifloVFXKit.Circle, KifloVFXKit.WithAlpha(rockOutline, 0.55f), new Vector3(0.18f, -0.1f, 0) * s, Vector2.one * s * 0.15f, sortingLayerName, sortingOrder + 4, false);
        // Lighting stays world-up while the rock tumbles: dark underside, bright rim on top.
        var light = new GameObject("Light").transform;
        light.SetParent(root, false);
        light.localRotation = Quaternion.Euler(0, 0, -ang);
        KifloVFXKit.MakeSprite(light, "Shade", KifloVFXKit.UnderShade, KifloVFXKit.WithAlpha(rockOutline, 0.6f), Vector3.zero, Vector2.one * s, sortingLayerName, sortingOrder + 4, false);
        KifloVFXKit.MakeSprite(light, "Rim", KifloVFXKit.UnderShade, KifloVFXKit.WithAlpha(rockHot, 0.75f), new Vector3(0f, 0.06f * s, 0f), new Vector2(s * 0.8f, -s * 0.75f), sortingLayerName, sortingOrder + 4, false);
        }
        var hot = KifloVFXKit.MakeSprite(spin, "Hot", KifloVFXKit.Glow, rockHot, new Vector3(0.12f, 0.1f, 0) * s, Vector2.one * s * 0.8f, sortingLayerName, sortingOrder + 5, true);

        // Two flame trails: a hot narrow one and a wide smoky-red one behind it.
        AddTrail(root, "TrailHot", s * 0.85f, flameTrailTime, Color.white, rockHot, flameColor, sortingOrder - 1, FireTrailHot);
        AddTrail(root, "TrailWide", s * 1.7f, flameTrailTime * 1.4f, KifloVFXKit.WithAlpha(flameColor, 0.9f), new Color(0.9f, 0.15f, 0.1f, 0.6f), new Color(0.4f, 0.05f, 0.2f, 0f), sortingOrder - 2, FireTrailWide);

        // Embers shedding off the rock and a puffy smoke trail behind it.
        var embers = KifloVFXKit.MakeParticles(root, "Embers", KifloVFXKit.Bulb, true, sortingLayerName, sortingOrder + 6, gravity: -0.25f);
        {
            var m = embers.main;
            m.startLifetime = new ParticleSystem.MinMaxCurve(0.25f, 0.55f);
            m.startSpeed = new ParticleSystem.MinMaxCurve(0.4f, 1.6f);
            m.startSize = new ParticleSystem.MinMaxCurve(0.07f, 0.2f);
            m.startColor = new ParticleSystem.MinMaxGradient(rockHot, flameColor);
            var e = embers.emission; e.rateOverDistance = 16f;
            var sh = embers.shape; sh.enabled = true; sh.shapeType = ParticleSystemShapeType.Circle; sh.radius = s * 0.35f;
        }
        // Painted flames licking off the back of the rock (animated flame sheet).
        ParticleSystem fireTrail = null;
        if (KifloVFXKit.Sheet("flame_sheet", 4, 4) != null)
        {
            fireTrail = KifloVFXKit.MakeParticles(root, "FlameTrail", null, false, sortingLayerName, sortingOrder - 1, gravity: -0.15f);
            KifloVFXKit.UseSheet(fireTrail, "flame_sheet", 4, 4, false, false);
            var m = fireTrail.main;
            m.startLifetime = new ParticleSystem.MinMaxCurve(0.2f, 0.34f);
            m.startSpeed = new ParticleSystem.MinMaxCurve(0.1f, 0.5f);
            m.startSize = new ParticleSystem.MinMaxCurve(s * 0.75f, s * 1.1f);
            var e = fireTrail.emission; e.rateOverDistance = 10f;
            var sh = fireTrail.shape; sh.enabled = true; sh.shapeType = ParticleSystemShapeType.Circle; sh.radius = s * 0.18f;
            var sol = fireTrail.sizeOverLifetime;
            sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.8f), new Keyframe(0.3f, 1f), new Keyframe(1f, 0.35f)));
        }
        var smoke = KifloVFXKit.MakeParticles(root, "Smoke", KifloVFXKit.Puff, false, sortingLayerName, sortingOrder - 3, gravity: -0.1f);
        {
            var m = smoke.main;
            m.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.6f);
            m.startSpeed = new ParticleSystem.MinMaxCurve(0.1f, 0.4f);
            m.startSize = new ParticleSystem.MinMaxCurve(0.3f, 0.55f);
            m.startColor = new ParticleSystem.MinMaxGradient(new Color(0.45f, 0.25f, 0.45f, 0.55f), new Color(0.3f, 0.15f, 0.3f, 0.45f));
            var e = smoke.emission; e.rateOverDistance = 7f;
            var sh = smoke.shape; sh.enabled = true; sh.shapeType = ParticleSystemShapeType.Circle; sh.radius = s * 0.2f;
            var sol = smoke.sizeOverLifetime;
            sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.5f), new Keyframe(1f, 1.4f)));
        }
        if (KifloVFXKit.Sheet("smoke_sheet", 2, 2) != null)
        {
            // Painted puffs (random variant per particle) instead of flat discs.
            KifloVFXKit.UseSheet(smoke, "smoke_sheet", 2, 2, false, true);
            var m = smoke.main;
            m.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 1f, 1f, 0.6f), new Color(0.85f, 0.8f, 0.9f, 0.45f));
            m.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        }

        float t = 0f;
        while (t < duration && root != null)
        {
            float k = t / duration;
            float e = k * k; // ease-in: accelerates into the board
            root.position = Vector3.LerpUnclamped(from, to, e);
            spin.localRotation = Quaternion.Euler(0, 0, -tumbleSpeed * t);
            flames.transform.localRotation = Quaternion.Euler(0, 0, t * 360f);
            flames.transform.localScale = Vector3.one * s * (1.5f + 0.15f * Mathf.Sin(t * 50f));
            hot.color = KifloVFXKit.WithAlpha(rockHot, 0.7f + 0.3f * Mathf.Sin(t * 35f));
            t += Time.deltaTime;
            yield return null;
        }
        if (root == null) yield break;
        root.position = to;
        // Leave the trails a moment to burn out rather than vanishing with the rock.
        KifloVFXKit.Release(embers, 0.7f);
        KifloVFXKit.Release(fireTrail, 0.5f);
        KifloVFXKit.Release(smoke, 0.7f);
        foreach (var sr in root.GetComponentsInChildren<SpriteRenderer>()) sr.enabled = false;
        foreach (var tr in root.GetComponentsInChildren<TrailRenderer>()) tr.emitting = false;
        Destroy(root.gameObject, flameTrailTime * 1.5f);
    }

    private void AddTrail(Transform parent, string name, float width, float time, Color c0, Color c1, Color c2, int order, Material material)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var tr = go.AddComponent<TrailRenderer>();
        tr.sharedMaterial = material;
        tr.textureMode = LineTextureMode.Stretch;
        tr.time = time;
        tr.minVertexDistance = 0.05f;
        tr.widthCurve = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(0.4f, 0.7f), new Keyframe(1f, 0f));
        tr.widthMultiplier = width;
        var g = new Gradient();
        g.SetKeys(
            new[] { new GradientColorKey(c0, 0f), new GradientColorKey(c1, 0.35f), new GradientColorKey(c2, 1f) },
            new[] { new GradientAlphaKey(c0.a, 0f), new GradientAlphaKey(c1.a, 0.35f), new GradientAlphaKey(0f, 1f) });
        tr.colorGradient = g;
        tr.numCapVertices = 4;
        tr.sortingLayerName = sortingLayerName;
        tr.sortingOrder = order;
    }

    // ------------------------------------------------------------------ KA-BOOM

    private void Boom(Vector3 p)
    {
        var root = new GameObject("MeteorBoom").transform;
        root.SetParent(transform, false);
        root.position = p;
        float s = boomSize;

        var flash = KifloVFXKit.MakeSprite(root, "Flash", KifloVFXKit.Glow, Color.white, Vector3.zero, Vector2.one * s * 1.6f, sortingLayerName, sortingOrder + 8, true);
        // Fireball blooming behind the starburst.
        var fireball = KifloVFXKit.MakeSprite(root, "Fireball", KifloVFXKit.Glow, boomOuter, Vector3.zero, Vector2.zero, sortingLayerName, sortingOrder + 2, true, FireHalo);
        float norm = 1f;
        SpriteRenderer outer;
        if (boomSprite != null)
        {
            norm = KifloVFXKit.UnitScale(boomSprite);
            outer = KifloVFXKit.MakeSprite(root, "BoomCustom", boomSprite, Color.white, Vector3.zero, Vector2.zero, sortingLayerName, sortingOrder + 5, false);
        }
        else
            outer = KifloVFXKit.MakeOutlined(root, "BoomOuter", KifloVFXKit.Star(12, 0.6f), boomOuter, boomOutline, 1.1f, Vector3.zero, Vector2.zero, sortingLayerName, sortingOrder + 5);
        var inner = KifloVFXKit.MakeSprite(root, "BoomInner", KifloVFXKit.Star(9, 0.62f), boomInner, Vector3.zero, Vector2.zero, sortingLayerName, sortingOrder + 6, false);
        var core = KifloVFXKit.MakeSprite(root, "BoomCore", KifloVFXKit.Circle, new Color(1f, 0.98f, 0.85f, 1f), Vector3.zero, Vector2.zero, sortingLayerName, sortingOrder + 7, false);
        var ring1 = KifloVFXKit.MakeSprite(root, "Shock1", KifloVFXKit.Ring, boomInner, Vector3.zero, Vector2.one * s * 0.3f, sortingLayerName, sortingOrder + 4, true);
        var ring2 = KifloVFXKit.MakeSprite(root, "Shock2", KifloVFXKit.Ring, boomOuter, Vector3.zero, Vector2.one * s * 0.2f, sortingLayerName, sortingOrder + 4, true);
        if (boomSprite != null) inner.enabled = core.enabled = false;
        else outer.transform.localRotation = Quaternion.Euler(0, 0, Random.Range(0f, 360f));

        // Painted fireballs: one big blast plus three offset puffs, each an animated sheet.
        var fire = boomSprite == null ? KifloVFXKit.Sheet("fire_burst_sheet", 4, 4) : null;
        if (fire != null)
        {
            foreach (var r in outer.GetComponentsInChildren<SpriteRenderer>()) r.enabled = false;
            inner.enabled = core.enabled = false;
            StartCoroutine(Fireball(p, s * 1.35f, 0f, 0.62f, fire, sortingOrder + 6));
            for (int i = 0; i < 3; i++)
                StartCoroutine(Fireball(p + (Vector3)(Random.insideUnitCircle * s * 0.3f), s * Random.Range(0.6f, 0.85f), 0.04f + i * 0.05f, 0.5f, fire, sortingOrder + 7));
        }
        var flareArt = KifloVFXKit.Art("flare");
        if (flareArt != null)
        {
            var fl = KifloVFXKit.MakeSprite(root, "Flare", flareArt, boomInner, Vector3.zero, Vector2.zero, sortingLayerName, sortingOrder + 9, true);
            fl.transform.localRotation = Quaternion.Euler(0, 0, Random.Range(0f, 45f));
            fl.transform.DOScale(s * 2.2f, 0.07f).SetEase(Ease.OutQuad).SetUpdate(true).SetLink(fl.gameObject);
            fl.DOFade(0f, 0.3f).SetDelay(0.07f).SetUpdate(true).SetLink(fl.gameObject);
        }

        EnsureBoomParticles();
        KifloVFXKit.Burst(boomEmbers, p, 38, boomOuter, new Vector2(3f, 8f), new Vector2(0.1f, 0.26f), new Vector2(0.45f, 0.85f), new Vector2(0f, 0.5f));
        KifloVFXKit.Burst(boomEmbers, p, 16, boomInner, new Vector2(2f, 5f), new Vector2(0.08f, 0.18f), new Vector2(0.35f, 0.6f), new Vector2(0f, 0.4f));
        KifloVFXKit.Burst(boomSparks, p, 14, Color.white, new Vector2(4f, 9f), new Vector2(0.14f, 0.3f), new Vector2(0.2f, 0.35f));

        var seq = DOTween.Sequence().SetUpdate(true).SetLink(root.gameObject);
        seq.Append(outer.transform.DOScale(s * norm, 0.1f).SetEase(Ease.OutBack, 3.5f));
        seq.Join(fireball.transform.DOScale(s * 1.5f, 0.16f).SetEase(Ease.OutCubic));
        seq.Insert(0.16f, fireball.DOFade(0f, 0.4f).SetEase(Ease.InQuad));
        seq.Join(inner.transform.DOScale(s * 0.68f, 0.1f).SetEase(Ease.OutBack, 3.5f));
        seq.Join(core.transform.DOScale(s * 0.34f, 0.1f).SetEase(Ease.OutBack, 2f));
        seq.Join(flash.DOFade(0f, 0.25f));
        seq.Join(outer.transform.DORotate(new Vector3(0, 0, 40f), 0.5f, RotateMode.LocalAxisAdd));
        seq.Join(inner.transform.DORotate(new Vector3(0, 0, -60f), 0.5f, RotateMode.LocalAxisAdd));
        seq.Join(ring1.transform.DOScale(s * 1.9f, 0.4f).SetEase(Ease.OutCubic));
        seq.Join(ring1.DOFade(0f, 0.4f).SetEase(Ease.InQuad));
        seq.Insert(0.08f, ring2.transform.DOScale(s * 1.4f, 0.45f).SetEase(Ease.OutCubic));
        seq.Insert(0.08f, ring2.DOFade(0f, 0.45f).SetEase(Ease.InQuad));
        // Wobbly hold, then collapse.
        seq.Insert(0.13f, outer.transform.DOPunchScale(Vector3.one * s * norm * 0.08f, 0.2f, 8, 0.6f));
        seq.Insert(0.32f, outer.transform.DOScale(0f, 0.2f).SetEase(Ease.InBack));
        seq.Insert(0.30f, inner.transform.DOScale(0f, 0.2f).SetEase(Ease.InBack));
        seq.Insert(0.26f, core.transform.DOScale(0f, 0.18f).SetEase(Ease.InBack));
        seq.OnComplete(() => Destroy(root.gameObject));

        for (int i = 0; i < debrisCount; i++) StartCoroutine(Debris(p, i));
        for (int i = 0; i < smokePuffs; i++) Smoke(p, i);
    }

    private IEnumerator Fireball(Vector3 p, float size, float delay, float duration, Sprite[] frames, int order)
    {
        if (delay > 0f) yield return new WaitForSecondsRealtime(delay);
        var sr = KifloVFXKit.MakeSprite(transform, "Fireball", frames[0], Color.white, Vector3.zero, Vector2.one * size, sortingLayerName, order, false);
        sr.transform.position = p;
        sr.transform.localRotation = Quaternion.Euler(0, 0, Random.Range(0f, 360f));
        yield return KifloVFXKit.Flipbook(sr, frames, duration, true);
        if (sr != null) Destroy(sr.gameObject);
    }

    /// <summary>Cartoon smoke: puffs bloom around the blast as it collapses, drift out and fade.</summary>
    private void Smoke(Vector3 p, int i)
    {
        float a = (i / (float)Mathf.Max(1, smokePuffs)) * Mathf.PI * 2f + Random.Range(-0.25f, 0.25f);
        var dir = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
        var puffs = KifloVFXKit.Sheet("smoke_sheet", 2, 2);
        SpriteRenderer sr;
        if (puffs != null)
        {
            sr = KifloVFXKit.MakeSprite(transform, "Smoke", puffs[Random.Range(0, puffs.Length)], Color.white, Vector3.zero, Vector2.zero, sortingLayerName, sortingOrder + 2, false);
            sr.transform.localRotation = Quaternion.Euler(0, 0, Random.Range(-25f, 25f));
        }
        else
        {
            sr = KifloVFXKit.MakeOutlined(transform, "Smoke", KifloVFXKit.Circle, smokeColor, smokeOutline, 1.12f, Vector3.zero, Vector2.zero, sortingLayerName, sortingOrder + 2);
            KifloVFXKit.MakeSprite(sr.transform, "Shine", KifloVFXKit.UnderShade, new Color(1f, 1f, 1f, 0.35f), new Vector3(-0.08f, 0.1f, 0f), new Vector2(0.65f, -0.55f), sortingLayerName, sortingOrder + 3, false);
        }
        sr.transform.position = p + dir * boomSize * 0.3f;
        float size = boomSize * Random.Range(0.3f, 0.42f) * (puffs != null ? 1.5f : 1f);
        float delay = 0.16f + Random.Range(0f, 0.06f);
        var seq = DOTween.Sequence().SetUpdate(true).SetLink(sr.gameObject);
        seq.Insert(delay, sr.transform.DOScale(size, 0.18f).SetEase(Ease.OutBack, 2f));
        seq.Insert(delay, sr.transform.DOMove(p + dir * boomSize * 0.55f + Vector3.up * 0.25f, 0.6f).SetEase(Ease.OutCubic));
        seq.Insert(delay + 0.32f, sr.transform.DOScale(0f, 0.26f).SetEase(Ease.InBack));
        seq.OnComplete(() => Destroy(sr.gameObject));
    }

    private IEnumerator Debris(Vector3 p, int i)
    {
        var tr = new GameObject("Debris").transform;
        tr.SetParent(transform, false);
        tr.position = p;
        float sz = Random.Range(0.16f, 0.3f);
        var chunk = KifloVFXKit.Art("meteor_rock");
        if (chunk != null)
            KifloVFXKit.MakeSprite(tr, "Chunk", chunk, Color.white, Vector3.zero, Vector2.one * sz * 1.35f, sortingLayerName, sortingOrder + 10, false);
        else
        {
            KifloVFXKit.MakeSprite(tr, "O", KifloVFXKit.Rock, rockOutline, Vector3.zero, Vector2.one * sz * 1.2f, sortingLayerName, sortingOrder + 9, false);
            KifloVFXKit.MakeSprite(tr, "B", KifloVFXKit.Rock, i % 2 == 0 ? rockBody : boomOuter, Vector3.zero, Vector2.one * sz, sortingLayerName, sortingOrder + 10, false);
        }

        float a = (i / (float)Mathf.Max(1, debrisCount)) * Mathf.PI * 2f + Random.Range(-0.3f, 0.3f);
        Vector3 v = new Vector3(Mathf.Cos(a), Mathf.Sin(a) * 0.8f + 0.9f, 0f) * Random.Range(3.5f, 6f);
        float spin = Random.Range(-720f, 720f), life = Random.Range(0.5f, 0.75f), t = 0f;
        while (t < life && tr != null)
        {
            float dt = Time.unscaledDeltaTime;
            v.y -= 16f * dt;
            tr.position += v * dt;
            tr.Rotate(0, 0, spin * dt);
            tr.localScale = Vector3.one * (1f - Mathf.Pow(t / life, 3f));
            t += dt;
            yield return null;
        }
        if (tr != null) Destroy(tr.gameObject);
    }
}
