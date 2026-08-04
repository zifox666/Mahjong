using Mahjong.Core.Domain;

namespace Mahjong.Rules.Sichuan
{
    public enum SelfDrawMode : byte
    {
        AddBase,
        AddFan
    }

    public enum ChaJiaoPaymentMode : byte
    {
        HighestPossibleFan,
        FixedPoint
    }

    /// <summary>Immutable-by-convention snapshot copied into every new round.</summary>
    public sealed class SichuanRuleConfig : IRuleConfiguration
    {
        public string RuleSetId => SichuanRuleSet.Id;

        public bool EnableExchangeThree { get; }
        public bool EnableDingQue { get; }
        public bool EnableBloodBattle { get; }
        public bool EnableMultipleWinners { get; }
        public bool EnableKongSettlement { get; }
        public bool EnableHuaZhuSettlement { get; }
        public bool EnableChaJiaoSettlement { get; }
        public bool EnableRobKongWin { get; }
        public bool ForceWinOnLastTiles { get; }
        public bool CountDragonSevenPairQuadsAsRoots { get; }

        public SelfDrawMode SelfDrawMode { get; }
        public ChaJiaoPaymentMode ChaJiaoPaymentMode { get; }
        public int BasePoint { get; }
        public int MaxFan { get; }
        public int ExposedKongPoint { get; }
        public int AddedKongPointPerOpponent { get; }
        public int ConcealedKongPointPerOpponent { get; }
        public int HuaZhuPointPerOpponent { get; }
        public int ChaJiaoFixedPoint { get; }

        public SichuanRuleConfig(
            bool enableExchangeThree = true,
            bool enableDingQue = true,
            bool enableBloodBattle = true,
            bool enableMultipleWinners = true,
            bool enableKongSettlement = true,
            bool enableHuaZhuSettlement = true,
            bool enableChaJiaoSettlement = true,
            bool enableRobKongWin = false,
            bool forceWinOnLastTiles = false,
            SelfDrawMode selfDrawMode = SelfDrawMode.AddBase,
            int basePoint = 1,
            int maxFan = 8,
            int exposedKongPoint = 1,
            int addedKongPointPerOpponent = 1,
            int concealedKongPointPerOpponent = 2,
            int huaZhuPointPerOpponent = 16,
            ChaJiaoPaymentMode chaJiaoPaymentMode = ChaJiaoPaymentMode.HighestPossibleFan,
            int chaJiaoFixedPoint = 1,
            bool countDragonSevenPairQuadsAsRoots = true)
        {
            EnableExchangeThree = enableExchangeThree;
            EnableDingQue = enableDingQue;
            EnableBloodBattle = enableBloodBattle;
            EnableMultipleWinners = enableMultipleWinners;
            EnableKongSettlement = enableKongSettlement;
            EnableHuaZhuSettlement = enableHuaZhuSettlement;
            EnableChaJiaoSettlement = enableChaJiaoSettlement;
            EnableRobKongWin = enableRobKongWin;
            ForceWinOnLastTiles = forceWinOnLastTiles;
            SelfDrawMode = selfDrawMode;
            BasePoint = basePoint;
            MaxFan = maxFan;
            ExposedKongPoint = exposedKongPoint;
            AddedKongPointPerOpponent = addedKongPointPerOpponent;
            ConcealedKongPointPerOpponent = concealedKongPointPerOpponent;
            HuaZhuPointPerOpponent = huaZhuPointPerOpponent;
            ChaJiaoPaymentMode = chaJiaoPaymentMode;
            ChaJiaoFixedPoint = chaJiaoFixedPoint;
            CountDragonSevenPairQuadsAsRoots = countDragonSevenPairQuadsAsRoots;
        }

        public SichuanRuleConfig Snapshot() => new SichuanRuleConfig(
            EnableExchangeThree, EnableDingQue, EnableBloodBattle, EnableMultipleWinners,
            EnableKongSettlement, EnableHuaZhuSettlement, EnableChaJiaoSettlement,
            EnableRobKongWin, ForceWinOnLastTiles, SelfDrawMode, BasePoint, MaxFan,
            ExposedKongPoint, AddedKongPointPerOpponent, ConcealedKongPointPerOpponent,
            HuaZhuPointPerOpponent, ChaJiaoPaymentMode, ChaJiaoFixedPoint,
            CountDragonSevenPairQuadsAsRoots);
    }
}
