using System;
using System.Collections.Generic;
using Mahjong.Core.Domain;
using Mahjong.Core.Random;

namespace Mahjong.Rules
{
    public sealed class RoundStartContext
    {
        public Seat Dealer { get; }
        public long Seed { get; }
        public IRandomSource Random { get; }
        public IReadOnlyList<int> InitialScores { get; }

        public RoundStartContext(Seat dealer, long seed, IRandomSource random = null,
            IReadOnlyList<int> initialScores = null)
        {
            Dealer = dealer;
            Seed = seed;
            Random = random ?? new Pcg32Random(seed);
            InitialScores = initialScores ?? Array.AsReadOnly(new[] { 0, 0, 0, 0 });
            if (InitialScores.Count != 4)
                throw new ArgumentException("Exactly four initial scores are required.", nameof(initialScores));
        }
    }

    public sealed class RuleValidationResult
    {
        public bool IsValid => Errors.Count == 0;
        public IReadOnlyList<string> Errors { get; }

        public RuleValidationResult(IEnumerable<string> errors)
        {
            Errors = Array.AsReadOnly(errors == null ? Array.Empty<string>() : new List<string>(errors).ToArray());
        }

        public static RuleValidationResult Success { get; } = new RuleValidationResult(Array.Empty<string>());
    }

    public sealed class RuleTransition
    {
        public RoundState State { get; }
        public IReadOnlyList<DomainEvent> Events { get; }

        public RuleTransition(RoundState state, IEnumerable<DomainEvent> events)
        {
            State = state ?? throw new ArgumentNullException(nameof(state));
            Events = Array.AsReadOnly(events == null ? Array.Empty<DomainEvent>() : new List<DomainEvent>(events).ToArray());
        }
    }

    public sealed class SettlementResult
    {
        public IReadOnlyList<ScoreTransfer> Transfers { get; }
        public IReadOnlyDictionary<Seat, int> ScoreChanges { get; }

        public SettlementResult(IEnumerable<ScoreTransfer> transfers)
        {
            var transferList = new List<ScoreTransfer>(transfers ?? Array.Empty<ScoreTransfer>());
            Transfers = transferList.AsReadOnly();
            var changes = new Dictionary<Seat, int>();
            foreach (Seat seat in Enum.GetValues(typeof(Seat)))
                changes[seat] = 0;
            foreach (ScoreTransfer transfer in transferList)
            {
                changes[transfer.From] -= transfer.Amount;
                changes[transfer.To] += transfer.Amount;
            }
            ScoreChanges = changes;
        }
    }

    public interface IMahjongRuleSet
    {
        string RuleSetId { get; }
        RuleValidationResult ValidateConfig(IRuleConfiguration config);
        RoundState CreateRound(RoundStartContext context);
        IReadOnlyList<PlayerAction> GetLegalActions(RoundState state, Seat seat);
        RuleTransition ApplyAction(RoundState state, PlayerAction action);
        SettlementResult Settle(RoundState state);
    }

    public sealed class RuleViolationException : InvalidOperationException
    {
        public RuleViolationException(string message) : base(message)
        {
        }
    }
}
