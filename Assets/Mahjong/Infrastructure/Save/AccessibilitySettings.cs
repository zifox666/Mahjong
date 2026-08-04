using System;
using System.Collections.Generic;
using Mahjong.Variants;
using UnityEngine;

namespace Mahjong.Infrastructure.Save
{
    /// <summary>Local-only presentation settings. Rules snapshot these switches when a round begins.</summary>
    public sealed class AccessibilitySettings
    {
        public int FontSize = 1;
        public int ButtonSize = 1;
        public int AnimationSpeed = 1;
        public int WindowMode = 0;
        public int WindowResolution = 1;
        public int AiDiscardDisplaySpeed = 1;
        public int AiPace = 0;
        public int AiDifficulty = 1;
        public int Volume = 80;
        public bool EnableVoice = true;
        public string MahjongVariantId = string.Empty;
        public bool ConfirmDiscard = true;
        public bool EnableGameLog = true;
        public bool DetailedAiLog = false;
        private readonly Dictionary<string, int> ruleOptions = new Dictionary<string, int>(StringComparer.Ordinal);

        public float FontScale => FontSize == 0 ? 0.88f : FontSize == 2 ? 1.18f : 1f;
        public float ButtonScale => ButtonSize == 0 ? 0.9f : ButtonSize == 2 ? 1.14f : 1f;

        public static AccessibilitySettings Load()
        {
            var result = new AccessibilitySettings
            {
                FontSize = PlayerPrefs.GetInt("ui.fontSize", 1),
                ButtonSize = PlayerPrefs.GetInt("ui.buttonSize", 1),
                AnimationSpeed = PlayerPrefs.GetInt("ui.animationSpeed", 1),
                WindowMode = Mathf.Clamp(PlayerPrefs.GetInt("display.windowMode", 0), 0, 2),
                WindowResolution = Mathf.Clamp(PlayerPrefs.GetInt("display.resolution", 1), 0, 3),
                AiDiscardDisplaySpeed = PlayerPrefs.GetInt("ui.aiDiscardDisplaySpeed", 1),
                AiPace = PlayerPrefs.GetInt("ui.aiPace", 0),
                AiDifficulty = PlayerPrefs.GetInt("ai.difficulty", 1),
                Volume = PlayerPrefs.GetInt("audio.volume", 80),
                EnableVoice = PlayerPrefs.GetInt("audio.voice", 1) == 1,
                MahjongVariantId = PlayerPrefs.GetString("mahjong.variant", string.Empty),
                ConfirmDiscard = PlayerPrefs.GetInt("input.confirmDiscard", 1) == 1,
                EnableGameLog = PlayerPrefs.GetInt("log.enabled", 1) == 1,
                DetailedAiLog = PlayerPrefs.GetInt("log.aiDetails", 0) == 1
            };
            MahjongVariantDefinition selected = MahjongVariantRegistry.GetOrDefault(result.MahjongVariantId);
            result.MahjongVariantId = selected.Id;
            foreach (MahjongVariantDefinition variant in MahjongVariantRegistry.All)
            foreach (RuleSettingDefinition setting in variant.RuleSettings)
            {
                string key = RulePreferenceKey(variant.Id, setting.Key);
                int legacyDefault = setting.DefaultOptionIndex;
                if (!PlayerPrefs.HasKey(key) && setting.Key == "exchange_three")
                    legacyDefault = PlayerPrefs.GetInt("rules.exchangeThree", 1);
                else if (!PlayerPrefs.HasKey(key) && setting.Key == "ding_que")
                    legacyDefault = PlayerPrefs.GetInt("rules.dingQue", 1);
                result.ruleOptions[RuleOptionKey(variant.Id, setting.Key)] =
                    setting.Normalize(PlayerPrefs.GetInt(key, legacyDefault));
            }
            return result;
        }

        public void Save()
        {
            PlayerPrefs.SetInt("ui.fontSize", FontSize);
            PlayerPrefs.SetInt("ui.buttonSize", ButtonSize);
            PlayerPrefs.SetInt("ui.animationSpeed", AnimationSpeed);
            PlayerPrefs.SetInt("display.windowMode", WindowMode);
            PlayerPrefs.SetInt("display.resolution", WindowResolution);
            PlayerPrefs.SetInt("ui.aiDiscardDisplaySpeed", AiDiscardDisplaySpeed);
            PlayerPrefs.SetInt("ui.aiPace", AiPace);
            PlayerPrefs.SetInt("ai.difficulty", AiDifficulty);
            PlayerPrefs.SetInt("audio.volume", Volume);
            PlayerPrefs.SetInt("audio.voice", EnableVoice ? 1 : 0);
            PlayerPrefs.SetString("mahjong.variant", MahjongVariantId);
            foreach (MahjongVariantDefinition variant in MahjongVariantRegistry.All)
            foreach (RuleSettingDefinition setting in variant.RuleSettings)
                PlayerPrefs.SetInt(RulePreferenceKey(variant.Id, setting.Key), GetRuleOption(variant, setting));
            PlayerPrefs.SetInt("input.confirmDiscard", ConfirmDiscard ? 1 : 0);
            PlayerPrefs.SetInt("log.enabled", EnableGameLog ? 1 : 0);
            PlayerPrefs.SetInt("log.aiDetails", DetailedAiLog ? 1 : 0);
            PlayerPrefs.Save();
        }

        public void ResetRecommended()
        {
            FontSize = 1;
            ButtonSize = 1;
            AnimationSpeed = 1;
            WindowMode = 0;
            WindowResolution = 1;
            AiDiscardDisplaySpeed = 1;
            AiPace = 0;
            AiDifficulty = 1;
            Volume = 80;
            EnableVoice = true;
            MahjongVariantId = MahjongVariantRegistry.GetOrDefault(string.Empty).Id;
            ruleOptions.Clear();
            foreach (MahjongVariantDefinition variant in MahjongVariantRegistry.All)
            foreach (RuleSettingDefinition setting in variant.RuleSettings)
                ruleOptions[RuleOptionKey(variant.Id, setting.Key)] = setting.DefaultOptionIndex;
            ConfirmDiscard = true;
            EnableGameLog = true;
            DetailedAiLog = false;
        }

        public void ApplyDisplaySettings()
        {
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            int[,] sizes = { { 1280, 720 }, { 1600, 900 }, { 1920, 1080 }, { 2560, 1440 } };
            int index = Mathf.Clamp(WindowResolution, 0, sizes.GetLength(0) - 1);
            int width = sizes[index, 0];
            int height = sizes[index, 1];
            if (WindowMode == 1)
            {
                Screen.SetResolution(Display.main.systemWidth, Display.main.systemHeight, FullScreenMode.FullScreenWindow);
            }
            else
            {
                FullScreenMode mode = WindowMode == 2 ? FullScreenMode.ExclusiveFullScreen : FullScreenMode.Windowed;
                Screen.SetResolution(width, height, mode);
            }
#endif
        }

        public int GetRuleOption(MahjongVariantDefinition variant, RuleSettingDefinition setting)
        {
            if (variant == null) throw new ArgumentNullException(nameof(variant));
            if (setting == null) throw new ArgumentNullException(nameof(setting));
            string key = RuleOptionKey(variant.Id, setting.Key);
            return setting.Normalize(ruleOptions.TryGetValue(key, out int value) ? value : setting.DefaultOptionIndex);
        }

        public void CycleRuleOption(MahjongVariantDefinition variant, RuleSettingDefinition setting)
        {
            int next = (GetRuleOption(variant, setting) + 1) % setting.Options.Count;
            ruleOptions[RuleOptionKey(variant.Id, setting.Key)] = next;
        }

        public void SetRuleOption(MahjongVariantDefinition variant, RuleSettingDefinition setting, int value)
        {
            if (variant == null) throw new ArgumentNullException(nameof(variant));
            if (setting == null) throw new ArgumentNullException(nameof(setting));
            ruleOptions[RuleOptionKey(variant.Id, setting.Key)] = setting.Normalize(value);
        }

        public MahjongRuleSettings GetRuleSettings(MahjongVariantDefinition variant)
        {
            if (variant == null) throw new ArgumentNullException(nameof(variant));
            var result = new MahjongRuleSettings();
            foreach (RuleSettingDefinition setting in variant.RuleSettings)
                result.Set(setting.Key, GetRuleOption(variant, setting));
            return result;
        }

        private static string RuleOptionKey(string variantId, string settingKey) => variantId + ":" + settingKey;

        private static string RulePreferenceKey(string variantId, string settingKey) =>
            "rules." + variantId + "." + settingKey;
    }
}
