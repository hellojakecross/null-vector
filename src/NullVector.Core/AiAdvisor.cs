namespace NullVector.Core;

public sealed record AiActionChoice(ActionType Action, int? TargetId = null);

/// <summary>
/// A lightweight bluffing AI. It uses its own hand and public information only; it never inspects
/// another player's hidden cards.
/// </summary>
public sealed class AiAdvisor
{
    private readonly Random _random;

    public AiAdvisor(int? seed = null) => _random = seed.HasValue ? new Random(seed.Value) : new Random();

    public AiActionChoice ChooseAction(GameSession game, int playerId)
    {
        var player = game.GetPlayer(playerId);
        var targets = game.Players.Where(candidate => !candidate.IsEliminated && candidate.Id != playerId).ToList();
        if (targets.Count == 0) throw new InvalidOperationException("No legal targets remain.");

        var richest = targets.OrderByDescending(target => target.Credits).ThenBy(_ => _random.Next()).First();
        var vulnerable = targets.OrderBy(target => target.Influence).ThenByDescending(target => target.Credits).First();

        if (player.Credits >= ActionRules.MandatoryOverthrowThreshold)
            return new AiActionChoice(ActionType.Overthrow, vulnerable.Id);
        if (player.Credits >= ActionRules.OverthrowCost && (vulnerable.Influence == 1 || Chance(0.58)))
            return new AiActionChoice(ActionType.Overthrow, vulnerable.Id);
        if (player.Credits >= ActionRules.AssassinationCost &&
            (Has(player, RoleType.Assassin) || Chance(0.12)) && Chance(0.48))
            return new AiActionChoice(ActionType.Assassinate, vulnerable.Id);
        if (Has(player, RoleType.Regent) || Chance(0.22))
            return new AiActionChoice(ActionType.Tax);
        if (richest.Credits > 0 && (Has(player, RoleType.Thief) || Chance(0.16)) && Chance(0.7))
            return new AiActionChoice(ActionType.Steal, richest.Id);
        if (Has(player, RoleType.Diplomat) && Chance(0.3))
            return new AiActionChoice(ActionType.Exchange);

        return Chance(0.78)
            ? new AiActionChoice(ActionType.ForeignAid)
            : new AiActionChoice(ActionType.Income);
    }

    public bool ShouldChallengeAction(GameSession game, int playerId)
    {
        var action = game.PendingAction ?? throw new InvalidOperationException("No action is pending.");
        if (action.ClaimedRole is not RoleType role) return false;
        if (VisibleRoleCount(game, playerId, role) >= ActionRules.CopiesPerRole) return true;

        var suspicion = role switch
        {
            RoleType.Assassin => 0.16,
            RoleType.Regent => 0.1,
            RoleType.Thief => 0.12,
            _ => 0.08
        };
        if (game.GetPlayer(action.ActorId).Influence == 1) suspicion += 0.08;
        return Chance(suspicion);
    }

    public RoleType? ChooseBlock(GameSession game, int playerId)
    {
        var action = game.PendingAction ?? throw new InvalidOperationException("No action is pending.");
        var roles = ActionRules.BlockingRoles(action.Type);
        var owned = roles.Where(role => Has(game.GetPlayer(playerId), role)).ToList();
        if (owned.Count > 0 && Chance(action.Type == ActionType.Assassinate ? 0.96 : 0.76))
            return owned[_random.Next(owned.Count)];

        var bluffChance = action.Type == ActionType.Assassinate ? 0.13 : 0.045;
        return Chance(bluffChance) ? roles[_random.Next(roles.Count)] : null;
    }

    public bool ShouldChallengeBlock(GameSession game, int playerId)
    {
        var block = game.PendingBlock ?? throw new InvalidOperationException("No block is pending.");
        if (VisibleRoleCount(game, playerId, block.ClaimedRole) >= ActionRules.CopiesPerRole) return true;
        return Chance(game.PendingAction?.Type == ActionType.Assassinate ? 0.14 : 0.075);
    }

    public Guid ChooseLoss(GameSession game, int playerId)
    {
        var player = game.GetPlayer(playerId);
        return player.HiddenCards
            .OrderBy(card => RoleValue(game, playerId, card.Role))
            .ThenBy(_ => _random.Next())
            .First().Id;
    }

    public IReadOnlyList<Guid> ChooseExchange(GameSession game, int playerId)
    {
        var player = game.GetPlayer(playerId);
        return game.ExchangeOptions
            .OrderByDescending(card => RoleValue(game, playerId, card.Role) + _random.NextDouble())
            .Take(player.Influence)
            .Select(card => card.Id)
            .ToList();
    }

    private static int VisibleRoleCount(GameSession game, int playerId, RoleType role)
    {
        // Own hidden cards are known to this AI. Everyone else's hidden cards are excluded.
        var own = game.GetPlayer(playerId).HiddenCards.Count(card => card.Role == role);
        var revealed = game.Players.SelectMany(player => player.Cards)
            .Count(card => card.IsRevealed && card.Role == role);
        return own + revealed;
    }

    private static bool Has(PlayerState player, RoleType role) => player.HiddenCards.Any(card => card.Role == role);

    private static double RoleValue(GameSession game, int playerId, RoleType role)
    {
        var player = game.GetPlayer(playerId);
        return role switch
        {
            RoleType.Regent => 4.2,
            RoleType.Assassin => player.Credits >= 3 ? 4.5 : 3.5,
            RoleType.Guardian => 3.7,
            RoleType.Thief => 3.4,
            RoleType.Diplomat => 2.8,
            _ => 0
        };
    }

    private bool Chance(double probability) => _random.NextDouble() < probability;
}
