using System.Text;
using System.Text.Json;

namespace Killer.Core;

public sealed class ModSettings
{
    public const int CurrentSchema = 1;

    public int Schema { get; set; } = CurrentSchema;
    public float MenuX { get; set; } = 40f;
    public float MenuY { get; set; } = 40f;
    public float MenuScale { get; set; } = 1f;
    public string Language { get; set; } = "tr";
    public Dictionary<string, bool> Features { get; set; } = new();

    /// <summary>Geçersiz veya aralık dışı değerleri güvenli değerlere çeker.</summary>
    public void Normalize()
    {
        MenuX = float.IsFinite(MenuX) ? Math.Clamp(MenuX, 0f, 10000f) : 40f;
        MenuY = float.IsFinite(MenuY) ? Math.Clamp(MenuY, 0f, 10000f) : 40f;
        MenuScale = float.IsFinite(MenuScale) ? Math.Clamp(MenuScale, 0.5f, 2.5f) : 1f;
        Language = Language is "tr" or "en" ? Language : "tr";
        Features ??= new Dictionary<string, bool>();
        Schema = CurrentSchema;
    }
}

public enum SettingsOutcome
{
    Loaded,
    CreatedDefaults,
    RecoveredFromCorruption,
    ReadFailed,
}

public sealed record SettingsLoadResult(ModSettings Settings, SettingsOutcome Outcome, string? Detail);

public static class SettingsStore
{
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
    };

    /// <summary>
    /// Ayarları okur. Dosya yoksa varsayılanlar döner (dosya oluşturulmaz). Bozuksa dosya
    /// "&lt;yol&gt;.corrupt" adıyla kenara alınır ve varsayılanlar döner. Okuma izni/IO hatasında
    /// istisna fırlatmaz, ReadFailed döner.
    /// </summary>
    public static SettingsLoadResult Load(string path)
    {
        string text;
        try
        {
            if (!File.Exists(path))
            {
                return new SettingsLoadResult(new ModSettings(), SettingsOutcome.CreatedDefaults, null);
            }
            text = File.ReadAllText(path, Encoding.UTF8);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return new SettingsLoadResult(new ModSettings(), SettingsOutcome.ReadFailed, e.Message);
        }

        try
        {
            var settings = JsonSerializer.Deserialize<ModSettings>(text, Options);
            if (settings is null) return Recover(path, "Dosya içeriği geçerli bir ayar nesnesi değil.");
            settings.Normalize();
            return new SettingsLoadResult(settings, SettingsOutcome.Loaded, null);
        }
        catch (JsonException e)
        {
            return Recover(path, e.Message);
        }
    }

    /// <summary>Atomik yazım: önce geçici dosyaya yazar, sonra yerine koyar. IO hataları çağırana iletilir.</summary>
    public static void Save(string path, ModSettings settings)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        ArgumentNullException.ThrowIfNull(settings);

        settings.Normalize();

        var dir = Path.GetDirectoryName(Path.GetFullPath(path));
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);

        var tmp = path + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(settings, Options), new UTF8Encoding(false));

        if (File.Exists(path)) File.Replace(tmp, path, null);
        else File.Move(tmp, path);
    }

    private static SettingsLoadResult Recover(string path, string why)
    {
        var detail = why;
        try
        {
            File.Move(path, path + ".corrupt", overwrite: true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            detail = why + " (Bozuk dosya kenara alınamadı: " + e.Message + ")";
        }
        return new SettingsLoadResult(new ModSettings(), SettingsOutcome.RecoveredFromCorruption, detail);
    }
}
