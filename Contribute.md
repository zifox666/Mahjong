# 为麻将框架贡献新玩法

感谢你愿意提交新的麻将规则、AI 或语音。框架的目标是让每种麻将都自包含，并让通用 UI、设置和离线对局不依赖某个具体玩法。

## 目录约定

每种玩法放在 `Assets/Mahjong/Variants/<玩法名>/` 下：

```text
Variants/<玩法名>/
  Rules/                              规则、计分、牌型与算法
    Mahjong.Rules.<玩法名>.asmdef
  AI/                                 该玩法的 AI 与评估算法
    Mahjong.AI.<玩法名>.asmdef
  Resources/Mahjong/<玩法名>/Voice/   可选的专属语音
  <玩法名>MahjongVariant.cs            玩法注册入口
  Mahjong.Variants.<玩法名>.asmdef
```

通用契约位于 `Core/`、`Rules/Abstractions/`、`AI/Abstractions/` 和 `Variants/Framework/`。不要把某个玩法的判断写入通用 UI 或 `OfflineRoundSession`。

## 1. 实现规则

1. 创建实现 `IRuleConfiguration` 的配置快照。配置对象应在开局后保持不可变。
2. 创建实现 `IMahjongRuleSet` 的规则类。合法动作只能由 `GetLegalActions` 给出，状态变化只能通过 `ApplyAction` 完成。
3. 牌型、向听、听牌与计分算法都留在该玩法的 `Rules/` 中。
4. `RuleSetId` 必须稳定且全局唯一，建议格式为 `<地区>.<规则>.v1`。修改不兼容语义时递增版本。

规则代码不能引用 `UnityEngine`，这样才能在 .NET 测试中独立验证。

## 2. 实现 AI

AI 实现 `IMahjongAgent`，只使用 `AgentObservation` 和规则模块给出的合法动作。不要读取其他玩家的隐藏手牌或直接修改 `RoundState`。

三档难度通过 `AgentDifficulty` 传入。玩法注册时可以为每位电脑玩家创建独立 AI 实例：

```csharp
difficulty => new MyMahjongAgent(new MyAgentConfig(difficulty))
```

即使暂时只有一个基础 AI，也请保留这个工厂边界，后续才能在不改对局流程的情况下替换。

## 3. 注册玩法和设置

在 `<玩法名>MahjongVariant.cs` 中创建一个 `MahjongVariantDefinition`，注册以下内容：

- 唯一 ID、显示标题、短标题和菜单说明；
- 专属语音的 Resources 路径；
- 玩法设置项；
- 配置、规则和 AI 工厂；
- 可选的听牌计算函数。

设置使用 `RuleSettingDefinition` 声明。每项都需要稳定的 key、中文标题、选项文字和默认选项。设置页会自动读取注册内容并持久化，不要再向 `AccessibilitySettings` 增加某个玩法专属字段。

```csharp
new RuleSettingDefinition("allow_chi", "允许吃牌", new[] { "关闭", "开启" }, 1)
```

配置工厂把 `MahjongRuleSettings` 转为你的强类型配置。不要让规则在牌局进行中读取 `PlayerPrefs`。

最后在 `Assets/Mahjong/Variants/BuiltInMahjongVariants.cs` 的 `RegisterAll()` 中调用你的 `Register()`。注册操作必须可以重复调用；`MahjongVariantRegistry` 会拒绝 ID 冲突。

四川玩法的完整示例见 `Assets/Mahjong/Variants/Sichuan/SichuanMahjongVariant.cs`。

## 4. 添加语音

专属语音放在：

```text
Assets/Mahjong/Variants/<玩法名>/Resources/Mahjong/<玩法名>/Voice/
```

并把注册项的 `VoiceResourceRoot` 设置为 `Mahjong/<玩法名>/Voice`。缺少某个文件时会自动使用 `Mahjong/Default/Voice`，因此可以只覆盖方言或玩法特有的部分。

当前文件名约定如下：

- 报牌：`female_1wan.wav` 到 `female_9wan.wav`，`tong` 和 `tiao` 同理；男声前缀为 `male_`。
- 动作：`female_peng.wav`、`female_gang.wav`、`female_hu.wav`、`female_zimo.wav`，男声同理。

新增语音必须说明来源和许可证，并在需要时更新 `THIRD_PARTY_NOTICES.md`。不要提交来源不明或无分发权限的素材。

## 5. 测试与提交检查

至少覆盖以下内容：

- 相同随机种子产生相同开局；
- 所有阶段只接受合法动作，牌张守恒；
- 胡牌、计分、流局和多人响应的关键边界；
- AI 返回的动作始终在合法动作列表中，且不读取隐藏信息；
- 注册设置能正确生成配置，玩法标题和 ID 正确。

在项目根目录运行：

```powershell
dotnet run --project .\CoreTests\Mahjong.Core.Tests.csproj -c Release
dotnet build .\CoreTests\AssemblyBuild\Mahjong.GameFlow.csproj -c Release
dotnet build .\CoreTests\AssemblyBuild\Mahjong.Variants.<玩法名>.csproj -c Release
```

还应在 Unity `6000.5.6f1` 中进入 Play Mode，检查玩法切换、设置保存、标题、完整一局和语音回退。PR 描述中请列出已验证的规则范围、仍未实现的规则，以及音频/图片的许可证。
