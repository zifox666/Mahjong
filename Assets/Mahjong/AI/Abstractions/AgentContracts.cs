using System;
using System.Collections.Generic;
using System.Linq;
using Mahjong.Core.Domain;
using Mahjong.Core.Random;

namespace Mahjong.AI
{
    public sealed class CandidateEvaluation
    {
        public PlayerAction Action { get; }
        public double Score { get; }
        public string Explanation { get; }

        public CandidateEvaluation(PlayerAction action, double score, string explanation)
        {
            Action = action ?? throw new ArgumentNullException(nameof(action));
            Score = score;
            Explanation = explanation ?? string.Empty;
        }
    }

    public sealed class AgentDecision
    {
        public PlayerAction Action { get; }
        public double Score { get; }
        public string Explanation { get; }
        public IReadOnlyList<CandidateEvaluation> Candidates { get; }

        public AgentDecision(PlayerAction action, double score, string explanation,
            IEnumerable<CandidateEvaluation> candidates)
        {
            Action = action ?? throw new ArgumentNullException(nameof(action));
            Score = score;
            Explanation = explanation ?? string.Empty;
            Candidates = Array.AsReadOnly((candidates ?? Array.Empty<CandidateEvaluation>()).ToArray());
        }
    }

    public interface IMahjongAgent
    {
        AgentDecision ChooseExchange(AgentObservation observation,
            IReadOnlyList<PlayerAction> legalOptions, IRandomSource random);

        AgentDecision ChooseDingQue(AgentObservation observation,
            IReadOnlyList<PlayerAction> legalOptions, IRandomSource random);

        AgentDecision ChooseAction(AgentObservation observation,
            IReadOnlyList<PlayerAction> legalActions, IRandomSource random);
    }
}
