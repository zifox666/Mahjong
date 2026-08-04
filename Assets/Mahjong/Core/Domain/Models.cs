using System;
using System.Collections.Generic;

namespace Mahjong.Core.Domain
{
    public enum Seat : byte
    {
        East = 0,
        South = 1,
        West = 2,
        North = 3
    }

    public static class SeatExtensions
    {
        public static Seat Offset(this Seat seat, int amount) => (Seat)(((int)seat + amount + 4) % 4);

        public static int DistanceAfter(this Seat seat, Seat origin)
        {
            int distance = ((int)origin - (int)seat + 4) % 4;
            return distance == 0 ? 4 : distance;
        }
    }

    public enum MeldType : byte
    {
        Peng,
        ExposedKong,
        ConcealedKong,
        AddedKong
    }

    public sealed class Meld
    {
        private readonly List<Tile> _tiles;

        public MeldType Type { get; }
        public IReadOnlyList<Tile> Tiles => _tiles.AsReadOnly();
        public Seat? FromSeat { get; }
        public Tile Tile => _tiles[0];

        public Meld(MeldType type, Tile tile, Seat? fromSeat = null)
        {
            Type = type;
            FromSeat = fromSeat;
            int count = type == MeldType.Peng ? 3 : 4;
            _tiles = new List<Tile>(count);
            for (int i = 0; i < count; i++)
                _tiles.Add(tile);
        }

        internal Meld Clone() => new Meld(Type, Tile, FromSeat);
    }

    public sealed class PlayerState
    {
        private readonly List<Tile> _hand = new List<Tile>();
        private readonly List<Meld> _melds = new List<Meld>();
        private readonly List<Tile> _discards = new List<Tile>();
        private readonly List<string> _winningPatterns = new List<string>();

        public Seat Seat { get; }
        public IReadOnlyList<Tile> Hand => _hand.AsReadOnly();
        public IReadOnlyList<Meld> Melds => _melds.AsReadOnly();
        public IReadOnlyList<Tile> Discards => _discards.AsReadOnly();
        public Suit? MissingSuit { get; internal set; }
        public bool IsActive { get; internal set; } = true;
        public bool HasWon { get; internal set; }
        public int WinOrder { get; internal set; }
        public Tile? WinningTile { get; internal set; }
        public bool WinningTileFromDiscard { get; internal set; }
        public WinSource? WinningSource { get; internal set; }
        public IReadOnlyList<string> WinningPatterns => _winningPatterns.AsReadOnly();
        public int WinningFan { get; internal set; }
        public int TotalScore { get; internal set; }
        public int RoundScore { get; internal set; }

        public PlayerState(Seat seat)
        {
            Seat = seat;
        }

        internal List<Tile> MutableHand => _hand;
        internal List<Meld> MutableMelds => _melds;
        internal List<Tile> MutableDiscards => _discards;
        internal List<string> MutableWinningPatterns => _winningPatterns;

        internal PlayerState Clone()
        {
            var result = new PlayerState(Seat)
            {
                MissingSuit = MissingSuit,
                IsActive = IsActive,
                HasWon = HasWon,
                WinOrder = WinOrder,
                WinningTile = WinningTile,
                WinningTileFromDiscard = WinningTileFromDiscard,
                WinningSource = WinningSource,
                WinningFan = WinningFan,
                TotalScore = TotalScore,
                RoundScore = RoundScore
            };
            result._hand.AddRange(_hand);
            foreach (Meld meld in _melds)
                result._melds.Add(meld.Clone());
            result._discards.AddRange(_discards);
            result._winningPatterns.AddRange(_winningPatterns);
            return result;
        }

        internal void SortHand() => _hand.Sort();
    }

    public enum RoundStage : byte
    {
        RoundPreparing,
        Dealing,
        ExchangeThreeSelecting,
        ExchangeThreeResolving,
        DingQueSelecting,
        DingQueResolving,
        Drawing,
        WaitingSelfActions,
        WaitingDiscard,
        CollectingDiscardResponses,
        ResolvingDiscardResponses,
        CheckingRoundEnd,
        RoundSettlement,
        RoundFinished
    }

    public enum ExchangeDirection : byte
    {
        Clockwise,
        CounterClockwise
    }

    public enum ActionKind : byte
    {
        ExchangeThree,
        SelectMissingSuit,
        Discard,
        Pass,
        Peng,
        ExposedKong,
        ConcealedKong,
        AddedKong,
        Win
    }

    public enum WinSource : byte
    {
        SelfDraw,
        Discard,
        KongReplacement,
        KongDiscard,
        RobKong
    }

    public interface IRuleConfiguration
    {
        string RuleSetId { get; }
    }
}
