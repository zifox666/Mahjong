using System;
using System.Collections.Generic;
using System.Linq;
using Mahjong.AI;
using Mahjong.AI.Heuristic;
using Mahjong.Core.Domain;
using Mahjong.Core.Random;
using Mahjong.GameFlow;
using Mahjong.Rules;
using Mahjong.Rules.Sichuan;
using Mahjong.Variants;
using Mahjong.Variants.Sichuan;

internal static class Program
{
    private static int _passed;

    private static int Main()
    {
        SichuanMahjongVariant.Register();
        Run("variant registration builds rules, AI and settings", TestVariantRegistration);
        Run("108 tiles and deterministic deal", TestDeterministicDeal);
        Run("turns advance counter-clockwise", TestCounterClockwiseTurnOrder);
        Run("four setup switch combinations", TestSetupSwitches);
        Run("standard and seven-pairs decomposition", TestHandAnalyzer);
        Run("dragon seven-pairs fan", TestDragonSevenPairsFan);
        Run("ding-que forced discard", TestDingQueDiscard);
        Run("exchange selection is same-suit and atomic", TestExchangeAtomicity);
        Run("self draw retains the actual winning tile", TestSelfDrawWinningTile);
        Run("win outranks peng response", TestResponsePriority);
        Run("one discard can produce multiple winners", TestMultipleWinners);
        Run("score transfers conserve zero sum", TestScoreConservation);
        Run("three kong payment modes", TestKongPayments);
        Run("hua-zhu and cha-jiao draw settlement", TestDrawSettlement);
        Run("scripted rounds finish with tile conservation", TestScriptedRounds);
        Run("standard and seven-pairs shanten", TestShanten);
        Run("shanten agrees with formal win decomposition", TestShantenConsistency);
        Run("agent observation hides concealed information", TestObservationPrivacy);
        Run("AI exchange and ding-que are legal", TestAiSetupDecisions);
        Run("AI decision is seed reproducible", TestAiReproducibility);
        Run("AI always accepts a legal win", TestAiAlwaysWins);
        Run("AI-controlled rounds remain legal and finish", TestAiRounds);
        Run("offline session chooses a seeded random dealer", TestOfflineSessionDealer);
        Run("offline session pauses for human and completes", TestOfflineSession);
        Console.WriteLine("PASS " + _passed + "/24 core tests");
        return 0;
    }

    private static void TestVariantRegistration()
    {
        SichuanMahjongVariant.Register();
        MahjongVariantDefinition variant = MahjongVariantRegistry.GetOrDefault(SichuanRuleSet.Id);
        Equal("四川麻将", variant.DisplayName, "registered display name");
        Equal(4, variant.RuleSettings.Count, "registered Sichuan settings");

        MahjongRuleSettings settings = variant.CreateDefaultSettings();
        settings.Set(SichuanMahjongVariant.ExchangeThreeKey, 0);
        settings.Set(SichuanMahjongVariant.MaxFanKey, 0);
        var config = (SichuanRuleConfig)variant.CreateConfiguration(settings);
        True(!config.EnableExchangeThree, "registered setting changes configuration");
        Equal(4, config.MaxFan, "registered choice maps to max fan");
        True(variant.CreateRuleSet(config) is SichuanRuleSet, "registered rule factory");
        True(variant.CreateAgent(AgentDifficulty.Medium) is HeuristicMahjongAgent, "registered AI factory");
    }

    private static void TestOfflineSession()
    {
        var session = new OfflineRoundSession(SichuanMahjongVariant.Definition, new SichuanRuleConfig(), AgentDifficulty.Medium,
            Seat.South, 20260804, new[] { 1000, 1000, 1000, 1000 });
        int humanActions = 0;
        int aiActions = 0;
        int guard = 0;
        while (!session.IsFinished && guard++ < 1000)
        {
            if (session.HumanNeedsInput)
            {
                AgentDecision decision = session.RecommendForHuman();
                True(decision != null, "human recommendation exists");
                session.ApplyHumanAction(decision.Action);
                humanActions++;
            }
            else
            {
                True(session.TryAdvanceOneAi(out RoundFlowStep step), "AI flow step exists");
                True(step.Seat != Seat.South, "AI step is not human");
                aiActions++;
            }
        }
        True(session.IsFinished, "offline session finishes");
        True(humanActions > 2, "human receives setup and turn decisions");
        True(aiActions > humanActions, "three AIs advance the round");
        Equal(4000, session.State.Players.Sum(player => player.TotalScore), "offline score conservation");
    }

    private static void TestOfflineSessionDealer()
    {
        var dealers = new HashSet<Seat>();
        for (long seed = 1; seed <= 32; seed++)
        {
            var session = new OfflineRoundSession(SichuanMahjongVariant.Definition,
                new SichuanRuleConfig(enableExchangeThree: false,
                enableDingQue: false), AgentDifficulty.Medium, Seat.South, seed);
            dealers.Add(session.State.Dealer);
            Equal(14, session.State.Player(session.State.Dealer).Hand.Count, "random dealer receives fourteen tiles");
            foreach (Seat seat in Seats().Where(seat => seat != session.State.Dealer))
                Equal(13, session.State.Player(seat).Hand.Count, "non-dealer receives thirteen tiles");
        }
        Equal(4, dealers.Count, "seeded dealer selection reaches all four seats");

        var first = new OfflineRoundSession(SichuanMahjongVariant.Definition, new SichuanRuleConfig(), AgentDifficulty.Medium,
            Seat.South, 20260804);
        var second = new OfflineRoundSession(SichuanMahjongVariant.Definition, new SichuanRuleConfig(), AgentDifficulty.Medium,
            Seat.South, 20260804);
        Equal(first.State.Dealer, second.State.Dealer, "same seed reproduces dealer");
        True(first.State.InitialWallOrder.SequenceEqual(second.State.InitialWallOrder),
            "same seed reproduces deal after dealer selection");
    }

    private static void TestDeterministicDeal()
    {
        var rules = new SichuanRuleSet(new SichuanRuleConfig(enableExchangeThree: false, enableDingQue: false));
        RoundState first = rules.CreateRound(new RoundStartContext(Seat.East, 20260804));
        RoundState second = rules.CreateRound(new RoundStartContext(Seat.East, 20260804));
        Equal(55, first.RemainingTileCount, "wall after deal");
        Equal(14, first.Player(Seat.East).Hand.Count, "dealer tiles");
        Equal(13, first.Player(Seat.South).Hand.Count, "non-dealer tiles");
        True(first.Wall.SequenceEqual(second.Wall), "same seed wall");
        Equal(108, first.InitialWallOrder.Count, "initial wall retained for replay");
        True(first.InitialWallOrder.SequenceEqual(second.InitialWallOrder), "same seed initial wall");
        True(first.Players.SelectMany(player => player.Hand)
            .SequenceEqual(second.Players.SelectMany(player => player.Hand)), "same seed hands");

        int[] counts = new int[27];
        foreach (Tile tile in first.Wall.Concat(first.Players.SelectMany(player => player.Hand)))
            counts[tile.Index]++;
        True(counts.All(count => count == 4), "27 kinds x four copies");
    }

    private static void TestCounterClockwiseTurnOrder()
    {
        Equal(Seat.North, Seat.East.Offset(-1), "east's next seat is north");
        Equal(1, Seat.North.DistanceAfter(Seat.East), "north has first response priority after east");
        var rules = new SichuanRuleSet(new SichuanRuleConfig(enableExchangeThree: false, enableDingQue: false));
        RoundState state = rules.CreateRound(new RoundStartContext(Seat.East, 20260804));
        RoundState advanced = null;
        foreach (PlayerAction discard in rules.GetLegalActions(state, Seat.East).Where(action => action.Kind == ActionKind.Discard))
        {
            RoundState candidate = rules.ApplyAction(state, discard).State;
            if (candidate.Stage == RoundStage.CollectingDiscardResponses) continue;
            advanced = candidate;
            break;
        }
        True(advanced != null, "a non-claimed opening discard exists");
        Equal(Seat.North, advanced.CurrentSeat, "turn advances east to north");
        Equal(Seat.North, advanced.LastDrawnSeat.Value, "draw marker follows the next seat");
        True(advanced.LastDrawnTile.HasValue, "drawn tile is tracked");
    }

    private static void TestSetupSwitches()
    {
        foreach (bool exchange in new[] { false, true })
        foreach (bool dingQue in new[] { false, true })
        {
            var rules = new SichuanRuleSet(new SichuanRuleConfig(enableExchangeThree: exchange,
                enableDingQue: dingQue));
            RoundState state = rules.CreateRound(new RoundStartContext(Seat.West, 91));
            if (exchange)
            {
                foreach (Seat seat in Seats())
                {
                    PlayerAction action = rules.GetLegalActions(state, seat).First();
                    state = rules.ApplyAction(state, action).State;
                }
            }
            if (dingQue)
            {
                foreach (Seat seat in Seats())
                {
                    PlayerAction action = rules.GetLegalActions(state, seat).First();
                    state = rules.ApplyAction(state, action).State;
                }
            }
            Equal(RoundStage.WaitingDiscard, state.Stage, "setup final stage");
            Equal(Seat.West, state.CurrentSeat, "dealer starts");
            Equal(14, state.Player(Seat.West).Hand.Count, "dealer count preserved");
            foreach (Seat seat in Seats().Where(seat => seat != Seat.West))
                Equal(13, state.Player(seat).Hand.Count, "non-dealer count preserved");
        }
    }

    private static void TestHandAnalyzer()
    {
        Tile[] standard = Tiles("123m", "123p", "123s", "789s", "55m");
        HandAnalysis standardResult = SichuanHandAnalyzer.Analyze(standard, Array.Empty<Meld>());
        True(standardResult.IsWinning, "standard hand");
        True(standardResult.Decompositions.Any(result => !result.IsSevenPairs), "standard decomposition returned");

        Tile[] dragon = Tiles("1111m", "22m", "33p", "44p", "55s", "66s");
        HandAnalysis dragonResult = SichuanHandAnalyzer.Analyze(dragon, Array.Empty<Meld>());
        True(dragonResult.Decompositions.Any(result => result.IsSevenPairs), "quad counts as two pairs");

        Tile[] illegal = Tiles("11111m", "222m", "333p", "44s", "5s");
        True(!SichuanHandAnalyzer.Analyze(illegal, Array.Empty<Meld>()).IsWinning, "fifth identical tile rejected");
    }

    private static void TestDragonSevenPairsFan()
    {
        var player = new PlayerState(Seat.East);
        player.MutableHand.AddRange(Tiles("1111m", "22m", "33m", "44m", "55m", "66m"));
        var config = new SichuanRuleConfig(enableDingQue: false, countDragonSevenPairQuadsAsRoots: false);
        WinningHandResult result = SichuanScoring.AnalyzeWin(player, null,
            new WinContext(WinSource.SelfDraw), config);
        True(result != null, "winning result");
        True(result.Fan.Items.Any(item => item.Code == "pure_dragon_seven_pairs"), "pure dragon pattern");
        Equal(5, result.Fan.RawFan, "dragon root excluded by config");
    }

    private static void TestDingQueDiscard()
    {
        var rules = new SichuanRuleSet(new SichuanRuleConfig(enableExchangeThree: false, enableDingQue: true));
        RoundState state = rules.CreateRound(new RoundStartContext(Seat.East, 77));
        Suit forcedSuit = state.Player(Seat.East).Hand.GroupBy(tile => tile.Suit).First().Key;
        foreach (Seat seat in Seats())
        {
            Suit choice = seat == Seat.East ? forcedSuit : Suit.Characters;
            state = rules.ApplyAction(state,
                new PlayerAction(seat, ActionKind.SelectMissingSuit, suit: choice)).State;
        }
        PlayerAction[] discards = rules.GetLegalActions(state, Seat.East)
            .Where(action => action.Kind == ActionKind.Discard).ToArray();
        True(discards.Length > 0, "has discards");
        True(discards.All(action => action.Tiles[0].Suit == forcedSuit), "only missing suit can be discarded");
        True(rules.GetLegalActions(state, Seat.East).All(action => action.Kind != ActionKind.Win),
            "cannot win while missing suit remains");
    }

    private static void TestExchangeAtomicity()
    {
        var rules = new SichuanRuleSet(new SichuanRuleConfig(enableExchangeThree: true, enableDingQue: false));
        RoundState state = rules.CreateRound(new RoundStartContext(Seat.East, 55));
        foreach (Seat seat in Seats())
        foreach (PlayerAction action in rules.GetLegalActions(state, seat))
            True(action.Tiles.Count == 3 && action.Tiles.Select(tile => tile.Suit).Distinct().Count() == 1,
                "all generated exchanges are same-suit triples");

        string before = string.Join(",", state.Player(Seat.East).Hand);
        PlayerAction invalid = new PlayerAction(Seat.East, ActionKind.ExchangeThree,
            state.Player(Seat.East).Hand.Take(2));
        Throws<RuleViolationException>(() => rules.ApplyAction(state, invalid));
        Equal(before, string.Join(",", state.Player(Seat.East).Hand), "invalid action leaves original unchanged");
    }

    private static void TestResponsePriority()
    {
        var rules = new SichuanRuleSet(new SichuanRuleConfig(enableExchangeThree: false, enableDingQue: false));
        RoundState state = rules.CreateRound(new RoundStartContext(Seat.East, 1));
        foreach (PlayerState player in state.Players)
        {
            player.MutableHand.Clear();
            player.MutableMelds.Clear();
            player.MutableDiscards.Clear();
        }
        state.Player(Seat.East).MutableHand.AddRange(Tiles("6m", "111m", "222p", "333s", "44p", "78s"));
        state.Player(Seat.South).MutableHand.AddRange(Tiles("123m", "123p", "123s", "77s", "45m"));
        state.Player(Seat.West).MutableHand.AddRange(Tiles("66m", "123p", "456p", "789s", "11s"));
        state.Player(Seat.North).MutableHand.AddRange(Tiles("123m", "456m", "789p", "123s", "9s"));

        state = rules.ApplyAction(state, PlayerAction.ForTile(Seat.East, ActionKind.Discard, T('m', 6))).State;
        PlayerAction southWin = rules.GetLegalActions(state, Seat.South).Single(action => action.Kind == ActionKind.Win);
        state = rules.ApplyAction(state, southWin).State;
        PlayerAction westPeng = rules.GetLegalActions(state, Seat.West).Single(action => action.Kind == ActionKind.Peng);
        state = rules.ApplyAction(state, westPeng).State;

        True(state.Player(Seat.South).HasWon, "win resolved");
        Equal(WinSource.Discard, state.Player(Seat.South).WinningSource.Value, "win source retained");
        Equal(T('m', 6), state.Player(Seat.South).WinningTile.Value, "winning tile retained");
        True(state.Player(Seat.South).WinningPatterns.Contains("标准胡"), "winning pattern retained");
        Equal(0, state.Player(Seat.South).WinningFan, "winning fan retained");
        Equal(0, state.Player(Seat.West).Melds.Count, "lower-priority peng ignored");
        True(state.ScoreTransfers.Any(transfer => transfer.From == Seat.East && transfer.To == Seat.South),
            "discarder paid winner");
    }

    private static void TestSelfDrawWinningTile()
    {
        var rules = new SichuanRuleSet(new SichuanRuleConfig(enableExchangeThree: false, enableDingQue: false));
        RoundState state = rules.CreateRound(new RoundStartContext(Seat.East, 404));
        foreach (PlayerState player in state.Players)
        {
            player.MutableHand.Clear();
            player.MutableMelds.Clear();
            player.MutableDiscards.Clear();
        }
        state.Player(Seat.East).MutableHand.AddRange(Tiles("111m", "234m", "123p", "789s", "55p"));
        state.Player(Seat.East).SortHand();
        state.CurrentSeat = Seat.East;
        state.Stage = RoundStage.WaitingSelfActions;
        state.LastDrawnSeat = Seat.East;
        state.LastDrawnTile = T('p', 5);
        state.LastActionWasKong = false;

        PlayerAction win = rules.GetLegalActions(state, Seat.East).Single(action => action.Kind == ActionKind.Win);
        state = rules.ApplyAction(state, win).State;

        Equal(WinSource.SelfDraw, state.Player(Seat.East).WinningSource.Value, "self draw source retained");
        Equal(T('p', 5), state.Player(Seat.East).WinningTile.Value, "last drawn tile is retained as winning tile");
    }

    private static void TestScoreConservation()
    {
        var state = new RoundState { RuleSetId = SichuanRuleSet.Id,
            Configuration = new SichuanRuleConfig(enableDingQue: false) };
        var fan = new FanResult(new WinDecomposition(false, Array.Empty<HandGroup>()),
            new[] { new FanItem("test", "test", 2) }, 8);
        IReadOnlyList<ScoreTransfer> transfers = SichuanScoring.WinTransfers(state, Seat.East,
            null, fan, WinSource.SelfDraw, (SichuanRuleConfig)state.Configuration);
        var changes = new Dictionary<Seat, int>();
        foreach (Seat seat in Seats()) changes[seat] = 0;
        foreach (ScoreTransfer transfer in transfers)
        {
            changes[transfer.From] -= transfer.Amount;
            changes[transfer.To] += transfer.Amount;
        }
        Equal(0, changes.Values.Sum(), "zero sum");
        Equal(3, transfers.Count, "all active opponents pay self draw");
    }

    private static void TestMultipleWinners()
    {
        var rules = new SichuanRuleSet(new SichuanRuleConfig(enableExchangeThree: false, enableDingQue: false,
            enableMultipleWinners: true));
        RoundState state = rules.CreateRound(new RoundStartContext(Seat.East, 2));
        foreach (PlayerState player in state.Players)
        {
            player.MutableHand.Clear();
            player.MutableMelds.Clear();
            player.MutableDiscards.Clear();
        }
        state.Player(Seat.East).MutableHand.AddRange(Tiles("6m", "111m", "222p", "333s", "44p", "78s"));
        state.Player(Seat.South).MutableHand.AddRange(Tiles("123m", "123p", "123s", "77s", "45m"));
        state.Player(Seat.West).MutableHand.AddRange(Tiles("123p", "123s", "789s", "55p", "45m"));
        state.Player(Seat.North).MutableHand.AddRange(Tiles("147m", "147p", "147s", "258m", "9p"));

        state = rules.ApplyAction(state, PlayerAction.ForTile(Seat.East, ActionKind.Discard, T('m', 6))).State;
        state = rules.ApplyAction(state,
            rules.GetLegalActions(state, Seat.South).Single(action => action.Kind == ActionKind.Win)).State;
        state = rules.ApplyAction(state,
            rules.GetLegalActions(state, Seat.West).Single(action => action.Kind == ActionKind.Win)).State;

        True(state.Player(Seat.South).HasWon && state.Player(Seat.West).HasWon, "both winners resolved");
        Equal(2, state.ScoreTransfers.Count(transfer => transfer.From == Seat.East &&
                                                       (transfer.To == Seat.South || transfer.To == Seat.West)),
            "discarder paid each winner independently");
    }

    private static void TestKongPayments()
    {
        var config = new SichuanRuleConfig(enableDingQue: false);
        var state = new RoundState { RuleSetId = SichuanRuleSet.Id, Configuration = config };
        IReadOnlyList<ScoreTransfer> exposed = SichuanScoring.KongTransfers(state, Seat.South,
            MeldType.ExposedKong, Seat.East, config);
        Equal(1, exposed.Count, "exposed kong has one payer");
        Equal(1, exposed[0].Amount, "exposed kong amount");

        state.Player(Seat.North).IsActive = false;
        IReadOnlyList<ScoreTransfer> added = SichuanScoring.KongTransfers(state, Seat.South,
            MeldType.AddedKong, null, config);
        Equal(2, added.Count, "added kong excludes inactive winner");
        True(added.All(transfer => transfer.Amount == 1), "added kong amount per opponent");

        IReadOnlyList<ScoreTransfer> concealed = SichuanScoring.KongTransfers(state, Seat.South,
            MeldType.ConcealedKong, null, config);
        Equal(2, concealed.Count, "concealed kong active payers");
        True(concealed.All(transfer => transfer.Amount == 2), "concealed kong amount per opponent");
    }

    private static void TestDrawSettlement()
    {
        var huaConfig = new SichuanRuleConfig(enableDingQue: true, enableChaJiaoSettlement: false,
            huaZhuPointPerOpponent: 16);
        var huaState = new RoundState { RuleSetId = SichuanRuleSet.Id, Configuration = huaConfig };
        foreach (PlayerState player in huaState.Players)
            player.MissingSuit = Suit.Characters;
        huaState.Player(Seat.East).MutableHand.Add(T('m', 1));
        IReadOnlyList<Seat> huaSeats;
        IReadOnlyDictionary<Seat, int> ignoredReady;
        IReadOnlyList<ScoreTransfer> huaTransfers = SichuanScoring.DrawSettlement(huaState, huaConfig,
            out huaSeats, out ignoredReady);
        True(huaSeats.SequenceEqual(new[] { Seat.East }), "hua-zhu detected");
        Equal(3, huaTransfers.Count, "hua-zhu pays every non-hua-zhu seat");
        True(huaTransfers.All(transfer => transfer.From == Seat.East && transfer.Amount == 16),
            "hua-zhu configured amount");

        var readyConfig = new SichuanRuleConfig(enableDingQue: false, enableHuaZhuSettlement: false,
            enableChaJiaoSettlement: true);
        var readyState = new RoundState { RuleSetId = SichuanRuleSet.Id, Configuration = readyConfig };
        readyState.Player(Seat.East).MutableHand.AddRange(Tiles("123m", "123p", "123s", "77s", "45m"));
        readyState.Player(Seat.South).MutableHand.AddRange(Tiles("147m", "147p", "147s", "258m", "9p"));
        readyState.Player(Seat.West).HasWon = readyState.Player(Seat.North).HasWon = true;
        IReadOnlyList<Seat> ignoredHua;
        IReadOnlyDictionary<Seat, int> ready;
        IReadOnlyList<ScoreTransfer> readyTransfers = SichuanScoring.DrawSettlement(readyState, readyConfig,
            out ignoredHua, out ready);
        True(ready.ContainsKey(Seat.East), "ready player detected through formal win analyzer");
        True(!ready.ContainsKey(Seat.South), "non-ready player detected");
        True(readyTransfers.Any(transfer => transfer.From == Seat.South && transfer.To == Seat.East &&
                                            transfer.Reason == ScoreReason.ChaJiao), "cha-jiao transfer generated");
    }

    private static void TestScriptedRounds()
    {
        int completed = 0;
        foreach (bool exchange in new[] { false, true })
        foreach (bool dingQue in new[] { false, true })
        for (int seed = 1; seed <= 5; seed++)
        {
            var rules = new SichuanRuleSet(new SichuanRuleConfig(enableExchangeThree: exchange,
                enableDingQue: dingQue));
            RoundState state = rules.CreateRound(new RoundStartContext((Seat)(seed % 4), seed * 1009));
            int commands = 0;
            while (state.Stage != RoundStage.RoundFinished && commands < 500)
            {
                PlayerAction action = ChooseScriptedAction(rules, state);
                True(action != null, "unfinished stage has a legal scripted action: " + state.Stage);
                state = rules.ApplyAction(state, action).State;
                AssertTileConservation(state);
                commands++;
            }
            Equal(RoundStage.RoundFinished, state.Stage, "scripted round finished");
            True(commands < 500, "scripted round did not stall");
            Equal(0, state.Players.Sum(player => player.RoundScore), "round score zero sum");
            completed++;
        }
        Equal(20, completed, "all switch/seed rounds completed");
    }

    private static void TestShanten()
    {
        Tile[] complete = Tiles("123m", "123p", "123s", "789s", "55m");
        Equal(-1, SichuanShantenCalculator.Calculate(complete, 0, true).Minimum, "complete standard hand");

        Tile[] ready = Tiles("123m", "123p", "123s", "789s", "5m");
        Equal(0, SichuanShantenCalculator.Calculate(ready, 0, true).Minimum, "single-pair wait");
        int[] known = new int[27];
        foreach (Tile tile in ready) known[tile.Index]++;
        known[T('m', 5).Index] = 4;
        UkeireResult blocked = SichuanShantenCalculator.CalculateUkeire(ready, 0, true, known);
        True(!blocked.TileKinds.Contains(T('m', 5)), "visible fourth copy is excluded from ukeire");

        Tile[] dragon = Tiles("1111m", "22m", "33p", "44p", "55s", "66s");
        Equal(-1, SichuanShantenCalculator.Calculate(dragon, 0, true).SevenPairs,
            "dragon quad counts as two pair units");
    }

    private static void TestObservationPrivacy()
    {
        var rules = new SichuanRuleSet(new SichuanRuleConfig(enableExchangeThree: false, enableDingQue: false));
        RoundState first = rules.CreateRound(new RoundStartContext(Seat.East, 808));
        RoundState second = first.Clone();
        second.Player(Seat.South).MutableHand.Reverse();
        if (second.Player(Seat.South).MutableHand.Count >= 2)
        {
            Tile temp = second.Player(Seat.South).MutableHand[0];
            second.Player(Seat.South).MutableHand[0] = second.Player(Seat.West).MutableHand[0];
            second.Player(Seat.West).MutableHand[0] = temp;
        }

        AgentObservation left = AgentObservation.Create(first, Seat.East);
        AgentObservation right = AgentObservation.Create(second, Seat.East);
        True(left.Hand.SequenceEqual(right.Hand), "own hand is stable");
        True(left.GetKnownTileCounts().SequenceEqual(right.GetKnownTileCounts()),
            "known counts do not include opponent concealed hands");
        True(typeof(AgentObservation).GetProperty("Wall") == null &&
             typeof(AgentObservation).GetProperty("InitialWallOrder") == null,
            "observation exposes no wall order");
        True(typeof(PublicPlayerObservation).GetProperty("Hand") == null,
            "public opponent model exposes no hand");

        var agent = new HeuristicMahjongAgent(new HeuristicAgentConfig(AgentDifficulty.Hard));
        AgentDecision leftDecision = agent.ChooseAction(left, rules.GetLegalActions(first, Seat.East),
            new Pcg32Random(404));
        AgentDecision rightDecision = agent.ChooseAction(right, rules.GetLegalActions(second, Seat.East),
            new Pcg32Random(404));
        True(leftDecision.Action.Equals(rightDecision.Action),
            "changing hidden opponent hands cannot change an AI decision");
    }

    private static void TestShantenConsistency()
    {
        var random = new Pcg32Random(20260804);
        int checkedHands = 0;
        for (int attempt = 0; attempt < 1000 && checkedHands < 200; attempt++)
        {
            var hand = new List<Tile>();
            for (int meld = 0; meld < 4; meld++)
            {
                bool triplet = random.NextInt(2) == 0;
                Suit suit = (Suit)random.NextInt(3);
                int rank = triplet ? random.NextInt(9) + 1 : random.NextInt(7) + 1;
                if (triplet)
                {
                    hand.Add(new Tile(suit, rank));
                    hand.Add(new Tile(suit, rank));
                    hand.Add(new Tile(suit, rank));
                }
                else
                {
                    hand.Add(new Tile(suit, rank));
                    hand.Add(new Tile(suit, rank + 1));
                    hand.Add(new Tile(suit, rank + 2));
                }
            }
            Tile pair = Tile.FromIndex(random.NextInt(27));
            hand.Add(pair);
            hand.Add(pair);
            if (hand.GroupBy(tile => tile).Any(group => group.Count() > 4))
                continue;

            HandAnalysis formal = SichuanHandAnalyzer.Analyze(hand, Array.Empty<Meld>());
            True(formal.IsWinning, "constructed standard hand is formally winning");
            Equal(-1, SichuanShantenCalculator.Calculate(hand, 0, true).Minimum,
                "winning hand has shanten -1");
            hand.RemoveAt(random.NextInt(hand.Count));
            Equal(0, SichuanShantenCalculator.Calculate(hand, 0, true).Minimum,
                "one tile removed from a winning hand is ready");
            checkedHands++;
        }
        Equal(200, checkedHands, "enough valid constructed hands checked");
    }

    private static void TestAiSetupDecisions()
    {
        var rules = new SichuanRuleSet(new SichuanRuleConfig(enableExchangeThree: true, enableDingQue: true));
        var agent = new HeuristicMahjongAgent(new HeuristicAgentConfig(AgentDifficulty.Hard));
        RoundState state = rules.CreateRound(new RoundStartContext(Seat.East, 909));
        IReadOnlyList<PlayerAction> exchangeLegal = rules.GetLegalActions(state, Seat.East);
        AgentDecision exchange = agent.ChooseExchange(AgentObservation.Create(state, Seat.East), exchangeLegal,
            new Pcg32Random(1));
        True(exchangeLegal.Contains(exchange.Action), "exchange action came from legal options");
        Equal(3, exchange.Action.Tiles.Count, "exchange count");
        Equal(1, exchange.Action.Tiles.Select(tile => tile.Suit).Distinct().Count(), "exchange same suit");

        foreach (Seat seat in Seats())
        {
            IReadOnlyList<PlayerAction> legal = rules.GetLegalActions(state, seat);
            AgentDecision decision = agent.ChooseExchange(AgentObservation.Create(state, seat), legal,
                new Pcg32Random(100 + (int)seat));
            state = rules.ApplyAction(state, decision.Action).State;
        }
        foreach (Seat seat in Seats())
        {
            IReadOnlyList<PlayerAction> legal = rules.GetLegalActions(state, seat);
            AgentDecision decision = agent.ChooseDingQue(AgentObservation.Create(state, seat), legal,
                new Pcg32Random(200 + (int)seat));
            True(legal.Contains(decision.Action), "ding-que action came from legal options");
            state = rules.ApplyAction(state, decision.Action).State;
        }
        Equal(RoundStage.WaitingDiscard, state.Stage, "AI setup reaches play");
    }

    private static void TestAiReproducibility()
    {
        var rules = new SichuanRuleSet(new SichuanRuleConfig(enableExchangeThree: false, enableDingQue: false));
        RoundState state = rules.CreateRound(new RoundStartContext(Seat.East, 1001));
        var agent = new HeuristicMahjongAgent(new HeuristicAgentConfig(AgentDifficulty.Medium));
        AgentObservation observation = AgentObservation.Create(state, Seat.East);
        IReadOnlyList<PlayerAction> legal = rules.GetLegalActions(state, Seat.East);
        AgentDecision first = agent.ChooseAction(observation, legal, new Pcg32Random(123456));
        AgentDecision second = agent.ChooseAction(observation, legal, new Pcg32Random(123456));
        True(first.Action.Equals(second.Action), "same seed action");
        Equal(first.Score, second.Score, "same seed score");
        Equal(first.Explanation, second.Explanation, "same seed explanation");
    }

    private static void TestAiAlwaysWins()
    {
        var rules = new SichuanRuleSet(new SichuanRuleConfig(enableExchangeThree: false, enableDingQue: false));
        RoundState state = rules.CreateRound(new RoundStartContext(Seat.East, 1002));
        foreach (PlayerState player in state.Players)
            player.MutableHand.Clear();
        state.Player(Seat.East).MutableHand.AddRange(Tiles("123m", "123p", "123s", "789s", "55m"));
        var agent = new HeuristicMahjongAgent();
        IReadOnlyList<PlayerAction> legal = rules.GetLegalActions(state, Seat.East);
        True(legal.Any(action => action.Kind == ActionKind.Win), "rule exposes win");
        AgentDecision decision = agent.ChooseAction(AgentObservation.Create(state, Seat.East), legal,
            new Pcg32Random(4));
        Equal(ActionKind.Win, decision.Action.Kind, "AI takes win");
    }

    private static void TestAiRounds()
    {
        int completed = 0;
        foreach (bool exchange in new[] { false, true })
        foreach (bool dingQue in new[] { false, true })
        for (int seed = 1; seed <= 5; seed++)
        {
            var rules = new SichuanRuleSet(new SichuanRuleConfig(enableExchangeThree: exchange,
                enableDingQue: dingQue));
            var agents = Seats().ToDictionary(seat => seat,
                seat => new HeuristicMahjongAgent(new HeuristicAgentConfig((AgentDifficulty)((int)seat % 3))));
            var randoms = Seats().ToDictionary(seat => seat,
                seat => (IRandomSource)new Pcg32Random((seed * 10000) + ((int)seat * 97)));
            RoundState state = rules.CreateRound(new RoundStartContext((Seat)(seed % 4), seed * 7919));
            int commands = 0;
            while (state.Stage != RoundStage.RoundFinished && commands < 500)
            {
                Seat actingSeat;
                IReadOnlyList<PlayerAction> legal;
                if (state.Stage == RoundStage.ExchangeThreeSelecting ||
                    state.Stage == RoundStage.DingQueSelecting ||
                    state.Stage == RoundStage.CollectingDiscardResponses)
                {
                    actingSeat = Seats().First(seat => rules.GetLegalActions(state, seat).Count > 0);
                    legal = rules.GetLegalActions(state, actingSeat);
                }
                else
                {
                    actingSeat = state.CurrentSeat;
                    legal = rules.GetLegalActions(state, actingSeat);
                }

                AgentObservation observation = AgentObservation.Create(state, actingSeat);
                AgentDecision decision = state.Stage == RoundStage.ExchangeThreeSelecting
                    ? agents[actingSeat].ChooseExchange(observation, legal, randoms[actingSeat])
                    : state.Stage == RoundStage.DingQueSelecting
                        ? agents[actingSeat].ChooseDingQue(observation, legal, randoms[actingSeat])
                        : agents[actingSeat].ChooseAction(observation, legal, randoms[actingSeat]);
                True(legal.Contains(decision.Action), "AI returned only a legal action");
                state = rules.ApplyAction(state, decision.Action).State;
                AssertTileConservation(state);
                commands++;
            }
            Equal(RoundStage.RoundFinished, state.Stage, "AI round finished");
            True(commands < 500, "AI round did not stall");
            Equal(0, state.Players.Sum(player => player.RoundScore), "AI round score zero sum");
            completed++;
        }
        Equal(20, completed, "all AI configuration rounds completed");
    }

    private static PlayerAction ChooseScriptedAction(SichuanRuleSet rules, RoundState state)
    {
        if (state.Stage == RoundStage.ExchangeThreeSelecting || state.Stage == RoundStage.DingQueSelecting)
        {
            foreach (Seat seat in Seats())
            {
                IReadOnlyList<PlayerAction> choices = rules.GetLegalActions(state, seat);
                if (choices.Count > 0)
                    return choices[0];
            }
        }
        else if (state.Stage == RoundStage.CollectingDiscardResponses)
        {
            foreach (Seat seat in Seats())
            {
                IReadOnlyList<PlayerAction> choices = rules.GetLegalActions(state, seat);
                if (choices.Count > 0)
                    return choices.FirstOrDefault(action => action.Kind == ActionKind.Win) ??
                           choices.FirstOrDefault(action => action.Kind == ActionKind.ExposedKong) ??
                           choices.FirstOrDefault(action => action.Kind == ActionKind.Peng) ?? choices[0];
            }
        }
        else
        {
            IReadOnlyList<PlayerAction> choices = rules.GetLegalActions(state, state.CurrentSeat);
            return choices.FirstOrDefault(action => action.Kind == ActionKind.Win) ??
                   choices.FirstOrDefault(action => action.Kind == ActionKind.ConcealedKong) ??
                   choices.FirstOrDefault(action => action.Kind == ActionKind.AddedKong) ??
                   choices.FirstOrDefault(action => action.Kind == ActionKind.Discard);
        }
        return null;
    }

    private static void AssertTileConservation(RoundState state)
    {
        int[] counts = new int[27];
        foreach (Tile tile in state.Wall)
            counts[tile.Index]++;
        foreach (PlayerState player in state.Players)
        {
            foreach (Tile tile in player.Hand) counts[tile.Index]++;
            foreach (Tile tile in player.Discards) counts[tile.Index]++;
            foreach (Meld meld in player.Melds)
            foreach (Tile tile in meld.Tiles) counts[tile.Index]++;
        }
        Equal(108, counts.Sum(), "total tile conservation");
        True(counts.All(count => count == 4), "every tile kind remains at four copies");
    }

    private static Tile[] Tiles(params string[] groups)
    {
        var result = new List<Tile>();
        foreach (string group in groups)
        {
            char suit = group[group.Length - 1];
            for (int i = 0; i < group.Length - 1; i++)
                result.Add(T(suit, group[i] - '0'));
        }
        return result.ToArray();
    }

    private static Tile T(char suit, int rank) => new Tile(
        suit == 'm' ? Suit.Characters : suit == 'p' ? Suit.Dots : Suit.Bamboo, rank);

    private static IEnumerable<Seat> Seats() => new[] { Seat.East, Seat.South, Seat.West, Seat.North };

    private static void Run(string name, Action test)
    {
        try
        {
            test();
            _passed++;
            Console.WriteLine("OK   " + name);
        }
        catch (Exception exception)
        {
            Console.Error.WriteLine("FAIL " + name + ": " + exception);
            Environment.Exit(1);
        }
    }

    private static void True(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }

    private static void Equal<T>(T expected, T actual, string message)
    {
        if (!EqualityComparer<T>.Default.Equals(expected, actual))
            throw new Exception(message + ": expected " + expected + ", got " + actual);
    }

    private static void Throws<T>(Action action) where T : Exception
    {
        try { action(); }
        catch (T) { return; }
        throw new Exception("Expected " + typeof(T).Name);
    }
}
