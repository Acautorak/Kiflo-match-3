using UnityEngine;

/// <summary>Kebab Karnage plaque (top band): time left, kebabs smashed, timer bar that turns red and
/// throbs in the last seconds. Driven by KebabKarnageProgressEvent.</summary>
public class KebabHud : ModeHudBase
{
    private int broken;
    private float left, duration;

    protected override void OnEnable() { base.OnEnable(); EventBus.Subscribe<KebabKarnageProgressEvent>(OnProgress); }
    protected override void OnDisable() { base.OnDisable(); EventBus.Unsubscribe<KebabKarnageProgressEvent>(OnProgress); }

    protected override void OnShow()
    {
        broken = 0; left = duration = 0f;
        SetValue("x0", false);
        SetSub("Tap the kebabs!");
        SetBar(1f, primary);
        SetPips(0, 0);
    }

    private void OnProgress(KebabKarnageProgressEvent e)
    {
        duration = e.Duration;
        left = e.Duration - e.Elapsed;
        if (e.AsteroidsBroken != broken)
        {
            bool more = e.AsteroidsBroken > broken;
            broken = e.AsteroidsBroken;
            SetValue("x" + broken, more);
            if (more) BurstAtValue(8);
        }
    }

    protected override void Tick(float t, float dt)
    {
        if (duration <= 0f) return;
        float k = left / duration;
        Color c = left < 5f ? Color.Lerp(secondary, Color.white, 0.5f + 0.5f * Mathf.Sin(t * 14f)) : Color.Lerp(secondary, primary, k);
        SetBar(k, c);
        SetSub("SURVIVE  " + Seconds(left));
    }

    protected override void OnHide(bool survived) =>
        FeatureModeFrame.ReportResult(featureId, broken == 1 ? "1 kebab smashed" : broken + " kebabs smashed");
}
