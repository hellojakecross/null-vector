namespace NullVector.Core;

/// <summary>Mechanical action metadata, deliberately independent of theme and UI.</summary>
public static class ActionRules
{
    public const int StartingCredits = 2;
    public const int AssassinationCost = 3;
    public const int OverthrowCost = 7;
    public const int MandatoryOverthrowThreshold = 10;
    public const int CopiesPerRole = 3;

    public static int Cost(ActionType action) => action switch
    {
        ActionType.Assassinate => AssassinationCost,
        ActionType.Overthrow => OverthrowCost,
        _ => 0
    };

    public static RoleType? RequiredRole(ActionType action) => action switch
    {
        ActionType.Tax => RoleType.Regent,
        ActionType.Assassinate => RoleType.Assassin,
        ActionType.Steal => RoleType.Thief,
        ActionType.Exchange => RoleType.Diplomat,
        _ => null
    };

    public static bool RequiresTarget(ActionType action) =>
        action is ActionType.Steal or ActionType.Assassinate or ActionType.Overthrow;

    public static bool CanBeChallenged(ActionType action) => RequiredRole(action) is not null;

    public static bool CanBeBlocked(ActionType action) =>
        action is ActionType.ForeignAid or ActionType.Steal or ActionType.Assassinate;

    public static IReadOnlyList<RoleType> BlockingRoles(ActionType action) => action switch
    {
        ActionType.ForeignAid => new[] { RoleType.Regent },
        ActionType.Steal => new[] { RoleType.Thief, RoleType.Diplomat },
        ActionType.Assassinate => new[] { RoleType.Guardian },
        _ => Array.Empty<RoleType>()
    };

    public static string ShortDescription(ActionType action) => action switch
    {
        ActionType.Income => "Gain 1 credit. Cannot be challenged or blocked.",
        ActionType.ForeignAid => "Gain 2 credits. A Regent can block.",
        ActionType.Tax => "Claim Regent and gain 3 credits.",
        ActionType.Steal => "Claim Thief and take up to 2 credits from a rival.",
        ActionType.Exchange => "Claim Diplomat, draw 2 cards, then choose which to keep.",
        ActionType.Assassinate => "Claim Assassin and pay 3 credits. A Guardian can block.",
        ActionType.Overthrow => "Pay 7 credits to remove one influence. Unblockable.",
        _ => throw new ArgumentOutOfRangeException(nameof(action))
    };
}
