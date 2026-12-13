using UnityEngine;

/// <summary>
/// Feedback for the Vitality family's saves (Thick Skin, Second Wind, Overheal): a floating label
/// over the top of the board in Vitality green, using the game's ComboPopupText.
/// </summary>
public static class VitalityFX
{
    public static readonly Color Green = PowerupFamilyStyle.ColorOf(PowerupFamily.Vitality);

    /// <summary>Pops `text` just above the top-centre of the board.</summary>
    public static void Popup(string text, Color? color = null, float size = 5.5f)
    {
        var board = Board.Instance;
        Vector3 pos = board != null
            ? board.GridToWorldPosition(board.Width / 2, board.Height - 1) + Vector3.up * 0.8f
            : Vector3.zero;
        ComboPopupText.CreateRuntime(pos).Play(text, color ?? Green, size, 0.9f, 1f, 1.35f, 0.15f);
    }
}
