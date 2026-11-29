using Godot;

namespace MagicznyMiecz;

internal static class TechnicalMatchSettings
{
    public static long HistoryBudget()
    {
        const int defaultMiB = 128;
        using var settings = new ConfigFile();
        var value = settings.Load("res://technical.cfg") == Error.Ok
            ? settings.GetValue("match_history", "budget_mib", defaultMiB)
            : (Variant)defaultMiB;
        var budget = value.VariantType == Variant.Type.Int && value.AsInt64() is >= 1 and <= 4096
            ? value.AsInt64()
            : defaultMiB;
        return budget * 1024 * 1024;
    }
}
