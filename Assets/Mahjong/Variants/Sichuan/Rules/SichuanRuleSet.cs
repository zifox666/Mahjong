using System;
using System.Collections.Generic;
using System.Linq;
using Mahjong.Core.Domain;
using Mahjong.Core.Random;

namespace Mahjong.Rules.Sichuan
{
    public sealed class SichuanRuleSet : IMahjongRuleSet
    {
        public const string Id = "sichuan.chengdu.blood-battle.v1";
        private readonly SichuanRuleConfig _config;

        public string RuleSetId => Id;

        public SichuanRuleSet(SichuanRuleConfig config = null)
        {
            _config = (config ?? new SichuanRuleConfig()).Snapshot();
            RuleValidationResult validation = ValidateConfig(_config);
            if (!validation.IsValid)
                throw new ArgumentException(string.Join("; ", validation.Errors), nameof(config));
        }

        public RuleValidationResult ValidateConfig(IRuleConfiguration config)
        {
            var errors = new List<string>();
            var value = config as SichuanRuleConfig;
            if (value == null)
            {
                errors.Add("Configuration must be SichuanRuleConfig.");
                return new RuleValidationResult(errors);
            }

            if (value.BasePoint <= 0) errors.Add("BasePoint must be positive.");
            if (value.MaxFan < 0 || value.MaxFan > 20) errors.Add("MaxFan must be between 0 and 20.");
            if (value.ExposedKongPoint <= 0) errors.Add("ExposedKongPoint must be positive.");
            if (value.AddedKongPointPerOpponent <= 0) errors.Add("AddedKongPointPerOpponent must be positive.");
            if (value.ConcealedKongPointPerOpponent <= 0) errors.Add("ConcealedKongPointPerOpponent must be positive.");
            if (value.HuaZhuPointPerOpponent <= 0) errors.Add("HuaZhuPointPerOpponent must be positive.");
            if (value.ChaJiaoFixedPoint <= 0) errors.Add("ChaJiaoFixedPoint must be positive.");
            if (value.EnableRobKongWin) errors.Add("Rob-kong win is reserved but not enabled in the first core version.");
            if (value.ForceWinOnLastTiles) errors.Add("Forced win on the last tiles is reserved but not enabled in the first core version.");
            return new RuleValidationResult(errors);
        }

        public RoundState CreateRound(RoundStartContext context)
        {
            if (context == null)
                throw new ArgumentNullException(nameof(context));

            var state = new RoundState
            {
                RuleSetId = Id,
                Configuration = _config.Snapshot(),
                Seed = context.Seed,
                Stage = RoundStage.RoundPreparing,
                Dealer = context.Dealer,
                CurrentSeat = context.Dealer
            };
            for (int i = 0; i < 4; i++)
                state.Player((Seat)i).TotalScore = context.InitialScores[i];

            state.Stage = RoundStage.Dealing;
            for (int index = 0; index < 27; index++)
            for (int copy = 0; copy < 4; copy++)
                state.MutableWall.Add(Tile.FromIndex(index));
            Shuffle(state.MutableWall, context.Random);
            state.MutableInitialWallOrder.AddRange(state.MutableWall);

            for (int count = 0; count < 13; count++)
            for (int seat = 0; seat < 4; seat++)
                state.Player((Seat)seat).MutableHand.Add(DrawFromWall(state));
            Tile openingTile = DrawFromWall(state);
            state.Player(context.Dealer).MutableHand.Add(openingTile);
            state.LastDrawnSeat = context.Dealer;
            state.LastDrawnTile = openingTile;
            foreach (PlayerState player in state.Players)
                player.SortHand();

            if (_config.EnableExchangeThree)
            {
                state.ExchangeDirection = context.Random.NextInt(2) == 0
                    ? ExchangeDirection.Clockwise
                    : ExchangeDirection.CounterClockwise;
                state.Stage = RoundStage.ExchangeThreeSelecting;
            }
            else if (_config.EnableDingQue)
            {
                state.Stage = RoundStage.DingQueSelecting;
            }
            else
            {
                state.Stage = RoundStage.WaitingDiscard;
            }
            return state;
        }

        public IReadOnlyList<PlayerAction> GetLegalActions(RoundState state, Seat seat)
        {
            EnsureCompatible(state);
            switch (state.Stage)
            {
                case RoundStage.ExchangeThreeSelecting:
                    return GetExchangeActions(state, seat);
                case RoundStage.DingQueSelecting:
                    return GetDingQueActions(state, seat);
                case RoundStage.WaitingSelfActions:
                case RoundStage.WaitingDiscard:
                    return GetTurnActions(state, seat);
                case RoundStage.CollectingDiscardResponses:
                    if (state.ResponseChoices.ContainsKey(seat))
                        return Array.Empty<PlayerAction>();
                    return GetResponseActions(state, seat, true);
                default:
                    return Array.Empty<PlayerAction>();
            }
        }

        public RuleTransition ApplyAction(RoundState state, PlayerAction action)
        {
            EnsureCompatible(state);
            if (action == null)
                throw new ArgumentNullException(nameof(action));
            if (!GetLegalActions(state, action.Seat).Contains(action))
                throw new RuleViolationException("Illegal action for the current state: " + action);

            RoundState next = state.Clone();
            var events = new List<DomainEvent>();
            next.MutableCommandLog.Add(new CommandRecord(next.CommandLog.Count + 1, next.Stage, action));

            switch (next.Stage)
            {
                case RoundStage.ExchangeThreeSelecting:
                    ApplyExchangeSelection(next, action, events);
                    break;
                case RoundStage.DingQueSelecting:
                    ApplyDingQueSelection(next, action, events);
                    break;
                case RoundStage.WaitingSelfActions:
                case RoundStage.WaitingDiscard:
                    ApplyTurnAction(next, action, events);
                    break;
                case RoundStage.CollectingDiscardResponses:
                    ApplyResponse(next, action, events);
                    break;
                default:
                    throw new RuleViolationException("The current stage does not accept a player action.");
            }
            return new RuleTransition(next, events);
        }

        public SettlementResult Settle(RoundState state)
        {
            EnsureCompatible(state);
            if (state.Stage != RoundStage.RoundFinished && state.Stage != RoundStage.RoundSettlement)
                throw new RuleViolationException("Settlement is only available when a round is settling or finished.");
            return new SettlementResult(state.ScoreTransfers);
        }

        private static IReadOnlyList<PlayerAction> GetExchangeActions(RoundState state, Seat seat)
        {
            if (state.ExchangeSelections.ContainsKey(seat))
                return Array.Empty<PlayerAction>();
            IReadOnlyList<Tile> hand = state.Player(seat).Hand;
            var unique = new HashSet<PlayerAction>();
            for (int i = 0; i < hand.Count - 2; i++)
            for (int j = i + 1; j < hand.Count - 1; j++)
            for (int k = j + 1; k < hand.Count; k++)
            {
                if (hand[i].Suit == hand[j].Suit && hand[i].Suit == hand[k].Suit)
                    unique.Add(new PlayerAction(seat, ActionKind.ExchangeThree, new[] { hand[i], hand[j], hand[k] }));
            }
            return unique.OrderBy(action => string.Join("", action.Tiles)).ToArray();
        }

        private static IReadOnlyList<PlayerAction> GetDingQueActions(RoundState state, Seat seat)
        {
            if (state.Player(seat).MissingSuit.HasValue)
                return Array.Empty<PlayerAction>();
            return new[]
            {
                new PlayerAction(seat, ActionKind.SelectMissingSuit, suit: Suit.Characters),
                new PlayerAction(seat, ActionKind.SelectMissingSuit, suit: Suit.Dots),
                new PlayerAction(seat, ActionKind.SelectMissingSuit, suit: Suit.Bamboo)
            };
        }

        private IReadOnlyList<PlayerAction> GetTurnActions(RoundState state, Seat seat)
        {
            if (seat != state.CurrentSeat || !state.Player(seat).IsActive)
                return Array.Empty<PlayerAction>();
            PlayerState player = state.Player(seat);
            SichuanRuleConfig config = Config(state);
            var result = new List<PlayerAction>();

            WinSource source = state.LastActionWasKong ? WinSource.KongReplacement : WinSource.SelfDraw;
            bool heaven = seat == state.Dealer && state.DiscardCount == 0 && state.DrawCount == 0;
            if (SichuanScoring.AnalyzeWin(player, null, new WinContext(source, heaven), config) != null)
                result.Add(new PlayerAction(seat, ActionKind.Win));

            foreach (var group in player.Hand.GroupBy(tile => tile).Where(group => group.Count() == 4))
            {
                if (!IsMissingSuitBlocked(player, group.Key))
                    result.Add(PlayerAction.ForTile(seat, ActionKind.ConcealedKong, group.Key));
            }
            foreach (Meld peng in player.Melds.Where(meld => meld.Type == MeldType.Peng))
            {
                if (player.Hand.Contains(peng.Tile) && !IsMissingSuitBlocked(player, peng.Tile))
                    result.Add(PlayerAction.ForTile(seat, ActionKind.AddedKong, peng.Tile));
            }

            IEnumerable<Tile> discards = player.Hand.Distinct();
            if (config.EnableDingQue && player.MissingSuit.HasValue &&
                player.Hand.Any(tile => tile.Suit == player.MissingSuit.Value))
                discards = discards.Where(tile => tile.Suit == player.MissingSuit.Value);
            result.AddRange(discards.OrderBy(tile => tile).Select(tile => PlayerAction.ForTile(seat, ActionKind.Discard, tile)));
            return result;
        }

        private IReadOnlyList<PlayerAction> GetResponseActions(RoundState state, Seat seat, bool includePass)
        {
            if (!state.LastDiscard.HasValue || !state.LastDiscardSeat.HasValue ||
                seat == state.LastDiscardSeat.Value || !state.Player(seat).IsActive)
                return Array.Empty<PlayerAction>();

            Tile tile = state.LastDiscard.Value;
            PlayerState player = state.Player(seat);
            SichuanRuleConfig config = Config(state);
            var result = new List<PlayerAction>();
            WinSource source = state.LastActionWasKong ? WinSource.KongDiscard : WinSource.Discard;
            if (SichuanScoring.AnalyzeWin(player, tile, new WinContext(source), config) != null)
                result.Add(PlayerAction.ForTile(seat, ActionKind.Win, tile));

            if (!IsMissingSuitBlocked(player, tile))
            {
                int count = player.Hand.Count(handTile => handTile == tile);
                if (count >= 3)
                    result.Add(PlayerAction.ForTile(seat, ActionKind.ExposedKong, tile));
                if (count >= 2)
                    result.Add(PlayerAction.ForTile(seat, ActionKind.Peng, tile));
            }

            if (result.Count > 0 && includePass)
                result.Add(new PlayerAction(seat, ActionKind.Pass));
            return result;
        }

        private void ApplyExchangeSelection(RoundState state, PlayerAction action, List<DomainEvent> events)
        {
            state.ExchangeSelections[action.Seat] = action;
            events.Add(new DomainEvent(DomainEventKind.ExchangeSelectionSubmitted, action.Seat,
                tiles: action.Tiles));
            if (state.ExchangeSelections.Count < 4)
                return;

            state.Stage = RoundStage.ExchangeThreeResolving;
            var outgoing = state.ExchangeSelections.ToDictionary(pair => pair.Key, pair => pair.Value.Tiles.ToArray());
            foreach (var pair in outgoing)
            foreach (Tile tile in pair.Value)
            {
                if (!TileCollections.RemoveOne(state.Player(pair.Key).MutableHand, tile))
                    throw new InvalidOperationException("Atomic exchange validation failed.");
            }

            int offset = state.ExchangeDirection == ExchangeDirection.Clockwise ? 1 : -1;
            foreach (var pair in outgoing)
            {
                Seat receiver = pair.Key.Offset(offset);
                state.Player(receiver).MutableHand.AddRange(pair.Value);
                state.Player(receiver).SortHand();
                events.Add(new DomainEvent(DomainEventKind.TilesExchanged, receiver, pair.Key, tiles: pair.Value,
                    reasonCode: state.ExchangeDirection.ToString()));
            }
            state.ExchangeSelections.Clear();
            state.Stage = Config(state).EnableDingQue ? RoundStage.DingQueSelecting : RoundStage.WaitingDiscard;
            MarkOpeningTile(state);
        }

        private void ApplyDingQueSelection(RoundState state, PlayerAction action, List<DomainEvent> events)
        {
            state.Player(action.Seat).MissingSuit = action.Suit.Value;
            events.Add(new DomainEvent(DomainEventKind.MissingSuitSelected, action.Seat,
                reasonCode: action.Suit.Value.ToString()));
            if (state.Players.All(player => player.MissingSuit.HasValue))
            {
                state.Stage = RoundStage.DingQueResolving;
                state.Stage = RoundStage.WaitingDiscard;
                state.CurrentSeat = state.Dealer;
                MarkOpeningTile(state);
            }
        }

        private void ApplyTurnAction(RoundState state, PlayerAction action, List<DomainEvent> events)
        {
            switch (action.Kind)
            {
                case ActionKind.Discard:
                    Discard(state, action.Seat, action.Tiles[0], events);
                    break;
                case ActionKind.Win:
                    ResolveSelfDrawWin(state, action.Seat, events);
                    break;
                case ActionKind.ConcealedKong:
                    ResolveOwnKong(state, action.Seat, action.Tiles[0], MeldType.ConcealedKong, events);
                    break;
                case ActionKind.AddedKong:
                    ResolveOwnKong(state, action.Seat, action.Tiles[0], MeldType.AddedKong, events);
                    break;
                default:
                    throw new RuleViolationException("Unsupported turn action: " + action.Kind);
            }
        }

        private void Discard(RoundState state, Seat seat, Tile tile, List<DomainEvent> events)
        {
            PlayerState player = state.Player(seat);
            if (!TileCollections.RemoveOne(player.MutableHand, tile))
                throw new InvalidOperationException("Validated discard tile is missing.");
            player.MutableDiscards.Add(tile);
            state.LastDiscard = tile;
            state.LastDiscardSeat = seat;
            state.LastDrawnSeat = null;
            state.LastDrawnTile = null;
            state.DiscardCount++;
            state.ResponseChoices.Clear();
            state.Stage = RoundStage.CollectingDiscardResponses;
            events.Add(new DomainEvent(DomainEventKind.TileDiscarded, seat, tile: tile));

            if (!SeatsWithResponse(state).Any())
                AdvanceAfterUnclaimedDiscard(state, events);
        }

        private void ApplyResponse(RoundState state, PlayerAction action, List<DomainEvent> events)
        {
            state.ResponseChoices[action.Seat] = action;
            Seat[] responders = SeatsWithResponse(state).ToArray();
            if (responders.Any(seat => !state.ResponseChoices.ContainsKey(seat)))
                return;
            ResolveResponses(state, events);
        }

        private IEnumerable<Seat> SeatsWithResponse(RoundState state)
        {
            foreach (Seat seat in Enum.GetValues(typeof(Seat)))
            {
                if (GetResponseActions(state, seat, false).Count > 0)
                    yield return seat;
            }
        }

        private void ResolveResponses(RoundState state, List<DomainEvent> events)
        {
            state.Stage = RoundStage.ResolvingDiscardResponses;
            Seat discarder = state.LastDiscardSeat.Value;
            Tile tile = state.LastDiscard.Value;
            PlayerAction[] selected = state.ResponseChoices.Values.Where(action => action.Kind != ActionKind.Pass).ToArray();
            PlayerAction[] wins = selected.Where(action => action.Kind == ActionKind.Win)
                .OrderBy(action => action.Seat.DistanceAfter(discarder)).ToArray();
            if (wins.Length > 0)
            {
                if (!Config(state).EnableMultipleWinners)
                    wins = new[] { wins[0] };
                foreach (PlayerAction win in wins)
                    ResolveDiscardWin(state, win.Seat, discarder, tile, events);
                if (wins.Length > 1)
                    events.Add(new DomainEvent(DomainEventKind.MultipleWinsDeclared, relatedSeat: discarder,
                        tile: tile, reasonCode: wins.Length.ToString()));
                ContinueAfterWins(state, discarder, events);
                return;
            }

            PlayerAction claim = selected.Where(action => action.Kind == ActionKind.ExposedKong)
                .OrderBy(action => action.Seat.DistanceAfter(discarder)).FirstOrDefault();
            if (claim == null)
                claim = selected.Where(action => action.Kind == ActionKind.Peng)
                    .OrderBy(action => action.Seat.DistanceAfter(discarder)).FirstOrDefault();
            if (claim == null)
            {
                AdvanceAfterUnclaimedDiscard(state, events);
                return;
            }

            RemoveClaimedDiscard(state, discarder, tile);
            PlayerState claimant = state.Player(claim.Seat);
            int removeCount = claim.Kind == ActionKind.ExposedKong ? 3 : 2;
            for (int i = 0; i < removeCount; i++)
                TileCollections.RemoveOne(claimant.MutableHand, tile);
            if (claim.Kind == ActionKind.ExposedKong)
            {
                claimant.MutableMelds.Add(new Meld(MeldType.ExposedKong, tile, discarder));
                events.Add(new DomainEvent(DomainEventKind.KongDeclared, claim.Seat, discarder, tile,
                    reasonCode: MeldType.ExposedKong.ToString()));
                ApplyTransfers(state, SichuanScoring.KongTransfers(state, claim.Seat, MeldType.ExposedKong,
                    discarder, Config(state)), events);
                state.CurrentSeat = claim.Seat;
                DrawReplacement(state, events);
            }
            else
            {
                claimant.MutableMelds.Add(new Meld(MeldType.Peng, tile, discarder));
                state.CurrentSeat = claim.Seat;
                state.LastDrawnSeat = null;
                state.LastDrawnTile = null;
                state.LastActionWasKong = false;
                state.Stage = RoundStage.WaitingDiscard;
                events.Add(new DomainEvent(DomainEventKind.PengDeclared, claim.Seat, discarder, tile));
                ClearResponseContext(state);
            }
        }

        private void ResolveSelfDrawWin(RoundState state, Seat winner, List<DomainEvent> events)
        {
            WinSource source = state.LastActionWasKong ? WinSource.KongReplacement : WinSource.SelfDraw;
            bool heaven = winner == state.Dealer && state.DiscardCount == 0 && state.DrawCount == 0;
            SichuanRuleConfig config = Config(state);
            WinningHandResult result = SichuanScoring.AnalyzeWin(state.Player(winner), null,
                new WinContext(source, heaven), config);
            ApplyTransfers(state, SichuanScoring.WinTransfers(state, winner, null, result.Fan, source, config), events);
            Tile winningTile = state.LastDrawnSeat == winner && state.LastDrawnTile.HasValue
                ? state.LastDrawnTile.Value
                : state.Player(winner).Hand.LastOrDefault();
            MarkWinner(state, winner, null, winningTile, source, result.Fan, events);
            if (!config.EnableBloodBattle || state.Players.Count(player => player.IsActive) <= 1)
                FinishRound(state, false, events);
            else
                AdvanceFromSeat(state, winner, events);
        }

        private void ResolveDiscardWin(RoundState state, Seat winner, Seat discarder, Tile tile,
            List<DomainEvent> events)
        {
            WinSource source = state.LastActionWasKong ? WinSource.KongDiscard : WinSource.Discard;
            SichuanRuleConfig config = Config(state);
            WinningHandResult result = SichuanScoring.AnalyzeWin(state.Player(winner), tile,
                new WinContext(source), config);
            ApplyTransfers(state, SichuanScoring.WinTransfers(state, winner, discarder, result.Fan, source, config), events);
            MarkWinner(state, winner, discarder, tile, source, result.Fan, events);
        }

        private void MarkWinner(RoundState state, Seat winner, Seat? discarder, Tile tile,
            WinSource source, FanResult fan, List<DomainEvent> events)
        {
            PlayerState player = state.Player(winner);
            state.WinCount++;
            player.HasWon = true;
            player.IsActive = false;
            player.WinOrder = state.WinCount;
            player.WinningTile = tile;
            player.WinningTileFromDiscard = discarder.HasValue;
            player.WinningSource = source;
            player.WinningFan = fan.CappedFan;
            player.MutableWinningPatterns.Clear();
            player.MutableWinningPatterns.AddRange(fan.Items.Select(item => item.DisplayName));
            events.Add(new DomainEvent(DomainEventKind.WinDeclared, winner, discarder, tile,
                reasonCode: string.Join("+", fan.Items.Select(item => item.Code)) + ";fan=" + fan.CappedFan));
            events.Add(new DomainEvent(DomainEventKind.PlayerBecameInactive, winner));
        }

        private void ResolveOwnKong(RoundState state, Seat seat, Tile tile, MeldType type,
            List<DomainEvent> events)
        {
            PlayerState player = state.Player(seat);
            if (type == MeldType.ConcealedKong)
            {
                for (int i = 0; i < 4; i++)
                    TileCollections.RemoveOne(player.MutableHand, tile);
                player.MutableMelds.Add(new Meld(type, tile));
            }
            else
            {
                int index = player.MutableMelds.FindIndex(meld => meld.Type == MeldType.Peng && meld.Tile == tile);
                TileCollections.RemoveOne(player.MutableHand, tile);
                Seat? from = player.MutableMelds[index].FromSeat;
                player.MutableMelds[index] = new Meld(type, tile, from);
            }

            events.Add(new DomainEvent(DomainEventKind.KongDeclared, seat, tile: tile, reasonCode: type.ToString()));
            ApplyTransfers(state, SichuanScoring.KongTransfers(state, seat, type, null, Config(state)), events);
            state.CurrentSeat = seat;
            DrawReplacement(state, events);
        }

        private void DrawReplacement(RoundState state, List<DomainEvent> events)
        {
            if (state.RemainingTileCount == 0)
            {
                FinishRound(state, true, events);
                return;
            }
            Tile tile = DrawFromWall(state);
            state.Player(state.CurrentSeat).MutableHand.Add(tile);
            state.Player(state.CurrentSeat).SortHand();
            state.LastDrawnSeat = state.CurrentSeat;
            state.LastDrawnTile = tile;
            state.DrawCount++;
            state.LastActionWasKong = true;
            state.Stage = RoundStage.WaitingSelfActions;
            ClearResponseContext(state);
            events.Add(new DomainEvent(DomainEventKind.ReplacementTileDrawn, state.CurrentSeat, tile: tile));
        }

        private void ContinueAfterWins(RoundState state, Seat discarder, List<DomainEvent> events)
        {
            ClearResponseContext(state);
            if (!Config(state).EnableBloodBattle || state.Players.Count(player => player.IsActive) <= 1)
                FinishRound(state, false, events);
            else
                AdvanceFromSeat(state, discarder, events);
        }

        private void AdvanceAfterUnclaimedDiscard(RoundState state, List<DomainEvent> events)
        {
            Seat origin = state.LastDiscardSeat.Value;
            ClearResponseContext(state);
            AdvanceFromSeat(state, origin, events);
        }

        private void AdvanceFromSeat(RoundState state, Seat origin, List<DomainEvent> events)
        {
            state.Stage = RoundStage.CheckingRoundEnd;
            if (state.Players.Count(player => player.IsActive) <= 1)
            {
                FinishRound(state, false, events);
                return;
            }

            Seat next = NextActiveSeat(state, origin);
            state.CurrentSeat = next;
            state.Stage = RoundStage.Drawing;
            if (state.RemainingTileCount == 0)
            {
                FinishRound(state, true, events);
                return;
            }

            Tile tile = DrawFromWall(state);
            state.Player(next).MutableHand.Add(tile);
            state.Player(next).SortHand();
            state.LastDrawnSeat = next;
            state.LastDrawnTile = tile;
            state.DrawCount++;
            state.LastActionWasKong = false;
            state.Stage = RoundStage.WaitingSelfActions;
            events.Add(new DomainEvent(DomainEventKind.TileDrawn, next, tile: tile));
        }

        private void FinishRound(RoundState state, bool wallExhausted, List<DomainEvent> events)
        {
            state.EndedByWallExhaustion = wallExhausted;
            state.Stage = RoundStage.RoundSettlement;
            if (wallExhausted)
            {
                events.Add(new DomainEvent(DomainEventKind.RoundDrawn));
                IReadOnlyList<Seat> huaZhu;
                IReadOnlyDictionary<Seat, int> ready;
                IReadOnlyList<ScoreTransfer> transfers = SichuanScoring.DrawSettlement(state, Config(state),
                    out huaZhu, out ready);
                foreach (Seat seat in huaZhu)
                    events.Add(new DomainEvent(DomainEventKind.HuaZhuDetected, seat));
                foreach (var pair in ready)
                    events.Add(new DomainEvent(DomainEventKind.ChaJiaoDetected, pair.Key,
                        reasonCode: "maxFan=" + pair.Value));
                ApplyTransfers(state, transfers, events);
            }
            state.Stage = RoundStage.RoundFinished;
            events.Add(new DomainEvent(DomainEventKind.RoundEnded,
                reasonCode: wallExhausted ? "wall_exhausted" : "blood_battle_complete"));
        }

        private static void ApplyTransfers(RoundState state, IEnumerable<ScoreTransfer> transfers,
            List<DomainEvent> events)
        {
            foreach (ScoreTransfer transfer in transfers)
            {
                state.MutableScoreTransfers.Add(transfer);
                PlayerState from = state.Player(transfer.From);
                PlayerState to = state.Player(transfer.To);
                from.RoundScore -= transfer.Amount;
                from.TotalScore -= transfer.Amount;
                to.RoundScore += transfer.Amount;
                to.TotalScore += transfer.Amount;
                events.Add(new DomainEvent(DomainEventKind.ScoreTransferred, transfer.To, transfer.From,
                    transfer: transfer, reasonCode: transfer.Reason.ToString()));
            }
        }

        private static void RemoveClaimedDiscard(RoundState state, Seat discarder, Tile tile)
        {
            List<Tile> river = state.Player(discarder).MutableDiscards;
            if (river.Count == 0 || river[river.Count - 1] != tile)
                throw new InvalidOperationException("The claimed tile is not the latest discard.");
            river.RemoveAt(river.Count - 1);
        }

        private static void ClearResponseContext(RoundState state)
        {
            state.LastDiscard = null;
            state.LastDiscardSeat = null;
            state.ResponseChoices.Clear();
        }

        private static Seat NextActiveSeat(RoundState state, Seat origin)
        {
            for (int distance = 1; distance <= 4; distance++)
            {
                Seat candidate = origin.Offset(-distance);
                if (state.Player(candidate).IsActive)
                    return candidate;
            }
            throw new InvalidOperationException("No active player remains.");
        }

        private static bool IsMissingSuitBlocked(PlayerState player, Tile tile) =>
            player.MissingSuit.HasValue && tile.Suit == player.MissingSuit.Value;

        private static void MarkOpeningTile(RoundState state)
        {
            PlayerState dealer = state.Player(state.Dealer);
            state.LastDrawnSeat = state.Dealer;
            state.LastDrawnTile = dealer.Hand.Count > 0 ? dealer.Hand[dealer.Hand.Count - 1] : (Tile?)null;
        }

        private static Tile DrawFromWall(RoundState state)
        {
            int index = state.MutableWall.Count - 1;
            Tile tile = state.MutableWall[index];
            state.MutableWall.RemoveAt(index);
            return tile;
        }

        private static void Shuffle(List<Tile> tiles, IRandomSource random)
        {
            for (int i = tiles.Count - 1; i > 0; i--)
            {
                int j = random.NextInt(i + 1);
                Tile temp = tiles[i];
                tiles[i] = tiles[j];
                tiles[j] = temp;
            }
        }

        private static void EnsureCompatible(RoundState state)
        {
            if (state == null)
                throw new ArgumentNullException(nameof(state));
            if (state.RuleSetId != Id || !(state.Configuration is SichuanRuleConfig))
                throw new ArgumentException("Round state belongs to a different rule set.", nameof(state));
        }

        private static SichuanRuleConfig Config(RoundState state) =>
            (SichuanRuleConfig)state.Configuration;
    }
}
