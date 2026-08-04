# 麻将框架

一个使用 Unity 6 开发的可扩展离线麻将框架。玩法可以独立注册规则、AI、细分设置和专属语音；当前内置四川麻将，支持换三张、定缺、血战到底、完整结算和可解释的 AI 决策。

![游戏牌桌](ui-dense-release.png)

## 主要功能

- 1 名玩家与 3 名 AI 的完整单机对局
- 换三张、定缺、摸牌、出牌、碰、杠、胡、过和多人响应裁决
- 血战到底、一炮多响、即时杠分、查花猪和查大叫
- 标准胡、七对子、龙七对及基于胡牌分解的番型计算
- 简单、中等、困难三档可解释规则型 AI
- 手牌、牌河、副露、行动日志、结算明细和安全区自适应 UI
- 界面、声音、规则、AI 与日志设置，全部保存在本地
- 在设置中切换已注册玩法，菜单标题和规则项自动跟随变化
- 玩法专属语音缺失时逐文件回退到默认普通话语音
- 不读取隐藏信息的 AI 观察模型，以及可复现的带种子随机源

## 环境要求

- Unity `6000.5.6f1`（建议使用完全相同版本）
- .NET 8 SDK（仅运行独立核心测试时需要）
- Windows、macOS 或 Linux 上可用的 Unity Hub

## 开始运行

1. 克隆仓库：

   ```bash
   git clone <你的仓库地址>
   ```

2. 在 Unity Hub 中选择“添加磁盘中的项目”，打开仓库根目录。
3. 等待 Unity 恢复 Packages 并完成首次资源导入。
4. 打开 `Assets/Scenes/Main.unity`，点击 Play。

首次打开时 Unity 会重新生成 `Library/`、`Temp/` 和解决方案文件，这是正常现象。

## 自动验证

在仓库根目录运行：

```powershell
dotnet run --project .\CoreTests\Mahjong.Core.Tests.csproj -c Release
dotnet build .\CoreTests\AssemblyBuild\Mahjong.GameFlow.csproj -c Release
dotnet build .\CoreTests\AssemblyBuild\Mahjong.Variants.Sichuan.csproj -c Release
```

第一条命令运行规则、AI、注册机制、完整离线会话和牌数守恒测试；后两条按 Unity 相同的程序集边界编译 `netstandard2.1` 框架与四川玩法模块。

## 项目结构

```text
Assets/
  Mahjong/
    AI/                 AI 契约
    Core/               领域模型、状态、动作、事件与随机源
    GameFlow/           离线单局编排
    Infrastructure/     本地设置与持久化
    Presentation/       Unity UI 与交互表现
    Rules/              规则契约
    Variants/           玩法注册框架及各玩法的规则、AI、语音
  Scenes/               Unity 场景
CoreTests/              不依赖 Unity 的核心测试与编译边界验证
Packages/               Unity Package Manager 清单与锁文件
ProjectSettings/        可共享的 Unity 项目设置
```

算法与对局编排程序集不引用 `UnityEngine`。AI 只对规则模块给出的合法动作评分；UI 只提交 `PlayerAction` 并消费领域事件，不重复实现合法性判断。新增玩法的方法见 [`Contribute.md`](Contribute.md)。

## 当前规则参数

四川规则差异集中在 `Variants/Sichuan/Rules/SichuanRuleConfig` 中，并由 `SichuanMahjongVariant` 注册到系统设置。目前默认启用换三张和定缺，并采用自摸加底、8 番封顶、花猪每名非花猪收 16 分、查大叫按最高可能番、龙七对四张牌计根。一炮多响后从放炮者下一名仍在牌局中的玩家继续。抢杠胡与最后四张强制胡暂未启用。

## Android 签名

仓库不包含签名密钥、口令或本机路径。需要发布 Android 版本时，请在 Unity 的 Player Settings 中创建或选择你自己的 keystore；不要提交 `*.keystore`、`*.jks` 或任何口令文件。

## 第三方素材

源代码采用 GPL-3.0 许可。仓库内的第三方图片、音频和麻将牌矢量素材仍遵循各自原始许可与署名要求，详情见 [`THIRD_PARTY_NOTICES.md`](THIRD_PARTY_NOTICES.md)。发布游戏构建前，请确认你对所有自行加入或从旧项目复用的素材拥有分发权。

## 许可证

除另有声明的第三方内容外，本项目依据 [GNU General Public License v3.0](LICENSE) 发布。
