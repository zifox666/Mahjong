using System;
using System.Collections.Generic;
using Mahjong.AI;
using Mahjong.AI.Heuristic;
using Mahjong.Core.Domain;
using Mahjong.Rules.Sichuan;

namespace Mahjong.Variants.Sichuan
{
    public static class SichuanMahjongVariant
    {
        public const string ExchangeThreeKey = "exchange_three";
        public const string DingQueKey = "ding_que";
        public const string SelfDrawModeKey = "self_draw_mode";
        public const string MaxFanKey = "max_fan";

        public static MahjongVariantDefinition Definition { get; } = new MahjongVariantDefinition(
            SichuanRuleSet.Id,
            "四川麻将",
            "四川麻将",
            "",
            "Mahjong/Sichuan/Voice",
            new[]
            {
                new RuleSettingDefinition(ExchangeThreeKey, "换三张", new[] { "关闭", "开启" }, 1),
                new RuleSettingDefinition(DingQueKey, "定缺", new[] { "关闭", "开启" }, 1),
                new RuleSettingDefinition(SelfDrawModeKey, "自摸计分", new[] { "加底", "加番" }, 0),
                new RuleSettingDefinition(MaxFanKey, "封顶番数", new[] { "4 番", "6 番", "8 番", "16 番" }, 2)
            },
            CreateConfiguration,
            configuration => new SichuanRuleSet((SichuanRuleConfig)configuration),
            difficulty => new HeuristicMahjongAgent(new HeuristicAgentConfig(difficulty)),
            FindWaitTiles);

        public static void Register() => MahjongVariantRegistry.Register(Definition);

        private static SichuanRuleConfig CreateConfiguration(MahjongRuleSettings settings)
        {
            int maxFanIndex = Math.Max(0, Math.Min(3, settings.Get(MaxFanKey, 2)));
            int[] maxFans = { 4, 6, 8, 16 };
            return new SichuanRuleConfig(
                enableExchangeThree: settings.Get(ExchangeThreeKey, 1) == 1,
                enableDingQue: settings.Get(DingQueKey, 1) == 1,
                selfDrawMode: settings.Get(SelfDrawModeKey, 0) == 1 ? SelfDrawMode.AddFan : SelfDrawMode.AddBase,
                maxFan: maxFans[maxFanIndex]);
        }

        private static IReadOnlyList<Tile> FindWaitTiles(RoundState state, PlayerState player)
        {
            if (state == null || player == null || player.HasWon) return Array.Empty<Tile>();
            var visible = new int[27];
            foreach (PlayerState tablePlayer in state.Players)
            {
                foreach (Tile tile in tablePlayer.Hand) visible[tile.Index]++;
                foreach (Tile tile in tablePlayer.Discards) visible[tile.Index]++;
                foreach (Meld meld in tablePlayer.Melds)
                foreach (Tile tile in meld.Tiles) visible[tile.Index]++;
            }

            var waits = new List<Tile>();
            var config = (SichuanRuleConfig)state.Configuration;
            foreach (Tile candidate in Tile.AllKinds)
            {
                if (visible[candidate.Index] >= 4) continue;
                if (SichuanScoring.AnalyzeWin(player, candidate, new WinContext(WinSource.Discard), config) != null)
                    waits.Add(candidate);
            }
            return waits.AsReadOnly();
        }
    }
}
