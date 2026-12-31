using System.Globalization;
using System.Text;
using System.Text.Json;
using FellowshipSim.Engine;
using FellowshipSim.Engine.Replay;

namespace FellowshipSim.Tests;

public class ReplayScriptBuilderTests
{
    private static string Fight(string events) => $$"""
        { "report_code": "rf7qpV3tATCx86hN", "report_start_time": 1000,
          "fight": { "id": 6, "name": "Wraithtide Vault", "startTime": 100, "endTime": 200, "friendlyPlayers": [1] },
          "master_data": { "actors": [ { "id": 1, "name": "Frost", "type": "Player", "subType": "Rime" } ], "abilities": [] },
          "events": {{events}} }
        """;

    public static TheoryData<string, string> Refused => new()
    {
        { "null", "has no events" },
        { """[ { "timestamp": 100, "type": "dungeonstart" } ]""", "has no character information (combatantinfo) for player 1" },
    };

    [Theory]
    [MemberData(nameof(Refused))]
    public void A_Fight_Without_The_Players_Events_Is_An_Argument_Error(string events, string reason)
    {
        var exception = Assert.Throws<ArgumentException>(() => ReplayReview.Run(Encoding.UTF8.GetBytes(Fight(events)), 1));
        Assert.Contains(reason, exception.Message);
    }

    [Theory]
    [MemberData(nameof(Refused))]
    public async Task The_Engine_Refuses_Its_Review(string events, string reason)
    {
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(Fight(events)));
        var exception = await Assert.ThrowsAsync<SimEngineException>(() => new LocalSimEngine().ReviewAsync(stream, 1));
        Assert.Contains(reason, exception.Message);
    }

    private const string Combatant = """{ "timestamp": 100, "type": "combatantinfo", "sourceID": 1, "gear": [] }""";

    private readonly record struct LoggedCast(double Timestamp, int AbilityId);

    private readonly record struct ScriptedCast(double Time, int AbilityId);

    private static byte[] Casts(params LoggedCast[] casts) => Encoding.UTF8.GetBytes(Fight(
        "[" + string.Join(", ", casts.Select(c => $$"""{ "timestamp": {{c.Timestamp}}, "type": "cast", "sourceID": 1, "abilityGameID": {{c.AbilityId}} }""").Prepend(Combatant)) + "]"));

    [Fact]
    public void An_Event_Earlier_Than_The_One_Before_It_Is_An_Argument_Error()
    {
        var exception = Assert.Throws<ArgumentException>(() => ReplayScriptBuilder.Build(Casts(new LoggedCast(150, 7), new LoggedCast(120, 7)), 1));
        Assert.Contains("out of time order at timestamp 120", exception.Message);
    }

    [Fact]
    public void An_Event_Equal_To_One_At_Its_Timestamp_Is_Dropped()
    {
        using var script = JsonDocument.Parse(ReplayScriptBuilder.Build(Casts(new LoggedCast(150, 7), new LoggedCast(150, 8), new LoggedCast(150, 7), new LoggedCast(160, 7)), 1));
        var casts = script.RootElement.GetProperty("commands").EnumerateArray()
            .Select(c => new ScriptedCast(c.GetProperty("t").GetDouble(), c.GetProperty("ability_id").GetInt32())).ToList();
        Assert.Equal([new ScriptedCast(0.05, 7), new ScriptedCast(0.05, 8), new ScriptedCast(0.06, 7)], casts);
    }

    [Fact]
    public void A_Revive_With_No_Logged_Death_Has_The_Death_At_The_First_Reading_Without_Health()
    {
        var script = ReplayScript.FromJson(ReplayScriptBuilder.Build(Encoding.UTF8.GetBytes(Fight("[" + string.Join(", ", Combatant,
            PlayerHit(110, 5000), PlayerHit(120, 4294955092), PlayerHit(125, 4294955092),
            """{ "timestamp": 160, "type": "resurrect", "sourceID": 3, "targetID": 1, "abilityGameID": 9 }""") + "]")), 1));

        Assert.Equal(0.02, Assert.Single(script.Commands, c => c.Kind == CommandKind.PlayerDeath).Time, 9);
        Assert.Equal(0.06, Assert.Single(script.Commands, c => c.Kind == CommandKind.PlayerRevive).Time, 9);
    }

    [Theory]
    [InlineData(1_000_109, 1)]
    [InlineData(1_000_110, 0)]
    public void A_Respawn_Cooldown_Effect_109_With_No_Logged_Death_Has_The_Death_Before_It(int effect, int deaths)
    {
        var script = ReplayScript.FromJson(ReplayScriptBuilder.Build(Encoding.UTF8.GetBytes(Fight("[" + string.Join(", ", Combatant,
            PlayerHit(110, 5000), PlayerHit(120, 0),
            $$"""{ "timestamp": 160, "type": "applydebuff", "sourceID": 1, "targetID": 1, "abilityGameID": {{effect}}, "targetResources": { "hitPoints": 10000, "maxHitPoints": 10000 } }""") + "]")), 1));

        Assert.Equal(Enumerable.Repeat(0.02, deaths), script.Commands.Where(c => c.Kind == CommandKind.PlayerDeath).Select(c => c.Time));
        Assert.Equal(Enumerable.Repeat(0.06, deaths), script.Commands.Where(c => c.Kind == CommandKind.PlayerRevive).Select(c => c.Time));
    }

    private static string PlayerHit(double timestamp, long health) => $$"""
        { "timestamp": {{timestamp}}, "type": "damage", "sourceID": 2, "targetID": 1, "abilityGameID": 8, "amount": 1,
          "targetResources": { "hitPoints": {{health}}, "maxHitPoints": 10000 } }
        """;

    [Theory]
    [InlineData(1500, 0.01)]
    [InlineData(5000, 4.9)]
    public void An_Enemy_Is_There_From_The_Cast_Of_The_Hit_That_First_Shows_It(double hitAt, double arises)
    {
        var raw = Encoding.UTF8.GetBytes($$"""
            { "report_code": "rf7qpV3tATCx86hN", "report_start_time": 1000,
              "fight": { "id": 6, "name": "Wraithtide Vault", "startTime": 100, "endTime": 9000, "friendlyPlayers": [1] },
              "master_data": { "actors": [ { "id": 1, "name": "Frost", "type": "Player", "subType": "Rime" }, { "id": 2, "name": "Enemy", "type": "NPC", "subType": "NPC" } ], "abilities": [] },
              "events": [ {{Combatant}}, { "timestamp": 110, "type": "cast", "sourceID": 1, "targetID": -1, "abilityGameID": 7 },
                { "timestamp": {{hitAt}}, "type": "damage", "sourceID": 1, "targetID": 2, "abilityGameID": 7, "amount": 1 } ] }
            """);
        var script = ReplayScript.FromJson(ReplayScriptBuilder.Build(raw, 1));
        Assert.Equal(arises, Assert.Single(script.Commands, c => c.Kind == CommandKind.EnemyArise).Time, 9);
    }

    [Theory]
    [InlineData(1, 5, 1)]
    [InlineData(47, 0, 47)]
    [InlineData(1, 0, null)]
    [InlineData(82, 0, null)]
    public void A_Replay_Has_The_Difficulty_Of_An_Eternal_Run_Alone(int level, int gameMode, int? difficulty)
    {
        var raw = Encoding.UTF8.GetBytes($$"""
            { "report_code": "rf7qpV3tATCx86hN", "report_start_time": 1000,
              "fight": { "id": 6, "name": "Wraithtide Vault", "startTime": 100, "endTime": 200, "friendlyPlayers": [1] },
              "master_data": { "actors": [ { "id": 1, "name": "Frost", "type": "Player", "subType": "Vigour" } ], "abilities": [] },
              "events": [ { "timestamp": 100, "type": "dungeonstart", "level": {{level}}, "affixes": [], "gameMode": {{gameMode}} }, {{Combatant}},
                { "timestamp": 110, "type": "cast", "sourceID": 1, "abilityGameID": 7 } ] }
            """);
        Assert.Equal(difficulty, ReplayScript.FromJson(ReplayScriptBuilder.Build(raw, 1)).Difficulty);
    }

    [Fact]
    public void A_Hit_On_An_Enemy_With_Greeds_Embrace_Has_No_Mitigated_Part()
    {
        var raw = Encoding.UTF8.GetBytes($$"""
            { "report_code": "rf7qpV3tATCx86hN", "report_start_time": 1000,
              "fight": { "id": 6, "name": "Wraithtide Vault", "startTime": 100, "endTime": 200, "friendlyPlayers": [1] },
              "master_data": { "actors": [ { "id": 1, "name": "Frost", "type": "Player", "subType": "Mara" },
                { "id": 27, "name": "Greedspawned Demon", "type": "NPC" } ], "abilities": [] },
              "events": [ {{Combatant}},
                { "timestamp": 110, "type": "applybuff", "sourceID": 27, "targetID": 27, "abilityGameID": 1000649 },
                { "timestamp": 120, "type": "damage", "sourceID": 1, "targetID": 27, "abilityGameID": 7, "amount": 1022, "unmitigatedAmount": 5109, "mitigated": 4087 },
                { "timestamp": 130, "type": "removebuff", "sourceID": 27, "targetID": 27, "abilityGameID": 1000649 },
                { "timestamp": 140, "type": "damage", "sourceID": 1, "targetID": 27, "abilityGameID": 7, "amount": 2488, "unmitigatedAmount": 4570, "mitigated": 2082 } ] }
            """);
        var hits = ReplayScript.FromJson(ReplayScriptBuilder.Build(raw, 1)).Observations.Damage;
        Assert.Equal(1022, hits[0].UnblockedAmount);
        Assert.Equal(1022, hits[0].DealtAmount);
        Assert.Equal(4570, hits[1].UnblockedAmount);
    }

    [Theory]
    [InlineData("""{ "x": -100, "y": 0 }""", """{ "x": 0, "y": 0, "facing": 0 }""", true)]
    [InlineData("""{ "x": 100, "y": 0 }""", """{ "x": 0, "y": 0, "facing": 0 }""", false)]
    [InlineData("""{ "x": 0, "y": 100 }""", """{ "x": 0, "y": 0, "facing": 157 }""", true)]
    [InlineData("""{ "x": 0, "y": -100 }""", """{ "x": 0, "y": 0, "facing": 157 }""", false)]
    [InlineData("""{ "x": -100, "y": 0 }""", """{ "x": 0, "y": 0 }""", null)]
    [InlineData("""{ "hitPoints": 5 }""", """{ "x": 0, "y": 0, "facing": 0 }""", null)]
    public void A_Hit_Is_From_Behind_The_Target_By_The_Logged_Positions_And_Facing(string source, string target, bool? fromBehind)
    {
        var raw = Encoding.UTF8.GetBytes(Fight($$"""
            [ {{Combatant}}, { "timestamp": 120, "type": "damage", "sourceID": 1, "targetID": 27, "abilityGameID": 7, "amount": 10, "unmitigatedAmount": 10,
                "sourceResources": {{source}}, "targetResources": {{target}} } ]
            """).Replace("\"subType\": \"Rime\" }", "\"subType\": \"Rime\" }, { \"id\": 27, \"name\": \"Demon\", \"type\": \"NPC\" }"));
        var script = ReplayScriptBuilder.Build(raw, 1);

        Assert.Equal(fromBehind, Assert.Single(ReplayScript.FromJson(script).Observations.Damage).FromBehind);
        Assert.Equal(fromBehind != null, Encoding.UTF8.GetString(script).Contains("from_behind"));
    }

    [Fact]
    public void A_Saved_Hit_Without_Facing_Loads_With_No_Side()
    {
        var hit = JsonSerializer.Deserialize<LogDamage>("""{ "t": 1, "ability_id": 7, "ability_name": "Hit", "target": { "id": 27, "instance": 1 }, "amount": 10 }""")!;
        Assert.Null(hit.FromBehind);
        Assert.Equal(10, hit.Amount);
    }

    [Theory]
    [InlineData("en-US")]
    [InlineData("da-DK")]
    [InlineData("fa-IR")]
    [InlineData("th-TH")]
    public void The_Fight_Date_Is_The_Same_In_Every_Culture(string culture)
    {
        var current = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(culture);
        try
        {
            using var script = JsonDocument.Parse(ReplayScriptBuilder.Build(Encoding.UTF8.GetBytes(Fight($"[{Combatant}]").Replace("\"report_start_time\": 1000", "\"report_start_time\": 1798391200900")), 1));
            Assert.Equal("2026-12-27T17:06:41Z", script.RootElement.GetProperty("fight_date").GetString());
        }
        finally
        {
            CultureInfo.CurrentCulture = current;
        }
    }
}
