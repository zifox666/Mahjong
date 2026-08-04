using System;
using System.Collections.Generic;

namespace Mahjong.Core.Domain
{
    public enum Suit : byte
    {
        Characters = 0,
        Dots = 1,
        Bamboo = 2
    }

    public readonly struct Tile : IEquatable<Tile>, IComparable<Tile>
    {
        public Suit Suit { get; }
        public byte Rank { get; }
        public int Index => ((int)Suit * 9) + Rank - 1;

        public Tile(Suit suit, int rank)
        {
            if (suit < Suit.Characters || suit > Suit.Bamboo)
                throw new ArgumentOutOfRangeException(nameof(suit));
            if (rank < 1 || rank > 9)
                throw new ArgumentOutOfRangeException(nameof(rank), "A Sichuan tile rank must be between 1 and 9.");

            Suit = suit;
            Rank = (byte)rank;
        }

        public static Tile FromIndex(int index)
        {
            if (index < 0 || index >= 27)
                throw new ArgumentOutOfRangeException(nameof(index));
            return new Tile((Suit)(index / 9), (index % 9) + 1);
        }

        public static IReadOnlyList<Tile> AllKinds { get; } = CreateAllKinds();

        public bool Equals(Tile other) => Suit == other.Suit && Rank == other.Rank;
        public override bool Equals(object obj) => obj is Tile other && Equals(other);
        public override int GetHashCode() => ((int)Suit * 397) ^ Rank;
        public int CompareTo(Tile other) => Index.CompareTo(other.Index);
        public static bool operator ==(Tile left, Tile right) => left.Equals(right);
        public static bool operator !=(Tile left, Tile right) => !left.Equals(right);

        public override string ToString()
        {
            string suffix = Suit == Suit.Characters ? "万" : Suit == Suit.Dots ? "筒" : "条";
            return Rank + suffix;
        }

        private static IReadOnlyList<Tile> CreateAllKinds()
        {
            var result = new Tile[27];
            for (int i = 0; i < result.Length; i++)
                result[i] = FromIndex(i);
            return Array.AsReadOnly(result);
        }
    }

    internal static class TileCollections
    {
        public static int[] ToCounts(IEnumerable<Tile> tiles)
        {
            var counts = new int[27];
            foreach (Tile tile in tiles)
            {
                counts[tile.Index]++;
                if (counts[tile.Index] > 4)
                    throw new InvalidOperationException("A tile kind cannot appear more than four times: " + tile);
            }
            return counts;
        }

        public static bool RemoveOne(List<Tile> tiles, Tile tile)
        {
            int index = tiles.IndexOf(tile);
            if (index < 0)
                return false;
            tiles.RemoveAt(index);
            return true;
        }
    }
}
