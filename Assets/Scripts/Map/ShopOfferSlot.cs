using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Put this on the offer prefab (one card in the shop) and drag its child objects into the fields.
/// ShopScreenUI spawns one per offer and calls Bind(). Every field except buyButton is optional.
/// </summary>
public class ShopOfferSlot : MonoBehaviour
{
    [SerializeField] private Image icon;
    [SerializeField] private TMP_Text titleText;
    [SerializeField] private TMP_Text descriptionText;
    [SerializeField] private TMP_Text priceText;
    [Tooltip("Optional. Shows how many copies are left (see stockFormat). If left empty, the count is " +
             "added to the end of the title instead.")]
    [SerializeField] private TMP_Text stockText;
    [Tooltip("{0} = copies left, {1} = copies the offer started with.")]
    [SerializeField] private string stockFormat = "x{0} left";
    [Tooltip("Optional. Shows the level this purchase grants (\"NEW\", \"Lv 3/5\", \"MAX\"). If left empty, " +
             "the badge is added to the end of the title instead.")]
    [SerializeField] private TMP_Text levelText;
    [Tooltip("Optional. Neon edge recolored to the powerup's family. If empty, the first NeonPulse in " +
             "this card's children is used.")]
    [SerializeField] private NeonPulse familyGlow;
    [Tooltip("Put the family name (STORM, PYRO, ...) in its color in front of the description.")]
    [SerializeField] private bool showFamilyTag = true;
    [SerializeField] private Button buyButton;
    [Tooltip("Shown instead of the buy button once sold out (e.g. a 'SOLD' overlay). Optional.")]
    [SerializeField] private GameObject soldRoot;
    [SerializeField] private Color affordableColor = Color.white;
    [SerializeField] private Color unaffordableColor = new Color(1f, 0.4f, 0.4f);

    /// <summary>Binds a shop offer, including its level badge and that level's description.</summary>
    public void Bind(ShopManager.ShopOffer offer, bool canAfford, Action onBuy)
    {
        var p = offer.powerup;
        bool maxed = !p.repeatable && offer.nextLevel > p.LevelCount;
        bool soldOut = offer.stock <= 0;
        // Sold out: describe the level that was just bought rather than one that isn't for sale.
        int describeLevel = maxed || soldOut ? Mathf.Max(1, offer.nextLevel - 1) : offer.nextLevel;
        string badge = maxed ? "MAX"
            : soldOut ? (p.repeatable ? "" : $"Lv {describeLevel}/{p.LevelCount}")
            : p.LevelLabel(offer.nextLevel);
        Bind(p, offer.price, offer.stock, offer.maxStock, canAfford, onBuy, badge, p.DescriptionForLevel(describeLevel));
    }

    public void Bind(PowerupDefinition powerup, int price, int stock, int maxStock, bool canAfford, Action onBuy)
        => Bind(powerup, price, stock, maxStock, canAfford, onBuy, "", powerup.description);

    private void Bind(PowerupDefinition powerup, int price, int stock, int maxStock, bool canAfford, Action onBuy,
        string levelBadge, string descriptionLine)
    {
        bool soldOut = stock <= 0;

        if (icon != null)
        {
            icon.sprite = powerup.icon;
            icon.enabled = powerup.icon != null;
        }

        // Family color: neon edge, level badge and a family tag on the description.
        var family = powerup.family;
        if (familyGlow == null) familyGlow = GetComponentInChildren<NeonPulse>(true);
        if (familyGlow != null) familyGlow.SetColor(PowerupFamilyStyle.ColorOf(family));
        if (showFamilyTag && family != PowerupFamily.None)
            descriptionLine = $"<b>{PowerupFamilyStyle.Tag(family)}</b>  {descriptionLine}";

        string stockLabel = soldOut ? "" : string.Format(stockFormat, stock, maxStock);
        string title = powerup.title;
        if (levelText != null)
        {
            levelText.text = levelBadge;
            levelText.color = PowerupFamilyStyle.ColorOf(family);
        }
        else if (!string.IsNullOrEmpty(levelBadge))
            title = $"{title} <size=70%>{PowerupFamilyStyle.Colorize(levelBadge, family)}</size>";

        if (stockText != null)
        {
            stockText.text = stockLabel;
            if (titleText != null) titleText.text = title;
        }
        else if (titleText != null)
        {
            titleText.text = soldOut ? title : $"{title}  <size=70%>({stockLabel})</size>";
        }

        if (descriptionText != null) descriptionText.text = descriptionLine;
        if (priceText != null)
        {
            priceText.text = price.ToString();
            priceText.color = canAfford ? affordableColor : unaffordableColor;
        }
        if (soldRoot != null) soldRoot.SetActive(soldOut);

        if (buyButton != null)
        {
            buyButton.onClick.RemoveAllListeners();
            buyButton.onClick.AddListener(() => onBuy?.Invoke());
            buyButton.interactable = !soldOut && canAfford;
        }
    }
}
