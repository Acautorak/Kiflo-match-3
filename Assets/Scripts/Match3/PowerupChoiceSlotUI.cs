using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// One tappable slot in the powerup picker. Bind() populates its visuals from a PowerupDefinition
/// and wires the button to report the pick back to whoever bound it (see PowerupSelectionUI).
/// </summary>
public class PowerupChoiceSlotUI : MonoBehaviour
{
    [SerializeField] private TextMeshProUGUI titleText;
    [SerializeField] private TextMeshProUGUI descriptionText;
    [SerializeField] private Image iconImage;
    [SerializeField] private Button selectButton;

    private PowerupDefinition assigned;
    private System.Action<PowerupDefinition> onSelected;

    private void Awake()
    {
        if (selectButton != null)
            selectButton.onClick.AddListener(HandleClicked);
    }

    public void Bind(PowerupDefinition powerup, System.Action<PowerupDefinition> onSelectedCallback)
    {
        assigned = powerup;
        onSelected = onSelectedCallback;

        // Show the level this pick would grant (and that level's text), not just the general blurb.
        int nextLevel = 1;
        if (powerup != null)
        {
            var stats = FindAnyObjectByType<PlayerRunStats>();
            nextLevel = (stats != null ? stats.GetPowerupLevel(powerup) : 0) + 1;
        }
        string badge = powerup != null ? powerup.LevelLabel(nextLevel) : "";
        if (titleText != null)
            titleText.text = powerup == null ? string.Empty
                : string.IsNullOrEmpty(badge) ? powerup.title : $"{powerup.title} <size=70%>{badge}</size>";
        if (descriptionText != null) descriptionText.text = powerup != null ? powerup.DescriptionForLevel(nextLevel) : string.Empty;
        if (iconImage != null)
        {
            iconImage.sprite = powerup != null ? powerup.icon : null;
            iconImage.enabled = powerup != null && powerup.icon != null;
        }

        gameObject.SetActive(powerup != null);
    }

    private void HandleClicked() => onSelected?.Invoke(assigned);
}
