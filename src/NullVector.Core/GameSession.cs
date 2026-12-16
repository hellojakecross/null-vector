namespace NullVector.Core;

/// <summary>
/// A complete local rules engine. All mutations go through validated commands; the UI never
/// changes credits, cards, turns, or reaction state directly.
/// </summary>
public sealed class GameSession
{
    private readonly Random _random;
    private readonly List<InfluenceCard> _deck = new();
    private readonly List<PlayerState> _players = new();
    private readonly List<GameEvent> _events = new();
    private List<InfluenceCard> _exchangeOptions = new();

    public IReadOnlyList<PlayerState> Players => _players;
    public IReadOnlyList<GameEvent> Events => _events;
    public IReadOnlyList<InfluenceCard> ExchangeOptions => _exchangeOptions;
    public GamePhase Phase { get; private set; } = GamePhase.ActionSelection;
    public PendingAction? PendingAction { get; private set; }
    public PendingBlock? PendingBlock { get; private set; }
    public PendingLoss? PendingLoss { get; private set; }
    public int CurrentPlayerId { get; private set; }
    public int TurnNumber { get; private set; } = 1;
    public int DeckCount => _deck.Count;
    public PlayerState CurrentPlayer => GetPlayer(CurrentPlayerId);
    public PlayerState? Winner { get; private set; }

    public GameSession(IEnumerable<string> playerNames, int humanPlayerId = 0, int? seed = null)
    {
        var names = playerNames.Select(name => name.Trim()).ToList();
        if (names.Count is < 2 or > 6)
            throw new ArgumentException("A game requires between 2 and 6 players.", nameof(playerNames));
        if (names.Any(string.IsNullOrWhiteSpace))
            throw new ArgumentException("Player names cannot be empty.", nameof(playerNames));
        if (humanPlayerId < 0 || humanPlayerId >= names.Count)
            throw new ArgumentOutOfRangeException(nameof(humanPlayerId));

        _random = seed.HasValue ? new Random(seed.Value) : new Random();
        foreach (var role in Enum.GetValues<RoleType>())
            for (var copy = 0; copy < ActionRules.CopiesPerRole; copy++)
                _deck.Add(new InfluenceCard(role));
        ShuffleDeck();

        for (var id = 0; id < names.Count; id++)
        {
            var cards = new[] { Draw(), Draw() };
            _players.Add(new PlayerState(id, names[id], id == humanPlayerId, cards));
        }

        AddEvent(GameEventKind.GameStarted);
        AddEvent(GameEventKind.TurnStarted, actorId: CurrentPlayerId);
    }

    public PlayerState GetPlayer(int playerId) =>
        _players.FirstOrDefault(player => player.Id == playerId)
        ?? throw new ArgumentException($"Unknown player {playerId}.", nameof(playerId));

    public void RenamePlayer(int playerId, string displayName)
    {
        if (string.IsNullOrWhiteSpace(displayName)) throw new ArgumentException("Name cannot be empty.", nameof(displayName));
        GetPlayer(playerId).Name = displayName.Trim();
    }

    public IReadOnlyList<int> AwaitingActionChallenge
    {
        get
        {
            if (Phase != GamePhase.ActionChallenge || PendingAction is null) return Array.Empty<int>();
            return ActivePlayers()
                .Where(player => player.Id != PendingAction.ActorId)
                .Select(player => player.Id)
                .Where(id => !PendingAction.RespondedPlayerIds.Contains(id))
                .ToList();
        }
    }

    public IReadOnlyList<int> AwaitingBlockDecision
    {
        get
        {
            if (Phase != GamePhase.BlockDecision || PendingAction is null) return Array.Empty<int>();
            return EligibleBlockers(PendingAction)
                .Where(id => !PendingAction.RespondedPlayerIds.Contains(id))
                .ToList();
        }
    }

    public IReadOnlyList<int> AwaitingBlockChallenge
    {
        get
        {
            if (Phase != GamePhase.BlockChallenge || PendingBlock is null) return Array.Empty<int>();
            return ActivePlayers()
                .Where(player => player.Id != PendingBlock.BlockerId)
                .Select(player => player.Id)
                .Where(id => !PendingBlock.RespondedPlayerIds.Contains(id))
                .ToList();
        }
    }

    public bool CanDeclareAction(ActionType action, int? targetId = null)
    {
        try
        {
            ValidateDeclaration(action, targetId);
            return true;
        }
        catch (Exception error) when (error is InvalidOperationException or ArgumentException)
        {
            return false;
        }
    }

    public void DeclareAction(ActionType action, int? targetId = null)
    {
        ValidateDeclaration(action, targetId);
        var actor = CurrentPlayer;
        var cost = ActionRules.Cost(action);
        actor.Credits -= cost;
        PendingAction = new PendingAction(actor.Id, action, targetId, ActionRules.RequiredRole(action));
        AddEvent(GameEventKind.ActionDeclared, actor.Id, targetId, action, amount: cost);

        switch (action)
        {
            case ActionType.Income:
                actor.Credits++;
                AddEvent(GameEventKind.ActionResolved, actor.Id, action: action, amount: 1);
                EndTurn();
                break;
            case ActionType.Overthrow:
                AddEvent(GameEventKind.ActionResolved, actor.Id, targetId, action, amount: cost);
                RequestLoss(GetPlayer(targetId!.Value), LossContinuation.EndTurn);
                break;
            case ActionType.ForeignAid:
                OfferBlocksOrResolve();
                break;
            default:
                Phase = GamePhase.ActionChallenge;
                break;
        }
    }

    public void ChallengeAction(int challengerId)
    {
        if (Phase != GamePhase.ActionChallenge || PendingAction is null)
            throw new InvalidOperationException("There is no action to challenge.");
        if (!AwaitingActionChallenge.Contains(challengerId))
            throw new InvalidOperationException("This player cannot challenge the action now.");

        var action = PendingAction;
        var actor = GetPlayer(action.ActorId);
        var challenger = GetPlayer(challengerId);
        var claimedRole = action.ClaimedRole!.Value;
        AddEvent(GameEventKind.Challenged, challengerId, actor.Id, action.Type, claimedRole);

        if (HasHiddenRole(actor, claimedRole))
        {
            ReplaceProvenCard(actor, claimedRole);
            AddEvent(GameEventKind.ChallengeFailed, actor.Id, challengerId, action.Type, claimedRole);
            RequestLoss(challenger, LossContinuation.OfferBlocks);
        }
        else
        {
            AddEvent(GameEventKind.ChallengeSucceeded, challengerId, actor.Id, action.Type, claimedRole);
            RequestLoss(actor, LossContinuation.EndTurn);
        }
    }

    public void PassActionChallenge(int playerId)
    {
        if (Phase != GamePhase.ActionChallenge || PendingAction is null || !AwaitingActionChallenge.Contains(playerId))
            throw new InvalidOperationException("This player cannot pass on the challenge now.");

        PendingAction.RespondedPlayerIds.Add(playerId);
        if (AwaitingActionChallenge.Count == 0)
            OfferBlocksOrResolve();
    }

    public void DeclareBlock(int blockerId, RoleType role)
    {
        if (Phase != GamePhase.BlockDecision || PendingAction is null)
            throw new InvalidOperationException("There is no action to block.");
        if (!AwaitingBlockDecision.Contains(blockerId))
            throw new InvalidOperationException("This player cannot block the action.");
        if (!ActionRules.BlockingRoles(PendingAction.Type).Contains(role))
            throw new InvalidOperationException($"{role} cannot block {PendingAction.Type}.");

        PendingBlock = new PendingBlock(blockerId, role);
        Phase = GamePhase.BlockChallenge;
        AddEvent(GameEventKind.Blocked, blockerId, PendingAction.ActorId, PendingAction.Type, role);
    }

    public void PassBlockDecision(int playerId)
    {
        if (Phase != GamePhase.BlockDecision || PendingAction is null || !AwaitingBlockDecision.Contains(playerId))
            throw new InvalidOperationException("This player cannot pass on blocking now.");

        PendingAction.RespondedPlayerIds.Add(playerId);
        if (AwaitingBlockDecision.Count == 0)
            ResolvePendingAction();
    }

    public void ChallengeBlock(int challengerId)
    {
        if (Phase != GamePhase.BlockChallenge || PendingAction is null || PendingBlock is null)
            throw new InvalidOperationException("There is no counteraction to challenge.");
        if (!AwaitingBlockChallenge.Contains(challengerId))
            throw new InvalidOperationException("This player cannot challenge the counteraction now.");

        var blocker = GetPlayer(PendingBlock.BlockerId);
        var role = PendingBlock.ClaimedRole;
        AddEvent(GameEventKind.Challenged, challengerId, blocker.Id, PendingAction.Type, role);

        if (HasHiddenRole(blocker, role))
        {
            ReplaceProvenCard(blocker, role);
            AddEvent(GameEventKind.ChallengeFailed, blocker.Id, challengerId, PendingAction.Type, role);
            RequestLoss(GetPlayer(challengerId), LossContinuation.EndTurn);
        }
        else
        {
            AddEvent(GameEventKind.ChallengeSucceeded, challengerId, blocker.Id, PendingAction.Type, role);
            RequestLoss(blocker, LossContinuation.ResolveAction);
        }
    }

    public void PassBlockChallenge(int playerId)
    {
        if (Phase != GamePhase.BlockChallenge || PendingBlock is null || !AwaitingBlockChallenge.Contains(playerId))
            throw new InvalidOperationException("This player cannot accept the counteraction now.");

        PendingBlock.RespondedPlayerIds.Add(playerId);
        if (AwaitingBlockChallenge.Count == 0)
            EndTurn();
    }

    public void ChooseLoss(int playerId, Guid cardId)
    {
        if (Phase != GamePhase.LossSelection || PendingLoss is null || PendingLoss.PlayerId != playerId)
            throw new InvalidOperationException("This player is not choosing an influence to lose.");
        var player = GetPlayer(playerId);
        var card = player.HiddenCards.FirstOrDefault(candidate => candidate.Id == cardId)
            ?? throw new InvalidOperationException("Choose one of your remaining hidden cards.");
        var continuation = PendingLoss.Continuation;

        RevealCard(player, card);
        PendingLoss = null;
        CompleteLoss(continuation);
    }

    public void ChooseExchangeCards(IReadOnlyCollection<Guid> cardIds)
    {
        if (Phase != GamePhase.ExchangeSelection || PendingAction is null)
            throw new InvalidOperationException("There is no exchange to complete.");
        var actor = GetPlayer(PendingAction.ActorId);
        var keepCount = actor.Influence;
        if (cardIds.Count != keepCount || cardIds.Distinct().Count() != keepCount)
            throw new InvalidOperationException($"Choose exactly {keepCount} cards to keep.");
        if (cardIds.Any(id => _exchangeOptions.All(card => card.Id != id)))
            throw new InvalidOperationException("Chosen cards must come from the exchange options.");

        var kept = _exchangeOptions.Where(card => cardIds.Contains(card.Id)).ToList();
        var returned = _exchangeOptions.Where(card => !cardIds.Contains(card.Id)).ToList();
        actor.MutableCards.RemoveAll(card => !card.IsRevealed);
        actor.MutableCards.AddRange(kept);
        _deck.AddRange(returned);
        ShuffleDeck();
        AddEvent(GameEventKind.CardsExchanged, actor.Id, action: ActionType.Exchange, amount: keepCount);
        EndTurn();
    }

    private void ValidateDeclaration(ActionType action, int? targetId)
    {
        if (Phase != GamePhase.ActionSelection)
            throw new InvalidOperationException("The current reaction must be resolved first.");
        if (CurrentPlayer.Credits >= ActionRules.MandatoryOverthrowThreshold && action != ActionType.Overthrow)
            throw new InvalidOperationException("With 10 or more credits, you must overthrow a rival.");
        if (CurrentPlayer.Credits < ActionRules.Cost(action))
            throw new InvalidOperationException($"Not enough credits for {action}.");

        if (ActionRules.RequiresTarget(action))
        {
            if (targetId is null)
                throw new InvalidOperationException($"{action} requires a target.");
            var target = GetPlayer(targetId.Value);
            if (target.Id == CurrentPlayerId || target.IsEliminated)
                throw new InvalidOperationException("Choose another active player as the target.");
        }
        else if (targetId is not null)
        {
            throw new InvalidOperationException($"{action} does not take a target.");
        }
    }

    private void OfferBlocksOrResolve()
    {
        if (PendingAction is null) throw new InvalidOperationException("No action is pending.");
        PendingAction.RespondedPlayerIds.Clear();
        if (!ActionRules.CanBeBlocked(PendingAction.Type))
        {
            ResolvePendingAction();
            return;
        }

        if (PendingAction.TargetId is not null && GetPlayer(PendingAction.TargetId.Value).IsEliminated)
        {
            EndTurn();
            return;
        }

        if (EligibleBlockers(PendingAction).Count == 0)
        {
            ResolvePendingAction();
            return;
        }

        Phase = GamePhase.BlockDecision;
    }

    private IReadOnlyList<int> EligibleBlockers(PendingAction action)
    {
        if (action.Type == ActionType.ForeignAid)
            return ActivePlayers().Where(player => player.Id != action.ActorId).Select(player => player.Id).ToList();
        if (action.Type is ActionType.Steal or ActionType.Assassinate)
            return action.TargetId is int targetId && !GetPlayer(targetId).IsEliminated
                ? new[] { targetId }
                : Array.Empty<int>();
        return Array.Empty<int>();
    }

    private void ResolvePendingAction()
    {
        if (PendingAction is null) throw new InvalidOperationException("No action is pending.");
        var action = PendingAction;
        var actor = GetPlayer(action.ActorId);

        switch (action.Type)
        {
            case ActionType.ForeignAid:
                actor.Credits += 2;
                AddEvent(GameEventKind.ActionResolved, actor.Id, action: action.Type, amount: 2);
                EndTurn();
                break;
            case ActionType.Tax:
                actor.Credits += 3;
                AddEvent(GameEventKind.ActionResolved, actor.Id, action: action.Type, amount: 3);
                EndTurn();
                break;
            case ActionType.Steal:
                if (action.TargetId is not int targetId || GetPlayer(targetId).IsEliminated)
                {
                    EndTurn();
                    break;
                }
                var target = GetPlayer(targetId);
                var amount = Math.Min(2, target.Credits);
                target.Credits -= amount;
                actor.Credits += amount;
                AddEvent(GameEventKind.ActionResolved, actor.Id, target.Id, action.Type, amount: amount);
                EndTurn();
                break;
            case ActionType.Assassinate:
                if (action.TargetId is not int victimId || GetPlayer(victimId).IsEliminated)
                {
                    EndTurn();
                    break;
                }
                AddEvent(GameEventKind.ActionResolved, actor.Id, victimId, action.Type, amount: ActionRules.AssassinationCost);
                RequestLoss(GetPlayer(victimId), LossContinuation.EndTurn);
                break;
            case ActionType.Exchange:
                _exchangeOptions = actor.HiddenCards.ToList();
                _exchangeOptions.Add(Draw());
                _exchangeOptions.Add(Draw());
                Phase = GamePhase.ExchangeSelection;
                break;
            default:
                throw new InvalidOperationException($"{action.Type} does not use the pending-action resolver.");
        }
    }

    private void RequestLoss(PlayerState player, LossContinuation continuation)
    {
        if (player.IsEliminated)
        {
            CompleteLoss(continuation);
            return;
        }

        if (player.Influence == 1)
        {
            RevealCard(player, player.HiddenCards.Single());
            CompleteLoss(continuation);
            return;
        }

        PendingLoss = new PendingLoss(player.Id, continuation);
        Phase = GamePhase.LossSelection;
    }

    private void RevealCard(PlayerState player, InfluenceCard card)
    {
        card.IsRevealed = true;
        AddEvent(GameEventKind.InfluenceLost, player.Id, role: card.Role);
        if (player.IsEliminated)
            AddEvent(GameEventKind.PlayerEliminated, player.Id);
    }

    private void CompleteLoss(LossContinuation continuation)
    {
        PendingLoss = null;
        var survivors = ActivePlayers().ToList();
        if (survivors.Count == 1)
        {
            Winner = survivors[0];
            Phase = GamePhase.GameOver;
            PendingAction = null;
            PendingBlock = null;
            AddEvent(GameEventKind.GameWon, Winner.Id);
            return;
        }

        switch (continuation)
        {
            case LossContinuation.EndTurn:
                EndTurn();
                break;
            case LossContinuation.OfferBlocks:
                OfferBlocksOrResolve();
                break;
            case LossContinuation.ResolveAction:
                ResolvePendingAction();
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(continuation));
        }
    }

    private void EndTurn()
    {
        if (Phase == GamePhase.GameOver) return;
        PendingAction = null;
        PendingBlock = null;
        PendingLoss = null;
        _exchangeOptions = new();

        do
        {
            CurrentPlayerId = (CurrentPlayerId + 1) % _players.Count;
        } while (CurrentPlayer.IsEliminated);

        TurnNumber++;
        Phase = GamePhase.ActionSelection;
        AddEvent(GameEventKind.TurnStarted, CurrentPlayerId);
    }

    private bool HasHiddenRole(PlayerState player, RoleType role) =>
        player.HiddenCards.Any(card => card.Role == role);

    private void ReplaceProvenCard(PlayerState player, RoleType role)
    {
        var proven = player.HiddenCards.First(card => card.Role == role);
        player.MutableCards.Remove(proven);
        _deck.Add(proven);
        ShuffleDeck();
        player.MutableCards.Add(Draw());
    }

    private InfluenceCard Draw()
    {
        if (_deck.Count == 0) throw new InvalidOperationException("The influence deck is empty.");
        var card = _deck[0];
        _deck.RemoveAt(0);
        return card;
    }

    private void ShuffleDeck()
    {
        for (var index = _deck.Count - 1; index > 0; index--)
        {
            var other = _random.Next(index + 1);
            (_deck[index], _deck[other]) = (_deck[other], _deck[index]);
        }
    }

    private IEnumerable<PlayerState> ActivePlayers() => _players.Where(player => !player.IsEliminated);

    private void AddEvent(
        GameEventKind kind,
        int? actorId = null,
        int? targetId = null,
        ActionType? action = null,
        RoleType? role = null,
        int amount = 0) =>
        _events.Add(new GameEvent(_events.Count + 1, kind, actorId, targetId, action, role, amount));

    internal void SetHand(int playerId, params RoleType[] roles)
    {
        var player = GetPlayer(playerId);
        player.MutableCards.Clear();
        player.MutableCards.AddRange(roles.Select(role => new InfluenceCard(role)));
    }

    internal void SetCredits(int playerId, int credits) => GetPlayer(playerId).Credits = credits;

    internal void SetCurrentPlayer(int playerId)
    {
        if (GetPlayer(playerId).IsEliminated) throw new InvalidOperationException("Player is eliminated.");
        CurrentPlayerId = playerId;
        Phase = GamePhase.ActionSelection;
        PendingAction = null;
        PendingBlock = null;
        PendingLoss = null;
    }
}
