using System;
using System.Collections.Generic;
using System.Linq;
using Mahjong.Core.Domain;

namespace Mahjong.AI.Heuristic
{
    internal static class HandStructureEvaluator
    {
        public static int ExchangeValue(IReadOnlyList<Tile> hand, Tile tile)
        {
            int[] counts = Counts(hand);
            int count = counts[tile.Index];
            bool isolated = IsIsolated(counts, tile);
            bool inSequence = IsInCompleteSequence(counts, tile);
            bool connected = IsConnected(counts, tile);

            int score = 0;
            if (isolated) score += 50;
            if (tile.Rank == 1 || tile.Rank == 9) score += 30;
            if (count >= 3) score += 20;
            if (count == 2) score -= 40;
            if (inSequence || connected) score -= 25;
            if (tile.Rank >= 4 && tile.Rank <= 6) score -= 10;
            return score;
        }

        public static int StructurePotential(IReadOnlyList<Tile> hand)
        {
            int[] counts = Counts(hand);
            int score = 0;
            for (int i = 0; i < counts.Length; i++)
            {
                if (counts[i] >= 3) score += 14;
                else if (counts[i] == 2) score += 9;
                Tile tile = Tile.FromIndex(i);
                if (counts[i] > 0 && IsIsolated(counts, tile)) score -= 5;
            }
            for (int suit = 0; suit < 3; suit++)
            for (int rank = 0; rank <= 6; rank++)
            {
                int index = suit * 9 + rank;
                if (counts[index] > 0 && counts[index + 1] > 0 && counts[index + 2] > 0)
                    score += 12;
                else if (counts[index] > 0 && counts[index + 1] > 0)
                    score += 5;
                else if (counts[index] > 0 && counts[index + 2] > 0)
                    score += 3;
            }
            return score;
        }

        public static int DiscardStructureScore(IReadOnlyList<Tile> hand, Tile discard)
        {
            int[] counts = Counts(hand);
            int count = counts[discard.Index];
            int score = 0;
            if (count >= 3) score -= 55;
            else if (count == 2) score -= 35;
            if (IsInCompleteSequence(counts, discard)) score -= 28;
            else if (IsConnected(counts, discard)) score -= 15;
            if (IsIsolated(counts, discard)) score += 35;
            if (discard.Rank == 1 || discard.Rank == 9) score += 7;
            if (discard.Rank >= 4 && discard.Rank <= 6 && IsConnected(counts, discard)) score -= 5;
            return score;
        }

        public static int CountPairsInSuit(IReadOnlyList<Tile> hand, Suit suit) =>
            hand.Where(tile => tile.Suit == suit).GroupBy(tile => tile).Count(group => group.Count() >= 2);

        public static int CountTripletsInSuit(IReadOnlyList<Tile> hand, Suit suit) =>
            hand.Where(tile => tile.Suit == suit).GroupBy(tile => tile).Count(group => group.Count() >= 3);

        public static int CountStrongSequencesInSuit(IReadOnlyList<Tile> hand, Suit suit)
        {
            int[] counts = Counts(hand);
            int offset = (int)suit * 9;
            int result = 0;
            for (int rank = 0; rank <= 6; rank++)
            {
                if (counts[offset + rank] > 0 && counts[offset + rank + 1] > 0 && counts[offset + rank + 2] > 0)
                    result++;
            }
            return result;
        }

        private static int[] Counts(IEnumerable<Tile> tiles)
        {
            var counts = new int[27];
            foreach (Tile tile in tiles)
                counts[tile.Index]++;
            return counts;
        }

        private static bool IsIsolated(int[] counts, Tile tile)
        {
            if (counts[tile.Index] > 1)
                return false;
            int start = (int)tile.Suit * 9;
            int rankIndex = tile.Rank - 1;
            for (int delta = -2; delta <= 2; delta++)
            {
                if (delta == 0)
                    continue;
                int neighborRank = rankIndex + delta;
                if (neighborRank >= 0 && neighborRank < 9 && counts[start + neighborRank] > 0)
                    return false;
            }
            return true;
        }

        private static bool IsConnected(int[] counts, Tile tile)
        {
            int start = (int)tile.Suit * 9;
            int rankIndex = tile.Rank - 1;
            foreach (int delta in new[] { -2, -1, 1, 2 })
            {
                int neighborRank = rankIndex + delta;
                if (neighborRank >= 0 && neighborRank < 9 && counts[start + neighborRank] > 0)
                    return true;
            }
            return false;
        }

        private static bool IsInCompleteSequence(int[] counts, Tile tile)
        {
            int start = (int)tile.Suit * 9;
            int rank = tile.Rank - 1;
            for (int sequenceStart = Math.Max(0, rank - 2); sequenceStart <= Math.Min(6, rank); sequenceStart++)
            {
                if (counts[start + sequenceStart] > 0 && counts[start + sequenceStart + 1] > 0 &&
                    counts[start + sequenceStart + 2] > 0)
                    return true;
            }
            return false;
        }
    }
}
