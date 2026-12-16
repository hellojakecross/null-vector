namespace NullVector.Core;

/// <summary>
/// All player-facing fiction lives here. Add another instance to ThemeCatalog to reskin the game
/// without changing the rules engine or components.
/// </summary>
public sealed record GameTheme
{
    public required string Id { get; init; }
    public required string Name { get; init; }
    public required string Universe { get; init; }
    public required string Tagline { get; init; }
    public required string Sigil { get; init; }
    public required string EntryAction { get; init; }
    public required string CurrencyName { get; init; }
    public required string CurrencySingular { get; init; }
    public required string CurrencySymbol { get; init; }
    public required string InfluenceName { get; init; }
    public required string InfluencePlural { get; init; }
    public required string PlayerTitle { get; init; }
    public required IReadOnlyList<string> RivalNames { get; init; }
    public required string Accent { get; init; }
    public required string AccentSecondary { get; init; }
    public required string Background { get; init; }
    public required IReadOnlyDictionary<RoleType, string> RoleNames { get; init; }
    public required IReadOnlyDictionary<RoleType, string> RoleAbilities { get; init; }
    public required IReadOnlyDictionary<ActionType, string> ActionNames { get; init; }

    public string Role(RoleType role) => RoleNames[role];
    public string Action(ActionType action) => ActionNames[action];
    public string Ability(RoleType role) => RoleAbilities[role];
}

public static class ThemeCatalog
{
    public static GameTheme NullVector { get; } = new()
    {
        Id = "null-vector",
        Name = "NULL VECTOR",
        Universe = "THE ORPHEUS STATION // 2189",
        Tagline = "Trust is a vulnerability.",
        Sigil = "N//V",
        EntryAction = "ENTER THE STATION",
        CurrencyName = "credits",
        CurrencySingular = "credit",
        CurrencySymbol = "₡",
        InfluenceName = "allegiance",
        InfluencePlural = "allegiances",
        PlayerTitle = "operative",
        RivalNames = new[] { "VEX", "KIRA-7", "ORBIT", "SABLE", "NYX" },
        Accent = "#8bffd9",
        AccentSecondary = "#9b8cff",
        Background = "#07110f",
        RoleNames = new Dictionary<RoleType, string>
        {
            [RoleType.Regent] = "REGENT",
            [RoleType.Assassin] = "WRAITH",
            [RoleType.Guardian] = "AEGIS",
            [RoleType.Thief] = "SHADE",
            [RoleType.Diplomat] = "CIPHER"
        },
        RoleAbilities = new Dictionary<RoleType, string>
        {
            [RoleType.Regent] = "Levy +3 · Block salvage",
            [RoleType.Assassin] = "Erase for 3",
            [RoleType.Guardian] = "Block erasure",
            [RoleType.Thief] = "Siphon 2 · Block siphon",
            [RoleType.Diplomat] = "Recompile · Block siphon"
        },
        ActionNames = new Dictionary<ActionType, string>
        {
            [ActionType.Income] = "HARVEST",
            [ActionType.ForeignAid] = "SALVAGE",
            [ActionType.Tax] = "LEVY",
            [ActionType.Steal] = "SIPHON",
            [ActionType.Exchange] = "RECOMPILE",
            [ActionType.Assassinate] = "ERASE",
            [ActionType.Overthrow] = "SEVER"
        }
    };

    public static GameTheme SolarCourt { get; } = new()
    {
        Id = "solar-court",
        Name = "SOLAR COURT",
        Universe = "THE HELIOS DOMINION // 3041",
        Tagline = "Every light casts a traitor.",
        Sigil = "S//C",
        EntryAction = "ENTER THE DOMINION",
        CurrencyName = "solars",
        CurrencySingular = "solar",
        CurrencySymbol = "◈",
        InfluenceName = "seal",
        InfluencePlural = "seals",
        PlayerTitle = "envoy",
        RivalNames = new[] { "HELIOS", "VESPER", "SOLSTICE", "AURELIA", "CORONA" },
        Accent = "#ffd48a",
        AccentSecondary = "#ff8fa3",
        Background = "#160d0a",
        RoleNames = new Dictionary<RoleType, string>
        {
            [RoleType.Regent] = "ARCHON",
            [RoleType.Assassin] = "ECLIPSE",
            [RoleType.Guardian] = "BASTION",
            [RoleType.Thief] = "COMET",
            [RoleType.Diplomat] = "ORACLE"
        },
        RoleAbilities = new Dictionary<RoleType, string>
        {
            [RoleType.Regent] = "Demand +3 · Block petition",
            [RoleType.Assassin] = "Extinguish for 3",
            [RoleType.Guardian] = "Block extinguishing",
            [RoleType.Thief] = "Plunder 2 · Block plunder",
            [RoleType.Diplomat] = "Augury · Block plunder"
        },
        ActionNames = new Dictionary<ActionType, string>
        {
            [ActionType.Income] = "TITHE",
            [ActionType.ForeignAid] = "PETITION",
            [ActionType.Tax] = "DEMAND",
            [ActionType.Steal] = "PLUNDER",
            [ActionType.Exchange] = "AUGURY",
            [ActionType.Assassinate] = "EXTINGUISH",
            [ActionType.Overthrow] = "DETHRONE"
        }
    };

    public static IReadOnlyList<GameTheme> All { get; } = new[] { NullVector, SolarCourt };

    public static GameTheme Get(string? id) => All.FirstOrDefault(theme => theme.Id == id) ?? NullVector;
}
