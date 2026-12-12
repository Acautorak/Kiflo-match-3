using UnityEngine;

/// <summary>Tile Collector plaque (top band): tiles grabbed + time left. Driven by
/// TileCollectorProgressEvent.</summary>
public class TileGrabHud : ModeHudBase
{
    private int collected;
    private float left, duration;

    protected override void OnEnable() { base.OnEnable(); EventBus.Subscribe<TileCollectorProgressEvent>(OnProgress); }
    protected override void OnDisable() { base.OnDisable(); EventBus.Unsubscribe<TileCollectorProgressEvent>(OnProgress); }

    protected override void OnShow()
    {
        collected = 0; left = duration = 0f;
        SetValue("x0", false);
        SetSub("Tap tiles to grab them!");
        SetBar(1f, primary);
        SetPips(0, 0);
    }

    private void OnProgress(TileCollectorProgressEvent e)
    {
        duration = e.Duration;
        left = e.Duration - e.Elapsed;
        if (e.TilesCollected != collected)
        {
            bool more = e.TilesCollected > collected;
            collected = e.TilesCollected;
            SetValue("x" + collected, more);
            if (more) BurstAtValue(6);
        }
    }

    protected override void Tick(float t, float dt)
    {
        if (duration <= 0f) return;
        float k = left / duration;
        Color c = left < 4f ? Color.Lerp(primary, Color.white, 0.5f + 0.5f * Mathf.Sin(t * 14f)) : Color.Lerp(secondary, primary, k);
        SetBar(k, c);
        SetSub("GRAB FAST  " + Seconds(left));
    }

    protected override void OnHide(bool survived) =>
        FeatureModeFrame.ReportResult(featureId, collected == 1 ? "1 tile grabbed" : collected + " tiles grabbed");
}
