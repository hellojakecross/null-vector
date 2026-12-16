using NullVector.Core;

namespace NullVector.UI;

public static class ThemeText
{
    public static string Description(GameTheme theme, ActionType action) => action switch
    {
        ActionType.Income => $"Gain {Credits(theme, 1)}. Safe and unblockable.",
        ActionType.ForeignAid => $"Gain {Credits(theme, 2)}. {theme.Role(RoleType.Regent)} can block.",
        ActionType.Tax => $"Claim {theme.Role(RoleType.Regent)}. Gain {Credits(theme, 3)}.",
        ActionType.Steal => $"Claim {theme.Role(RoleType.Thief)}. Take up to 2 from a rival.",
        ActionType.Exchange => $"Claim {theme.Role(RoleType.Diplomat)}. Draw 2, then choose your hand.",
        ActionType.Assassinate => $"Claim {theme.Role(RoleType.Assassin)}. Remove 1 {theme.InfluenceName}.",
        ActionType.Overthrow => $"Remove 1 {theme.InfluenceName}. Cannot be blocked or challenged.",
        _ => string.Empty
    };

    public static string Credits(GameTheme theme, int amount) =>
        $"{amount} {(amount == 1 ? theme.CurrencySingular : theme.CurrencyName)}";

    public static string Code(ActionType action) => action switch
    {
        ActionType.Income => "+1",
        ActionType.ForeignAid => "+2",
        ActionType.Tax => "+3",
        ActionType.Steal => "⇄",
        ActionType.Exchange => "⟳",
        ActionType.Assassinate => "⌁",
        ActionType.Overthrow => "×",
        _ => "·"
    };

    public static string Event(GameSession game, GameTheme theme, GameEvent item)
    {
        string Player(int? id) => id is int playerId ? game.GetPlayer(playerId).Name : "SYSTEM";
        string Action(ActionType? action) => action is ActionType value ? theme.Action(value) : "action";
        string Role(RoleType? role) => role is RoleType value ? theme.Role(value) : "role";

        return item.Kind switch
        {
            GameEventKind.GameStarted => $"Secure channel opened. Hidden {theme.InfluencePlural} distributed.",
            GameEventKind.TurnStarted => $"{Player(item.ActorId)} has the channel.",
            GameEventKind.ActionDeclared => item.TargetId is not null
                ? $"{Player(item.ActorId)} initiated {Action(item.Action)} → {Player(item.TargetId)}."
                : $"{Player(item.ActorId)} initiated {Action(item.Action)}.",
            GameEventKind.ActionResolved => item.Action switch
            {
                ActionType.Steal => $"{Player(item.ActorId)} transferred {Credits(theme, item.Amount)} from {Player(item.TargetId)}.",
                ActionType.Assassinate => $"{Player(item.ActorId)}'s {Action(item.Action)} reached {Player(item.TargetId)}.",
                ActionType.Overthrow => $"{Player(item.ActorId)} used {Action(item.Action)} on {Player(item.TargetId)}.",
                _ => $"{Player(item.ActorId)} gained {Credits(theme, item.Amount)}."
            },
            GameEventKind.Challenged => $"{Player(item.ActorId)} challenged {Player(item.TargetId)}'s {Role(item.Role)} claim.",
            GameEventKind.ChallengeFailed => $"{Player(item.ActorId)} proved {Role(item.Role)}. The challenge failed.",
            GameEventKind.ChallengeSucceeded => $"{Player(item.ActorId)} exposed the bluff. {Player(item.TargetId)} loses {theme.InfluenceName}.",
            GameEventKind.Blocked => $"{Player(item.ActorId)} claimed {Role(item.Role)} to block {Action(item.Action)}.",
            GameEventKind.BlockPassed => $"{Player(item.ActorId)} allowed the action.",
            GameEventKind.InfluenceLost => $"{Player(item.ActorId)} lost {Role(item.Role)}.",
            GameEventKind.CardsExchanged => $"{Player(item.ActorId)} exchanged their hidden hand.",
            GameEventKind.PlayerEliminated => $"{Player(item.ActorId)} was eliminated.",
            GameEventKind.GameWon => $"{Player(item.ActorId)} is the last player standing.",
            _ => "Unknown transmission."
        };
    }
}
