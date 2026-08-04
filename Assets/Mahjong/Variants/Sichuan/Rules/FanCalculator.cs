using System;
using System.Collections.Generic;
using System.Linq;
using Mahjong.Core.Domain;

namespace Mahjong.Rules.Sichuan
{
    public sealed class WinContext
    {
        public WinSource Source { get; }
        public bool IsHeavenHand { get; }
        public bool IsEarthHand { get; }
        public bool WasReadyAfterDeal { get; }

        public WinContext(WinSource source, bool isHeavenHand = false, bool isEarthHand = false,
            bool wasReadyAfterDeal = false)
        {
            Source = source;
            IsHeavenHand = isHeavenHand;
            IsEarthHand = isEarthHand;
            WasReadyAfterDeal = wasReadyAfterDeal;
        }
    }

    public sealed class FanItem
    {
        public string Code { get; }
        public string DisplayName { get; }
        public int Fan { get; }

        public FanItem(string code, string displayName, int fan)
        {
            Code = code;
            DisplayName = displayName;
            Fan = fan;
        }
    }

    public sealed class FanResult
    {
        public WinDecomposition Decomposition { get; }
        public IReadOnlyList<FanItem> Items { get; }
        public int RawFan { get; }
        public int CappedFan { get; }
        public int Multiplier { get; }

        public FanResult(WinDecomposition decomposition, IEnumerable<FanItem> items, int maxFan)
        {
            Decomposition = decomposition;
            Items = Array.AsReadOnly(items.ToArray());
            RawFan = Items.Sum(item => item.Fan);
            CappedFan = Math.Min(RawFan, maxFan);
            Multiplier = 1 << CappedFan;
        }
    }

    public static class SichuanFanCalculator
    {
        public static FanResult Calculate(PlayerState player, IEnumerable<Tile> concealedWinningTiles,
            HandAnalysis analysis, WinContext context, SichuanRuleConfig config)
        {
            if (!analysis.IsWinning)
                throw new ArgumentException("The hand is not winning.", nameof(analysis));

            Tile[] concealed = concealedWinningTiles.ToArray();
            FanResult best = null;
            foreach (WinDecomposition decomposition in analysis.Decompositions)
            {
                var items = new List<FanItem>();
                items.Add(ChooseBasePattern(player, concealed, decomposition, context));

                int rootCount = CountRoots(player, concealed);
                bool dragonSevenPairs = decomposition.IsSevenPairs && concealed.GroupBy(tile => tile).Any(group => group.Count() == 4);
                if (dragonSevenPairs && !config.CountDragonSevenPairQuadsAsRoots)
                    rootCount -= concealed.GroupBy(tile => tile).Count(group => group.Count() == 4);
                for (int i = 0; i < rootCount; i++)
                    items.Add(new FanItem("root", "根", 1));

                if (context.Source == WinSource.KongReplacement)
                    items.Add(new FanItem("kong_replacement_win", "杠上花", 1));
                else if (context.Source == WinSource.KongDiscard)
                    items.Add(new FanItem("kong_discard_win", "杠上炮", 1));

                var candidate = new FanResult(decomposition, items, config.MaxFan);
                if (best == null || candidate.RawFan > best.RawFan)
                    best = candidate;
            }
            return best;
        }

        private static FanItem ChooseBasePattern(PlayerState player, Tile[] concealed,
            WinDecomposition decomposition, WinContext context)
        {
            if (context.IsHeavenHand)
                return new FanItem("heaven_hand", "天胡", 5);
            if (context.IsEarthHand)
                return new FanItem("earth_hand", "地胡", 5);

            bool pure = IsPureSuit(player, concealed);
            bool dragon = decomposition.IsSevenPairs && concealed.GroupBy(tile => tile).Any(group => group.Count() == 4);
            bool allTriplets = !decomposition.IsSevenPairs &&
                               decomposition.ConcealedGroups.All(group => group.Type != HandGroupType.Sequence);
            bool terminals = !decomposition.IsSevenPairs && IsTerminalHand(player, decomposition);
            bool all258 = allTriplets && AllTiles(player, concealed).All(tile => tile.Rank == 2 || tile.Rank == 5 || tile.Rank == 8);

            var candidates = new List<FanItem> { new FanItem("standard", "标准胡", 0) };
            if (allTriplets) candidates.Add(new FanItem("all_triplets", "大对子", 1));
            if (pure) candidates.Add(new FanItem("pure_suit", "清一色", 2));
            if (decomposition.IsSevenPairs) candidates.Add(new FanItem("seven_pairs", "七对子", 2));
            if (terminals) candidates.Add(new FanItem("terminals", "幺九牌", 2));
            if (context.WasReadyAfterDeal) candidates.Add(new FanItem("ready_after_deal", "报叫", 2));
            if (all258) candidates.Add(new FanItem("all_258_triplets", "将对", 3));
            if (pure && allTriplets) candidates.Add(new FanItem("pure_triplets", "清对", 3));
            if (pure && decomposition.IsSevenPairs) candidates.Add(new FanItem("pure_seven_pairs", "清七对", 4));
            if (dragon) candidates.Add(new FanItem("dragon_seven_pairs", "龙七对", 4));
            if (pure && terminals) candidates.Add(new FanItem("pure_terminals", "清幺九", 4));
            if (pure && dragon) candidates.Add(new FanItem("pure_dragon_seven_pairs", "清龙七对", 5));
            return candidates.OrderByDescending(item => item.Fan).First();
        }

        private static bool IsPureSuit(PlayerState player, IEnumerable<Tile> concealed)
        {
            Suit? suit = null;
            foreach (Tile tile in AllTiles(player, concealed))
            {
                if (!suit.HasValue)
                    suit = tile.Suit;
                else if (suit.Value != tile.Suit)
                    return false;
            }
            return suit.HasValue;
        }

        private static bool IsTerminalHand(PlayerState player, WinDecomposition decomposition)
        {
            foreach (HandGroup group in decomposition.ConcealedGroups)
            {
                if (group.Type == HandGroupType.Sequence)
                {
                    if (group.Tile.Rank != 1 && group.Tile.Rank != 7)
                        return false;
                }
                else if (group.Tile.Rank != 1 && group.Tile.Rank != 9)
                {
                    return false;
                }
            }

            foreach (Meld meld in player.Melds)
            {
                if (meld.Tile.Rank != 1 && meld.Tile.Rank != 9)
                    return false;
            }
            return true;
        }

        private static int CountRoots(PlayerState player, IEnumerable<Tile> concealed)
        {
            return AllTiles(player, concealed).GroupBy(tile => tile).Count(group => group.Count() == 4);
        }

        private static IEnumerable<Tile> AllTiles(PlayerState player, IEnumerable<Tile> concealed)
        {
            foreach (Tile tile in concealed)
                yield return tile;
            foreach (Meld meld in player.Melds)
            foreach (Tile tile in meld.Tiles)
                yield return tile;
        }
    }
}
