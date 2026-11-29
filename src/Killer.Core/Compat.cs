using System.Globalization;

namespace Killer.Core;

/// <summary>Oyunun versionName değeri (örn. "13.0.8"). Yalnızca "sayı.sayı.sayı" biçimi kabul edilir.</summary>
public readonly record struct GameVersion(int Major, int Minor, int Patch) : IComparable<GameVersion>
{
    public static bool TryParse(string? text, out GameVersion version)
    {
        version = default;
        if (string.IsNullOrWhiteSpace(text)) return false;

        var parts = text.Trim().Split('.');
        if (parts.Length != 3) return false;

        if (!int.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out var major)) return false;
        if (!int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out var minor)) return false;
        if (!int.TryParse(parts[2], NumberStyles.None, CultureInfo.InvariantCulture, out var patch)) return false;

        version = new GameVersion(major, minor, patch);
        return true;
    }

    public int CompareTo(GameVersion other)
    {
        var c = Major.CompareTo(other.Major);
        if (c != 0) return c;
        c = Minor.CompareTo(other.Minor);
        if (c != 0) return c;
        return Patch.CompareTo(other.Patch);
    }

    public override string ToString() => $"{Major}.{Minor}.{Patch}";
}

/// <summary>Bilinen bir oyun sürümü. BaseApkSha256, temiz base.apk'nın SHA-256 değeridir (bilinmiyorsa null).</summary>
public sealed record VersionProfile(GameVersion GameVersion, string? BaseApkSha256, bool Supported, string Note);

public static class VersionRegistry
{
    public static IReadOnlyList<VersionProfile> All { get; } = new[]
    {
        new VersionProfile(
            new GameVersion(13, 0, 8),
            null,
            true,
            "Hedef sürüm. Temiz APK hash'i henüz doğrulanmadı."),
        new VersionProfile(
            new GameVersion(13, 0, 9),
            "2bc71ec674fc6f78d4f7aa801a793403675d8002531bde3da1c891979fcfb1df",
            false,
            "Play Store sürümü. SBAModLoader yaması doğrulanmadı, mod devre dışı kalır."),
    };

    public static VersionProfile? Find(GameVersion version) =>
        All.FirstOrDefault(p => p.GameVersion == version);
}

public enum GateReason
{
    Supported,
    VersionUnknown,
    VersionUnrecognized,
    VersionNotSupported,
}

public sealed record GateResult(bool Enabled, GateReason Reason, VersionProfile? Profile, string Message);

/// <summary>Sürüm uyuşmazsa mod çökmek yerine güvenli şekilde devre dışı kalır. Asla istisna fırlatmaz.</summary>
public static class CompatGate
{
    public static GateResult Evaluate(string? installedVersionName)
    {
        if (!GameVersion.TryParse(installedVersionName, out var version))
        {
            return new GateResult(false, GateReason.VersionUnknown, null,
                $"Oyun sürümü okunamadı: '{installedVersionName ?? "null"}'. Mod devre dışı.");
        }

        var profile = VersionRegistry.Find(version);
        if (profile is null)
        {
            return new GateResult(false, GateReason.VersionUnrecognized, null,
                $"Oyun sürümü {version} tanınmıyor. Mod devre dışı.");
        }

        if (!profile.Supported)
        {
            return new GateResult(false, GateReason.VersionNotSupported, profile,
                $"Oyun sürümü {version} desteklenmiyor: {profile.Note}");
        }

        return new GateResult(true, GateReason.Supported, profile, $"Oyun sürümü {version} destekleniyor.");
    }
}
