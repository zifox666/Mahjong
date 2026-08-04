using UnityEngine;

namespace Mahjong.Infrastructure.Save
{
    /// <summary>Local-only presentation settings. Rules snapshot these switches when a round begins.</summary>
    public sealed class AccessibilitySettings
    {
        public int FontSize = 1;
        public int ButtonSize = 1;
        public int AnimationSpeed = 1;
        public int AiDiscardDisplaySpeed = 1;
        public int AiPace = 0;
        public int AiDifficulty = 1;
        public int Volume = 80;
        public bool EnableVoice = true;
        public bool EnableDingQue = true;
        public bool EnableExchangeThree = true;
        public bool ConfirmDiscard = true;
        public bool EnableGameLog = true;
        public bool DetailedAiLog = false;

        public float FontScale => FontSize == 0 ? 0.88f : FontSize == 2 ? 1.18f : 1f;
        public float ButtonScale => ButtonSize == 0 ? 0.9f : ButtonSize == 2 ? 1.14f : 1f;

        public static AccessibilitySettings Load()
        {
            return new AccessibilitySettings
            {
                FontSize = PlayerPrefs.GetInt("ui.fontSize", 1),
                ButtonSize = PlayerPrefs.GetInt("ui.buttonSize", 1),
                AnimationSpeed = PlayerPrefs.GetInt("ui.animationSpeed", 1),
                AiDiscardDisplaySpeed = PlayerPrefs.GetInt("ui.aiDiscardDisplaySpeed", 1),
                AiPace = PlayerPrefs.GetInt("ui.aiPace", 0),
                AiDifficulty = PlayerPrefs.GetInt("ai.difficulty", 1),
                Volume = PlayerPrefs.GetInt("audio.volume", 80),
                EnableVoice = PlayerPrefs.GetInt("audio.voice", 1) == 1,
                EnableDingQue = PlayerPrefs.GetInt("rules.dingQue", 1) == 1,
                EnableExchangeThree = PlayerPrefs.GetInt("rules.exchangeThree", 1) == 1,
                ConfirmDiscard = PlayerPrefs.GetInt("input.confirmDiscard", 1) == 1,
                EnableGameLog = PlayerPrefs.GetInt("log.enabled", 1) == 1,
                DetailedAiLog = PlayerPrefs.GetInt("log.aiDetails", 0) == 1
            };
        }

        public void Save()
        {
            PlayerPrefs.SetInt("ui.fontSize", FontSize);
            PlayerPrefs.SetInt("ui.buttonSize", ButtonSize);
            PlayerPrefs.SetInt("ui.animationSpeed", AnimationSpeed);
            PlayerPrefs.SetInt("ui.aiDiscardDisplaySpeed", AiDiscardDisplaySpeed);
            PlayerPrefs.SetInt("ui.aiPace", AiPace);
            PlayerPrefs.SetInt("ai.difficulty", AiDifficulty);
            PlayerPrefs.SetInt("audio.volume", Volume);
            PlayerPrefs.SetInt("audio.voice", EnableVoice ? 1 : 0);
            PlayerPrefs.SetInt("rules.dingQue", EnableDingQue ? 1 : 0);
            PlayerPrefs.SetInt("rules.exchangeThree", EnableExchangeThree ? 1 : 0);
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
            AiDiscardDisplaySpeed = 1;
            AiPace = 0;
            AiDifficulty = 1;
            Volume = 80;
            EnableVoice = true;
            EnableDingQue = true;
            EnableExchangeThree = true;
            ConfirmDiscard = true;
            EnableGameLog = true;
            DetailedAiLog = false;
        }
    }
}
