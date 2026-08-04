using System;
using System.Collections.Generic;
using System.Linq;
using Mahjong.Core.Domain;

namespace Mahjong.Rules.Sichuan
{
    public sealed class ShantenResult
    {
        public int Standard { get; }
        public int SevenPairs { get; }
        public int Minimum => Math.Min(Standard, SevenPairs);

        public ShantenResult(int standard, int sevenPairs)
        {
            Standard = standard;
            SevenPairs = sevenPairs;
        }
    }

    public sealed class UkeireResult
    {
        public int BaseShanten { get; }
        public IReadOnlyList<Tile> TileKinds { get; }
        public int TotalRemainingTiles { get; }

        public UkeireResult(int baseShanten, IEnumerable<Tile> tileKinds, int totalRemainingTiles)
        {
            BaseShanten = baseShanten;
            TileKinds = Array.AsReadOnly(tileKinds.ToArray());
            TotalRemainingTiles = totalRemainingTiles;
        }
    }

    public static class SichuanShantenCalculator
    {
        public static ShantenResult Calculate(IReadOnlyList<Tile> concealedTiles,
            int openMeldCount, bool allowSevenPairs = true)
        {
            if (concealedTiles == null)
                throw new ArgumentNullException(nameof(concealedTiles));
            if (openMeldCount < 0 || openMeldCount > 4)
                throw new ArgumentOutOfRangeException(nameof(openMeldCount));

            int[] counts = new int[27];
            foreach (Tile tile in concealedTiles)
            {
                counts[tile.Index]++;
                if (counts[tile.Index] > 4)
                    return new ShantenResult(8, int.MaxValue);
            }

            var memo = new Dictionary<SearchKey, int>();
            int standard = Search(counts, 0, 0, 0, openMeldCount, memo);
            int sevenPairs = allowSevenPairs && openMeldCount == 0
                ? CalculateSevenPairs(counts)
                : int.MaxValue;
            return new ShantenResult(standard, sevenPairs);
        }

        public static UkeireResult CalculateUkeire(IReadOnlyList<Tile> concealedTiles,
            int openMeldCount, bool allowSevenPairs, IReadOnlyList<int> knownTileCounts)
        {
            if (knownTileCounts == null || knownTileCounts.Count != 27)
                throw new ArgumentException("Known tile counts must contain 27 entries.", nameof(knownTileCounts));

            int before = Calculate(concealedTiles, openMeldCount, allowSevenPairs).Minimum;
            var improving = new List<Tile>();
            int remaining = 0;
            foreach (Tile candidate in Tile.AllKinds)
            {
                int available = Math.Max(0, 4 - knownTileCounts[candidate.Index]);
                if (available == 0)
                    continue;

                var next = new List<Tile>(concealedTiles) { candidate };
                int after = Calculate(next, openMeldCount, allowSevenPairs).Minimum;
                if (after < before)
                {
                    improving.Add(candidate);
                    remaining += available;
                }
            }
            return new UkeireResult(before, improving, remaining);
        }

        private static int CalculateSevenPairs(int[] counts)
        {
            int pairUnits = counts.Sum(count => count / 2);
            return 6 - Math.Min(7, pairUnits);
        }

        private static int Search(int[] counts, int concealedMelds, int taatsu, int hasPair,
            int openMelds, Dictionary<SearchKey, int> memo)
        {
            var key = new SearchKey(Encode(counts), concealedMelds, taatsu, hasPair);
            int cached;
            if (memo.TryGetValue(key, out cached))
                return cached;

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
                int totalMelds = openMelds + concealedMelds;
                int usefulTaatsu = Math.Min(taatsu, Math.Max(0, 4 - totalMelds));
                int value = 8 - (2 * totalMelds) - usefulTaatsu - hasPair;
                memo[key] = value;
                return value;
            }

            int best = 8;
            Tile tile = Tile.FromIndex(first);
            int maxConcealedMelds = 4 - openMelds;

            counts[first]--;
            best = Math.Min(best, Search(counts, concealedMelds, taatsu, hasPair, openMelds, memo));
            counts[first]++;

            if (counts[first] >= 3 && concealedMelds < maxConcealedMelds)
            {
                counts[first] -= 3;
                best = Math.Min(best, Search(counts, concealedMelds + 1, taatsu, hasPair, openMelds, memo));
                counts[first] += 3;
            }

            if (concealedMelds < maxConcealedMelds && tile.Rank <= 7 &&
                counts[first + 1] > 0 && counts[first + 2] > 0 && first / 9 == (first + 2) / 9)
            {
                counts[first]--;
                counts[first + 1]--;
                counts[first + 2]--;
                best = Math.Min(best, Search(counts, concealedMelds + 1, taatsu, hasPair, openMelds, memo));
                counts[first]++;
                counts[first + 1]++;
                counts[first + 2]++;
            }

            if (counts[first] >= 2)
            {
                counts[first] -= 2;
                if (hasPair == 0)
                    best = Math.Min(best, Search(counts, concealedMelds, taatsu, 1, openMelds, memo));
                best = Math.Min(best, Search(counts, concealedMelds, taatsu + 1, hasPair, openMelds, memo));
                counts[first] += 2;
            }

            if (tile.Rank <= 8 && counts[first + 1] > 0 && first / 9 == (first + 1) / 9)
            {
                counts[first]--;
                counts[first + 1]--;
                best = Math.Min(best, Search(counts, concealedMelds, taatsu + 1, hasPair, openMelds, memo));
                counts[first]++;
                counts[first + 1]++;
            }

            if (tile.Rank <= 7 && counts[first + 2] > 0 && first / 9 == (first + 2) / 9)
            {
                counts[first]--;
                counts[first + 2]--;
                best = Math.Min(best, Search(counts, concealedMelds, taatsu + 1, hasPair, openMelds, memo));
                counts[first]++;
                counts[first + 2]++;
            }

            memo[key] = best;
            return best;
        }

        private static ulong Encode(int[] counts)
        {
            ulong code = 0;
            ulong factor = 1;
            for (int i = 0; i < counts.Length; i++)
            {
                code += (ulong)counts[i] * factor;
                factor *= 5;
            }
            return code;
        }

        private readonly struct SearchKey : IEquatable<SearchKey>
        {
            private readonly ulong _counts;
            private readonly byte _melds;
            private readonly byte _taatsu;
            private readonly byte _pair;

            public SearchKey(ulong counts, int melds, int taatsu, int pair)
            {
                _counts = counts;
                _melds = (byte)melds;
                _taatsu = (byte)taatsu;
                _pair = (byte)pair;
            }

            public bool Equals(SearchKey other) => _counts == other._counts && _melds == other._melds &&
                                                    _taatsu == other._taatsu && _pair == other._pair;
            public override bool Equals(object obj) => obj is SearchKey other && Equals(other);
            public override int GetHashCode()
            {
                int hash = _counts.GetHashCode();
                hash = (hash * 397) ^ _melds;
                hash = (hash * 397) ^ _taatsu;
                return (hash * 397) ^ _pair;
            }
        }
    }
}
