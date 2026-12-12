using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Shop screen: shows ShopManager's priced offers, lets the player buy, reroll, or leave.
/// Replaces the old powerup selection screen.
///
/// Put this on an ALWAYS-ACTIVE object (not on shopPanel itself) so it can hear events while the
/// panel is hidden.
///
/// Setup:
///  - shopPanel:      the panel shown while in a shop (hidden in Start).
///  - offersContainer: parent for the offer cards (give it a Horizontal/Vertical/Grid Layout Group).
///  - slotPrefab:     a card with a ShopOfferSlot component (see ShopOfferSlot).
///  - rerollButton / rerollCostText: optional; the button is greyed out when you can't afford it.
///  - leaveButton:    leaves the shop and returns to the map.
///  - coinText:       optional wallet display.
/// </summary>
public class ShopScreenUI : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private GameObject shopPanel;
    [SerializeField] private Transform offersContainer;
    [SerializeField] private ShopOfferSlot slotPrefab;
    [SerializeField] private Button rerollButton;
    [SerializeField] private TMP_Text rerollCostText;
    [SerializeField] private Button leaveButton;
    [SerializeField] private TMP_Text coinText;

    [Header("Text")]
    [Tooltip("{0} is replaced with the reroll price.")]
    [SerializeField] private string rerollFormat = "Reroll ({0})";

    private readonly List<GameObject> spawned = new List<GameObject>();
    private int hideVersion;

    private void OnEnable()
    {
        Unsub();
        EventBus.Subscribe<ShopOpenedEvent>(HandleOpened);
        EventBus.Subscribe<ShopOffersChangedEvent>(HandleOffersChanged);
        EventBus.Subscribe<ShopClosedEvent>(HandleClosed);
        EventBus.Subscribe<CurrencyChangedEvent>(HandleCurrency);

        if (rerollButton != null)
        {
            rerollButton.onClick.RemoveAllListeners();
            rerollButton.onClick.AddListener(() => ShopManager.Instance?.Reroll());
        }
        if (leaveButton != null)
        {
            leaveButton.onClick.RemoveAllListeners();
            leaveButton.onClick.AddListener(() => ShopManager.Instance?.Leave());
        }
        if (coinText != null && CurrencyManager.Instance != null)
            coinText.text = CurrencyManager.Instance.Balance.ToString();
    }

    private void OnDisable() => Unsub();

    private void Unsub()
    {
        EventBus.Unsubscribe<ShopOpenedEvent>(HandleOpened);
        EventBus.Unsubscribe<ShopOffersChangedEvent>(HandleOffersChanged);
        EventBus.Unsubscribe<ShopClosedEvent>(HandleClosed);
        EventBus.Unsubscribe<CurrencyChangedEvent>(HandleCurrency);
    }

    private void Start()
    {
        if (shopPanel != null) shopPanel.SetActive(false);
    }

    private void HandleOpened(ShopOpenedEvent evt)
    {
        hideVersion++; // cancels the clean-up of a close that's still animating out
        UIAnim.SetActive(shopPanel, true);
        Refresh();
    }

    private void HandleOffersChanged(ShopOffersChangedEvent evt) => Refresh();

    private void HandleClosed(ShopClosedEvent evt)
    {
        // Animate out (UIPanelTween, if present), then remove the offer cards.
        int version = ++hideVersion;
        UIAnim.SetActive(shopPanel, false, () => { if (version == hideVersion) Clear(); });
    }

    private void HandleCurrency(CurrencyChangedEvent evt)
    {
        if (coinText != null) coinText.text = evt.Balance.ToString();
        var shop = ShopManager.Instance;
        if (shop != null && shop.IsOpen) Refresh(); // affordability changed
    }

    private void Clear()
    {
        foreach (var go in spawned)
            if (go != null) Destroy(go);
        spawned.Clear();
    }

    private void Refresh()
    {
        var shop = ShopManager.Instance;
        var wallet = CurrencyManager.Instance;
        if (shop == null || !shop.IsOpen || slotPrefab == null || offersContainer == null) return;

        Clear();

        var offers = shop.Offers;
        for (int i = 0; i < offers.Count; i++)
        {
            var offer = offers[i];
            if (offer.powerup == null) continue;

            var slot = Instantiate(slotPrefab, offersContainer);
            spawned.Add(slot.gameObject);

            int index = i; // capture per-slot, not the loop variable
            bool canAfford = wallet != null && wallet.CanAfford(offer.price);
            slot.Bind(offer.powerup, offer.price, offer.stock, offer.maxStock, canAfford, () => shop.Purchase(index));
        }

        int rerollCost = shop.RerollCost;
        if (rerollCostText != null) rerollCostText.text = string.Format(rerollFormat, rerollCost);
        if (rerollButton != null) rerollButton.interactable = wallet != null && wallet.CanAfford(rerollCost);
    }
}
