using Godot;

namespace MagicznyMiecz;

internal static class UserSettingsFile
{
    public const string Path = "user://settings.cfg";

    public static Error Save(ConfigFile file)
    {
        var temporary = Path + ".tmp";
        var error = file.Save(temporary);
        return error == Error.Ok
            ? DirAccess.RenameAbsolute(ProjectSettings.GlobalizePath(temporary), ProjectSettings.GlobalizePath(Path))
            : error;
    }
}
