using UnityEngine;

public class PlayerHealth : MonoBehaviour
{
    [Header("Health")]
    [SerializeField, Min(1)] private int startingMaxHealth = 5;
    [SerializeField] private int maxHealth;
    [SerializeField] private int currentHealth;

    public int CurrentHealth => currentHealth;
    public int MaxHealth => maxHealth;
    /// <summary>True while a Grace Move (see GraceMoveController) is being resolved - TakeDamage
    /// no-ops entirely while this is set, covering every damage source that routes through it
    /// (match-based color damage, the no-match swap penalty, Madness ignite effects, etc.)
    /// without needing to touch any of those systems individually. Heal is deliberately NOT
    /// gated by this - a Grace Move blocks damage, not healing.</summary>
    public bool IsDamageImmune { get; private set; }

    /// <summary>Toggles damage immunity - Board wraps this around a Grace Move's resolution.</summary>
    public void SetDamageImmune(bool immune) => IsDamageImmune = immune;

    private void Awake()
    {
        InitializeHealth();
    }

    public void ResetForNewRun()
    {
        maxHealth = Mathf.Max(1, startingMaxHealth);
        currentHealth = maxHealth;
        PublishState();
    }

    public void ResetToFullHealth()
    {
        currentHealth = Mathf.Max(1, startingMaxHealth);
        maxHealth = currentHealth;
        PublishState();
    }

    public void SetHealth(int current, int max)
    {
        maxHealth = Mathf.Max(1, max);
        currentHealth = Mathf.Clamp(current, 0, maxHealth);
        PublishState();
    }

    public void TakeDamage(int amount = 1)
    {
        if (amount <= 0 || currentHealth <= 0) return;

        if (IsDamageImmune)
        {
            Debug.Log($"[PlayerHealth] TakeDamage({amount}) suppressed - a Grace Move is active.");
            return;
        }

        // Lethal hit: Second Wind (Vitality, once per stage) first, then Phoenix (Pyro, per run).
        if (currentHealth - amount <= 0 && (TrySecondWind() || TryRiseFromAshes())) return;

        currentHealth = Mathf.Max(0, currentHealth - amount);
        PublishState();

        if (currentHealth <= 0)
            EventBus.Publish(new GameOverEvent(0));
    }

    [Tooltip("Run stats, for Phoenix revives. Found automatically if empty.")]
    [SerializeField] private PlayerRunStats runStats;

    /// <summary>Second Wind (Vitality): once per stage, a lethal hit leaves you standing.</summary>
    private bool TrySecondWind()
    {
        if (runStats == null) runStats = FindAnyObjectByType<PlayerRunStats>();
        if (runStats == null || !runStats.TrySecondWind(out int healthAfter)) return false;

        currentHealth = Mathf.Clamp(healthAfter, 1, maxHealth);
        Debug.Log($"[PlayerHealth] Second Wind! Lethal hit prevented - {currentHealth} HP.");
        PublishState();
        VitalityFX.Popup("SECOND WIND!", null, 6.5f);
        return true;
    }

    /// <summary>Phoenix: if a revive is left, come back with its HP and announce it (Board sets
    /// tiles on fire, see PhoenixRisenEvent).</summary>
    private bool TryRiseFromAshes()
    {
        if (runStats == null) runStats = FindAnyObjectByType<PlayerRunStats>();
        if (runStats == null || !runStats.TryConsumePhoenix(out int reviveHealth, out int fireTiles)) return false;

        currentHealth = Mathf.Clamp(reviveHealth, 1, maxHealth);
        Debug.Log($"[PlayerHealth] Phoenix! Lethal hit prevented - back to {currentHealth} HP, {runStats.PhoenixChargesLeft} revive(s) left.");
        PublishState();
        EventBus.Publish(new PhoenixRisenEvent(currentHealth, fireTiles));
        return true;
    }

    /// <summary>Restores HP without changing maxHealth. Clamped to maxHealth.</summary>
    public void Heal(int amount)
    {
        if (amount <= 0 || currentHealth <= 0) return;
        int overflow = Mathf.Max(0, currentHealth + amount - maxHealth);
        currentHealth = Mathf.Min(maxHealth, currentHealth + amount);
        PublishState();
        if (overflow > 0) PayOverheal(overflow);
    }

    /// <summary>Overheal (Vitality): healing past full health turns into coins and score.</summary>
    private void PayOverheal(int overflowHp)
    {
        if (runStats == null) runStats = FindAnyObjectByType<PlayerRunStats>();
        if (runStats == null) return;
        int coins = runStats.OverhealCoinsPerHp * overflowHp;
        int score = runStats.OverhealScorePerHp * overflowHp;
        if (coins <= 0 && score <= 0) return;

        if (coins > 0 && CurrencyManager.Instance != null) CurrencyManager.Instance.Add(coins, "Overheal");
        if (score > 0 && Board.Instance != null) Board.Instance.AddBonusScore(score);
        VitalityFX.Popup(coins > 0 ? $"OVERHEAL +{coins}c" : $"OVERHEAL +{score}", null, 4.5f);
    }

    /// <summary>Raises the health ceiling for the rest of this run (a powerup effect). Also heals by the same amount unless healToFull is set.</summary>
    public void IncreaseMaxHealth(int amount, bool healToFull = false)
    {
        if (amount <= 0) return;
        maxHealth += amount;
        currentHealth = healToFull ? maxHealth : Mathf.Min(maxHealth, currentHealth + amount);
        PublishState();
    }

    private void InitializeHealth()
    {
        if (maxHealth <= 0)
            maxHealth = startingMaxHealth;

        if (currentHealth <= 0 || currentHealth > maxHealth)
            currentHealth = maxHealth;

        PublishState();
    }

    private void PublishState()
    {
        EventBus.Publish(new HealthChangedEvent(currentHealth, maxHealth));
    }
}
