using System;
using System.Collections.Generic;
using System.Linq;
using Mahjong.AI;
using Mahjong.Core.Domain;
using Mahjong.Rules;

namespace Mahjong.Variants
{
    public sealed class RuleSettingDefinition
    {
        public string Key { get; }
        public string DisplayName { get; }
        public IReadOnlyList<string> Options { get; }
        public int DefaultOptionIndex { get; }

        public RuleSettingDefinition(string key, string displayName, IEnumerable<string> options,
            int defaultOptionIndex = 0)
        {
            if (string.IsNullOrWhiteSpace(key)) throw new ArgumentException("A setting key is required.", nameof(key));
            if (string.IsNullOrWhiteSpace(displayName))
                throw new ArgumentException("A setting display name is required.", nameof(displayName));
            string[] values = (options ?? Array.Empty<string>()).ToArray();
            if (values.Length == 0 || values.Any(string.IsNullOrWhiteSpace))
                throw new ArgumentException("At least one non-empty option is required.", nameof(options));
            if (defaultOptionIndex < 0 || defaultOptionIndex >= values.Length)
                throw new ArgumentOutOfRangeException(nameof(defaultOptionIndex));

            Key = key;
            DisplayName = displayName;
            Options = Array.AsReadOnly(values);
            DefaultOptionIndex = defaultOptionIndex;
        }

        public int Normalize(int optionIndex) => optionIndex < 0 || optionIndex >= Options.Count
            ? DefaultOptionIndex
            : optionIndex;
    }

    public sealed class MahjongRuleSettings
    {
        private readonly Dictionary<string, int> values;

        public MahjongRuleSettings()
        {
            values = new Dictionary<string, int>(StringComparer.Ordinal);
        }

        public MahjongRuleSettings(IEnumerable<KeyValuePair<string, int>> source)
        {
            values = source == null
                ? new Dictionary<string, int>(StringComparer.Ordinal)
                : new Dictionary<string, int>(source, StringComparer.Ordinal);
        }

        public int Get(string key, int defaultValue = 0) => values.TryGetValue(key, out int value) ? value : defaultValue;

        public void Set(string key, int value)
        {
            if (string.IsNullOrWhiteSpace(key)) throw new ArgumentException("A setting key is required.", nameof(key));
            values[key] = value;
        }

        public MahjongRuleSettings Snapshot() => new MahjongRuleSettings(values);
    }

    public sealed class MahjongVariantDefinition
    {
        private readonly Func<MahjongRuleSettings, IRuleConfiguration> createConfiguration;
        private readonly Func<IRuleConfiguration, IMahjongRuleSet> createRuleSet;
        private readonly Func<AgentDifficulty, IMahjongAgent> createAgent;
        private readonly Func<RoundState, PlayerState, IReadOnlyList<Tile>> findWaitTiles;

        public string Id { get; }
        public string DisplayName { get; }
        public string ShortName { get; }
        public string Description { get; }
        public string VoiceResourceRoot { get; }
        public IReadOnlyList<RuleSettingDefinition> RuleSettings { get; }

        public MahjongVariantDefinition(string id, string displayName, string shortName, string description,
            string voiceResourceRoot, IEnumerable<RuleSettingDefinition> ruleSettings,
            Func<MahjongRuleSettings, IRuleConfiguration> createConfiguration,
            Func<IRuleConfiguration, IMahjongRuleSet> createRuleSet,
            Func<AgentDifficulty, IMahjongAgent> createAgent,
            Func<RoundState, PlayerState, IReadOnlyList<Tile>> findWaitTiles = null)
        {
            if (string.IsNullOrWhiteSpace(id)) throw new ArgumentException("A variant id is required.", nameof(id));
            if (string.IsNullOrWhiteSpace(displayName))
                throw new ArgumentException("A display name is required.", nameof(displayName));
            Id = id;
            DisplayName = displayName;
            ShortName = string.IsNullOrWhiteSpace(shortName) ? displayName : shortName;
            Description = description ?? string.Empty;
            VoiceResourceRoot = (voiceResourceRoot ?? string.Empty).Trim('/');
            RuleSettings = Array.AsReadOnly((ruleSettings ?? Array.Empty<RuleSettingDefinition>()).ToArray());
            if (RuleSettings.Select(setting => setting.Key).Distinct(StringComparer.Ordinal).Count() != RuleSettings.Count)
                throw new ArgumentException("Rule setting keys must be unique.", nameof(ruleSettings));
            this.createConfiguration = createConfiguration ?? throw new ArgumentNullException(nameof(createConfiguration));
            this.createRuleSet = createRuleSet ?? throw new ArgumentNullException(nameof(createRuleSet));
            this.createAgent = createAgent ?? throw new ArgumentNullException(nameof(createAgent));
            this.findWaitTiles = findWaitTiles;
        }

        public MahjongRuleSettings CreateDefaultSettings()
        {
            var result = new MahjongRuleSettings();
            foreach (RuleSettingDefinition setting in RuleSettings)
                result.Set(setting.Key, setting.DefaultOptionIndex);
            return result;
        }

        public IRuleConfiguration CreateConfiguration(MahjongRuleSettings settings) =>
            createConfiguration((settings ?? CreateDefaultSettings()).Snapshot());

        public IMahjongRuleSet CreateRuleSet(IRuleConfiguration configuration)
        {
            if (configuration == null) throw new ArgumentNullException(nameof(configuration));
            if (!string.Equals(configuration.RuleSetId, Id, StringComparison.Ordinal))
                throw new ArgumentException("Configuration does not belong to variant " + Id + ".", nameof(configuration));
            return createRuleSet(configuration);
        }

        public IMahjongAgent CreateAgent(AgentDifficulty difficulty) => createAgent(difficulty);

        public IReadOnlyList<Tile> FindWaitTiles(RoundState state, PlayerState player) =>
            findWaitTiles == null ? Array.Empty<Tile>() : findWaitTiles(state, player) ?? Array.Empty<Tile>();
    }

    public static class MahjongVariantRegistry
    {
        public const string DefaultVoiceResourceRoot = "Mahjong/Default/Voice";
        private static readonly List<MahjongVariantDefinition> variants = new List<MahjongVariantDefinition>();

        public static IReadOnlyList<MahjongVariantDefinition> All => variants.AsReadOnly();

        public static void Register(MahjongVariantDefinition variant)
        {
            if (variant == null) throw new ArgumentNullException(nameof(variant));
            MahjongVariantDefinition existing = variants.FirstOrDefault(value => value.Id == variant.Id);
            if (ReferenceEquals(existing, variant)) return;
            if (existing != null) throw new InvalidOperationException("Mahjong variant already registered: " + variant.Id);
            variants.Add(variant);
        }

        public static MahjongVariantDefinition Find(string id) =>
            variants.FirstOrDefault(variant => string.Equals(variant.Id, id, StringComparison.Ordinal));

        public static MahjongVariantDefinition GetOrDefault(string id)
        {
            MahjongVariantDefinition result = Find(id);
            if (result != null) return result;
            if (variants.Count == 0) throw new InvalidOperationException("No Mahjong variants have been registered.");
            return variants[0];
        }
    }
}
