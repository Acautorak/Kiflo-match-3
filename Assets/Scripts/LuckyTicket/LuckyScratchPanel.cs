using System;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// One scratchable window on the ticket: a ScratchSurface (the foil) sitting over a reward
/// icon/text that's already there, just covered - scratching doesn't create the content, it
/// uncovers it. LuckyScratchTicketManager assigns the reward via Setup() right before the ticket
/// becomes interactive, then listens for OnRevealed to apply it and check win/lose.
/// </summary>
[RequireComponent(typeof(ScratchSurface))]
public class LuckyScratchPanel : MonoBehaviour
{
    [Header("Reward Display (sits underneath the foil)")]
    [SerializeField] private Image rewardIcon;
    [SerializeField] private TextMeshProUGUI rewardText;
    [Tooltip("Optional - a small grow/pop tween plays on this once revealed. Leave unassigned to skip.")]
    [SerializeField] private Transform popTarget;

    [Tooltip("Optional - tinted toward the reward's family color under the foil. If empty, a child named " +
             "\"Back\" is used.")]
    [SerializeField] private Image familyBack;
    [Range(0f, 1f)] [SerializeField] private float familyBackTint = 0.35f;

    private ScratchSurface scratchSurface;
    private Color backBase;
    private Color textBase;
    private bool basesCaptured;

    public ScratchRewardDefinition AssignedReward { get; private set; }
    /// <summary>This panel's foil (safe to read before Awake has run).</summary>
    public ScratchSurface Surface => scratchSurface != null ? scratchSurface : (scratchSurface = GetComponent<ScratchSurface>());
    public bool IsRevealed => scratchSurface != null && scratchSurface.IsRevealed;

    /// <summary>Raised once this panel is fully scratched - passes itself so the manager can read AssignedReward.</summary>
    public event Action<LuckyScratchPanel> OnRevealed;

    private void Awake()
    {
        Surface.OnFullyRevealed += HandleFullyRevealed;
    }

    private void OnDestroy()
    {
        if (scratchSurface != null) scratchSurface.OnFullyRevealed -= HandleFullyRevealed;
    }

    /// <summary>Called by LuckyScratchTicketManager right after rolling this panel's reward,
    /// before the player can scratch anything. Also resets the foil, so panels can be reused
    /// across multiple ticket instances instead of being instantiated fresh every time.</summary>
    public void Setup(ScratchRewardDefinition reward)
    {
        AssignedReward = reward;
        Surface.ResetSurface();

        if (rewardIcon != null)
        {
            rewardIcon.sprite = reward != null ? reward.icon : null;
            rewardIcon.enabled = reward != null && reward.icon != null;
        }
        if (rewardText != null)
            rewardText.text = reward != null ? reward.BuildDisplayText() : string.Empty;

        ApplyFamilyColor(reward);
    }

    /// <summary>Colors what sits UNDER the foil (back plate + reward text) by the reward's family, so
    /// nothing gives the result away before it's scratched.</summary>
    private void ApplyFamilyColor(ScratchRewardDefinition reward)
    {
        if (familyBack == null)
        {
            var back = transform.Find("Back");
            if (back != null) familyBack = back.GetComponent<Image>();
        }
        if (!basesCaptured)
        {
            if (familyBack != null) backBase = familyBack.color;
            if (rewardText != null) textBase = rewardText.color;
            basesCaptured = true;
        }

        if (reward == null)
        {
            if (familyBack != null) familyBack.color = backBase;
            if (rewardText != null) rewardText.color = textBase;
            return;
        }

        Color fam = PowerupFamilyStyle.ColorOf(reward.Family);
        if (familyBack != null) familyBack.color = Color.Lerp(backBase, fam, familyBackTint);
        if (rewardText != null) rewardText.color = Color.Lerp(fam, Color.white, 0.15f);
    }

    /// <summary>Skip button / timeout path - see LuckyScratchTicketManager.RevealAllRemaining.</summary>
    public void ForceReveal() => Surface.RevealFully();

    private void HandleFullyRevealed()
    {
        if (popTarget != null)
        {
            popTarget.localScale = Vector3.one * 0.85f;
            DOTween.Sequence()
                .Append(popTarget.DOScale(1.15f, 0.12f).SetEase(Ease.OutBack))
                .Append(popTarget.DOScale(1f, 0.08f));
        }

        OnRevealed?.Invoke(this);
    }
}
