using System.IO;
using System.Text.Json.Nodes;
using MagicznyMiecz.Gameplay;

internal static class MatchFixture
{
    public static MatchSetup Read(string path)
    {
        var fixture = JsonNode.Parse(File.ReadAllText(path))!.AsObject();
        fixture.Remove("choiceCaptions");
        return MatchSetupJson.Read(fixture.ToJsonString());
    }
}
