using Killer.Core;

namespace Killer.Tests;

public class VersionTests
{
    [Theory]
    [InlineData("13.0.8", 13, 0, 8)]
    [InlineData(" 13.0.9 ", 13, 0, 9)]
    [InlineData("0.0.0", 0, 0, 0)]
    public void Parses_valid_versions(string text, int major, int minor, int patch)
    {
        Assert.True(GameVersion.TryParse(text, out var v));
        Assert.Equal(new GameVersion(major, minor, patch), v);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("13.0")]
    [InlineData("13.0.8.1")]
    [InlineData("13.0.8-beta")]
    [InlineData("-1.0.0")]
    [InlineData("a.b.c")]
    [InlineData("99999999999.0.0")]
    public void Rejects_invalid_versions(string? text)
    {
        Assert.False(GameVersion.TryParse(text, out _));
    }

    [Fact]
    public void Compares_by_major_minor_patch()
    {
        Assert.True(new GameVersion(13, 0, 9).CompareTo(new GameVersion(13, 0, 8)) > 0);
        Assert.True(new GameVersion(12, 9, 9).CompareTo(new GameVersion(13, 0, 0)) < 0);
        Assert.Equal(0, new GameVersion(13, 0, 8).CompareTo(new GameVersion(13, 0, 8)));
    }
}

public class CompatGateTests
{
    [Fact]
    public void Target_version_is_enabled()
    {
        var r = CompatGate.Evaluate("13.0.8");
        Assert.True(r.Enabled);
        Assert.Equal(GateReason.Supported, r.Reason);
    }

    [Fact]
    public void Known_but_unsupported_version_is_disabled()
    {
        var r = CompatGate.Evaluate("13.0.9");
        Assert.False(r.Enabled);
        Assert.Equal(GateReason.VersionNotSupported, r.Reason);
    }

    [Fact]
    public void Unknown_version_is_disabled()
    {
        var r = CompatGate.Evaluate("14.0.0");
        Assert.False(r.Enabled);
        Assert.Equal(GateReason.VersionUnrecognized, r.Reason);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("garbage")]
    public void Unreadable_version_is_disabled_without_throwing(string? text)
    {
        var r = CompatGate.Evaluate(text);
        Assert.False(r.Enabled);
        Assert.Equal(GateReason.VersionUnknown, r.Reason);
    }

    [Fact]
    public void Registry_hashes_are_well_formed()
    {
        foreach (var p in VersionRegistry.All)
        {
            if (p.BaseApkSha256 is null) continue;
            Assert.Equal(64, p.BaseApkSha256.Length);
            Assert.Matches("^[0-9a-f]{64}$", p.BaseApkSha256);
        }
    }
}

public sealed class TempDir : IDisposable
{
    public string Dir { get; } = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "killer-" + Guid.NewGuid().ToString("N"));

    public TempDir() => Directory.CreateDirectory(Dir);

    public string File(string name) => System.IO.Path.Combine(Dir, name);

    public void Dispose()
    {
        try { Directory.Delete(Dir, true); }
        catch (IOException) { }
    }
}

public class SettingsTests
{
    [Fact]
    public void Missing_file_gives_defaults_and_is_not_created()
    {
        using var t = new TempDir();
        var path = t.File("settings.json");

        var r = SettingsStore.Load(path);

        Assert.Equal(SettingsOutcome.CreatedDefaults, r.Outcome);
        Assert.Equal(1f, r.Settings.MenuScale);
        Assert.False(System.IO.File.Exists(path));
    }

    [Fact]
    public void Save_then_load_roundtrips()
    {
        using var t = new TempDir();
        var path = t.File("sub/settings.json");
        var s = new ModSettings { MenuX = 123.5f, Language = "en" };
        s.Features["fly"] = true;

        SettingsStore.Save(path, s);
        var r = SettingsStore.Load(path);

        Assert.Equal(SettingsOutcome.Loaded, r.Outcome);
        Assert.Equal(123.5f, r.Settings.MenuX);
        Assert.Equal("en", r.Settings.Language);
        Assert.True(r.Settings.Features["fly"]);
    }

    [Fact]
    public void Corrupt_json_is_quarantined_and_defaults_returned()
    {
        using var t = new TempDir();
        var path = t.File("settings.json");
        System.IO.File.WriteAllText(path, "{ not json");

        var r = SettingsStore.Load(path);

        Assert.Equal(SettingsOutcome.RecoveredFromCorruption, r.Outcome);
        Assert.Equal(1f, r.Settings.MenuScale);
        Assert.True(System.IO.File.Exists(path + ".corrupt"));
        Assert.False(System.IO.File.Exists(path));
    }

    [Fact]
    public void Null_json_is_treated_as_corrupt()
    {
        using var t = new TempDir();
        var path = t.File("settings.json");
        System.IO.File.WriteAllText(path, "null");

        var r = SettingsStore.Load(path);

        Assert.Equal(SettingsOutcome.RecoveredFromCorruption, r.Outcome);
    }

    [Fact]
    public void Out_of_range_values_are_clamped()
    {
        using var t = new TempDir();
        var path = t.File("settings.json");
        System.IO.File.WriteAllText(path, "{\"MenuScale\": 99, \"MenuX\": -5, \"Language\": \"xx\"}");

        var r = SettingsStore.Load(path);

        Assert.Equal(SettingsOutcome.Loaded, r.Outcome);
        Assert.Equal(2.5f, r.Settings.MenuScale);
        Assert.Equal(0f, r.Settings.MenuX);
        Assert.Equal("tr", r.Settings.Language);
    }

    [Fact]
    public void Save_leaves_no_temp_file()
    {
        using var t = new TempDir();
        var path = t.File("settings.json");

        SettingsStore.Save(path, new ModSettings());
        SettingsStore.Save(path, new ModSettings());

        Assert.True(System.IO.File.Exists(path));
        Assert.False(System.IO.File.Exists(path + ".tmp"));
    }
}
