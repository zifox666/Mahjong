using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Mahjong.AI;
using Mahjong.Core.Domain;
using Mahjong.GameFlow;
using Mahjong.Infrastructure.Save;
using Mahjong.Variants;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Mahjong.Presentation.UI
{
    /// <summary>Runtime-built offline table. Every gameplay control comes from legal rule actions.</summary>
    public sealed class MahjongUiBootstrap : MonoBehaviour
    {
        private static readonly Color Ink = Hex("#F7F2DE");
        private static readonly Color Muted = Hex("#C8D7CE");
        private static readonly Color Gold = Hex("#F4C95D");
        private static readonly Color Jade = Hex("#20A878");
        private static readonly Color DeepJade = Hex("#063D2C");
        private static readonly Color Red = Hex("#D95852");
        private static readonly Color Blue = Hex("#3284C7");
        private static readonly Color Panel = new Color(.015f, .12f, .085f, .95f);
        private static readonly Seat HumanSeat = Seat.South;
        private static readonly string[] WindowModeNames = { "窗口化", "无边框全屏", "独占全屏" };
        private static readonly string[] ResolutionNames = { "1280 × 720", "1600 × 900", "1920 × 1080", "2560 × 1440" };
        private static readonly string[] SizeNames = { "标准", "大号", "特大号" };
        private static readonly string[] SpeedNames = { "慢", "标准", "快" };
        private static readonly string[] AiPaceNames = { "慢", "标准", "快" };
        private static readonly string[] AiDiscardNames = { "快 · 2 秒", "中 · 4 秒", "慢 · 6 秒" };
        private static readonly string[] AiDifficultyNames = { "休闲", "标准", "高手" };

        private AccessibilitySettings settings;
        private Font font;
        private RectTransform safeRoot;
        private RectTransform screenRoot;
        private MahjongAudioController audio;
        private Sprite tileBackgroundSprite;
        private Sprite tileBackSprite;
        private readonly Dictionary<string, Sprite> sprites = new Dictionary<string, Sprite>();
        private readonly HashSet<int> exchangeSelection = new HashSet<int>();
        private readonly List<string> gameLog = new List<string>();
        private OfflineRoundSession session;
        private int selectedTileIndex = -1;
        private bool showingGame;
        private string settingsCategory = "界面";
        private Coroutine aiRoutine;
        private RectTransform aiDiscardPreview;
        private bool settlementVisible;
        private MahjongVariantDefinition CurrentVariant => MahjongVariantRegistry.GetOrDefault(settings?.MahjongVariantId);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void EnsureBootstrap()
        {
            if (FindAnyObjectByType<MahjongUiBootstrap>() != null) return;
            var host = new GameObject("Mahjong UI Bootstrap");
            DontDestroyOnLoad(host);
            host.AddComponent<MahjongUiBootstrap>();
        }

        private void Awake()
        {
            if (FindObjectsByType<MahjongUiBootstrap>().Length > 1)
            {
                Destroy(gameObject);
                return;
            }
            Application.targetFrameRate = 60;
            Screen.orientation = ScreenOrientation.LandscapeLeft;
            BuiltInMahjongVariants.RegisterAll();
            settings = AccessibilitySettings.Load();
            settings.ApplyDisplaySettings();
            font = Font.CreateDynamicFontFromOSFont(
                new[] { "Microsoft YaHei UI", "Microsoft YaHei", "PingFang SC", "Noto Sans CJK SC", "Arial" }, 32);
            audio = gameObject.AddComponent<MahjongAudioController>();
            audio.Initialize(settings.Volume / 100f, settings.EnableVoice, HumanSeat, CurrentVariant.VoiceResourceRoot);
            BuildCanvas();
            ShowMainMenu();
            StartCoroutine(CaptureScreenshotFromCommandLine());
        }

        private IEnumerator CaptureScreenshotFromCommandLine()
        {
            string[] args = Environment.GetCommandLineArgs();
            int index = Array.IndexOf(args, "-uiScreenshot");
            if (index < 0 || index + 1 >= args.Length) yield break;
            int buttonSizeIndex = Array.IndexOf(args, "-uiButtonSize");
            if (buttonSizeIndex >= 0 && buttonSizeIndex + 1 < args.Length &&
                int.TryParse(args[buttonSizeIndex + 1], out int buttonSize))
                settings.ButtonSize = Mathf.Clamp(buttonSize, 0, 2);
            int screenIndex = Array.IndexOf(args, "-uiScreen");
            if (screenIndex >= 0 && screenIndex + 1 < args.Length)
            {
                if (args[screenIndex + 1] == "table") StartNewGame(20260804L);
                else if (args[screenIndex + 1] == "table-flow")
                {
                    StartNewGame(20260804L);
                    PrepareTableScreenshotState(15);
                }
                else if (args[screenIndex + 1] == "table-dense")
                {
                    StartNewGame(20260804L);
                    PrepareTableScreenshotState(36);
                }
                else if (args[screenIndex + 1] == "settlement")
                {
                    StartNewGame(20260804L);
                    PrepareTableScreenshotState(200);
                    if (session.IsFinished) ShowSettlement();
                }
                else if (args[screenIndex + 1] == "action-preview")
                {
                    StartNewGame(20260804L);
                    PrepareTableScreenshotState(15);
                    ShowActionPreview(Seat.West, PlayerAction.ForTile(Seat.West, ActionKind.Peng, new Tile(Suit.Dots, 5)));
                }
                else if (args[screenIndex + 1] == "settings") ShowSettingsCategory("界面");
            }
            yield return null;
            yield return new WaitForEndOfFrame();
            yield return new WaitForSecondsRealtime(.8f);
            ScreenCapture.CaptureScreenshot(args[index + 1]);
            yield return new WaitForSecondsRealtime(1.5f);
            Application.Quit();
        }

        private void BuildCanvas()
        {
            if (FindAnyObjectByType<EventSystem>() == null)
            {
                var eventSystem = new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
                DontDestroyOnLoad(eventSystem);
            }
            var canvasGo = new GameObject("Mahjong UI", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 50;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = .5f;
            safeRoot = CreateRect("Safe Area", canvasGo.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            safeRoot.gameObject.AddComponent<SafeAreaFitter>();
            screenRoot = CreateRect("Screen", safeRoot, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        }

        private void ShowMainMenu()
        {
            StopAi();
            showingGame = false;
            session = null;
            Clear(screenRoot);
            CreateBackground(screenRoot);
            CreatePanel("Shade", screenRoot, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
                new Color(0, .045f, .028f, .58f));
            MahjongVariantDefinition variant = CurrentVariant;
            CreateText("Brand", screenRoot, variant.ShortName, 30, FontStyle.Bold, Ink,
                new Vector2(0, 1), new Vector2(0, 1), new Vector2(267, -72), new Vector2(430, 56), TextAnchor.MiddleLeft);
            CreateButton("Settings", screenRoot, "设置", 24, new Vector2(1, 1), new Vector2(-154, -70),
                new Vector2(220, 64), DeepJade, ShowSettings, false);

            RectTransform card = CreatePanel("Menu Card", screenRoot, new Vector2(.5f, .5f), new Vector2(.5f, .5f),
                new Vector2(-385, -390), new Vector2(385, 390), Panel);
            AddOutline(card.gameObject, new Color(.94f, .78f, .35f, .35f), 2);
            CreateText("Eyebrow", card, variant.Description, 25, FontStyle.Bold, Gold,
                new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, -74), new Vector2(650, 46), TextAnchor.MiddleCenter);
            CreateText("Title", card, variant.DisplayName, 72, FontStyle.Bold, Ink,
                new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, -152), new Vector2(650, 92), TextAnchor.MiddleCenter);
            RuleSettingDefinition[] menuSettings = variant.RuleSettings.Take(3).ToArray();
            for (int i = 0; i < menuSettings.Length; i++)
            {
                RuleSettingDefinition ruleSetting = menuSettings[i];
                int selected = settings.GetRuleOption(variant, ruleSetting);
                string label = ruleSetting.Options.Count == 2 && ruleSetting.Options[0] == "关闭"
                    ? ruleSetting.DisplayName
                    : ruleSetting.DisplayName + " · " + ruleSetting.Options[selected];
                bool enabled = ruleSetting.Options.Count != 2 || ruleSetting.Options[0] != "关闭" || selected != 0;
                CreateRulePill(card, label, enabled, (i - (menuSettings.Length - 1) / 2f) * 186);
            }
            CreateButton("Start", card, "开始", 35, new Vector2(.5f, .5f), new Vector2(0, -62),
                new Vector2(570, 98), Jade, () => StartNewGame(), true);
            CreateButton("Settings2", card, "设置", 27, new Vector2(.5f, .5f), new Vector2(0, -182),
                new Vector2(570, 78), Hex("#31594B"), ShowSettings, false);
        }

        private void StartNewGame(long? fixedSeed = null)
        {
            StopAi();
            showingGame = true;
            settlementVisible = false;
            selectedTileIndex = -1;
            exchangeSelection.Clear();
            gameLog.Clear();
            long seed = fixedSeed ?? DateTime.UtcNow.Ticks;
            MahjongVariantDefinition variant = CurrentVariant;
            var config = variant.CreateConfiguration(settings.GetRuleSettings(variant));
            session = new OfflineRoundSession(variant, config, CurrentDifficulty(), HumanSeat, seed,
                new[] { 1000, 1000, 1000, 1000 });
            audio.SetVariantVoiceRoot(variant.VoiceResourceRoot);
            audio.BeginRound();
            AddLog("牌局开始，随机种子 " + seed);
            AddLog("随机庄家：" + SeatName(session.State.Dealer));
            AddLog("已完成发牌，" + SeatShortName(session.State.Dealer) + "家十四张，其余十三张");
            BuildGameTable();
            aiRoutine = StartCoroutine(AdvanceAiLoop());
        }

        private void PrepareTableScreenshotState(int targetDiscardCount)
        {
            StopAi();
            int guard = 0;
            while (!session.IsFinished && guard++ < 160 && session.State.Players.Sum(player => player.Discards.Count) < targetDiscardCount)
            {
                RoundFlowStep step;
                if (session.HumanNeedsInput)
                {
                    IReadOnlyList<PlayerAction> legal = session.HumanLegalActions;
                    PlayerAction action = legal.FirstOrDefault(candidate => candidate.Kind == ActionKind.ExchangeThree) ??
                        legal.FirstOrDefault(candidate => candidate.Kind == ActionKind.SelectMissingSuit) ??
                        legal.FirstOrDefault(candidate => candidate.Kind == ActionKind.Discard) ??
                        legal.FirstOrDefault(candidate => candidate.Kind == ActionKind.Pass) ?? legal.FirstOrDefault();
                    if (action == null) break;
                    step = session.ApplyHumanAction(action);
                }
                else if (!session.TryAdvanceOneAi(out step)) break;
                HandleFlowStep(step);
            }
            selectedTileIndex = -1;
            exchangeSelection.Clear();
            BuildGameTable();
        }

        private void BuildGameTable()
        {
            if (session == null) return;
            RoundState state = session.State;
            Clear(screenRoot);
            CreateBackground(screenRoot);
            CreatePanel("Table Tint", screenRoot, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
                new Color(0, .08f, .06f, .14f));
            RectTransform playArea = CreatePanel("Play Area", screenRoot, new Vector2(.5f, .52f), new Vector2(.5f, .52f),
                new Vector2(-565, -392), new Vector2(565, 392), new Color(0, .035f, .025f, .10f));
            AddOutline(playArea.gameObject, new Color(.72f, .63f, .35f, .18f), 2);

            RectTransform top = CreatePanel("Top Bar", screenRoot, new Vector2(0, 1), new Vector2(1, 1),
                new Vector2(0, -70), Vector2.zero, new Color(.015f, .10f, .07f, .86f));
            CreateLiveWinSummary(top);
            CreateButton("Log", top, "日志", 19, new Vector2(1, .5f), new Vector2(-310, 0), new Vector2(92, 46),
                Hex("#31594B"), ShowGameLog, false);
            CreateButton("Exit", top, "退出", 19, new Vector2(1, .5f), new Vector2(-205, 0), new Vector2(92, 46),
                Hex("#52635D"), ShowExitPrompt, false);
            CreateButton("Settings", top, "设置", 19, new Vector2(1, .5f), new Vector2(-88, 0), new Vector2(118, 46),
                DeepJade, ShowSettings, false);

            CreatePlayerCard(Seat.North, new Vector2(.5f, 1), new Vector2(800, -145));
            CreatePlayerCard(Seat.West, new Vector2(0, .52f), new Vector2(104, 0));
            CreatePlayerCard(Seat.East, new Vector2(1, .52f), new Vector2(-104, 0));
            CreatePlayerCard(Seat.South, new Vector2(0, 0), new Vector2(230, 108));
            if (session.IsFinished)
            {
                CreateFinalHand(Seat.North);
                CreateFinalHand(Seat.West);
                CreateFinalHand(Seat.East);
                CreateFinalHand(Seat.South);
            }
            else
            {
                CreateOpponentHandLine(Seat.North);
                CreateOpponentHandLine(Seat.West);
                CreateOpponentHandLine(Seat.East);
            }

            CreateDiscardPile(Seat.North, state.Player(Seat.North).Discards);
            CreateDiscardPile(Seat.West, state.Player(Seat.West).Discards);
            CreateDiscardPile(Seat.East, state.Player(Seat.East).Discards);
            CreateDiscardPile(Seat.South, state.Player(Seat.South).Discards);
            float centerHalfSize = Mathf.Lerp(110, 92, LargeTileLayoutFactor());
            RectTransform center = CreatePanel("Round Center", screenRoot, new Vector2(.5f, .52f), new Vector2(.5f, .52f),
                new Vector2(-centerHalfSize, -centerHalfSize), new Vector2(centerHalfSize, centerHalfSize),
                new Color(.015f, .10f, .085f, .97f));
            AddOutline(center.gameObject, new Color(.96f, .79f, .37f, .58f), 2);
            CreateText("Stage", center, StageText(), 17, FontStyle.Bold, Muted,
                new Vector2(0, 1), new Vector2(1, 1), new Vector2(8, -44), new Vector2(-8, -9), TextAnchor.MiddleCenter);
            Text remainingText = CreateText("Remaining", center, state.RemainingTileCount.ToString(), 46, FontStyle.Bold, Gold,
                new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(0, 17), new Vector2(190, 84), TextAnchor.MiddleCenter);
            // Android system fonts can have a taller line box than their Windows
            // equivalents. Truncating a single line whose line box does not fit
            // makes the whole counter disappear, so let this short value overflow.
            remainingText.verticalOverflow = VerticalWrapMode.Overflow;
            CreateText("Remaining Label", center, "余牌", 18, FontStyle.Bold, Ink,
                new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(0, -32), new Vector2(180, 30), TextAnchor.MiddleCenter);
            CreateText("Turn", center, TurnText(), 17, FontStyle.Normal, Muted,
                new Vector2(0, 0), new Vector2(1, 0), new Vector2(8, 10), new Vector2(-8, 47), TextAnchor.MiddleCenter);

            if (!session.IsFinished)
            {
                BuildActionButtons();
                BuildHand();
            }
        }

        private void BuildHand()
        {
            PlayerState player = session.State.Player(HumanSeat);
            float tileScale = TileUiScale();
            Vector2 slotSize = new Vector2(100, 146) * tileScale;
            RectTransform root = CreateRect("Your Hand", screenRoot, new Vector2(.5f, 0), new Vector2(.5f, 0),
                new Vector2(-720, 15), new Vector2(720, 15 + slotSize.y));
            var layout = root.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = -7 * tileScale;
            layout.childAlignment = TextAnchor.LowerCenter;
            layout.childControlWidth = false;
            layout.childControlHeight = false;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;
            IReadOnlyList<PlayerAction> legal = session.HumanLegalActions;
            bool exchange = session.State.Stage == RoundStage.ExchangeThreeSelecting && legal.Count > 0;
            HashSet<Tile> legalDiscards = new HashSet<Tile>(legal.Where(a => a.Kind == ActionKind.Discard).Select(a => a.Tiles[0]));
            List<int> displayIndices = Enumerable.Range(0, player.Hand.Count).ToList();
            int drawnIndex = -1;
            if (session.State.LastDrawnSeat == HumanSeat && session.State.LastDrawnTile.HasValue)
            {
                for (int i = player.Hand.Count - 1; i >= 0; i--)
                {
                    if (player.Hand[i] != session.State.LastDrawnTile.Value) continue;
                    drawnIndex = i;
                    displayIndices.Remove(i);
                    displayIndices.Add(i);
                    break;
                }
            }
            foreach (int handIndex in displayIndices)
            {
                int captured = handIndex;
                Tile tileValue = player.Hand[handIndex];
                bool selected = exchange ? exchangeSelection.Contains(handIndex) : selectedTileIndex == handIndex;
                bool enabled = exchange ? CanToggleExchange(handIndex) : legalDiscards.Contains(tileValue);
                if (handIndex == drawnIndex) CreateLayoutSpacer(root, 20 * tileScale, 1);
                RectTransform slot = CreateRect("Tile Slot " + handIndex, root, Vector2.zero, Vector2.zero, Vector2.zero, slotSize);
                var element = slot.gameObject.AddComponent<LayoutElement>();
                element.preferredWidth = slotSize.x;
                element.preferredHeight = slotSize.y;
                RectTransform tile = CreateRect("Tile", slot, Vector2.zero, Vector2.one,
                    new Vector2(2, selected ? 20 : 3), new Vector2(-2, selected ? 14 : -3));
                Image image = CreateTileVisual(tile, tileValue,
                    enabled || selected ? Color.white : new Color(.67f, .72f, .69f, .72f));
                if (enabled)
                {
                    var button = tile.gameObject.AddComponent<Button>();
                    button.targetGraphic = image;
                    button.onClick.AddListener(() => SelectHandTile(captured));
                }
                if (selected) AddOutline(tile.gameObject, Gold, 4);
                if (player.MissingSuit.HasValue && tileValue.Suit == player.MissingSuit.Value)
                    AddOutline(tile.gameObject, new Color(.9f, .28f, .25f, .7f), selected ? 5 : 2);
            }
            AppendMeldTiles(root, player, slotSize, 28 * tileScale, 8 * tileScale);
        }

        private void BuildActionButtons()
        {
            IReadOnlyList<PlayerAction> legal = session.HumanLegalActions;
            float handTop = 15 + 146 * TileUiScale();
            RectTransform row = CreateRect("Actions", screenRoot, new Vector2(.5f, 0), new Vector2(.5f, 0),
                new Vector2(-500, handTop + 9), new Vector2(500, handTop + 83));
            var layout = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = 13;
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.childControlWidth = false;
            layout.childControlHeight = false;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;
            if (legal.Count == 0) return;

            if (session.State.Stage == RoundStage.ExchangeThreeSelecting)
            {
                if (FindSelectedExchangeAction() != null)
                    CreateLayoutButton(row, "确认换三张", Jade, ConfirmExchange, 190);
                CreateLayoutButton(row, "推荐", Hex("#52635D"), SelectRecommendedExchange, 140);
                return;
            }
            if (session.State.Stage == RoundStage.DingQueSelecting)
            {
                foreach (PlayerAction action in legal.Where(a => a.Kind == ActionKind.SelectMissingSuit))
                {
                    PlayerAction captured = action;
                    CreateLayoutButton(row, "定缺 " + SuitName(action.Suit.Value), SuitColor(action.Suit.Value),
                        () => ApplyHumanAction(captured), 170);
                }
                return;
            }

            foreach (PlayerAction action in legal.Where(a => a.Kind != ActionKind.Discard))
            {
                PlayerAction captured = action;
                CreateLayoutButton(row, ActionLabel(action), ActionColor(action.Kind), () => ApplyHumanAction(captured),
                    action.Kind == ActionKind.ConcealedKong || action.Kind == ActionKind.AddedKong ? 175 : 140);
            }
            PlayerAction discard = SelectedDiscardAction();
            if (discard != null)
                CreateLayoutButton(row, "出牌", Hex("#E39934"), () => ApplyHumanAction(discard), 150);
        }

        private Button CreateLayoutButton(Transform parent, string label, Color color, Action action, float width)
        {
            Button button = CreateButton(label, parent, label, 27, Vector2.zero, Vector2.zero,
                new Vector2(width, 78), color, action, true);
            var element = button.gameObject.AddComponent<LayoutElement>();
            element.preferredWidth = width;
            element.preferredHeight = 78 * settings.ButtonScale;
            return button;
        }

        private static void CreateLayoutSpacer(Transform parent, float width, float height)
        {
            RectTransform spacer = CreateRect("Gap", parent, Vector2.zero, Vector2.zero, Vector2.zero, new Vector2(width, height));
            var element = spacer.gameObject.AddComponent<LayoutElement>();
            element.preferredWidth = width;
            element.preferredHeight = height;
        }

        private void SelectHandTile(int index)
        {
            PlayerState player = session.State.Player(HumanSeat);
            if (index < 0 || index >= player.Hand.Count) return;
            audio.PlayUiSelect();
            if (session.State.Stage == RoundStage.ExchangeThreeSelecting)
            {
                if (exchangeSelection.Contains(index)) exchangeSelection.Remove(index);
                else if (CanToggleExchange(index)) exchangeSelection.Add(index);
                BuildGameTable();
                if (exchangeSelection.Count < 3) ShowToast("换三张：请选择三张同花色手牌");
                return;
            }
            if (selectedTileIndex == index)
            {
                PlayerAction action = SelectedDiscardAction();
                if (action != null) ApplyHumanAction(action);
                return;
            }
            selectedTileIndex = selectedTileIndex == index ? -1 : index;
            if (!settings.ConfirmDiscard)
            {
                PlayerAction action = SelectedDiscardAction();
                if (action != null)
                {
                    ApplyHumanAction(action);
                    return;
                }
            }
            BuildGameTable();
        }

        private bool CanToggleExchange(int index)
        {
            PlayerState player = session.State.Player(HumanSeat);
            if (index < 0 || index >= player.Hand.Count) return false;
            if (exchangeSelection.Contains(index)) return true;
            if (exchangeSelection.Count >= 3) return false;
            return exchangeSelection.Count == 0 || player.Hand[exchangeSelection.First()].Suit == player.Hand[index].Suit;
        }

        private PlayerAction FindSelectedExchangeAction()
        {
            if (exchangeSelection.Count != 3) return null;
            Tile[] tiles = exchangeSelection.Select(i => session.State.Player(HumanSeat).Hand[i]).OrderBy(t => t).ToArray();
            return session.HumanLegalActions.FirstOrDefault(a => a.Kind == ActionKind.ExchangeThree && a.Tiles.SequenceEqual(tiles));
        }

        private void ConfirmExchange()
        {
            PlayerAction action = FindSelectedExchangeAction();
            if (action == null) { ShowToast("请选择三张同花色手牌"); return; }
            ApplyHumanAction(action);
        }

        private void SelectRecommendedExchange()
        {
            AgentDecision recommendation = session.RecommendForHuman();
            if (recommendation == null || recommendation.Action.Kind != ActionKind.ExchangeThree) return;
            exchangeSelection.Clear();
            var remaining = recommendation.Action.Tiles.ToList();
            IReadOnlyList<Tile> hand = session.State.Player(HumanSeat).Hand;
            for (int i = 0; i < hand.Count && remaining.Count > 0; i++)
            {
                int match = remaining.IndexOf(hand[i]);
                if (match < 0) continue;
                exchangeSelection.Add(i);
                remaining.RemoveAt(match);
            }
            BuildGameTable();
            ShowToast("已选中 AI 推荐的三张牌，可直接确认");
        }

        private PlayerAction SelectedDiscardAction()
        {
            IReadOnlyList<Tile> hand = session.State.Player(HumanSeat).Hand;
            if (selectedTileIndex < 0 || selectedTileIndex >= hand.Count) return null;
            Tile selected = hand[selectedTileIndex];
            return session.HumanLegalActions.FirstOrDefault(a => a.Kind == ActionKind.Discard && a.Tiles[0] == selected);
        }

        private Tile? SelectedHandTile()
        {
            if (session == null || session.State.Stage == RoundStage.ExchangeThreeSelecting) return null;
            IReadOnlyList<Tile> hand = session.State.Player(HumanSeat).Hand;
            return selectedTileIndex >= 0 && selectedTileIndex < hand.Count ? hand[selectedTileIndex] : (Tile?)null;
        }

        private void ApplyHumanAction(PlayerAction action)
        {
            try
            {
                RoundFlowStep step = session.ApplyHumanAction(action);
                HandleFlowStep(step);
                selectedTileIndex = -1;
                exchangeSelection.Clear();
                BuildGameTable();
                if (step.Action.Kind != ActionKind.Discard && ShouldShowActionPreview(step.Action))
                {
                    StopAi();
                    aiRoutine = StartCoroutine(CompleteHumanActionPreview(step));
                    return;
                }
                if (session.IsFinished) { ShowSettlement(); return; }
                StopAi();
                aiRoutine = StartCoroutine(AdvanceAiLoop());
            }
            catch (Exception exception)
            {
                AddLog("操作失败：" + exception.Message);
                ShowToast("该操作已失效，请重新选择");
                BuildGameTable();
            }
        }

        private IEnumerator AdvanceAiLoop()
        {
            while (session != null && !session.IsFinished)
            {
                if (session.HumanNeedsInput) { aiRoutine = null; yield break; }
                yield return new WaitForSecondsRealtime(AiThinkDelay());
                if (session == null || session.HumanNeedsInput) { aiRoutine = null; yield break; }
                if (!session.TryAdvanceOneAi(out RoundFlowStep step))
                {
                    AddLog("流程暂停：当前状态没有可执行动作");
                    aiRoutine = null;
                    yield break;
                }
                HandleFlowStep(step);
                BuildGameTable();
                if (step.Seat != HumanSeat && ShouldShowActionPreview(step.Action))
                {
                    ShowActionPreview(step.Seat, step.Action);
                    yield return new WaitForSecondsRealtime(AiDiscardDisplayDuration());
                    HideAiDiscardPreview();
                }
                yield return new WaitForSecondsRealtime(AiActionDelay());
            }
            aiRoutine = null;
            if (session != null && session.IsFinished)
            {
                BuildGameTable();
                yield return new WaitForSecondsRealtime(.45f);
                ShowSettlement();
            }
        }

        private IEnumerator CompleteHumanActionPreview(RoundFlowStep step)
        {
            ShowActionPreview(step.Seat, step.Action);
            yield return new WaitForSecondsRealtime(AiDiscardDisplayDuration());
            HideAiDiscardPreview();
            aiRoutine = null;
            if (session == null) yield break;
            if (session.IsFinished)
            {
                BuildGameTable();
                yield return new WaitForSecondsRealtime(.45f);
                ShowSettlement();
                yield break;
            }
            aiRoutine = StartCoroutine(AdvanceAiLoop());
        }

        private void HandleFlowStep(RoundFlowStep step)
        {
            AddLog(SeatName(step.Seat) + "：" + ActionDescription(step.Action));
            if (settings.DetailedAiLog && step.Decision != null)
                AddLog("AI分析：" + step.Decision.Explanation);
            foreach (DomainEvent domainEvent in step.Events)
            {
                if (domainEvent.Kind == DomainEventKind.ScoreTransferred && domainEvent.Transfer != null)
                    AddLog(TransferText(domainEvent.Transfer));
                else if (domainEvent.Kind == DomainEventKind.TilesExchanged && domainEvent.Seat == HumanSeat)
                    AddLog("你收到换入牌：" + string.Join("、", domainEvent.Tiles.Select(TileName)));
                else if (domainEvent.Kind == DomainEventKind.WinDeclared && domainEvent.Seat.HasValue && !session.IsFinished)
                {
                    PlayerState winner = session.State.Player(domainEvent.Seat.Value);
                    string message = SeatName(domainEvent.Seat.Value) + " · " + WinDescription(winner, true) + "，牌局继续";
                    AddLog(message);
                    ShowToast(message);
                }
            }
            audio.PlayStep(step);
        }

        private static bool ShouldShowActionPreview(PlayerAction action) => action.Kind == ActionKind.Discard ||
            action.Kind == ActionKind.Peng || action.Kind == ActionKind.ExposedKong ||
            action.Kind == ActionKind.ConcealedKong || action.Kind == ActionKind.AddedKong || action.Kind == ActionKind.Win;

        private void ShowActionPreview(Seat seat, PlayerAction action)
        {
            HideAiDiscardPreview();
            Vector2 anchor = seat == Seat.North ? new Vector2(.5f, .74f) :
                seat == Seat.West ? new Vector2(.24f, .56f) : seat == Seat.East ? new Vector2(.76f, .56f) : new Vector2(.5f, .30f);
            float scale = Mathf.Clamp(TileUiScale(), .82f, 1.22f);
            aiDiscardPreview = CreatePanel("AI Discard Preview", safeRoot, anchor, anchor,
                new Vector2(-104, -132) * scale, new Vector2(104, 132) * scale, new Color(.01f, .08f, .055f, .94f));
            aiDiscardPreview.SetAsLastSibling();
            AddOutline(aiDiscardPreview.gameObject, ActionColor(action.Kind), 5);
            Tile? tileValue = action.Tiles.Count > 0 ? action.Tiles[0] : session.State.Player(seat).WinningTile;
            if (tileValue.HasValue)
            {
                RectTransform tile = CreateRect("Tile", aiDiscardPreview, new Vector2(.5f, 1), new Vector2(.5f, 1),
                    new Vector2(-64, -187) * scale, new Vector2(64, -11) * scale);
                CreateTileVisual(tile, tileValue.Value, Color.white);
            }
            string actionText = PreviewActionName(action.Kind);
            Text actionLabel = CreateText("Action", aiDiscardPreview, actionText, action.Kind == ActionKind.Discard ? 24 : 40,
                FontStyle.Bold, ActionColor(action.Kind), new Vector2(0, 0), new Vector2(1, 0),
                new Vector2(7, 45), new Vector2(-7, 104), TextAnchor.MiddleCenter);
            actionLabel.verticalOverflow = VerticalWrapMode.Overflow;
            string detail = SeatShortName(seat) + "家 · " + actionText +
                (tileValue.HasValue ? " " + TileName(tileValue.Value) : string.Empty);
            CreateText("Caption", aiDiscardPreview, detail, 18, FontStyle.Bold, Ink,
                new Vector2(0, 0), new Vector2(1, 0), new Vector2(7, 7), new Vector2(-7, 43), TextAnchor.MiddleCenter);
        }

        private void HideAiDiscardPreview()
        {
            if (aiDiscardPreview == null) return;
            Destroy(aiDiscardPreview.gameObject);
            aiDiscardPreview = null;
        }

        private void AddLog(string message)
        {
            if (!settings.EnableGameLog) return;
            gameLog.Add((gameLog.Count + 1).ToString("00") + "  " + message);
            if (gameLog.Count > 120) gameLog.RemoveAt(0);
        }

        private void ShowGameLog()
        {
            StopAi();
            RectTransform modal = CreateModal("牌局日志", "牌局日志", settings.EnableGameLog ? "最近的行动与结算记录" : "日志记录已在设置中关闭", 980, 770);
            string content = gameLog.Count == 0 ? "暂无记录" : string.Join("\n", gameLog.Skip(Math.Max(0, gameLog.Count - 15)));
            CreateText("Content", modal, content, 20, FontStyle.Normal, Ink,
                new Vector2(0, 0), new Vector2(1, 1), new Vector2(55, 105), new Vector2(-55, -185), TextAnchor.UpperLeft);
            CreateButton("Close", modal, "返回牌桌", 25, new Vector2(.5f, 0), new Vector2(0, 54), new Vector2(260, 68), Jade,
                () => { Destroy(modal.parent.gameObject); ResumeFlow(); }, true);
        }

        private void ShowSettlement()
        {
            if (session == null || !session.IsFinished) return;
            HideAiDiscardPreview();
            if (settlementVisible) return;
            settlementVisible = true;
            string title = session.State.EndedByWallExhaustion ? "牌墙已摸完" : "本局结算";
            RectTransform bar = CreatePanel("Settlement Bar", screenRoot, new Vector2(0, 1), new Vector2(1, 1),
                new Vector2(0, -116), Vector2.zero, new Color(.015f, .10f, .075f, .98f));
            bar.SetAsLastSibling();
            AddOutline(bar.gameObject, new Color(.95f, .79f, .37f, .55f), 2);
            CreateText("Title", bar, title, 25, FontStyle.Bold, Gold,
                new Vector2(0, 0), new Vector2(0, 1), new Vector2(25, 0), new Vector2(270, 0), TextAnchor.MiddleLeft);
            Seat[] seats = { Seat.East, Seat.North, Seat.West, Seat.South };
            for (int i = 0; i < seats.Length; i++)
            {
                PlayerState player = session.State.Player(seats[i]);
                string result = SeatName(seats[i]) + ScoreDelta(player.RoundScore) + "\n" +
                                (player.HasWon ? WinDescription(player, true) : "未胡");
                CreateText("Result " + seats[i], bar, result, 15, FontStyle.Bold,
                    player.HasWon ? Gold : player.RoundScore < 0 ? Red : player.RoundScore > 0 ? Gold : Muted,
                    new Vector2(0, 0), new Vector2(0, 1), new Vector2(270 + i * 405, 8), new Vector2(665 + i * 405, -8),
                    TextAnchor.MiddleCenter);
            }
            RectTransform actions = CreateRect("Settlement Actions", screenRoot, new Vector2(.5f, 0), new Vector2(.5f, 0),
                new Vector2(-185, 159), new Vector2(185, 217));
            actions.SetAsLastSibling();
            CreateButton("Again", actions, "再来一局", 20, new Vector2(.5f, .5f), new Vector2(-90, 0), new Vector2(165, 52), Jade,
                () => StartNewGame(), true);
            CreateButton("Menu", actions, "返回首页", 19, new Vector2(.5f, .5f), new Vector2(90, 0), new Vector2(165, 52), Hex("#52635D"),
                ShowMainMenu, false);
        }

        private void ShowSettings() => ShowSettingsCategory(settingsCategory);

        private void ShowSettingsCategory(string category)
        {
            StopAi();
            if (category == "牌局规则") category = "玩法";
            settingsCategory = category;
            RectTransform overlay = CreatePanel("Settings Overlay", safeRoot, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
                new Color(0, 0, 0, .76f));
            overlay.SetAsLastSibling();
            RectTransform card = CreatePanel("Settings Card", overlay, new Vector2(.5f, .5f), new Vector2(.5f, .5f),
                new Vector2(-590, -440), new Vector2(590, 440), Panel);
            AddOutline(card.gameObject, new Color(.94f, .78f, .35f, .45f), 2);
            CreateText("Title", card, "设置", 44, FontStyle.Bold, Ink,
                new Vector2(0, 1), new Vector2(1, 1), new Vector2(38, -90), new Vector2(-38, -25), TextAnchor.MiddleLeft);
            CreateText("Subtitle", card, "显示与玩法配置会保存在本机", 19, FontStyle.Normal, Muted,
                new Vector2(0, 1), new Vector2(1, 1), new Vector2(40, -120), new Vector2(-40, -84), TextAnchor.MiddleLeft);
            CreateButton("Close", card, "×", 34, new Vector2(1, 1), new Vector2(-50, -53), new Vector2(56, 56),
                Hex("#31594B"), () => { Destroy(overlay.gameObject); ResumeFlow(); }, false);

            RectTransform tabs = CreateRect("Settings Tabs", card, new Vector2(0, 1), new Vector2(1, 1),
                new Vector2(36, -204), new Vector2(-36, -128));
            string[] categories = { "界面", "声音", "玩法", "AI", "日志" };
            for (int i = 0; i < categories.Length; i++)
            {
                string captured = categories[i];
                float x = (i - 2) * 210;
                Button tab = CreateButton(captured + " Tab", tabs, captured, 22, new Vector2(.5f, .5f), new Vector2(x, 0),
                    new Vector2(190, 58), captured == category ? Hex("#247F5D") : Hex("#183C31"),
                    () => { Destroy(overlay.gameObject); ShowSettingsCategory(captured); }, captured == category);
                if (captured == category)
                    CreatePanel("Selected", tab.transform, new Vector2(0, 0), new Vector2(1, 0),
                        new Vector2(8, 0), new Vector2(-8, 4), Gold);
            }
            RectTransform content = CreateRect("Settings Content", card, new Vector2(0, 0), new Vector2(1, 1),
                new Vector2(45, 118), new Vector2(-45, -220));
            BuildSettingsContent(content, overlay, category);
            CreateButton("Reset", card, "恢复推荐设置", 23, new Vector2(.5f, 0), new Vector2(-165, 54), new Vector2(270, 68),
                Hex("#52635D"), () => { settings.ResetRecommended(); RefreshSettings(overlay); }, false);
            CreateButton("Save", card, "保存并返回", 25, new Vector2(.5f, 0), new Vector2(165, 54), new Vector2(270, 68), Jade,
                () => SaveSettingsAndClose(overlay), true);
        }

        private void BuildSettingsContent(Transform content, RectTransform overlay, string category)
        {
            switch (category)
            {
                case "声音":
                    string[] volumes = { "静音", "20%", "40%", "60%", "80%", "100%" };
                    CreateDropdownSettingRow(content, overlay, "游戏音量", volumes, Mathf.Clamp(settings.Volume / 20, 0, 5),
                        value => settings.Volume = value * 20, 0);
                    CreateToggleSettingRow(content, overlay, "角色语音", settings.EnableVoice,
                        () => settings.EnableVoice = !settings.EnableVoice, 1);
                    break;
                case "玩法":
                    MahjongVariantDefinition variant = CurrentVariant;
                    MahjongVariantDefinition[] variants = MahjongVariantRegistry.All.ToArray();
                    int selectedVariant = Array.FindIndex(variants, item => item.Id == variant.Id);
                    CreateDropdownSettingRow(content, overlay, "麻将玩法", variants.Select(item => item.DisplayName).ToArray(),
                        Mathf.Max(0, selectedVariant), value => settings.MahjongVariantId = variants[value].Id, 0);
                    for (int i = 0; i < variant.RuleSettings.Count; i++)
                    {
                        RuleSettingDefinition ruleSetting = variant.RuleSettings[i];
                        CreateDropdownSettingRow(content, overlay, ruleSetting.DisplayName, ruleSetting.Options,
                            settings.GetRuleOption(variant, ruleSetting),
                            value => settings.SetRuleOption(variant, ruleSetting, value), i + 1);
                    }
                    break;
                case "AI":
                    CreateDropdownSettingRow(content, overlay, "行动节奏", AiPaceNames, settings.AiPace,
                        value => settings.AiPace = value, 0);
                    CreateDropdownSettingRow(content, overlay, "出牌展示时间", AiDiscardNames, settings.AiDiscardDisplaySpeed,
                        value => settings.AiDiscardDisplaySpeed = value, 1);
                    CreateDropdownSettingRow(content, overlay, "决策难度", AiDifficultyNames, settings.AiDifficulty,
                        value => settings.AiDifficulty = value, 2);
                    break;
                case "日志":
                    CreateToggleSettingRow(content, overlay, "记录牌局日志", settings.EnableGameLog,
                        () => settings.EnableGameLog = !settings.EnableGameLog, 0);
                    CreateToggleSettingRow(content, overlay, "记录 AI 分析", settings.DetailedAiLog,
                        () => settings.DetailedAiLog = !settings.DetailedAiLog, 1);
                    break;
                default:
                    int row = 0;
#if UNITY_STANDALONE_WIN || UNITY_EDITOR
                    CreateDropdownSettingRow(content, overlay, "窗口模式", WindowModeNames, settings.WindowMode,
                        value => settings.WindowMode = value, row++);
                    CreateDropdownSettingRow(content, overlay, "窗口分辨率", ResolutionNames, settings.WindowResolution,
                        value => settings.WindowResolution = value, row++);
#endif
                    CreateDropdownSettingRow(content, overlay, "字体大小", SizeNames, settings.FontSize,
                        value => settings.FontSize = value, row++);
                    CreateDropdownSettingRow(content, overlay, "按钮与牌面大小", SizeNames, settings.ButtonSize,
                        value => settings.ButtonSize = value, row++);
                    CreateDropdownSettingRow(content, overlay, "动画速度", SpeedNames, settings.AnimationSpeed,
                        value => settings.AnimationSpeed = value, row++);
                    CreateToggleSettingRow(content, overlay, "出牌前再次确认", settings.ConfirmDiscard,
                        () => settings.ConfirmDiscard = !settings.ConfirmDiscard, row);
                    break;
            }
        }

        private RectTransform CreateSettingRowPanel(Transform parent, string label, int row)
        {
            float top = -4 - row * 82;
            RectTransform panel = CreatePanel(label + " Row", parent, new Vector2(0, 1), new Vector2(1, 1),
                new Vector2(0, top - 70), new Vector2(0, top), Hex("#12372D"));
            AddOutline(panel.gameObject, new Color(1, 1, 1, .08f), 1);
            CreateText("Label", panel, label, 22, FontStyle.Bold, Ink, new Vector2(0, 0), new Vector2(.62f, 1),
                new Vector2(24, 4), new Vector2(-8, -4), TextAnchor.MiddleLeft);
            return panel;
        }

        private void CreateDropdownSettingRow(Transform parent, RectTransform overlay, string label,
            IReadOnlyList<string> options, int selectedIndex, Action<int> onChanged, int row)
        {
            if (options == null || options.Count == 0) return;
            int selected = Mathf.Clamp(selectedIndex, 0, options.Count - 1);
            RectTransform panel = CreateSettingRowPanel(parent, label, row);
            CreateButton(label + " Dropdown", panel, options[selected] + "   ▾", 20, new Vector2(1, .5f),
                new Vector2(-164, 0), new Vector2(300, 50), Hex("#265747"),
                () => ShowSettingsDropdown(parent, overlay, label, options, selected, onChanged, row), false);
        }

        private void ShowSettingsDropdown(Transform content, RectTransform overlay, string label,
            IReadOnlyList<string> options, int selectedIndex, Action<int> onChanged, int row)
        {
            Transform existing = content.Find("Active Dropdown");
            if (existing != null) Destroy(existing.gameObject);
            float height = options.Count * 50 + 12;
            float rowTop = -4 - row * 82;
            bool openUp = row >= 3;
            float popupTop = openUp ? rowTop + height + 4 : rowTop - 74;
            float popupBottom = openUp ? rowTop + 4 : popupTop - height;
            RectTransform popup = CreatePanel("Active Dropdown", content, new Vector2(1, 1), new Vector2(1, 1),
                new Vector2(-330, popupBottom), new Vector2(-8, popupTop), Hex("#0B2A21"));
            popup.SetAsLastSibling();
            AddOutline(popup.gameObject, Gold, 2);
            for (int i = 0; i < options.Count; i++)
            {
                int captured = i;
                CreateButton(label + " " + i, popup, (i == selectedIndex ? "✓  " : "    ") + options[i], 19,
                    new Vector2(.5f, 1), new Vector2(0, -31 - i * 50), new Vector2(298, 42),
                    i == selectedIndex ? Hex("#247F5D") : Hex("#173F33"),
                    () => { onChanged?.Invoke(captured); RefreshSettings(overlay); }, i == selectedIndex);
            }
        }

        private void CreateToggleSettingRow(Transform parent, RectTransform overlay, string label, bool value,
            Action onToggle, int row)
        {
            RectTransform panel = CreateSettingRowPanel(parent, label, row);
            CreateText("State", panel, value ? "开启" : "关闭", 18, FontStyle.Bold, value ? Hex("#A8E7C9") : Muted,
                new Vector2(1, .5f), new Vector2(1, .5f), new Vector2(-205, 0), new Vector2(90, 42), TextAnchor.MiddleRight);
            RectTransform track = CreatePanel("Switch", panel, new Vector2(1, .5f), new Vector2(1, .5f),
                new Vector2(-104, -23), new Vector2(-24, 23), value ? Jade : Hex("#485953"));
            var image = track.GetComponent<Image>();
            var button = track.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.onClick.AddListener(() => { audio.PlayUiSelect(); onToggle?.Invoke(); RefreshSettings(overlay); });
            float knobX = value ? -22 : -58;
            RectTransform knob = CreatePanel("Knob", track, new Vector2(1, .5f), new Vector2(1, .5f),
                new Vector2(knobX - 17, -17), new Vector2(knobX + 17, 17), value ? Ink : Hex("#C3CBC7"));
            knob.GetComponent<Image>().raycastTarget = false;
        }

        private void RefreshSettings(RectTransform overlay)
        {
            Destroy(overlay.gameObject);
            ShowSettingsCategory(settingsCategory);
        }

        private void SaveSettingsAndClose(RectTransform overlay)
        {
            settings.Save();
            settings.ApplyDisplaySettings();
            audio.SetMasterVolume(settings.Volume / 100f);
            audio.SetVoiceEnabled(settings.EnableVoice);
            audio.SetVariantVoiceRoot(CurrentVariant.VoiceResourceRoot);
            Destroy(overlay.gameObject);
            if (showingGame && session != null) { BuildGameTable(); ResumeFlow(); } else ShowMainMenu();
        }

        private void ShowExitPrompt()
        {
            StopAi();
            RectTransform modal = CreateModal("退出牌局", "确定返回首页吗？", "当前牌局进度不会保留。", 650, 410);
            CreateButton("Stay", modal, "继续打牌", 27, new Vector2(.5f, 0), new Vector2(-128, 65), new Vector2(230, 76), Jade,
                () => { Destroy(modal.parent.gameObject); ResumeFlow(); }, true);
            CreateButton("Exit", modal, "返回首页", 26, new Vector2(.5f, 0), new Vector2(128, 65), new Vector2(230, 76), Hex("#52635D"),
                () => { Destroy(modal.parent.gameObject); ShowMainMenu(); }, false);
        }

        private RectTransform CreateModal(string name, string title, string subtitle, float width, float height)
        {
            RectTransform overlay = CreatePanel(name + " Overlay", safeRoot, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
                new Color(0, 0, 0, .74f));
            overlay.SetAsLastSibling();
            RectTransform modal = CreatePanel(name, overlay, new Vector2(.5f, .5f), new Vector2(.5f, .5f),
                new Vector2(-width / 2, -height / 2), new Vector2(width / 2, height / 2), Panel);
            AddOutline(modal.gameObject, new Color(.95f, .79f, .37f, .6f), 3);
            CreateText("Title", modal, title, 40, FontStyle.Bold, Ink,
                new Vector2(0, 1), new Vector2(1, 1), new Vector2(40, -100), new Vector2(-40, -28), TextAnchor.MiddleCenter);
            CreateText("Subtitle", modal, subtitle, 21, FontStyle.Normal, Muted,
                new Vector2(0, 1), new Vector2(1, 1), new Vector2(42, -158), new Vector2(-42, -100), TextAnchor.MiddleCenter);
            return modal;
        }

        private void CreatePlayerCard(Seat seat, Vector2 anchor, Vector2 position)
        {
            PlayerState player = session.State.Player(seat);
            bool turn = player.IsActive && session.State.CurrentSeat == seat &&
                        (session.State.Stage == RoundStage.WaitingDiscard || session.State.Stage == RoundStage.WaitingSelfActions);
            bool human = seat == HumanSeat;
            Color color = player.HasWon ? new Color(.46f, .12f, .075f, .96f) :
                turn ? new Color(.12f, .37f, .27f, .88f) : new Color(.02f, .13f, .09f, .42f);
            RectTransform card = CreatePanel(SeatName(seat), screenRoot, anchor, anchor,
                position - new Vector2(56, 66), position + new Vector2(56, 66), color);
            AddOutline(card.gameObject, player.HasWon ? Gold : turn ? Gold : human ? new Color(.2f, .75f, .55f, .42f) : new Color(1, 1, 1, .08f),
                player.HasWon ? 5 : turn ? 3 : 1);
            RectTransform avatarRect = CreateRect("Avatar", card, Vector2.zero, Vector2.zero,
                new Vector2(14, 32), new Vector2(98, 116));
            var image = avatarRect.gameObject.AddComponent<Image>();
            image.sprite = LoadSprite(AvatarPath(seat));
            image.preserveAspect = true;
            CreateText("Name", card, PlayerName(seat), 16, FontStyle.Bold, Ink,
                new Vector2(0, 0), new Vector2(1, 0), new Vector2(4, 3), new Vector2(-4, 31), TextAnchor.MiddleCenter);

            RectTransform seatBadge = CreatePanel("Seat", card, Vector2.zero, Vector2.zero,
                new Vector2(3, 96), new Vector2(35, 128), Hex("#405CC7"));
            CreateText("Label", seatBadge, SeatShortName(seat), 17, FontStyle.Bold, Color.white,
                Vector2.zero, Vector2.one, new Vector2(2, 1), new Vector2(-2, -1), TextAnchor.MiddleCenter);

            if (session.State.Dealer == seat)
            {
                RectTransform dealerBadge = CreatePanel("Dealer", card, Vector2.zero, Vector2.zero,
                    new Vector2(38, 96), new Vector2(70, 128), Gold);
                CreateText("Label", dealerBadge, "庄", 17, FontStyle.Bold, DeepJade,
                    Vector2.zero, Vector2.one, new Vector2(2, 1), new Vector2(-2, -1), TextAnchor.MiddleCenter);
            }

            string missing = player.MissingSuit.HasValue ? SuitName(player.MissingSuit.Value) : "?";
            Color missingColor = player.MissingSuit.HasValue ? SuitColor(player.MissingSuit.Value) : Hex("#52635D");
            RectTransform badge = CreatePanel("Missing Suit", card, new Vector2(0, 0), new Vector2(0, 0),
                new Vector2(77, 96), new Vector2(109, 128), missingColor);
            CreateText("Label", badge, missing, 17, FontStyle.Bold, Color.white,
                Vector2.zero, Vector2.one, new Vector2(2, 1), new Vector2(-2, -1), TextAnchor.MiddleCenter);

            if (player.HasWon)
            {
                RectTransform winBadge = CreatePanel("Win Status", card, Vector2.zero, Vector2.zero,
                    new Vector2(3, 30), new Vector2(109, 65), Red);
                string winningTile = player.WinningTile.HasValue ? TileName(player.WinningTile.Value) : "?";
                CreateText("Label", winBadge, WinSourceName(player) + " · " + winningTile, 15, FontStyle.Bold, Color.white,
                    Vector2.zero, Vector2.one, new Vector2(2, 1), new Vector2(-2, -1), TextAnchor.MiddleCenter);
                AddOutline(winBadge.gameObject, Gold, 2);
            }
        }

        private void CreateOpponentHandLine(Seat seat)
        {
            PlayerState player = session.State.Player(seat);
            int count = player.Hand.Count;
            float tileScale = TileUiScale();
            Vector2 anchor = seat == Seat.North ? new Vector2(.5f, 1) : seat == Seat.West ? new Vector2(0, .52f) : new Vector2(1, .52f);
            Vector2 position = seat == Seat.North ? new Vector2(0, -168) : seat == Seat.West ? new Vector2(315, 0) : new Vector2(-315, 0);
            Vector2 tileSize = new Vector2(48, 68) * tileScale;
            Vector2 size = new Vector2(1120, 78) * tileScale;
            RectTransform root = CreateRect(seat + " Concealed", screenRoot, anchor, anchor, position - size / 2, position + size / 2);
            root.localEulerAngles = new Vector3(0, 0,
                seat == Seat.North ? 180 : seat == Seat.West ? -90 : seat == Seat.East ? 90 : 0);
            var layout = root.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = -3 * tileScale;
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.childControlWidth = false;
            layout.childControlHeight = false;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;
            for (int i = 0; i < count; i++)
            {
                if (i == count - 1 && session.State.LastDrawnSeat == seat)
                    CreateLayoutSpacer(root, 12 * tileScale, 1);
                RectTransform tile = CreateRect("Back", root, Vector2.zero, Vector2.zero, Vector2.zero, tileSize);
                var element = tile.gameObject.AddComponent<LayoutElement>();
                element.preferredWidth = tileSize.x;
                element.preferredHeight = tileSize.y;
                CreateTileBackVisual(tile);
            }
            AppendMeldTiles(root, player, tileSize, 24 * tileScale, 7 * tileScale);
        }

        private void CreateFinalHand(Seat seat)
        {
            PlayerState player = session.State.Player(seat);
            bool south = seat == Seat.South;
            float tileScale = TileUiScale();
            Vector2 anchor = seat == Seat.North ? new Vector2(.5f, 1) : south ? new Vector2(.5f, 0) :
                seat == Seat.West ? new Vector2(0, .52f) : new Vector2(1, .52f);
            Vector2 position = seat == Seat.North ? new Vector2(0, -145) : south ? new Vector2(0, 65) :
                seat == Seat.West ? new Vector2(315, 0) : new Vector2(-315, 0);
            Vector2 size = south ? new Vector2(1540, 112) : new Vector2(1120, 78);
            RectTransform root = CreateRect(seat + " Final Hand", screenRoot, anchor, anchor,
                position - size / 2, position + size / 2);
            root.localEulerAngles = new Vector3(0, 0,
                seat == Seat.North ? 180 : seat == Seat.West ? -90 : seat == Seat.East ? 90 : 0);
            var layout = root.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = (south ? -5 : -3) * tileScale;
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.childControlWidth = false;
            layout.childControlHeight = false;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;

            Vector2 tileSize = (south ? new Vector2(72, 98) : new Vector2(50, 68)) * tileScale;
            foreach (Tile tileValue in player.Hand)
                CreateFinalTile(root, tileValue, tileSize);
            if (player.WinningTileFromDiscard && player.WinningTile.HasValue)
            {
                CreateLayoutSpacer(root, (south ? 16 : 10) * tileScale, 1);
                CreateFinalTile(root, player.WinningTile.Value, tileSize);
            }

            AppendMeldTiles(root, player, tileSize, (south ? 28 : 20) * tileScale, (south ? 9 : 6) * tileScale);

            IReadOnlyList<Tile> waits = SettlementWaitTiles(player);
            CreateLayoutSpacer(root, (south ? 18 : 12) * tileScale, 1);
            string status = player.HasWon ? "已胡" : waits.Count > 0 ? "听" :
                player.MissingSuit.HasValue && player.Hand.Any(tile => tile.Suit == player.MissingSuit.Value) ? "花猪" : "未听";
            Color statusColor = player.HasWon ? Gold : waits.Count > 0 ? Jade : player.MissingSuit.HasValue &&
                player.Hand.Any(tile => tile.Suit == player.MissingSuit.Value) ? Red : Hex("#52635D");
            CreateFinalStatusBadge(root, status, statusColor, (south ? new Vector2(58, 48) : new Vector2(44, 38)) * tileScale);
            Vector2 waitSize = (south ? new Vector2(46, 63) : new Vector2(37, 50)) * tileScale;
            foreach (Tile wait in waits)
                CreateFinalTile(root, wait, waitSize);
        }

        private void CreateFinalTile(Transform parent, Tile tileValue, Vector2 size)
        {
            RectTransform tile = CreateRect("Final " + TileName(tileValue), parent, Vector2.zero, Vector2.zero, Vector2.zero, size);
            var element = tile.gameObject.AddComponent<LayoutElement>();
            element.preferredWidth = size.x;
            element.preferredHeight = size.y;
            CreateTileVisual(tile, tileValue, Color.white);
        }

        private void CreateFinalStatusBadge(Transform parent, string label, Color color, Vector2 size)
        {
            RectTransform badge = CreatePanel("Final Status " + label, parent, Vector2.zero, Vector2.zero, Vector2.zero, size, color);
            var element = badge.gameObject.AddComponent<LayoutElement>();
            element.preferredWidth = size.x;
            element.preferredHeight = size.y;
            CreateText("Label", badge, label, 17, FontStyle.Bold, Color.white,
                Vector2.zero, Vector2.one, new Vector2(3, 2), new Vector2(-3, -2), TextAnchor.MiddleCenter);
        }

        private IReadOnlyList<Tile> SettlementWaitTiles(PlayerState player)
        {
            return session.Variant.FindWaitTiles(session.State, player);
        }

        private void CreateDiscardPile(Seat seat, IReadOnlyList<Tile> tiles)
        {
            float tileScale = TileUiScale();
            float layoutFactor = LargeTileLayoutFactor();
            Vector2 anchor = seat == Seat.North ? new Vector2(.5f, Mathf.Lerp(.704f, .755f, layoutFactor)) :
                seat == Seat.South ? new Vector2(.5f, Mathf.Lerp(.336f, .285f, layoutFactor)) :
                seat == Seat.West ? new Vector2(Mathf.Lerp(.39f, .335f, layoutFactor), .52f) :
                new Vector2(Mathf.Lerp(.61f, .665f, layoutFactor), .52f);
            Vector2 cellSize = new Vector2(52, 70) * tileScale;
            Vector2 gridSpacing = new Vector2(2, 2) * tileScale;
            float halfWidth = (cellSize.x * 6 + gridSpacing.x * 5) / 2;
            float halfHeight = (cellSize.y * 3 + gridSpacing.y * 2) / 2;
            RectTransform root = CreateRect(seat + " Discards", screenRoot, anchor, anchor,
                new Vector2(-halfWidth, -halfHeight), new Vector2(halfWidth, halfHeight));
            root.localEulerAngles = new Vector3(0, 0, seat == Seat.North ? 180 : seat == Seat.West ? -90 : seat == Seat.East ? 90 : 0);
            var grid = root.gameObject.AddComponent<GridLayoutGroup>();
            grid.cellSize = cellSize;
            grid.spacing = gridSpacing;
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 6;
            grid.startCorner = GridLayoutGroup.Corner.UpperLeft;
            grid.childAlignment = TextAnchor.UpperLeft;
            Tile? highlighted = SelectedHandTile();
            foreach (Tile tileValue in tiles)
            {
                RectTransform tile = CreateRect("Discard", root, Vector2.zero, Vector2.zero, Vector2.zero, grid.cellSize);
                Image image = CreateTileVisual(tile, tileValue, Color.white);
                if (highlighted.HasValue && highlighted.Value == tileValue)
                {
                    image.color = new Color(1f, .93f, .55f, 1f);
                    AddOutline(tile.gameObject, Gold, 3);
                }
            }
        }

        private void AppendMeldTiles(Transform parent, PlayerState player, Vector2 tileSize, float leadingGap, float groupGap)
        {
            IReadOnlyList<Meld> melds = player.Melds;
            if (melds.Count == 0) return;
            CreateLayoutSpacer(parent, leadingGap, 1);
            for (int meldIndex = 0; meldIndex < melds.Count; meldIndex++)
            {
                if (meldIndex > 0) CreateLayoutSpacer(parent, groupGap, 1);
                foreach (Tile tileValue in melds[meldIndex].Tiles)
                {
                    RectTransform tile = CreateRect("Meld", parent, Vector2.zero, Vector2.zero, Vector2.zero, tileSize);
                    var element = tile.gameObject.AddComponent<LayoutElement>();
                    element.preferredWidth = tileSize.x;
                    element.preferredHeight = tileSize.y;
                    CreateTileVisual(tile, tileValue, Color.white);
                }
            }
        }

        private void CreateRulePill(Transform card, string text, bool enabled, float x)
        {
            RectTransform pill = CreatePanel(text, card, new Vector2(.5f, .5f), new Vector2(.5f, .5f),
                new Vector2(x - 82, 45), new Vector2(x + 82, 97), enabled ? Hex("#215A44") : Hex("#3E4945"));
            CreateText("Label", pill, text, 21, FontStyle.Bold, enabled ? Hex("#BDEAD5") : Muted,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, TextAnchor.MiddleCenter);
        }

        private string TurnText()
        {
            if (session.IsFinished) return "本局已结束";
            if (session.HumanNeedsInput)
            {
                if (session.State.Stage == RoundStage.ExchangeThreeSelecting) return "请选择换三张";
                if (session.State.Stage == RoundStage.DingQueSelecting) return "请选择定缺";
                if (session.HumanLegalActions.Any(a => a.Kind == ActionKind.Discard)) return "轮到你出牌";
                return "请确认操作";
            }
            return SeatShortName(session.State.CurrentSeat) + "家行动中";
        }

        private string StageText()
        {
            switch (session.State.Stage)
            {
                case RoundStage.ExchangeThreeSelecting: return "换三张阶段";
                case RoundStage.DingQueSelecting: return "定缺阶段";
                case RoundStage.CollectingDiscardResponses: return "等待响应";
                case RoundStage.RoundFinished: return "本局结算";
                default: return "正常行牌";
            }
        }

        private string MissingSuitText()
        {
            Suit? suit = session.State.Player(HumanSeat).MissingSuit;
            return suit.HasValue ? "我的定缺：" + SuitName(suit.Value) : "尚未定缺";
        }

        private static string ActionLabel(PlayerAction action)
        {
            string tile = action.Tiles.Count > 0 ? " " + TileName(action.Tiles[0]) : string.Empty;
            switch (action.Kind)
            {
                case ActionKind.Win: return "胡";
                case ActionKind.Peng: return "碰" + tile;
                case ActionKind.ExposedKong: return "杠" + tile;
                case ActionKind.ConcealedKong: return "暗杠" + tile;
                case ActionKind.AddedKong: return "加杠" + tile;
                case ActionKind.Pass: return "过";
                default: return action.Kind.ToString();
            }
        }

        private static string ActionDescription(PlayerAction action)
        {
            switch (action.Kind)
            {
                case ActionKind.ExchangeThree: return "提交换三张 " + string.Join("、", action.Tiles.Select(TileName));
                case ActionKind.SelectMissingSuit: return "定缺 " + SuitName(action.Suit.Value);
                case ActionKind.Discard: return "打出 " + TileName(action.Tiles[0]);
                default: return ActionLabel(action);
            }
        }

        private static string PreviewActionName(ActionKind kind)
        {
            switch (kind)
            {
                case ActionKind.Discard: return "打出";
                case ActionKind.Peng: return "碰";
                case ActionKind.ExposedKong: return "杠";
                case ActionKind.ConcealedKong: return "暗杠";
                case ActionKind.AddedKong: return "加杠";
                case ActionKind.Win: return "胡";
                default: return kind.ToString();
            }
        }

        private static Color ActionColor(ActionKind kind) => kind == ActionKind.Win ? Red :
            kind == ActionKind.Peng ? Jade : kind == ActionKind.Pass ? Hex("#52635D") : Blue;
        private static Color SuitColor(Suit suit) => suit == Suit.Characters ? Red : suit == Suit.Dots ? Blue : Jade;
        private AgentDifficulty CurrentDifficulty() => settings.AiDifficulty == 0 ? AgentDifficulty.Easy :
            settings.AiDifficulty == 2 ? AgentDifficulty.Hard : AgentDifficulty.Medium;
        private float AiThinkDelay() => settings.AiPace == 0 ? .58f : settings.AiPace == 1 ? .30f : .08f;
        private float AiActionDelay() => settings.AiPace == 0 ? .36f : settings.AiPace == 1 ? .18f : .05f;
        private float AiDiscardDisplayDuration() => settings.AiDiscardDisplaySpeed == 0 ? 2f : settings.AiDiscardDisplaySpeed == 2 ? 6f : 4f;
        private float TileUiScale()
        {
            float aspect = Screen.width / (float)Mathf.Max(1, Screen.height);
            float responsive = aspect < 1f ? .70f : aspect < 1.45f ? Mathf.Lerp(.80f, 1f, (aspect - 1f) / .45f) : 1f;
            return Mathf.Clamp(settings.ButtonScale * responsive, .68f, 1.28f);
        }
        private float LargeTileLayoutFactor() => Mathf.InverseLerp(1f, 1.14f, TileUiScale());
        private string AiPaceName() => settings.AiPace == 0 ? "慢" : settings.AiPace == 1 ? "标准" : "快";
        private string AiDiscardDisplayName() => settings.AiDiscardDisplaySpeed == 0 ? "快 · 2 秒" : settings.AiDiscardDisplaySpeed == 2 ? "慢 · 6 秒" : "中 · 4 秒";
        private string AiDifficultyName() => settings.AiDifficulty == 0 ? "休闲" : settings.AiDifficulty == 1 ? "标准" : "高手";
        private static string SizeName(int value) => value == 0 ? "标准" : value == 1 ? "大号" : "特大号";
        private static string SpeedName(int value) => value == 0 ? "慢" : value == 1 ? "标准" : "快";
        private static string OnOff(bool value) => value ? "开启" : "关闭";
        private static string ScoreDelta(int score) => score == 0 ? "  ±0" : score > 0 ? "  +" + score : "  " + score;
        private static string SeatName(Seat seat) => seat == Seat.East ? "东家 · 王大爷" : seat == Seat.South ? "南家 · 我" : seat == Seat.West ? "西家 · 陈师傅" : "北家 · 李阿姨";
        private static string SeatShortName(Seat seat) => seat == Seat.East ? "东" : seat == Seat.South ? "南" : seat == Seat.West ? "西" : "北";
        private static string PlayerName(Seat seat) => seat == Seat.East ? "王大爷" : seat == Seat.South ? "我" : seat == Seat.West ? "陈师傅" : "李阿姨";
        private static string SuitName(Suit suit) => suit == Suit.Characters ? "万" : suit == Suit.Dots ? "筒" : "条";
        private static string TileName(Tile tile) => tile.Rank + SuitName(tile.Suit);
        private static string TileFaceSpritePath(Tile tile) => tile.Suit == Suit.Characters
            ? "UI/TilesSvg/m" + tile.Rank
            : tile.Suit == Suit.Dots ? "UI/TilesSvg/p" + tile.Rank : "UI/TilesSvg/s" + tile.Rank;
        private static string AvatarPath(Seat seat) => seat == Seat.South ? "UI/Avatars/avatar1" : seat == Seat.North ? "UI/Avatars/avatar2" : seat == Seat.West ? "UI/Avatars/avatar3" : "UI/Avatars/avatar4";

        private void CreateLiveWinSummary(RectTransform top)
        {
            PlayerState[] winners = session.State.Players.Where(player => player.HasWon)
                .OrderBy(player => player.WinOrder).ToArray();
            if (winners.Length == 0) return;
            string summary = "已胡  " + string.Join("   |   ", winners.Select(player =>
                PlayerName(player.Seat) + " · " + WinDescription(player, false)));
            CreateText("Live Win Summary", top, summary, 18, FontStyle.Bold, Gold,
                new Vector2(0, 0), new Vector2(.76f, 1), new Vector2(35, 0), new Vector2(-12, 0), TextAnchor.MiddleLeft);
        }

        private string WinDescription(PlayerState player, bool includePatterns)
        {
            if (!player.HasWon) return "未胡";
            var details = new List<string> { WinSourceName(player) };
            if (player.WinningTile.HasValue)
                details.Add("胡 " + TileName(player.WinningTile.Value));
            if (includePatterns)
            {
                foreach (string pattern in player.WinningPatterns)
                {
                    if (!details.Contains(pattern)) details.Add(pattern);
                }
                details.Add(player.WinningFan + "番");
            }
            return string.Join(" · ", details);
        }

        private static string WinSourceName(PlayerState player)
        {
            if (player.WinningSource.HasValue) return WinSourceName(player.WinningSource.Value);
            return player.WinningTileFromDiscard ? "点炮胡" : "自摸";
        }

        private static string WinSourceName(WinSource source)
        {
            switch (source)
            {
                case WinSource.SelfDraw: return "自摸";
                case WinSource.Discard: return "点炮胡";
                case WinSource.KongReplacement: return "杠上花";
                case WinSource.KongDiscard: return "杠上炮";
                case WinSource.RobKong: return "抢杠胡";
                default: return "胡牌";
            }
        }

        private static string TransferText(ScoreTransfer transfer)
        {
            string reason = transfer.Reason == ScoreReason.DiscardWin ? "点炮" : transfer.Reason == ScoreReason.SelfDrawWin ? "自摸" :
                transfer.Reason == ScoreReason.HuaZhu ? "花猪" : transfer.Reason == ScoreReason.ChaJiao ? "查叫" : "杠分";
            return SeatName(transfer.From) + " → " + SeatName(transfer.To) + "  " + transfer.Amount + " 分（" + reason + (string.IsNullOrEmpty(transfer.Detail) ? "" : " · " + transfer.Detail) + "）";
        }

        private void StopAi()
        {
            HideAiDiscardPreview();
            if (aiRoutine == null) return;
            StopCoroutine(aiRoutine);
            aiRoutine = null;
        }

        private void ResumeFlow()
        {
            if (!showingGame || session == null || session.IsFinished || aiRoutine != null) return;
            aiRoutine = StartCoroutine(AdvanceAiLoop());
        }

        private void CreateBackground(Transform parent)
        {
            RectTransform rect = CreateRect("Table Background", parent, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            rect.SetAsFirstSibling();
            var image = rect.gameObject.AddComponent<Image>();
            image.sprite = LoadSprite("UI/table");
            image.preserveAspect = false;
            image.raycastTarget = false;
        }

        private Image CreateTileVisual(RectTransform rect, Tile tileValue, Color tint)
        {
            var background = rect.gameObject.AddComponent<Image>();
            background.sprite = TileBackgroundSprite();
            background.preserveAspect = true;
            background.color = tint;
            var shadow = rect.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(.01f, .04f, .025f, .55f * tint.a);
            shadow.effectDistance = new Vector2(2, -3);
            shadow.useGraphicAlpha = true;

            RectTransform face = CreateRect("Face", rect, new Vector2(.08f, .10f), new Vector2(.92f, .89f),
                Vector2.zero, Vector2.zero);
            var faceImage = face.gameObject.AddComponent<Image>();
            faceImage.sprite = LoadSprite(TileFaceSpritePath(tileValue));
            faceImage.preserveAspect = true;
            faceImage.color = tint;
            faceImage.raycastTarget = false;
            return background;
        }

        private void CreateTileBackVisual(RectTransform rect)
        {
            var image = rect.gameObject.AddComponent<Image>();
            image.sprite = TileBackSprite();
            image.preserveAspect = true;
            image.raycastTarget = false;
            var shadow = rect.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(.01f, .04f, .025f, .52f);
            shadow.effectDistance = new Vector2(2, -3);
            shadow.useGraphicAlpha = true;
        }

        private Sprite TileBackgroundSprite()
        {
            if (tileBackgroundSprite != null) return tileBackgroundSprite;
            const int width = 256;
            const int height = 372;
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                name = "Procedural Mahjong Tile Background",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            var pixels = new Color32[width * height];
            Color ivoryTop = Hex("#FFFDF8");
            Color ivoryBottom = Hex("#D8D7D0");
            Color greenDark = Hex("#154B36");
            Color greenLight = Hex("#397A5A");
            const int greenBandHeight = 30;
            const int greenBandStart = height - greenBandHeight;
            for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                float outer = TrapezoidCoverage(x, y, width, height, 11, 3, 20);
                if (outer <= 0)
                {
                    pixels[y * width + x] = new Color32(0, 0, 0, 0);
                    continue;
                }
                float tx = x / (float)(width - 1);
                Color color;
                if (y >= greenBandStart)
                {
                    float band = (y - greenBandStart) / (float)Mathf.Max(1, greenBandHeight - 1);
                    color = Color.Lerp(greenDark, greenLight, band * .78f);
                    if (y >= height - 5) color = Color.Lerp(color, Color.white, .16f);
                }
                else
                {
                    float body = y / (float)Mathf.Max(1, greenBandStart - 1);
                    color = Color.Lerp(ivoryBottom, ivoryTop, Mathf.SmoothStep(0, 1, body));
                    if (y >= greenBandStart - 8)
                        color = Color.Lerp(color, Hex("#B8C5BC"), (y - (greenBandStart - 8)) / 8f * .32f);
                    if (y < 10) color = Color.Lerp(color, Hex("#AAA99F"), (10 - y) / 10f * .18f);
                }
                color = Color.Lerp(color, Color.white, Mathf.Clamp01((.18f - tx) * 1.4f) * .15f);
                color = Color.Lerp(color, Hex("#8F9992"), Mathf.Clamp01((tx - .84f) * 3.8f) * .22f);
                color.a = outer;
                pixels[y * width + x] = color;
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            tileBackgroundSprite = Sprite.Create(texture, new Rect(0, 0, width, height), new Vector2(.5f, .5f), 100);
            tileBackgroundSprite.name = "Procedural Mahjong Tile Background";
            return tileBackgroundSprite;
        }

        private Sprite TileBackSprite()
        {
            if (tileBackSprite != null) return tileBackSprite;
            const int width = 256;
            const int height = 372;
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                name = "Procedural Mahjong Tile Back",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            var pixels = new Color32[width * height];
            Color greenTop = Hex("#3C805F");
            Color greenBottom = Hex("#18523A");
            Color ivory = Hex("#F7F4E8");
            for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                float coverage = TrapezoidCoverage(x, y, width, height, 11, 3, 20);
                if (coverage <= 0)
                {
                    pixels[y * width + x] = new Color32(0, 0, 0, 0);
                    continue;
                }
                float tx = x / (float)(width - 1);
                float ty = y / (float)(height - 1);
                Color color = y < 24
                    ? Color.Lerp(Color.white, ivory, y / 24f)
                    : Color.Lerp(greenTop, greenBottom, Mathf.Clamp01((ty - .06f) / .94f));
                if (y >= 24 && y < 32) color = Color.Lerp(color, Hex("#0D3C2B"), .22f);
                color = Color.Lerp(color, Color.white, Mathf.Clamp01((.14f - tx) * 2.2f) * .12f);
                color = Color.Lerp(color, Hex("#0D3C2B"), Mathf.Clamp01((tx - .82f) * 3.2f) * .28f);
                color.a = coverage;
                pixels[y * width + x] = color;
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            tileBackSprite = Sprite.Create(texture, new Rect(0, 0, width, height), new Vector2(.5f, .5f), 100);
            tileBackSprite.name = "Procedural Mahjong Tile Back";
            return tileBackSprite;
        }

        private static float TrapezoidCoverage(int x, int y, int width, int height,
            float topInset, float bottomInset, float radius)
        {
            if (y < 0 || y >= height) return 0;
            float t = y / (float)Mathf.Max(1, height - 1);
            float inset = Mathf.Lerp(topInset, bottomInset, t);
            float edgeDistance = Mathf.Min(y, height - 1 - y);
            if (edgeDistance < radius)
            {
                float circleY = radius - edgeDistance;
                inset += radius - Mathf.Sqrt(Mathf.Max(0, radius * radius - circleY * circleY));
            }
            float horizontal = Mathf.Min(x - inset, (width - 1 - inset) - x);
            return Mathf.Clamp01(horizontal + 1f);
        }

        private Button CreateButton(string name, Transform parent, string label, int fontSize, Vector2 anchor, Vector2 position,
            Vector2 size, Color color, Action action, bool accent)
        {
            size.y *= settings.ButtonScale;
            RectTransform rect = CreateRect(name, parent, anchor, anchor, position - size / 2, position + size / 2);
            var image = rect.gameObject.AddComponent<Image>();
            image.color = color;
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            ColorBlock colors = button.colors;
            colors.normalColor = color;
            colors.highlightedColor = Color.Lerp(color, Color.white, .13f);
            colors.pressedColor = Color.Lerp(color, Color.black, .22f);
            colors.disabledColor = new Color(.23f, .29f, .27f, .72f);
            button.colors = colors;
            button.onClick.AddListener(() => { audio.PlayUiSelect(); action?.Invoke(); });
            AddOutline(rect.gameObject, accent ? new Color(1, .85f, .45f, .48f) : new Color(1, 1, 1, .13f), accent ? 2 : 1);
            CreateText("Label", rect, label, fontSize, FontStyle.Bold, Ink, Vector2.zero, Vector2.one,
                new Vector2(8, 4), new Vector2(-8, -4), TextAnchor.MiddleCenter);
            return button;
        }

        private Text CreateText(string name, Transform parent, string content, int size, FontStyle style, Color color,
            Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax, TextAnchor alignment)
        {
            bool fixedAnchor = anchorMin == anchorMax;
            RectTransform rect = fixedAnchor
                ? CreateRect(name, parent, anchorMin, anchorMax, offsetMin - offsetMax / 2, offsetMin + offsetMax / 2)
                : CreateRect(name, parent, anchorMin, anchorMax, offsetMin, offsetMax);
            var text = rect.gameObject.AddComponent<Text>();
            text.font = font;
            text.text = content;
            text.fontSize = Mathf.RoundToInt(size * settings.FontScale);
            text.fontStyle = style;
            text.color = color;
            text.alignment = alignment;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Truncate;
            text.raycastTarget = false;
            return text;
        }

        private static RectTransform CreatePanel(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax,
            Vector2 offsetMin, Vector2 offsetMax, Color color)
        {
            RectTransform rect = CreateRect(name, parent, anchorMin, anchorMax, offsetMin, offsetMax);
            rect.gameObject.AddComponent<Image>().color = color;
            return rect;
        }

        private static RectTransform CreateRect(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax,
            Vector2 offsetMin, Vector2 offsetMax)
        {
            var go = new GameObject(name, typeof(RectTransform));
            RectTransform rect = go.GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.offsetMin = offsetMin;
            rect.offsetMax = offsetMax;
            rect.localScale = Vector3.one;
            return rect;
        }

        private Sprite LoadSprite(string path)
        {
            if (sprites.TryGetValue(path, out Sprite cached)) return cached;
            Sprite imported = Resources.Load<Sprite>(path);
            if (imported == null)
                imported = Resources.LoadAll<Sprite>(path).FirstOrDefault();
            if (imported != null)
            {
                sprites[path] = imported;
                return imported;
            }
            Texture2D texture = Resources.Load<Texture2D>(path);
            if (texture == null) return null;
            Sprite sprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), new Vector2(.5f, .5f), 100);
            sprites[path] = sprite;
            return sprite;
        }

        private void ShowToast(string message)
        {
            AddLog(message);
        }

        private static void AddOutline(GameObject target, Color color, float distance)
        {
            var outline = target.AddComponent<Outline>();
            outline.effectColor = color;
            outline.effectDistance = new Vector2(distance, -distance);
            outline.useGraphicAlpha = true;
        }

        private static void Clear(Transform target)
        {
            for (int i = target.childCount - 1; i >= 0; i--) Destroy(target.GetChild(i).gameObject);
        }

        private static Color Hex(string value)
        {
            ColorUtility.TryParseHtmlString(value, out Color color);
            return color;
        }
    }

    public sealed class SafeAreaFitter : MonoBehaviour
    {
        private Rect lastSafeArea;
        private Vector2Int lastSize;

        private void Update()
        {
            if (lastSafeArea == Screen.safeArea && lastSize.x == Screen.width && lastSize.y == Screen.height) return;
            lastSafeArea = Screen.safeArea;
            lastSize = new Vector2Int(Screen.width, Screen.height);
            var rect = (RectTransform)transform;
            Vector2 min = Screen.safeArea.position;
            Vector2 max = Screen.safeArea.position + Screen.safeArea.size;
            min.x /= Screen.width;
            min.y /= Screen.height;
            max.x /= Screen.width;
            max.y /= Screen.height;
            rect.anchorMin = min;
            rect.anchorMax = max;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }
    }
}
