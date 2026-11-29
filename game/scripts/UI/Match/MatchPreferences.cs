using Godot;

namespace MagicznyMiecz;

internal sealed class MatchPreferences
{
    private const string Section = "match";

    public bool Open(string panel) => Read(panel, true).AsBool();
    public int Animation => System.Math.Clamp(Read("animation", 0).AsInt32(), 0, 3);
    public bool Development => Read("development", false).AsBool();
    public bool Intercept => Read("development_intercept", true).AsBool();
    public bool Reveal => Read("development_reveal", false).AsBool();
    public bool SkipHandoff => Read("development_skip_handoff", false).AsBool();
    public bool AutoSave => Read("auto_save", true).AsBool();
    public int AutoSaveInterval => System.Math.Clamp(Read("auto_save_interval", 1).AsInt32(), 1, 100);
    public int AutoSaveRetention => System.Math.Clamp(Read("auto_save_retention", 5).AsInt32(), 1, 100);
    public bool Follow => Read("auto_follow", true).AsBool();

    public Variant Read(string key, Variant fallback)
    {
        using var file = new ConfigFile();
        if (file.Load(UserSettingsFile.Path) != Error.Ok)
            return fallback;
        var value = file.GetValue(Section, key, fallback);
        return value.VariantType == fallback.VariantType ? value : fallback;
    }

    public void Save(string key, Variant value)
    {
        using var file = new ConfigFile();
        var read = file.Load(UserSettingsFile.Path);
        if (read != Error.Ok && read != Error.FileNotFound)
            return;
        file.SetValue(Section, key, value);
        var error = UserSettingsFile.Save(file);
        if (error != Error.Ok)
            GD.PushWarning($"Nie udało się zapisać ustawień partii ({error}).");
    }
}
