namespace NullVector.Core;

/// <summary>The five mechanical roles. Display names belong to a <see cref="GameTheme"/>.</summary>
public enum RoleType
{
    Regent,
    Assassin,
    Guardian,
    Thief,
    Diplomat
}

public enum ActionType
{
    Income,
    ForeignAid,
    Tax,
    Steal,
    Exchange,
    Assassinate,
    Overthrow
}

public enum GamePhase
{
    ActionSelection,
    ActionChallenge,
    BlockDecision,
    BlockChallenge,
    LossSelection,
    ExchangeSelection,
    GameOver
}

public enum GameEventKind
{
    GameStarted,
    TurnStarted,
    ActionDeclared,
    ActionResolved,
    Challenged,
    ChallengeSucceeded,
    ChallengeFailed,
    Blocked,
    BlockPassed,
    InfluenceLost,
    CardsExchanged,
    PlayerEliminated,
    GameWon
}

public enum LossContinuation
{
    EndTurn,
    OfferBlocks,
    ResolveAction
}

public sealed class InfluenceCard
{
    public Guid Id { get; } = Guid.NewGuid();
    public RoleType Role { get; }
    public bool IsRevealed { get; internal set; }

    public InfluenceCard(RoleType role) => Role = role;
}

public sealed class PlayerState
{
    private readonly List<InfluenceCard> _cards;

    public int Id { get; }
    public string Name { get; internal set; }
    public bool IsHuman { get; }
    public int Credits { get; internal set; }
    public IReadOnlyList<InfluenceCard> Cards => _cards;
    public IEnumerable<InfluenceCard> HiddenCards => _cards.Where(card => !card.IsRevealed);
    public int Influence => _cards.Count(card => !card.IsRevealed);
    public bool IsEliminated => Influence == 0;

    internal List<InfluenceCard> MutableCards => _cards;

    public PlayerState(int id, string name, bool isHuman, IEnumerable<InfluenceCard> cards)
    {
        Id = id;
        Name = name;
        IsHuman = isHuman;
        Credits = 2;
        _cards = cards.ToList();
    }
}

public sealed class PendingAction
{
    public int ActorId { get; }
    public ActionType Type { get; }
    public int? TargetId { get; }
    public RoleType? ClaimedRole { get; }
    public HashSet<int> RespondedPlayerIds { get; } = new();

    public PendingAction(int actorId, ActionType type, int? targetId, RoleType? claimedRole)
    {
        ActorId = actorId;
        Type = type;
        TargetId = targetId;
        ClaimedRole = claimedRole;
    }
}

public sealed class PendingBlock
{
    public int BlockerId { get; }
    public RoleType ClaimedRole { get; }
    public HashSet<int> RespondedPlayerIds { get; } = new();

    public PendingBlock(int blockerId, RoleType claimedRole)
    {
        BlockerId = blockerId;
        ClaimedRole = claimedRole;
    }
}

public sealed class PendingLoss
{
    public int PlayerId { get; }
    public LossContinuation Continuation { get; }

    public PendingLoss(int playerId, LossContinuation continuation)
    {
        PlayerId = playerId;
        Continuation = continuation;
    }
}

public sealed record GameEvent(
    int Sequence,
    GameEventKind Kind,
    int? ActorId = null,
    int? TargetId = null,
    ActionType? Action = null,
    RoleType? Role = null,
    int Amount = 0);
