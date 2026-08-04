using System;
using System.Collections.Generic;
using System.Linq;

namespace Mahjong.Core.Domain
{
    public sealed class RoundState
    {
        private readonly List<PlayerState> _players;
        private readonly List<Tile> _wall;
        private readonly List<Tile> _initialWallOrder = new List<Tile>(108);
        private readonly Dictionary<Seat, PlayerAction> _exchangeSelections = new Dictionary<Seat, PlayerAction>();
        private readonly Dictionary<Seat, PlayerAction> _responseChoices = new Dictionary<Seat, PlayerAction>();
        private readonly List<ScoreTransfer> _scoreTransfers = new List<ScoreTransfer>();
        private readonly List<CommandRecord> _commandLog = new List<CommandRecord>();

        public string RuleSetId { get; internal set; }
        public IRuleConfiguration Configuration { get; internal set; }
        public long Seed { get; internal set; }
        public RoundStage Stage { get; internal set; }
        public Seat Dealer { get; internal set; }
        public Seat CurrentSeat { get; internal set; }
        public ExchangeDirection? ExchangeDirection { get; internal set; }
        public Seat? LastDiscardSeat { get; internal set; }
        public Tile? LastDiscard { get; internal set; }
        public Seat? LastDrawnSeat { get; internal set; }
        public Tile? LastDrawnTile { get; internal set; }
        public bool LastActionWasKong { get; internal set; }
        public int DrawCount { get; internal set; }
        public int DiscardCount { get; internal set; }
        public int WinCount { get; internal set; }
        public bool EndedByWallExhaustion { get; internal set; }

        public IReadOnlyList<PlayerState> Players => _players.AsReadOnly();
        public IReadOnlyList<Tile> Wall => _wall.AsReadOnly();
        public IReadOnlyList<Tile> InitialWallOrder => _initialWallOrder.AsReadOnly();
        public IReadOnlyList<ScoreTransfer> ScoreTransfers => _scoreTransfers.AsReadOnly();
        public IReadOnlyList<CommandRecord> CommandLog => _commandLog.AsReadOnly();
        public int RemainingTileCount => _wall.Count;

        public RoundState()
        {
            _players = new List<PlayerState>(4)
            {
                new PlayerState(Seat.East),
                new PlayerState(Seat.South),
                new PlayerState(Seat.West),
                new PlayerState(Seat.North)
            };
            _wall = new List<Tile>(108);
        }

        public PlayerState Player(Seat seat) => _players[(int)seat];

        internal List<Tile> MutableWall => _wall;
        internal Dictionary<Seat, PlayerAction> ExchangeSelections => _exchangeSelections;
        internal Dictionary<Seat, PlayerAction> ResponseChoices => _responseChoices;
        internal List<ScoreTransfer> MutableScoreTransfers => _scoreTransfers;
        internal List<CommandRecord> MutableCommandLog => _commandLog;

        internal RoundState Clone()
        {
            var result = new RoundState
            {
                RuleSetId = RuleSetId,
                Configuration = Configuration,
                Seed = Seed,
                Stage = Stage,
                Dealer = Dealer,
                CurrentSeat = CurrentSeat,
                ExchangeDirection = ExchangeDirection,
                LastDiscardSeat = LastDiscardSeat,
                LastDiscard = LastDiscard,
                LastDrawnSeat = LastDrawnSeat,
                LastDrawnTile = LastDrawnTile,
                LastActionWasKong = LastActionWasKong,
                DrawCount = DrawCount,
                DiscardCount = DiscardCount,
                WinCount = WinCount,
                EndedByWallExhaustion = EndedByWallExhaustion
            };
            result._players.Clear();
            result._players.AddRange(_players.Select(player => player.Clone()));
            result._wall.AddRange(_wall);
            result._initialWallOrder.AddRange(_initialWallOrder);
            foreach (var pair in _exchangeSelections)
                result._exchangeSelections.Add(pair.Key, pair.Value);
            foreach (var pair in _responseChoices)
                result._responseChoices.Add(pair.Key, pair.Value);
            result._scoreTransfers.AddRange(_scoreTransfers);
            result._commandLog.AddRange(_commandLog);
            return result;
        }

        internal List<Tile> MutableInitialWallOrder => _initialWallOrder;
    }
}
