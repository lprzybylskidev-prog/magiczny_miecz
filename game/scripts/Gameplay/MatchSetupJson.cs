#nullable enable

using System.Text.Json;
using System.Text.Json.Serialization;

namespace MagicznyMiecz.Gameplay;

internal static class MatchSetupJson
{
    internal static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        AllowOutOfOrderMetadataProperties = true
    };

    public static MatchSetup Read(string json) =>
        JsonSerializer.Deserialize<MatchSetup>(json, Options)
        ?? throw new JsonException("Plik danych partii jest pusty.");
}
