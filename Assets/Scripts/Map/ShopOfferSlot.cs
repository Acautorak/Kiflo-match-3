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
    [SerializeField] private Button buyButton;
    [Tooltip("Shown instead of the buy button once sold out (e.g. a 'SOLD' overlay). Optional.")]
    [SerializeField] private GameObject soldRoot;
    [SerializeField] private Color affordableColor = Color.white;
    [SerializeField] private Color unaffordableColor = new Color(1f, 0.4f, 0.4f);

    public void Bind(PowerupDefinition powerup, int price, int stock, int maxStock, bool canAfford, Action onBuy)
    {
        bool soldOut = stock <= 0;

        if (icon != null)
        {
            icon.sprite = powerup.icon;
            icon.enabled = powerup.icon != null;
        }

        string stockLabel = soldOut ? "" : string.Format(stockFormat, stock, maxStock);
        if (stockText != null)
        {
            stockText.text = stockLabel;
            if (titleText != null) titleText.text = powerup.title;
        }
        else if (titleText != null)
        {
            titleText.text = soldOut ? powerup.title : $"{powerup.title}  <size=70%>({stockLabel})</size>";
        }

        if (descriptionText != null) descriptionText.text = powerup.description;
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
