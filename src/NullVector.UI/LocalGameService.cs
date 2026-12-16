using NullVector.Core;

namespace NullVector.UI;

/// <summary>Coordinates human commands and AI turns for both Blazor WebAssembly and MAUI.</summary>
public sealed class LocalGameService
{
    private const int HumanPlayerId = 0;
    private AiAdvisor _ai = new();
    private int _version;

    public GameSession? Game { get; private set; }
    public bool IsBusy { get; private set; }
    public string? Error { get; private set; }
    public event Action? Changed;

    public Task StartGameAsync(string playerName, int playerCount, GameTheme theme)
    {
        Reset();
        var names = new[] { playerName.Trim() }
            .Concat(theme.RivalNames.Take(playerCount - 1))
            .ToList();
        Game = new GameSession(names, HumanPlayerId);
        _ai = new AiAdvisor();
        return ExecuteAsync(() => { });
    }

    public void ApplyTheme(GameTheme theme)
    {
        if (Game is null) return;
        foreach (var player in Game.Players.Where(player => !player.IsHuman))
            Game.RenamePlayer(player.Id, theme.RivalNames[(player.Id - 1) % theme.RivalNames.Count]);
        Notify();
    }

    public void ClearError()
    {
        Error = null;
        Notify();
    }

    public void Reset()
    {
        _version++;
        Game = null;
        Error = null;
        IsBusy = false;
        Notify();
    }

    public Task DeclareAction(ActionType action, int? targetId = null) =>
        ExecuteAsync(() => RequiredGame.DeclareAction(action, targetId));

    public Task ChallengeAction() => ExecuteAsync(() => RequiredGame.ChallengeAction(HumanPlayerId));
    public Task PassActionChallenge() => ExecuteAsync(() => RequiredGame.PassActionChallenge(HumanPlayerId));
    public Task DeclareBlock(RoleType role) => ExecuteAsync(() => RequiredGame.DeclareBlock(HumanPlayerId, role));
    public Task PassBlockDecision() => ExecuteAsync(() => RequiredGame.PassBlockDecision(HumanPlayerId));
    public Task ChallengeBlock() => ExecuteAsync(() => RequiredGame.ChallengeBlock(HumanPlayerId));
    public Task PassBlockChallenge() => ExecuteAsync(() => RequiredGame.PassBlockChallenge(HumanPlayerId));
    public Task ChooseLoss(Guid cardId) => ExecuteAsync(() => RequiredGame.ChooseLoss(HumanPlayerId, cardId));
    public Task ChooseExchange(IReadOnlyCollection<Guid> cardIds) =>
        ExecuteAsync(() => RequiredGame.ChooseExchangeCards(cardIds));

    private GameSession RequiredGame => Game ?? throw new InvalidOperationException("Start a game first.");

    private async Task ExecuteAsync(Action command)
    {
        if (IsBusy || Game is null) return;
        var version = ++_version;
        IsBusy = true;
        Error = null;
        Notify();

        try
        {
            command();
            await AdvanceAsync(version);
        }
        catch (OperationCanceledException) when (version != _version)
        {
            // A reset superseded this run.
        }
        catch (Exception error) when (error is InvalidOperationException or ArgumentException)
        {
            Error = error.Message;
        }
        finally
        {
            if (version == _version)
            {
                IsBusy = false;
                Notify();
            }
        }
    }

    private async Task AdvanceAsync(int version)
    {
        while (Game is not null && Game.Phase != GamePhase.GameOver && version == _version)
        {
            var game = Game;
            switch (game.Phase)
            {
                case GamePhase.ActionSelection:
                    if (game.CurrentPlayer.IsHuman) return;
                    await AiDelay(version);
                    if (version != _version) return;
                    var choice = _ai.ChooseAction(game, game.CurrentPlayerId);
                    game.DeclareAction(choice.Action, choice.TargetId);
                    break;

                case GamePhase.ActionChallenge:
                    var challenger = game.AwaitingActionChallenge[0];
                    if (challenger == HumanPlayerId) return;
                    await AiDelay(version);
                    if (version != _version) return;
                    if (_ai.ShouldChallengeAction(game, challenger)) game.ChallengeAction(challenger);
                    else game.PassActionChallenge(challenger);
                    break;

                case GamePhase.BlockDecision:
                    var blocker = game.AwaitingBlockDecision[0];
                    if (blocker == HumanPlayerId) return;
                    await AiDelay(version);
                    if (version != _version) return;
                    var role = _ai.ChooseBlock(game, blocker);
                    if (role is RoleType blockingRole) game.DeclareBlock(blocker, blockingRole);
                    else game.PassBlockDecision(blocker);
                    break;

                case GamePhase.BlockChallenge:
                    var blockChallenger = game.AwaitingBlockChallenge[0];
                    if (blockChallenger == HumanPlayerId) return;
                    await AiDelay(version);
                    if (version != _version) return;
                    if (_ai.ShouldChallengeBlock(game, blockChallenger)) game.ChallengeBlock(blockChallenger);
                    else game.PassBlockChallenge(blockChallenger);
                    break;

                case GamePhase.LossSelection:
                    var loser = game.PendingLoss!.PlayerId;
                    if (loser == HumanPlayerId) return;
                    await AiDelay(version);
                    if (version != _version) return;
                    game.ChooseLoss(loser, _ai.ChooseLoss(game, loser));
                    break;

                case GamePhase.ExchangeSelection:
                    var actor = game.PendingAction!.ActorId;
                    if (actor == HumanPlayerId) return;
                    await AiDelay(version);
                    if (version != _version) return;
                    game.ChooseExchangeCards(_ai.ChooseExchange(game, actor));
                    break;

                default:
                    return;
            }

            Notify();
        }
    }

    private async Task AiDelay(int version)
    {
        await Task.Delay(420);
        if (version != _version) throw new OperationCanceledException();
    }

    private void Notify() => Changed?.Invoke();
}
