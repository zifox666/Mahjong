using System;
using System.Collections.Generic;
using System.Linq;
using Mahjong.Core.Domain;

namespace Mahjong.Rules.Sichuan
{
    public sealed class WinningHandResult
    {
        public IReadOnlyList<Tile> ConcealedTiles { get; }
        public HandAnalysis Hand { get; }
        public FanResult Fan { get; }

        public WinningHandResult(IEnumerable<Tile> concealedTiles, HandAnalysis hand, FanResult fan)
        {
            ConcealedTiles = Array.AsReadOnly(concealedTiles.ToArray());
            Hand = hand;
            Fan = fan;
        }
    }

    public static class SichuanScoring
    {
        public static WinningHandResult AnalyzeWin(PlayerState player, Tile? candidate,
            WinContext context, SichuanRuleConfig config)
        {
            if (!player.IsActive)
                return null;

            var concealed = new List<Tile>(player.Hand);
            if (candidate.HasValue)
                concealed.Add(candidate.Value);

            try
            {
                TileCollections.ToCounts(concealed.Concat(player.Melds.SelectMany(meld => meld.Tiles)));
            }
            catch (InvalidOperationException)
            {
                return null;
            }

            if (config.EnableDingQue)
            {
                if (!player.MissingSuit.HasValue)
                    return null;
                Suit missing = player.MissingSuit.Value;
                if (concealed.Any(tile => tile.Suit == missing) ||
                    player.Melds.SelectMany(meld => meld.Tiles).Any(tile => tile.Suit == missing))
                    return null;
            }

            HandAnalysis hand = SichuanHandAnalyzer.Analyze(concealed, player.Melds);
            if (!hand.IsWinning)
                return null;
            FanResult fan = SichuanFanCalculator.Calculate(player, concealed, hand, context, config);
            return new WinningHandResult(concealed, hand, fan);
        }

        public static IReadOnlyList<ScoreTransfer> WinTransfers(RoundState state, Seat winner,
            Seat? discarder, FanResult fan, WinSource source, SichuanRuleConfig config)
        {
            var result = new List<ScoreTransfer>();
            if (discarder.HasValue)
            {
                int point = checked(config.BasePoint * fan.Multiplier);
                result.Add(new ScoreTransfer(discarder.Value, winner, point,
                    ScoreReason.DiscardWin, DescribeFan(fan)));
                return result;
            }

            int selfDrawFan = config.SelfDrawMode == SelfDrawMode.AddFan
                ? Math.Min(fan.CappedFan + 1, config.MaxFan)
                : fan.CappedFan;
            int multiplier = 1 << selfDrawFan;
            int basePoint = config.SelfDrawMode == SelfDrawMode.AddBase
                ? config.BasePoint + 1
                : config.BasePoint;
            int amount = checked(basePoint * multiplier);
            foreach (PlayerState payer in state.Players.Where(player => player.IsActive && player.Seat != winner))
            {
                result.Add(new ScoreTransfer(payer.Seat, winner, amount,
                    ScoreReason.SelfDrawWin, DescribeFan(fan)));
            }
            return result;
        }

        public static IReadOnlyList<ScoreTransfer> KongTransfers(RoundState state, Seat winner,
            MeldType kongType, Seat? discarder, SichuanRuleConfig config)
        {
            var result = new List<ScoreTransfer>();
            if (!config.EnableKongSettlement)
                return result;

            if (kongType == MeldType.ExposedKong)
            {
                if (!discarder.HasValue)
                    throw new ArgumentException("An exposed kong requires a discarder.", nameof(discarder));
                result.Add(new ScoreTransfer(discarder.Value, winner, config.ExposedKongPoint,
                    ScoreReason.ExposedKong));
                return result;
            }

            int amount = kongType == MeldType.ConcealedKong
                ? config.ConcealedKongPointPerOpponent
                : config.AddedKongPointPerOpponent;
            ScoreReason reason = kongType == MeldType.ConcealedKong
                ? ScoreReason.ConcealedKong
                : ScoreReason.AddedKong;
            foreach (PlayerState payer in state.Players.Where(player => player.IsActive && player.Seat != winner))
                result.Add(new ScoreTransfer(payer.Seat, winner, amount, reason));
            return result;
        }

        public static IReadOnlyList<ScoreTransfer> DrawSettlement(RoundState state, SichuanRuleConfig config,
            out IReadOnlyList<Seat> huaZhuSeats, out IReadOnlyDictionary<Seat, int> readyMaxFan)
        {
            var result = new List<ScoreTransfer>();
            var huaZhu = new HashSet<Seat>();
            if (config.EnableDingQue && config.EnableHuaZhuSettlement)
            {
                foreach (PlayerState player in state.Players.Where(player => !player.HasWon))
                {
                    if (player.MissingSuit.HasValue &&
                        (player.Hand.Any(tile => tile.Suit == player.MissingSuit.Value) ||
                         player.Melds.SelectMany(meld => meld.Tiles).Any(tile => tile.Suit == player.MissingSuit.Value)))
                        huaZhu.Add(player.Seat);
                }

                foreach (Seat offender in huaZhu)
                foreach (PlayerState receiver in state.Players.Where(player => !huaZhu.Contains(player.Seat)))
                {
                    result.Add(new ScoreTransfer(offender, receiver.Seat, config.HuaZhuPointPerOpponent,
                        ScoreReason.HuaZhu));
                }
            }

            var ready = new Dictionary<Seat, int>();
            if (config.EnableChaJiaoSettlement)
            {
                foreach (PlayerState player in state.Players.Where(player => !player.HasWon && !huaZhu.Contains(player.Seat)))
                {
                    int maxFan = FindReadyMaxFan(state, player, config);
                    if (maxFan >= 0)
                        ready[player.Seat] = maxFan;
                }

                var eligible = state.Players.Where(player => !player.HasWon && !huaZhu.Contains(player.Seat)).ToArray();
                foreach (PlayerState payer in eligible.Where(player => !ready.ContainsKey(player.Seat)))
                foreach (var winner in ready)
                {
                    int amount = config.ChaJiaoPaymentMode == ChaJiaoPaymentMode.FixedPoint
                        ? config.ChaJiaoFixedPoint
                        : checked(config.BasePoint * (1 << Math.Min(winner.Value, config.MaxFan)));
                    result.Add(new ScoreTransfer(payer.Seat, winner.Key, amount, ScoreReason.ChaJiao,
                        "maxFan=" + winner.Value));
                }
            }

            huaZhuSeats = huaZhu.OrderBy(seat => seat).ToArray();
            readyMaxFan = ready;
            return result;
        }

        private static int FindReadyMaxFan(RoundState state, PlayerState player, SichuanRuleConfig config)
        {
            int[] visible = new int[27];
            foreach (Tile tile in player.Hand)
                visible[tile.Index]++;
            foreach (PlayerState tablePlayer in state.Players)
            {
                foreach (Tile tile in tablePlayer.Discards)
                    visible[tile.Index]++;
                foreach (Meld meld in tablePlayer.Melds)
                foreach (Tile tile in meld.Tiles)
                    visible[tile.Index]++;
            }

            int maxFan = -1;
            foreach (Tile candidate in Tile.AllKinds)
            {
                if (visible[candidate.Index] >= 4)
                    continue;
                var context = new WinContext(WinSource.Discard);
                WinningHandResult result = AnalyzeWin(player, candidate, context, config);
                if (result != null)
                    maxFan = Math.Max(maxFan, result.Fan.CappedFan);
            }
            return maxFan;
        }

        private static string DescribeFan(FanResult fan) =>
            string.Join("+", fan.Items.Select(item => item.Code)) + ";fan=" + fan.CappedFan;
    }
}
