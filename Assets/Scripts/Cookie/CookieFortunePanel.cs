using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The "you crack open the cookie" panel: fortune flavor text plus whatever powerup Cookie Smash
/// just rolled, with a single dismiss button. Same optional-reference/callback shape as
/// KebabKarnageIntroPopup (Show(...) takes a callback, fires it on dismiss) so CookieSmashManager
/// can wait on it the same way KebabKarnageManager waits on its intro popup.
///
/// Assumes TextMeshPro - swap the TMP_Text fields for UnityEngine.UI.Text if this project isn't
/// using TMP.
/// </summary>
public class CookieFortunePanel : MonoBehaviour
{
    [SerializeField] private GameObject root; // the panel's own root GameObject, toggled active/inactive
    [SerializeField] private TMP_Text fortuneText;
    [SerializeField] private TMP_Text powerupTitleText;
    [SerializeField] private TMP_Text powerupDescriptionText;
    [SerializeField] private Image powerupIcon;
    [SerializeField] private GameObject powerupSection; // parent of the three fields above - hidden if no powerup was granted
    [SerializeField] private Button dismissButton;

    private System.Action _onDismissed;

    private void Awake()
    {
        if (dismissButton != null) dismissButton.onClick.AddListener(HandleDismissClicked);
        if (root != null) root.SetActive(false);
    }

    /// <summary>Shows the panel populated with the given fortune line and (optionally) the
    /// granted powerup's presentation fields. Pass a null powerup to hide that section entirely -
    /// keeps this panel reusable even if Cookie Smash is ever configured to grant nothing.</summary>
    public void Show(string fortune, PowerupDefinition grantedPowerup, System.Action onDismissed, int grantedLevel = 0)
    {
        _onDismissed = onDismissed;

        if (fortuneText != null) fortuneText.text = fortune;

        bool hasPowerup = grantedPowerup != null;
        if (powerupSection != null) powerupSection.SetActive(hasPowerup);
        if (hasPowerup)
        {
            // Family color on the title, family tag in front of the description, glow behind the icon.
            var family = grantedPowerup.family;
            string badge = grantedLevel > 0 ? grantedPowerup.LevelLabel(grantedLevel) : "";
            string title = PowerupFamilyStyle.Colorize(grantedPowerup.title, family);
            if (powerupTitleText != null)
                powerupTitleText.text = string.IsNullOrEmpty(badge) ? title : $"{title} <size=70%>{badge}</size>";
            string desc = grantedLevel > 0 ? grantedPowerup.DescriptionForLevel(grantedLevel) : grantedPowerup.description;
            if (family != PowerupFamily.None) desc = $"<b>{PowerupFamilyStyle.Tag(family)}</b>  {desc}";
            if (powerupDescriptionText != null) powerupDescriptionText.text = desc;
            SetIconGlow(PowerupFamilyStyle.ColorOf(family));
            if (powerupIcon != null)
            {
                powerupIcon.sprite = grantedPowerup.icon;
                powerupIcon.enabled = grantedPowerup.icon != null;
            }
        }

        if (root != null) UIAnim.SetActive(root, true);
    }

    private Image iconGlow;

    /// <summary>Family-colored neon frame behind the powerup icon (built once, recolored per show).</summary>
    private void SetIconGlow(Color color)
    {
        if (powerupIcon == null) return;
        if (iconGlow == null)
        {
            var iconRt = powerupIcon.rectTransform;
            var go = new GameObject("FamilyGlow", typeof(RectTransform)) { layer = powerupIcon.gameObject.layer };
            var rt = (RectTransform)go.transform;
            rt.SetParent(iconRt.parent, false);
            rt.SetSiblingIndex(iconRt.GetSiblingIndex()); // just behind the icon
            rt.anchorMin = iconRt.anchorMin;
            rt.anchorMax = iconRt.anchorMax;
            rt.pivot = iconRt.pivot;
            rt.anchoredPosition = iconRt.anchoredPosition;
            rt.sizeDelta = iconRt.sizeDelta + new Vector2(28f, 28f);
            iconGlow = go.AddComponent<Image>();
            iconGlow.sprite = PowerupFamilyStyle.RoundedRing;
            iconGlow.type = Image.Type.Sliced;
            iconGlow.raycastTarget = false;
            go.AddComponent<NeonPulse>();
        }
        iconGlow.color = color;
        var pulse = iconGlow.GetComponent<NeonPulse>();
        if (pulse != null) pulse.SetColor(color);
    }

    private void HandleDismissClicked()
    {
        if (root != null) UIAnim.SetActive(root, false);

        var callback = _onDismissed;
        _onDismissed = null;
        callback?.Invoke();
    }
}
