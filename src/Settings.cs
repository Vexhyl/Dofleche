using System.IO;
using System.Text.Json;
using System.Windows.Input;

namespace Dofleche;

public sealed class Settings
{
    public string RouteText { get; set; } = "";
    public int Index { get; set; }
    public string? RoutesFolder { get; set; }
    /// <summary>Fichier d'où vient l'itinéraire affiché.</summary>
    public string? RouteFile { get; set; }
    public HotkeySpec Next { get; set; } = new(ModifierKeys.Control, Key.F10);
    public HotkeySpec Previous { get; set; } = new(ModifierKeys.Control, Key.F9);
    public HotkeySpec Toggle { get; set; } = new(ModifierKeys.Control, Key.F8);
    public double? Left { get; set; }
    public double? Top { get; set; }
    public double Scale { get; set; } = 1;
    public double Opacity { get; set; } = 0.9;
    public bool ArrowOnly { get; set; }
    public bool NoBackground { get; set; }
    public bool Outline { get; set; } = true;
    public string ArrowColor { get; set; } = DefaultArrowColor;

    public const string DefaultArrowColor = "#FFC83D";

    private static string FilePath => Path.Combine(AppContext.BaseDirectory, "reglages.json");

    public static Settings Load()
    {
        try
        {
            return File.Exists(FilePath)
                ? JsonSerializer.Deserialize<Settings>(File.ReadAllText(FilePath)) ?? new()
                : new();
        }
        catch (Exception e) when (e is JsonException or IOException or UnauthorizedAccessException)
        {
            return new();
        }
    }

    public void Save() => File.WriteAllText(FilePath, JsonSerializer.Serialize(this));
}
