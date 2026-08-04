using System;
using System.Collections.Generic;
using System.Linq;
using Mahjong.Core.Domain;

namespace Mahjong.AI
{
    public sealed class PublicPlayerObservation
    {
        public Seat Seat { get; }
        public IReadOnlyList<Meld> Melds { get; }
        public IReadOnlyList<Tile> Discards { get; }
        public Suit? MissingSuit { get; }
        public bool IsActive { get; }
        public bool HasWon { get; }
        public int TotalScore { get; }
        public int RoundScore { get; }

        internal PublicPlayerObservation(PlayerState player)
        {
            Seat = player.Seat;
            Melds = Array.AsReadOnly(player.Melds
                .Select(meld => new Meld(meld.Type, meld.Tile, meld.FromSeat)).ToArray());
            Discards = Array.AsReadOnly(player.Discards.ToArray());
            MissingSuit = player.MissingSuit;
            IsActive = player.IsActive;
            HasWon = player.HasWon;
            TotalScore = player.TotalScore;
            RoundScore = player.RoundScore;
        }
    }

    /// <summary>
    /// A deliberately restricted snapshot. It contains the observing seat's concealed hand and
    /// public table facts, but never another hand, the wall order, or the initial deal order.
    /// </summary>
    public sealed class AgentObservation
    {
        public Seat Seat { get; }
        public IReadOnlyList<Tile> Hand { get; }
        public IReadOnlyList<PublicPlayerObservation> Players { get; }
        public RoundStage Stage { get; }
        public Seat Dealer { get; }
        public Seat CurrentSeat { get; }
        public Seat? LastDiscardSeat { get; }
        public Tile? LastDiscard { get; }
        public int RemainingTileCount { get; }
        public int DrawCount { get; }
        public int DiscardCount { get; }
        public IRuleConfiguration Configuration { get; }

        private AgentObservation(RoundState state, Seat seat)
        {
            Seat = seat;
            Hand = Array.AsReadOnly(state.Player(seat).Hand.ToArray());
            Players = Array.AsReadOnly(state.Players.Select(player => new PublicPlayerObservation(player)).ToArray());
            Stage = state.Stage;
            Dealer = state.Dealer;
            CurrentSeat = state.CurrentSeat;
            LastDiscardSeat = state.LastDiscardSeat;
            LastDiscard = state.LastDiscard;
            RemainingTileCount = state.RemainingTileCount;
            DrawCount = state.DrawCount;
            DiscardCount = state.DiscardCount;
            Configuration = state.Configuration;
        }

        public PublicPlayerObservation Self => Players[(int)Seat];

        public static AgentObservation Create(RoundState state, Seat seat)
        {
            if (state == null)
                throw new ArgumentNullException(nameof(state));
            return new AgentObservation(state, seat);
        }

        public int[] GetKnownTileCounts()
        {
            var counts = new int[27];
            foreach (Tile tile in Hand)
                counts[tile.Index]++;
            foreach (PublicPlayerObservation player in Players)
            {
                foreach (Tile tile in player.Discards)
                    counts[tile.Index]++;
                foreach (Meld meld in player.Melds)
                foreach (Tile tile in meld.Tiles)
                    counts[tile.Index]++;
            }
            return counts;
        }
    }
}
