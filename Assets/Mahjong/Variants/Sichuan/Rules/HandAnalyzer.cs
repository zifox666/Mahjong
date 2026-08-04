using System;
using System.Collections.Generic;
using System.Linq;
using Mahjong.Core.Domain;

namespace Mahjong.Rules.Sichuan
{
    public enum HandGroupType : byte
    {
        Pair,
        Sequence,
        Triplet
    }

    public sealed class HandGroup
    {
        public HandGroupType Type { get; }
        public Tile Tile { get; }

        public HandGroup(HandGroupType type, Tile tile)
        {
            Type = type;
            Tile = tile;
        }

        public override string ToString() => Type + ":" + Tile;
    }

    public sealed class WinDecomposition
    {
        public bool IsSevenPairs { get; }
        public IReadOnlyList<HandGroup> ConcealedGroups { get; }

        public WinDecomposition(bool isSevenPairs, IEnumerable<HandGroup> groups)
        {
            IsSevenPairs = isSevenPairs;
            ConcealedGroups = Array.AsReadOnly(groups.ToArray());
        }
    }

    public sealed class HandAnalysis
    {
        public IReadOnlyList<WinDecomposition> Decompositions { get; }
        public bool IsWinning => Decompositions.Count > 0;

        public HandAnalysis(IEnumerable<WinDecomposition> decompositions)
        {
            Decompositions = Array.AsReadOnly(decompositions.ToArray());
        }
    }

    public static class SichuanHandAnalyzer
    {
        public static HandAnalysis Analyze(IEnumerable<Tile> concealedTiles, IReadOnlyList<Meld> melds)
        {
            if (concealedTiles == null)
                throw new ArgumentNullException(nameof(concealedTiles));
            if (melds == null)
                throw new ArgumentNullException(nameof(melds));

            Tile[] tiles = concealedTiles.ToArray();
            int requiredMelds = 4 - melds.Count;
            if (requiredMelds < 0 || tiles.Length != (requiredMelds * 3) + 2)
                return new HandAnalysis(Array.Empty<WinDecomposition>());

            int[] counts;
            try
            {
                counts = TileCollections.ToCounts(tiles);
            }
            catch (InvalidOperationException)
            {
                return new HandAnalysis(Array.Empty<WinDecomposition>());
            }

            var results = new List<WinDecomposition>();
            var groups = new List<HandGroup>(requiredMelds + 1);
            FindStandard(counts, requiredMelds, false, groups, results);

            if (melds.Count == 0 && tiles.Length == 14)
            {
                int pairUnits = counts.Sum(count => count / 2);
                if (pairUnits == 7 && counts.All(count => count % 2 == 0))
                {
                    var pairs = new List<HandGroup>(7);
                    for (int i = 0; i < counts.Length; i++)
                    {
                        for (int pair = 0; pair < counts[i] / 2; pair++)
                            pairs.Add(new HandGroup(HandGroupType.Pair, Tile.FromIndex(i)));
                    }
                    results.Add(new WinDecomposition(true, pairs));
                }
            }

            return new HandAnalysis(results);
        }

        private static void FindStandard(int[] counts, int requiredMelds, bool hasPair,
            List<HandGroup> groups, List<WinDecomposition> results)
        {
            int first = -1;
            for (int i = 0; i < counts.Length; i++)
            {
                if (counts[i] > 0)
                {
                    first = i;
                    break;
                }
            }

            if (first < 0)
            {
                int meldCount = groups.Count(group => group.Type != HandGroupType.Pair);
                if (hasPair && meldCount == requiredMelds)
                    results.Add(new WinDecomposition(false, groups));
                return;
            }

            int currentMeldCount = groups.Count(group => group.Type != HandGroupType.Pair);
            Tile tile = Tile.FromIndex(first);

            if (!hasPair && counts[first] >= 2)
            {
                counts[first] -= 2;
                groups.Add(new HandGroup(HandGroupType.Pair, tile));
                FindStandard(counts, requiredMelds, true, groups, results);
                groups.RemoveAt(groups.Count - 1);
                counts[first] += 2;
            }

            if (currentMeldCount >= requiredMelds)
                return;

            if (counts[first] >= 3)
            {
                counts[first] -= 3;
                groups.Add(new HandGroup(HandGroupType.Triplet, tile));
                FindStandard(counts, requiredMelds, hasPair, groups, results);
                groups.RemoveAt(groups.Count - 1);
                counts[first] += 3;
            }

            if (tile.Rank <= 7 && counts[first + 1] > 0 && counts[first + 2] > 0 &&
                first / 9 == (first + 2) / 9)
            {
                counts[first]--;
                counts[first + 1]--;
                counts[first + 2]--;
                groups.Add(new HandGroup(HandGroupType.Sequence, tile));
                FindStandard(counts, requiredMelds, hasPair, groups, results);
                groups.RemoveAt(groups.Count - 1);
                counts[first]++;
                counts[first + 1]++;
                counts[first + 2]++;
            }
        }
    }
}
