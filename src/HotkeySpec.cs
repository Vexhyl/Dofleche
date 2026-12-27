using System.Runtime.InteropServices;
using System.Windows.Input;

namespace Dofleche;

/// <summary>Une touche ou, si Mouse est renseigné, un bouton de souris, avec ses modificateurs.</summary>
public sealed record HotkeySpec(ModifierKeys Modifiers, Key Key, MouseButton? Mouse = null)
{
    /// <summary>Vrai si Windows retire cette touche aux autres applications alors qu'elle sert couramment seule.</summary>
    public bool BlocksOrdinaryKey =>
        Mouse is null && Modifiers is (ModifierKeys.None or ModifierKeys.Shift) && Key is not (>= Key.F1 and <= Key.F24);

    public override string ToString()
    {
        var parts = new List<string>();
        if (Modifiers.HasFlag(ModifierKeys.Control)) parts.Add("Ctrl");
        if (Modifiers.HasFlag(ModifierKeys.Alt)) parts.Add("Alt");
        if (Modifiers.HasFlag(ModifierKeys.Shift)) parts.Add("Maj");
        if (Modifiers.HasFlag(ModifierKeys.Windows)) parts.Add("Win");
        parts.Add(Mouse is { } button ? MouseName(button) : KeyName(Key));
        return string.Join("+", parts);
    }

    private static string MouseName(MouseButton button) => button switch
    {
        MouseButton.Left => "Clic gauche",
        MouseButton.Right => "Clic droit",
        MouseButton.Middle => "Clic molette",
        MouseButton.XButton1 => "Souris 4",
        _ => "Souris 5"
    };

    private static string KeyName(Key key)
    {
        switch (key)
        {
            case Key.Right: return "→";
            case Key.Left: return "←";
            case Key.Up: return "↑";
            case Key.Down: return "↓";
            case Key.Space: return "Espace";
            case Key.Enter: return "Entrée";
            case Key.Back: return "Retour arrière";
            case Key.Delete: return "Suppr";
            case Key.Insert: return "Inser";
            case Key.Home: return "Début";
            case Key.End: return "Fin";
            case Key.PageUp: return "Page préc.";
            case Key.PageDown: return "Page suiv.";
            case Key.CapsLock: return "Verr. maj.";
            case Key.NumLock: return "Verr. num.";
            case Key.Scroll: return "Arrêt défil.";
            case Key.PrintScreen: return "Impr. écran";
            case Key.Escape: return "Échap";
            case >= Key.D0 and <= Key.D9: return key.ToString()[1..];
            case >= Key.NumPad0 and <= Key.NumPad9: return "Pavé " + key.ToString()[^1];
            case Key.Add: return "Pavé +";
            case Key.Subtract: return "Pavé -";
            case Key.Multiply: return "Pavé *";
            case Key.Divide: return "Pavé /";
            case Key.Decimal: return "Pavé .";
        }
        // Les touches de ponctuation dépendent de la disposition du clavier : on affiche leur caractère.
        if (key.ToString().StartsWith("Oem", StringComparison.Ordinal))
        {
            var c = (char)(MapVirtualKey((uint)KeyInterop.VirtualKeyFromKey(key), 2) & 0xFFFF);
            if (c > ' ') return c.ToString();
        }
        return key.ToString();
    }

    [DllImport("user32.dll", EntryPoint = "MapVirtualKeyW")]
    private static extern uint MapVirtualKey(uint code, uint mapType);
}
