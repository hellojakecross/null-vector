using NullVector.Core;

namespace NullVector.Core.Tests;

public sealed class GameSessionTests
{
    private static GameSession Game(int players = 2, int seed = 42) =>
        new(Enumerable.Range(0, players).Select(index => $"Player {index}"), seed: seed);

    [Fact]
    public void NewGame_DealsTwoHiddenCardsAndTwoCredits()
    {
        var game = Game(4);

        Assert.Equal(4, game.Players.Count);
        Assert.All(game.Players, player =>
        {
            Assert.Equal(2, player.Credits);
            Assert.Equal(2, player.Influence);
        });
        Assert.Equal(15 - 8, game.DeckCount);
        Assert.Equal(GamePhase.ActionSelection, game.Phase);
        Assert.Equal(0, game.CurrentPlayerId);
    }

    [Fact]
    public void Income_GainsOneAndEndsTurn()
    {
        var game = Game();
        game.DeclareAction(ActionType.Income);

        Assert.Equal(3, game.GetPlayer(0).Credits);
        Assert.Equal(1, game.CurrentPlayerId);
        Assert.Equal(GamePhase.ActionSelection, game.Phase);
    }

    [Fact]
    public void ForeignAid_GainsTwoAfterEveryonePasses()
    {
        var game = Game(3);
        game.DeclareAction(ActionType.ForeignAid);
        game.PassBlockDecision(1);
        Assert.Equal(GamePhase.BlockDecision, game.Phase);
        game.PassBlockDecision(2);

        Assert.Equal(4, game.GetPlayer(0).Credits);
        Assert.Equal(1, game.CurrentPlayerId);
    }

    [Fact]
    public void Tax_GainsThreeWhenNotChallenged()
    {
        var game = Game();
        game.DeclareAction(ActionType.Tax);
        game.PassActionChallenge(1);

        Assert.Equal(5, game.GetPlayer(0).Credits);
        Assert.Equal(GamePhase.ActionSelection, game.Phase);
    }

    [Fact]
    public void Challenge_WhenActorHasRole_ChallengerLosesAndActionContinues()
    {
        var game = Game();
        game.SetHand(0, RoleType.Regent, RoleType.Guardian);
        game.SetHand(1, RoleType.Assassin, RoleType.Thief);
        var lostCard = game.GetPlayer(1).HiddenCards.First().Id;

        game.DeclareAction(ActionType.Tax);
        game.ChallengeAction(1);
        Assert.Equal(GamePhase.LossSelection, game.Phase);
        game.ChooseLoss(1, lostCard);

        Assert.Equal(5, game.GetPlayer(0).Credits);
        Assert.Equal(1, game.GetPlayer(1).Influence);
        Assert.Equal(2, game.GetPlayer(0).Influence);
        Assert.Equal(1, game.CurrentPlayerId);
    }

    [Fact]
    public void Challenge_WhenActorBluffed_ActorLosesAndActionIsCancelled()
    {
        var game = Game();
        game.SetHand(0, RoleType.Thief, RoleType.Diplomat);
        var lostCard = game.GetPlayer(0).HiddenCards.First().Id;

        game.DeclareAction(ActionType.Tax);
        game.ChallengeAction(1);
        game.ChooseLoss(0, lostCard);

        Assert.Equal(2, game.GetPlayer(0).Credits);
        Assert.Equal(1, game.GetPlayer(0).Influence);
        Assert.Equal(1, game.CurrentPlayerId);
    }

    [Fact]
    public void ForeignAidBlock_WhenAccepted_PreventsCredits()
    {
        var game = Game();
        game.DeclareAction(ActionType.ForeignAid);
        game.DeclareBlock(1, RoleType.Regent);
        game.PassBlockChallenge(0);

        Assert.Equal(2, game.GetPlayer(0).Credits);
        Assert.Equal(1, game.CurrentPlayerId);
    }

    [Fact]
    public void BlockChallenge_WhenBlockerBluffed_BlockerLosesAndActionResolves()
    {
        var game = Game();
        game.SetHand(1, RoleType.Thief, RoleType.Assassin);
        var lostCard = game.GetPlayer(1).HiddenCards.First().Id;

        game.DeclareAction(ActionType.ForeignAid);
        game.DeclareBlock(1, RoleType.Regent);
        game.ChallengeBlock(0);
        game.ChooseLoss(1, lostCard);

        Assert.Equal(4, game.GetPlayer(0).Credits);
        Assert.Equal(1, game.GetPlayer(1).Influence);
    }

    [Fact]
    public void Assassination_CostsThreeAndTargetChoosesLoss()
    {
        var game = Game();
        game.SetCredits(0, 5);
        game.DeclareAction(ActionType.Assassinate, 1);
        game.PassActionChallenge(1);
        game.PassBlockDecision(1);
        var lostCard = game.GetPlayer(1).HiddenCards.First().Id;
        game.ChooseLoss(1, lostCard);

        Assert.Equal(2, game.GetPlayer(0).Credits);
        Assert.Equal(1, game.GetPlayer(1).Influence);
        Assert.Equal(1, game.CurrentPlayerId);
    }

    [Fact]
    public void Assassination_GuardianBlockKeepsTargetSafe()
    {
        var game = Game();
        game.SetCredits(0, 5);
        game.DeclareAction(ActionType.Assassinate, 1);
        game.PassActionChallenge(1);
        game.DeclareBlock(1, RoleType.Guardian);
        game.PassBlockChallenge(0);

        Assert.Equal(2, game.GetPlayer(0).Credits);
        Assert.Equal(2, game.GetPlayer(1).Influence);
    }

    [Fact]
    public void Steal_TransfersAtMostTwoCredits()
    {
        var game = Game();
        game.SetCredits(1, 1);
        game.DeclareAction(ActionType.Steal, 1);
        game.PassActionChallenge(1);
        game.PassBlockDecision(1);

        Assert.Equal(3, game.GetPlayer(0).Credits);
        Assert.Equal(0, game.GetPlayer(1).Credits);
    }

    [Fact]
    public void Steal_CanBeBlockedByThiefOrDiplomat()
    {
        var game = Game();
        game.DeclareAction(ActionType.Steal, 1);
        game.PassActionChallenge(1);
        game.DeclareBlock(1, RoleType.Diplomat);
        game.PassBlockChallenge(0);

        Assert.Equal(2, game.GetPlayer(0).Credits);
        Assert.Equal(2, game.GetPlayer(1).Credits);
    }

    [Fact]
    public void Overthrow_IsMandatoryAtTenCredits()
    {
        var game = Game();
        game.SetCredits(0, 10);

        Assert.False(game.CanDeclareAction(ActionType.Income));
        Assert.True(game.CanDeclareAction(ActionType.Overthrow, 1));
        Assert.Throws<InvalidOperationException>(() => game.DeclareAction(ActionType.Tax));
    }

    [Fact]
    public void Overthrow_CannotBeChallengedOrBlocked()
    {
        var game = Game();
        game.SetCredits(0, 7);
        game.DeclareAction(ActionType.Overthrow, 1);

        Assert.Equal(0, game.GetPlayer(0).Credits);
        Assert.Equal(GamePhase.LossSelection, game.Phase);
        Assert.Equal(1, game.PendingLoss?.PlayerId);
    }

    [Fact]
    public void Exchange_DrawsTwoAndKeepsExactlyCurrentInfluence()
    {
        var game = Game();
        game.DeclareAction(ActionType.Exchange);
        game.PassActionChallenge(1);

        Assert.Equal(GamePhase.ExchangeSelection, game.Phase);
        Assert.Equal(4, game.ExchangeOptions.Count);
        var keep = game.ExchangeOptions.Take(2).Select(card => card.Id).ToList();
        game.ChooseExchangeCards(keep);

        Assert.Equal(2, game.GetPlayer(0).Influence);
        Assert.Equal(keep.Count, game.GetPlayer(0).HiddenCards.Count(card => keep.Contains(card.Id)));
        Assert.Equal(1, game.CurrentPlayerId);
    }

    [Fact]
    public void LastInfluenceLost_EndsGame()
    {
        var game = Game();
        game.SetCredits(0, 7);
        game.SetHand(1, RoleType.Guardian);

        game.DeclareAction(ActionType.Overthrow, 1);

        Assert.Equal(GamePhase.GameOver, game.Phase);
        Assert.Equal(0, game.Winner?.Id);
        Assert.True(game.GetPlayer(1).IsEliminated);
    }

    [Fact]
    public void TurnAdvancing_SkipsEliminatedPlayers()
    {
        var game = Game(3);
        game.SetCredits(0, 7);
        game.SetHand(1, RoleType.Guardian);

        game.DeclareAction(ActionType.Overthrow, 1);

        Assert.Equal(2, game.CurrentPlayerId);
        Assert.Equal(GamePhase.ActionSelection, game.Phase);
    }

    [Fact]
    public void TargetedActions_RejectSelfAndMissingTargets()
    {
        var game = Game();
        game.SetCredits(0, 7);

        Assert.False(game.CanDeclareAction(ActionType.Overthrow));
        Assert.False(game.CanDeclareAction(ActionType.Overthrow, 0));
        Assert.False(game.CanDeclareAction(ActionType.Steal, 99));
    }

    [Fact]
    public void Assassination_RequiresThreeCredits()
    {
        var game = Game();
        Assert.False(game.CanDeclareAction(ActionType.Assassinate, 1));
        Assert.Throws<InvalidOperationException>(() => game.DeclareAction(ActionType.Assassinate, 1));
    }

    [Fact]
    public void Exchange_RejectsWrongNumberOfCards()
    {
        var game = Game();
        game.DeclareAction(ActionType.Exchange);
        game.PassActionChallenge(1);

        Assert.Throws<InvalidOperationException>(() =>
            game.ChooseExchangeCards(game.ExchangeOptions.Take(1).Select(card => card.Id).ToList()));
    }

    [Theory]
    [InlineData(2, 7)]
    [InlineData(4, 19)]
    [InlineData(6, 81)]
    public void AiSimulation_AlwaysReachesAWinner(int playerCount, int seed)
    {
        var game = Game(playerCount, seed);
        var ai = new AiAdvisor(seed);
        var steps = 0;

        while (game.Phase != GamePhase.GameOver && steps++ < 5000)
        {
            switch (game.Phase)
            {
                case GamePhase.ActionSelection:
                    var choice = ai.ChooseAction(game, game.CurrentPlayerId);
                    game.DeclareAction(choice.Action, choice.TargetId);
                    break;
                case GamePhase.ActionChallenge:
                    var challenger = game.AwaitingActionChallenge[0];
                    if (ai.ShouldChallengeAction(game, challenger)) game.ChallengeAction(challenger);
                    else game.PassActionChallenge(challenger);
                    break;
                case GamePhase.BlockDecision:
                    var blocker = game.AwaitingBlockDecision[0];
                    var role = ai.ChooseBlock(game, blocker);
                    if (role is RoleType blockRole) game.DeclareBlock(blocker, blockRole);
                    else game.PassBlockDecision(blocker);
                    break;
                case GamePhase.BlockChallenge:
                    var blockChallenger = game.AwaitingBlockChallenge[0];
                    if (ai.ShouldChallengeBlock(game, blockChallenger)) game.ChallengeBlock(blockChallenger);
                    else game.PassBlockChallenge(blockChallenger);
                    break;
                case GamePhase.LossSelection:
                    var loser = game.PendingLoss!.PlayerId;
                    game.ChooseLoss(loser, ai.ChooseLoss(game, loser));
                    break;
                case GamePhase.ExchangeSelection:
                    game.ChooseExchangeCards(ai.ChooseExchange(game, game.PendingAction!.ActorId));
                    break;
                default:
                    throw new InvalidOperationException($"Unhandled phase {game.Phase}");
            }
        }

        Assert.True(steps < 5000, $"Simulation did not finish after {steps} steps.");
        Assert.Equal(GamePhase.GameOver, game.Phase);
        Assert.NotNull(game.Winner);
        Assert.Single(game.Players, player => !player.IsEliminated);
    }
}
