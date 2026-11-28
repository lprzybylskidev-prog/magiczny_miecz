#nullable enable

using System.Text.Json;
using System.Text.Json.Serialization;

namespace MagicznyMiecz.Gameplay;

internal static class MatchSetupJson
{
    // An assignment layer can contain a condition, choice, branch and nested effect array.
    internal const int MaxCatalogDepth = 256;
    internal static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        AllowOutOfOrderMetadataProperties = true,
        MaxDepth = MaxCatalogDepth
    };

    public static MatchSetup Read(string json) =>
        JsonSerializer.Deserialize<MatchSetup>(json, Options)
        ?? throw new JsonException("Plik danych partii jest pusty.");
}
