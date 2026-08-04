using System;
using System.Collections.Generic;
using System.Linq;
using Mahjong.Core.Domain;
using Mahjong.Core.Random;
using Mahjong.Rules.Sichuan;

namespace Mahjong.AI.Heuristic
{
    public sealed class HeuristicMahjongAgent : IMahjongAgent
    {
        private readonly HeuristicAgentConfig _config;

        public HeuristicMahjongAgent(HeuristicAgentConfig config = null)
        {
            _config = config ?? new HeuristicAgentConfig();
            _config.Validate();
        }

        public AgentDecision ChooseExchange(AgentObservation observation,
            IReadOnlyList<PlayerAction> legalOptions, IRandomSource random)
        {
            ValidateInput(observation, legalOptions, random);
            if (legalOptions.Any(action => action.Kind != ActionKind.ExchangeThree))
                throw new ArgumentException("Exchange decision received a non-exchange action.", nameof(legalOptions));

            int beforePotential = HandStructureEvaluator.StructurePotential(observation.Hand);
            var evaluations = new List<CandidateEvaluation>();
            foreach (PlayerAction option in legalOptions)
            {
                var remaining = new List<Tile>(observation.Hand);
                int singleValue = 0;
                foreach (Tile tile in option.Tiles)
                {
                    singleValue += HandStructureEvaluator.ExchangeValue(observation.Hand, tile);
                    RemoveOne(remaining, tile);
                }
                int afterPotential = HandStructureEvaluator.StructurePotential(remaining);
                int structureLoss = Math.Max(0, beforePotential - afterPotential);
                double score = singleValue + afterPotential - structureLoss;
                evaluations.Add(new CandidateEvaluation(option, score,
                    "换出价值=" + singleValue + ",剩余结构=" + afterPotential + ",结构损失=" + structureLoss));
            }
            return Select(evaluations, random, "换三张");
        }

        public AgentDecision ChooseDingQue(AgentObservation observation,
            IReadOnlyList<PlayerAction> legalOptions, IRandomSource random)
        {
            ValidateInput(observation, legalOptions, random);
            if (legalOptions.Any(action => action.Kind != ActionKind.SelectMissingSuit || !action.Suit.HasValue))
                throw new ArgumentException("Ding-que decision received an invalid action.", nameof(legalOptions));

            int[] known = observation.GetKnownTileCounts();
            var evaluations = new List<CandidateEvaluation>();
            foreach (PlayerAction option in legalOptions)
            {
                Suit suit = option.Suit.Value;
                int count = observation.Hand.Count(tile => tile.Suit == suit);
                int pairs = HandStructureEvaluator.CountPairsInSuit(observation.Hand, suit);
                int triplets = HandStructureEvaluator.CountTripletsInSuit(observation.Hand, suit);
                int sequences = HandStructureEvaluator.CountStrongSequencesInSuit(observation.Hand, suit);
                int cost = (5 * count) + (20 * pairs) + (15 * sequences) + (_config.DingQueTripletCost * triplets);

                Tile[] remaining = observation.Hand.Where(tile => tile.Suit != suit).ToArray();
                ShantenResult shanten = SichuanShantenCalculator.Calculate(remaining, 0, true);
                UkeireResult ukeire = SichuanShantenCalculator.CalculateUkeire(remaining, 0, true, known);
                int usefulRemaining = ukeire.TileKinds.Where(tile => tile.Suit != suit)
                    .Sum(tile => Math.Max(0, 4 - known[tile.Index]));
                double score = -cost - (10 * shanten.Minimum) + usefulRemaining;
                evaluations.Add(new CandidateEvaluation(option, score,
                    "定缺成本=" + cost + ",剩余向听=" + shanten.Minimum + ",有效进张=" + usefulRemaining));
            }
            return Select(evaluations, random, "定缺");
        }

        public AgentDecision ChooseAction(AgentObservation observation,
            IReadOnlyList<PlayerAction> legalActions, IRandomSource random)
        {
            ValidateInput(observation, legalActions, random);
            PlayerAction win = legalActions.FirstOrDefault(action => action.Kind == ActionKind.Win);
            if (win != null)
            {
                var evaluation = new CandidateEvaluation(win, 1000000000, "规则提供合法胡牌，首期AI必胡");
                return new AgentDecision(win, evaluation.Score, evaluation.Explanation, new[] { evaluation });
            }

            var evaluations = new List<CandidateEvaluation>();
            foreach (PlayerAction discard in legalActions.Where(action => action.Kind == ActionKind.Discard))
                evaluations.Add(EvaluateDiscard(observation, discard));

            PlayerAction pass = legalActions.FirstOrDefault(action => action.Kind == ActionKind.Pass);
            if (pass != null)
                evaluations.Add(new CandidateEvaluation(pass, 0, "放弃当前弃牌响应"));

            PlayerAction peng = legalActions.FirstOrDefault(action => action.Kind == ActionKind.Peng);
            if (peng != null)
                evaluations.Add(EvaluatePeng(observation, peng));

            bool hasDiscardChoice = evaluations.Any(evaluation => evaluation.Action.Kind == ActionKind.Discard);
            double discardBaseline = hasDiscardChoice
                ? evaluations.Where(evaluation => evaluation.Action.Kind == ActionKind.Discard).Max(evaluation => evaluation.Score)
                : 0;
            foreach (PlayerAction kong in legalActions.Where(action => action.Kind == ActionKind.ExposedKong ||
                                                                         action.Kind == ActionKind.ConcealedKong ||
                                                                         action.Kind == ActionKind.AddedKong))
            {
                CandidateEvaluation kongEvaluation = EvaluateKong(observation, kong);
                double comparableScore = hasDiscardChoice
                    ? discardBaseline + kongEvaluation.Score - _config.KongThreshold
                    : kongEvaluation.Score - _config.KongThreshold;
                evaluations.Add(new CandidateEvaluation(kong, comparableScore, kongEvaluation.Explanation));
            }

            if (evaluations.Count == 0)
                throw new InvalidOperationException("No supported legal action was supplied to the heuristic agent.");
            return Select(evaluations, random, "行动");
        }

        private CandidateEvaluation EvaluateDiscard(AgentObservation observation, PlayerAction action)
        {
            Tile discard = action.Tiles[0];
            var remaining = new List<Tile>(observation.Hand);
            RemoveOne(remaining, discard);
            int openMelds = observation.Self.Melds.Count;
            bool allowSevenPairs = openMelds == 0;
            ShantenResult shanten = SichuanShantenCalculator.Calculate(remaining, openMelds, allowSevenPairs);
            int[] known = observation.GetKnownTileCounts();
            UkeireResult ukeire = SichuanShantenCalculator.CalculateUkeire(remaining, openMelds, allowSevenPairs, known);
            int structure = HandStructureEvaluator.DiscardStructureScore(observation.Hand, discard);
            int danger = DangerPenalty(observation, discard, known);
            double score = (-_config.ShantenWeight * shanten.Minimum) +
                           (_config.UkeireWeight * ukeire.TotalRemainingTiles) +
                           (_config.UkeireKindWeight * ukeire.TileKinds.Count) +
                           structure - (_config.DangerWeight * danger);
            return new CandidateEvaluation(action, score,
                "向听=" + shanten.Minimum + ",进张=" + ukeire.TotalRemainingTiles + "/" + ukeire.TileKinds.Count +
                ",结构=" + structure + ",危险=" + danger);
        }

        private CandidateEvaluation EvaluatePeng(AgentObservation observation, PlayerAction action)
        {
            Tile claimed = action.Tiles[0];
            int currentOpenMelds = observation.Self.Melds.Count;
            ShantenResult before = SichuanShantenCalculator.Calculate(observation.Hand, currentOpenMelds,
                currentOpenMelds == 0);
            var afterClaim = new List<Tile>(observation.Hand);
            RemoveOne(afterClaim, claimed);
            RemoveOne(afterClaim, claimed);
            Projection best = BestDiscardProjection(afterClaim, currentOpenMelds + 1,
                false, observation.GetKnownTileCounts());
            int improvement = before.Minimum - best.Shanten;
            int value = improvement > 0 ? 30 + (10 * improvement) : improvement == 0 ? 5 : -15 * -improvement;
            if (before.SevenPairs < before.Standard)
                value -= 18;
            value += Math.Min(12, best.Ukeire / 2);
            value -= 6;
            value -= _config.PengThreshold;
            return new CandidateEvaluation(action, value,
                "碰前向听=" + before.Minimum + ",碰后最佳向听=" + best.Shanten +
                ",碰后进张=" + best.Ukeire + ",净价值=" + value);
        }

        private CandidateEvaluation EvaluateKong(AgentObservation observation, PlayerAction action)
        {
            Tile tile = action.Tiles[0];
            int currentOpenMelds = observation.Self.Melds.Count;
            int openAfter = currentOpenMelds;
            int removeCount;
            int pointUnits;
            int typeBonus;
            int activeOpponents = observation.Players.Count(player => player.IsActive && player.Seat != observation.Seat);

            switch (action.Kind)
            {
                case ActionKind.ExposedKong:
                    removeCount = 3;
                    openAfter++;
                    pointUnits = 1;
                    typeBonus = 5;
                    break;
                case ActionKind.ConcealedKong:
                    removeCount = 4;
                    openAfter++;
                    pointUnits = 2 * activeOpponents;
                    typeBonus = 8;
                    break;
                default:
                    removeCount = 1;
                    pointUnits = activeOpponents;
                    typeBonus = 3;
                    break;
            }

            var afterKong = new List<Tile>(observation.Hand);
            for (int i = 0; i < removeCount; i++)
                RemoveOne(afterKong, tile);
            int[] known = observation.GetKnownTileCounts();
            double replacementShanten = EstimateReplacementShanten(afterKong, openAfter, known);
            int beforeShanten = SichuanShantenCalculator.Calculate(observation.Hand, currentOpenMelds,
                currentOpenMelds == 0).Minimum;
            double shapeValue = (beforeShanten - replacementShanten) * 22;
            double latePenalty = observation.RemainingTileCount < 12 ? 12 - observation.RemainingTileCount : 0;
            double score = (pointUnits * _config.KongPointWeight) + typeBonus + 12 + shapeValue - latePenalty;
            return new CandidateEvaluation(action, score,
                "杠分期望=" + pointUnits + ",补牌后向听=" + replacementShanten.ToString("0.00") +
                ",结构收益=" + shapeValue.ToString("0.0") + ",牌墙惩罚=" + latePenalty);
        }

        private static Projection BestDiscardProjection(IReadOnlyList<Tile> hand, int openMelds,
            bool allowSevenPairs, int[] known)
        {
            int bestShanten = int.MaxValue;
            int bestUkeire = -1;
            foreach (Tile discard in hand.Distinct())
            {
                var remaining = new List<Tile>(hand);
                RemoveOne(remaining, discard);
                int shanten = SichuanShantenCalculator.Calculate(remaining, openMelds, allowSevenPairs).Minimum;
                int ukeire = SichuanShantenCalculator.CalculateUkeire(remaining, openMelds, allowSevenPairs, known)
                    .TotalRemainingTiles;
                if (shanten < bestShanten || shanten == bestShanten && ukeire > bestUkeire)
                {
                    bestShanten = shanten;
                    bestUkeire = ukeire;
                }
            }
            if (bestShanten == int.MaxValue)
                bestShanten = SichuanShantenCalculator.Calculate(hand, openMelds, allowSevenPairs).Minimum;
            return new Projection(bestShanten, Math.Max(0, bestUkeire));
        }

        private static double EstimateReplacementShanten(IReadOnlyList<Tile> afterKong, int openMelds, int[] known)
        {
            double weighted = 0;
            int totalWeight = 0;
            foreach (Tile draw in Tile.AllKinds)
            {
                int available = Math.Max(0, 4 - known[draw.Index]);
                if (available == 0)
                    continue;
                var withDraw = new List<Tile>(afterKong) { draw };
                int complete = SichuanShantenCalculator.Calculate(withDraw, openMelds, false).Minimum;
                int projected = complete < 0
                    ? -1
                    : BestDiscardProjection(withDraw, openMelds, false, known).Shanten;
                weighted += projected * available;
                totalWeight += available;
            }
            return totalWeight == 0
                ? SichuanShantenCalculator.Calculate(afterKong, openMelds, false).Minimum
                : weighted / totalWeight;
        }

        private static int DangerPenalty(AgentObservation observation, Tile tile, int[] known)
        {
            int danger = 4;
            foreach (PublicPlayerObservation opponent in observation.Players.Where(player =>
                         player.Seat != observation.Seat && player.IsActive))
            {
                if (opponent.Discards.Contains(tile))
                    danger -= 2;
                int sameSuitMelds = opponent.Melds.Count(meld => meld.Tile.Suit == tile.Suit);
                if (sameSuitMelds >= 2 && tile.Rank >= 3 && tile.Rank <= 7)
                    danger += sameSuitMelds;
            }
            if (known[tile.Index] >= 3)
                danger -= 2;
            return Math.Max(0, danger);
        }

        private AgentDecision Select(IReadOnlyList<CandidateEvaluation> evaluations,
            IRandomSource random, string decisionType)
        {
            CandidateEvaluation[] ranked = evaluations
                .OrderByDescending(evaluation => evaluation.Score)
                .ThenBy(evaluation => evaluation.Action.ToString(), StringComparer.Ordinal)
                .ToArray();
            CandidateEvaluation selected;
            bool choseOptimal = ranked.Length == 1 || random.NextInt(100) < _config.OptimalDecisionPercent;
            if (choseOptimal)
            {
                CandidateEvaluation[] tied = ranked.Where(candidate =>
                    Math.Abs(candidate.Score - ranked[0].Score) < 0.0001).ToArray();
                selected = tied[random.NextInt(tied.Length)];
            }
            else
            {
                int count = Math.Min(_config.RandomCandidateCount, ranked.Length);
                CandidateEvaluation[] pool = ranked.Take(count).ToArray();
                double scale = Math.Max(1, Math.Abs(ranked[0].Score) * _config.CandidateNoisePercent / 100.0);
                selected = pool.OrderByDescending(candidate => candidate.Score +
                    ((random.NextInt(2001) - 1000) / 1000.0 * scale)).First();
            }

            string explanation = selected.Explanation + ";" + decisionType + ";难度=" + _config.Difficulty +
                                 ";最优路径=" + choseOptimal;
            return new AgentDecision(selected.Action, selected.Score, explanation, ranked);
        }

        private static void ValidateInput(AgentObservation observation,
            IReadOnlyList<PlayerAction> legalActions, IRandomSource random)
        {
            if (observation == null)
                throw new ArgumentNullException(nameof(observation));
            if (legalActions == null || legalActions.Count == 0)
                throw new ArgumentException("At least one legal action is required.", nameof(legalActions));
            if (random == null)
                throw new ArgumentNullException(nameof(random));
            if (legalActions.Any(action => action.Seat != observation.Seat))
                throw new ArgumentException("Every legal action must belong to the observing seat.", nameof(legalActions));
        }

        private static void RemoveOne(List<Tile> tiles, Tile tile)
        {
            int index = tiles.IndexOf(tile);
            if (index < 0)
                throw new InvalidOperationException("AI simulation could not find tile " + tile + ".");
            tiles.RemoveAt(index);
        }

        private readonly struct Projection
        {
            public int Shanten { get; }
            public int Ukeire { get; }

            public Projection(int shanten, int ukeire)
            {
                Shanten = shanten;
                Ukeire = ukeire;
            }
        }
    }
}
