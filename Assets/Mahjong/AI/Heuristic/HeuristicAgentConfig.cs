using System;

namespace Mahjong.AI.Heuristic
{
    public enum AgentDifficulty : byte
    {
        Easy,
        Medium,
        Hard
    }

    public sealed class HeuristicAgentConfig
    {
        public AgentDifficulty Difficulty { get; }
        public int OptimalDecisionPercent { get; }
        public int CandidateNoisePercent { get; }
        public int RandomCandidateCount { get; }

        public int ShantenWeight { get; }
        public int UkeireWeight { get; }
        public int UkeireKindWeight { get; }
        public int DangerWeight { get; }
        public int DingQueTripletCost { get; }
        public int PengThreshold { get; }
        public int KongThreshold { get; }
        public int KongPointWeight { get; }

        public HeuristicAgentConfig(AgentDifficulty difficulty = AgentDifficulty.Medium,
            int shantenWeight = 1000, int ukeireWeight = 10, int ukeireKindWeight = 4,
            int dangerWeight = 3, int dingQueTripletCost = 30, int pengThreshold = 8,
            int kongThreshold = 0, int kongPointWeight = 12)
        {
            Difficulty = difficulty;
            ShantenWeight = shantenWeight;
            UkeireWeight = ukeireWeight;
            UkeireKindWeight = ukeireKindWeight;
            DangerWeight = dangerWeight;
            DingQueTripletCost = dingQueTripletCost;
            PengThreshold = pengThreshold;
            KongThreshold = kongThreshold;
            KongPointWeight = kongPointWeight;

            switch (difficulty)
            {
                case AgentDifficulty.Easy:
                    OptimalDecisionPercent = 70;
                    CandidateNoisePercent = 30;
                    RandomCandidateCount = 3;
                    break;
                case AgentDifficulty.Hard:
                    OptimalDecisionPercent = 95;
                    CandidateNoisePercent = 5;
                    RandomCandidateCount = 2;
                    break;
                default:
                    OptimalDecisionPercent = 85;
                    CandidateNoisePercent = 15;
                    RandomCandidateCount = 3;
                    break;
            }
        }

        public void Validate()
        {
            if (OptimalDecisionPercent < 0 || OptimalDecisionPercent > 100)
                throw new InvalidOperationException("Optimal decision percent must be between 0 and 100.");
            if (CandidateNoisePercent < 0 || CandidateNoisePercent > 100)
                throw new InvalidOperationException("Candidate noise percent must be between 0 and 100.");
            if (RandomCandidateCount <= 0)
                throw new InvalidOperationException("Random candidate count must be positive.");
            if (ShantenWeight <= 0 || UkeireWeight < 0 || UkeireKindWeight < 0 || DangerWeight < 0)
                throw new InvalidOperationException("AI scoring weights are invalid.");
        }
    }
}
