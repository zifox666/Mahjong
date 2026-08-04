using System;
using System.Collections.Generic;
using System.Linq;
using Mahjong.AI;
using Mahjong.Core.Domain;
using Mahjong.Core.Random;
using Mahjong.Rules;
using Mahjong.Variants;

namespace Mahjong.GameFlow
{
    /// <summary>Unity-independent driver for one human and three local AI players.</summary>
    public sealed class OfflineRoundSession
    {
        private readonly IMahjongRuleSet rules;
        private readonly Dictionary<Seat, IMahjongAgent> agents = new Dictionary<Seat, IMahjongAgent>();
        private readonly Dictionary<Seat, IRandomSource> randoms = new Dictionary<Seat, IRandomSource>();

        public Seat HumanSeat { get; }
        public MahjongVariantDefinition Variant { get; }
        public RoundState State { get; private set; }
        public bool IsFinished => State.Stage == RoundStage.RoundFinished;
        public IReadOnlyList<PlayerAction> HumanLegalActions => GetLegalActions(HumanSeat);
        public bool HumanNeedsInput => !IsFinished && HumanLegalActions.Count > 0;

        public OfflineRoundSession(MahjongVariantDefinition variant, IRuleConfiguration configuration,
            AgentDifficulty difficulty,
            Seat humanSeat, long seed, IReadOnlyList<int> initialScores = null)
        {
            Variant = variant ?? throw new ArgumentNullException(nameof(variant));
            HumanSeat = humanSeat;
            rules = Variant.CreateRuleSet(configuration ?? throw new ArgumentNullException(nameof(configuration)));
            foreach (Seat seat in Enum.GetValues(typeof(Seat)))
            {
                agents[seat] = Variant.CreateAgent(difficulty);
                randoms[seat] = new Pcg32Random(seed + 1009L * ((int)seat + 1));
            }
            var roundRandom = new Pcg32Random(seed);
            Seat dealer = (Seat)roundRandom.NextInt(4);
            State = rules.CreateRound(new RoundStartContext(dealer, seed, roundRandom, initialScores));
        }

        public IReadOnlyList<PlayerAction> GetLegalActions(Seat seat) => rules.GetLegalActions(State, seat);

        public AgentDecision RecommendForHuman()
        {
            IReadOnlyList<PlayerAction> legal = HumanLegalActions;
            return legal.Count == 0 ? null : Decide(HumanSeat, legal);
        }

        public RoundFlowStep ApplyHumanAction(PlayerAction action)
        {
            if (action == null) throw new ArgumentNullException(nameof(action));
            if (action.Seat != HumanSeat)
                throw new ArgumentException("The action does not belong to the human seat.", nameof(action));
            RuleTransition transition = rules.ApplyAction(State, action);
            State = transition.State;
            return new RoundFlowStep(action.Seat, action, null, transition.Events);
        }

        public bool TryAdvanceOneAi(out RoundFlowStep step)
        {
            step = null;
            if (IsFinished || HumanNeedsInput) return false;
            foreach (Seat seat in CandidateSeatOrder())
            {
                if (seat == HumanSeat) continue;
                IReadOnlyList<PlayerAction> legal = GetLegalActions(seat);
                if (legal.Count == 0) continue;
                AgentDecision decision = Decide(seat, legal);
                RuleTransition transition = rules.ApplyAction(State, decision.Action);
                State = transition.State;
                step = new RoundFlowStep(seat, decision.Action, decision, transition.Events);
                return true;
            }
            return false;
        }

        public SettlementResult GetSettlement() => rules.Settle(State);

        private AgentDecision Decide(Seat seat, IReadOnlyList<PlayerAction> legal)
        {
            AgentObservation observation = AgentObservation.Create(State, seat);
            switch (State.Stage)
            {
                case RoundStage.ExchangeThreeSelecting:
                    return agents[seat].ChooseExchange(observation, legal, randoms[seat]);
                case RoundStage.DingQueSelecting:
                    return agents[seat].ChooseDingQue(observation, legal, randoms[seat]);
                default:
                    return agents[seat].ChooseAction(observation, legal, randoms[seat]);
            }
        }

        private IEnumerable<Seat> CandidateSeatOrder()
        {
            if (State.Stage == RoundStage.WaitingDiscard || State.Stage == RoundStage.WaitingSelfActions)
                return new[] { State.CurrentSeat };
            if (State.Stage == RoundStage.CollectingDiscardResponses && State.LastDiscardSeat.HasValue)
            {
                Seat origin = State.LastDiscardSeat.Value;
                return new[] { origin.Offset(-1), origin.Offset(-2), origin.Offset(-3) };
            }
            return Enum.GetValues(typeof(Seat)).Cast<Seat>();
        }
    }

    public sealed class RoundFlowStep
    {
        public Seat Seat { get; }
        public PlayerAction Action { get; }
        public AgentDecision Decision { get; }
        public IReadOnlyList<DomainEvent> Events { get; }

        public RoundFlowStep(Seat seat, PlayerAction action, AgentDecision decision,
            IReadOnlyList<DomainEvent> events)
        {
            Seat = seat;
            Action = action ?? throw new ArgumentNullException(nameof(action));
            Decision = decision;
            Events = events ?? Array.Empty<DomainEvent>();
        }
    }
}
