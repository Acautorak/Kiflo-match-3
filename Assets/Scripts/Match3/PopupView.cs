using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Dumb display piece for a single popup - knows nothing about queues or GameManager, just how
/// to show a PopupRequest's content and report back when it's closed. PopupManager is the only
/// thing that should call Show().
///
/// Layout (built by Kiflo > Arrange UI): a dimmed full-screen backdrop (root) holding a card that
/// sizes itself to its content - optional icon, small eyebrow label ("TIP  1/3"), title, divider,
/// body text and one full-width button. Parts with nothing to show (no icon, no eyebrow) collapse.
///
/// Wires a single static button already placed in the scene (under ButtonParent) rather than
/// instantiating one from a prefab - popups only ever have one button.
/// </summary>
public class PopupView : MonoBehaviour
{
    [SerializeField] private GameObject root;
    [SerializeField] private TMP_Text titleText;
    [SerializeField] private TMP_Text bodyText;
    [SerializeField] private PopupButtonView button;

    [Header("Optional")]
    [SerializeField] private Image iconImage;
    [SerializeField] private TMP_Text eyebrowText;

    [Header("Button labels (used when a request has no custom button)")]
    [SerializeField] private string nextLabel = "Next";
    [SerializeField] private string doneLabel = "Got it!";

    private Action onClosedCallback;

    private void Awake()
    {
        if (root != null) root.SetActive(false);
    }

    public void Show(PopupRequest request, Action onClosed)
    {
        onClosedCallback = onClosed;

        if (titleText != null) titleText.text = request.Title ?? string.Empty;
        if (bodyText != null) bodyText.text = request.Body ?? string.Empty;

        if (iconImage != null)
        {
            iconImage.sprite = request.Icon;
            iconImage.gameObject.SetActive(request.Icon != null);
        }

        if (eyebrowText != null)
        {
            string eyebrow = request.Eyebrow ?? string.Empty;
            if (request.PageCount > 1)
                eyebrow = string.IsNullOrEmpty(eyebrow)
                    ? $"{request.PageNumber}/{request.PageCount}"
                    : $"{eyebrow}  ·  {request.PageNumber}/{request.PageCount}";
            eyebrowText.text = eyebrow;
            eyebrowText.gameObject.SetActive(!string.IsNullOrEmpty(eyebrow));
        }

        var option = request.Button ?? new PopupButtonOption
        {
            Label = request.PageNumber < request.PageCount ? nextLabel : doneLabel
        };

        if (button == null)
            Debug.LogWarning("[PopupView] No button assigned - can't wire up the popup's button.");
        else
            button.Setup(option.Label, () => HandleButtonClicked(option));

        if (root != null) UIAnim.SetActive(root, true);
    }

    private void HandleButtonClicked(PopupButtonOption option)
    {
        // Close BEFORE invoking OnClick: OnClick often triggers further game-flow logic that may
        // itself need to call GameManager.SetState, which gets silently blocked while GameManager
        // still thinks this popup is open. Closing first means we're fully out of Popup state
        // before OnClick runs.
        if (option.ClosesPopup)
        {
            Close();
            option.OnClick?.Invoke();
        }
        else
        {
            option.OnClick?.Invoke();
        }
    }

    private void Close()
    {
        if (root != null) UIAnim.SetActive(root, false);
        var callback = onClosedCallback;
        onClosedCallback = null;
        callback?.Invoke();
    }
}
