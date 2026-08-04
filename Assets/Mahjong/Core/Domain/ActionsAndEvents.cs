using System;
using System.Collections.Generic;
using System.Linq;

namespace Mahjong.Core.Domain
{
    public sealed class PlayerAction : IEquatable<PlayerAction>
    {
        private readonly Tile[] _tiles;

        public Seat Seat { get; }
        public ActionKind Kind { get; }
        public IReadOnlyList<Tile> Tiles => Array.AsReadOnly(_tiles);
        public Suit? Suit { get; }

        public PlayerAction(Seat seat, ActionKind kind, IEnumerable<Tile> tiles = null, Suit? suit = null)
        {
            Seat = seat;
            Kind = kind;
            _tiles = tiles == null ? Array.Empty<Tile>() : tiles.OrderBy(tile => tile).ToArray();
            Suit = suit;
        }

        public static PlayerAction ForTile(Seat seat, ActionKind kind, Tile tile) =>
            new PlayerAction(seat, kind, new[] { tile });

        public bool Equals(PlayerAction other)
        {
            return other != null && Seat == other.Seat && Kind == other.Kind && Suit == other.Suit &&
                   _tiles.SequenceEqual(other._tiles);
        }

        public override bool Equals(object obj) => Equals(obj as PlayerAction);
        public override int GetHashCode()
        {
            int hash = ((int)Seat * 397) ^ (int)Kind;
            hash = (hash * 397) ^ (Suit.HasValue ? (int)Suit.Value + 1 : 0);
            foreach (Tile tile in _tiles)
                hash = (hash * 397) ^ tile.GetHashCode();
            return hash;
        }

        public override string ToString()
        {
            string detail = Suit.HasValue ? Suit.Value.ToString() : string.Join(",", _tiles);
            return Seat + ":" + Kind + (detail.Length == 0 ? string.Empty : "(" + detail + ")");
        }
    }

    public enum ScoreReason : byte
    {
        DiscardWin,
        SelfDrawWin,
        ExposedKong,
        AddedKong,
        ConcealedKong,
        HuaZhu,
        ChaJiao
    }

    public sealed class ScoreTransfer
    {
        public Seat From { get; }
        public Seat To { get; }
        public int Amount { get; }
        public ScoreReason Reason { get; }
        public string Detail { get; }

        public ScoreTransfer(Seat from, Seat to, int amount, ScoreReason reason, string detail = "")
        {
            if (from == to)
                throw new ArgumentException("A score transfer requires different seats.");
            if (amount <= 0)
                throw new ArgumentOutOfRangeException(nameof(amount));
            From = from;
            To = to;
            Amount = amount;
            Reason = reason;
            Detail = detail ?? string.Empty;
        }
    }

    public enum DomainEventKind : byte
    {
        RoundStarted,
        TilesDealt,
        ExchangeSelectionSubmitted,
        TilesExchanged,
        MissingSuitSelected,
        TileDrawn,
        TileDiscarded,
        PengDeclared,
        KongDeclared,
        ReplacementTileDrawn,
        WinDeclared,
        MultipleWinsDeclared,
        PlayerBecameInactive,
        ScoreTransferred,
        HuaZhuDetected,
        ChaJiaoDetected,
        RoundDrawn,
        RoundEnded
    }

    public sealed class DomainEvent
    {
        public DomainEventKind Kind { get; }
        public Seat? Seat { get; }
        public Seat? RelatedSeat { get; }
        public Tile? Tile { get; }
        public IReadOnlyList<Tile> Tiles { get; }
        public ScoreTransfer Transfer { get; }
        public string ReasonCode { get; }

        public DomainEvent(DomainEventKind kind, Seat? seat = null, Seat? relatedSeat = null,
            Tile? tile = null, IEnumerable<Tile> tiles = null, ScoreTransfer transfer = null, string reasonCode = "")
        {
            Kind = kind;
            Seat = seat;
            RelatedSeat = relatedSeat;
            Tile = tile;
            Tiles = Array.AsReadOnly(tiles == null ? Array.Empty<Tile>() : tiles.ToArray());
            Transfer = transfer;
            ReasonCode = reasonCode ?? string.Empty;
        }
    }

    public sealed class CommandRecord
    {
        public int Sequence { get; }
        public RoundStage Stage { get; }
        public PlayerAction Action { get; }

        public CommandRecord(int sequence, RoundStage stage, PlayerAction action)
        {
            Sequence = sequence;
            Stage = stage;
            Action = action;
        }
    }
}
