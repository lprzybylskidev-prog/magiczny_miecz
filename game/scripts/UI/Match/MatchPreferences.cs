using Godot;

namespace MagicznyMiecz;

internal sealed class MatchPreferences
{
    private const string Section = "match";

    public bool Open(string panel) => Read(panel, true).AsBool();
    public int Animation => System.Math.Clamp(Read("animation", 0).AsInt32(), 0, 3);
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
