using System.Text.Json;
using System.Text.Json.Serialization;
using KomorebiStatus.Shell;
using Microsoft.Win32;

namespace KomorebiStatus;

internal enum Theme { System, Light, Dark }

internal sealed record Preferences(
    Anchor Position = Anchor.Auto,
    Theme Theme = Theme.System,
    bool HideEmpty = false,
    bool Numbered = false,
    bool ShowTitle = true,
    bool Compact = false)
{
    private static readonly string PathName = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "KomorebiStatus", "settings.json");
    private static readonly JsonSerializerOptions Format = new()
    {
        WriteIndented = true, Converters = { new JsonStringEnumConverter(allowIntegerValues:false) }
    };

    public bool IsDark()
    {
        if (Theme != Theme.System) return Theme == Theme.Dark;
        try
        {
            return Registry.GetValue(
                @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize",
                "SystemUsesLightTheme", 1) is 0;
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or IOException or System.Security.SecurityException)
        {
            return false;
        }
    }

    public static Preferences Load()
    {
        try
        {
            return JsonSerializer.Deserialize<Preferences>(File.ReadAllText(PathName), Format) ?? new();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            return new();
        }
    }

    public void Save()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(PathName)!);
        File.WriteAllText(PathName + ".new", JsonSerializer.Serialize(this, Format));
        File.Move(PathName + ".new", PathName, overwrite:true);
    }
}
