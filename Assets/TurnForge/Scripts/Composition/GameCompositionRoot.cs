using Cysharp.Threading.Tasks;
using System;
using System.Collections.Generic;
using System.IO;
using TF.Battle.AI;
using TF.Battle.Campaign;
using TF.Battle.Decks;
using TF.Battle.Flow;
using TF.Battle.Models;
using TF.Battle.Preparation;
using TF.Battle.Saving;
using TF.GameFlow;
using TF.Infrastructure.Saving;
using TF.Infrastructure.Updating;
using TF.MasterData;
using TF.UI.Battle;
using TF.UI.Campaign;
using TF.UI.Common;
using TF.UI.CpuMenu;
using TF.UI.GameFlow;
using TF.UI.OnlineMenu;
using TF.UI.Result;
using TF.UI.Title;
using UnityEngine;

namespace TF.Composition
{
    /// <summary>
    /// ゲームの依存関係を組み立て、終了時に解放する
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(GameLoopRunner))]
    public class GameCompositionRoot : MonoBehaviour
    {
        /// <summary>
        /// 更新登録を解除するためのハンドル
        /// </summary>
        private readonly List<IDisposable> _registrations = new List<IDisposable>();
        
        /// <summary>
        ///  Unityの更新イベントの受け取り口
        /// </summary>
        [SerializeField] private GameLoopRunner _runner;

        /// <summary>
        /// ゲーム全体の画面切り替え
        /// </summary>
        [SerializeField] private GameScreenView _gameScreenView;

        /// <summary>
        /// タイトル画面の操作受付
        /// </summary>
        [SerializeField] private TitleView _titleView;

        /// <summary>
        /// CPUメニューの操作受付と案内表示
        /// </summary>
        [SerializeField] private CpuMenuView _cpuMenuView;

        /// <summary>
        /// プリセット一覧とデッキ内容の表示・操作受付
        /// </summary>
        [SerializeField] private CpuDeckSelectView _cpuDeckSelectView;

        /// <summary>
        /// 連戦の進捗・報酬・終了確認の表示
        /// </summary>
        [SerializeField] private CpuCampaignView _campaignView;

        /// <summary>
        /// オンライン対戦メニューの戻る操作受付
        /// </summary>
        [SerializeField] private OnlineMenuView _onlineMenuView;

        /// <summary>
        /// 戦闘画面の操作受付と表示
        /// </summary>
        [SerializeField] private BattleView _battleView;

        /// <summary>
        /// 結果画面の操作受付と表示
        /// </summary>
        [SerializeField] private ResultView _resultView;

        /// <summary>
        /// 使用するデッキ構築ルールのID
        /// </summary>
        [SerializeField] private ulong _deckRuleId = 1;

        /// <summary>
        /// 各画面のUI選択を管理するコンポーネント
        /// </summary>
        [SerializeField]
        private UiSelectionController[] _uiSelectionControllers =
             new UiSelectionController[0];

        /// <summary>
        /// 1人目に使用するキャラクターマスタのID
        /// </summary>
        [SerializeField] private ulong _firstCombatantId = 1;
        
        /// <summary>
        /// 2人目に使用するキャラクターマスタのID
        /// </summary>
        [SerializeField] private ulong _secondCombatantId = 1;

        /// <summary>
        /// 更新対象と実行順を管理
        /// </summary>
        private UpdateScheduler _scheduler;

        /// <summary>
        /// このRootがRunnerを初期化したか
        /// </summary>
        private bool _ownsRunner;

        /// <summary>
        /// 入力受付と演出待ちを管理する進行処理
        /// </summary>
        private BattleFlowController _battleFlow;

        /// <summary>
        /// このRootの解放処理が行われたか
        /// </summary>
        private bool _isReleased = false;

        /// <summary>
        /// ゲーム全体の進行管理
        /// </summary>
        private GameFlowController _gameFlow;
        
        /// <summary>
        /// 戦闘開始前の準備管理
        /// </summary>
        private BattleLoadingController _battleLoading;
        
        /// <summary>
        /// 戦闘開始処理が進行中か
        /// </summary>
        private bool _isStartingBattle = false;

        /// <summary>
        /// ゲーム状態を画面に表示するPresenter
        /// </summary>
        private GameScreenPresenter _gameScreenPresenter;

        /// <summary>
        /// タイトル画面の操作受付と、戦闘開始処理を接続するPresenter
        /// </summary>
        private TitlePresenter _titlePresenter;

        /// <summary>
        /// CPUメニューの操作と画面遷移を接続
        /// </summary>
        private CpuMenuPresenter _cpuMenuPresenter;

        /// <summary>
        /// プリセット選択と戦闘開始を接続
        /// </summary>
        private CpuDeckSelectPresenter _cpuDeckSelectPresenter;

        /// <summary>
        /// 連戦の画面操作と進行を接続
        /// </summary>
        private CpuCampaignPresenter _campaignPresenter;

        /// <summary>
        /// 各試合を通して保持する連戦の状態
        /// </summary>
        private CpuCampaign _campaign;

        /// <summary>
        /// オンライン対戦メニューの戻る操作と画面遷移を接続
        /// </summary>
        private OnlineMenuPresenter _onlineMenuPresenter;

        /// <summary>
        /// 戦闘結果の表示と再戦・タイトルへの遷移を接続
        /// </summary>
        private ResultPresenter _resultPresenter;

        /// <summary>
        /// 戦闘画面の操作受付・状態表示・結果演出を接続するPresenter
        /// </summary>
        private BattlePresenter _battlePresenter;

        /// <summary>
        /// CPUの行動選択と実行指示を管理
        /// </summary>
        private BattleCpuController _battleCpu;

        /// <summary>
        /// 戦闘終了時にCPUの更新登録を解除するハンドル
        /// </summary>
        private IDisposable _cpuRegistration;

        /// <summary>
        /// 起動中の戦績と保存状態を管理
        /// </summary>
        private BattleRecordService _battleRecordService;

        private BattleSessionService _battleSessionService;
        private ulong _activeFirstCombatantId;
        private ulong _activeSecondCombatantId;

        /// <summary>
        /// 現在のゲーム全体の状態
        /// </summary>
        public GameState CurrentState => _gameFlow?.CurrentState ?? GameState.Inactive;

        /// <summary>
        /// 途中のバトルから再開できるか
        /// </summary>
        public bool CanResumeBattle => false; // カード戦の保存・復元は第4節で接続する。

        private void Awake()
        {
            // 更新基盤とゲームの依存関係を初期化
            if (_runner == null)
            {
                _runner = GetComponent<GameLoopRunner>();
            }
            
            _scheduler = new UpdateScheduler();

            if (_runner != null && _runner.TryInitialize(_scheduler))
            {
                _ownsRunner = true;
            }
            else
            {
                Debug.LogError("更新基盤を初期化できませんでした。", this);
                
                // // 初期化途中で作ったリソースを解放
                Release();
                enabled = false;
            }
        }

        /// <summary>
        /// 更新基盤の初期化後に、戦闘の組み立てを開始する
        /// </summary>
        private void Start()
        {
            if (_isReleased || !_ownsRunner)
            {
                return;
            }

            _gameFlow = new GameFlowController();

            if (_gameScreenView == null)
            {
                Debug.LogError("GameScreenViewが設定されていません。", this);
                Release();
                enabled = false;
                return;
            }

            _gameScreenPresenter = new GameScreenPresenter(_gameFlow, _gameScreenView);

            if (!_gameScreenPresenter.TryInitialize())
            {
                Debug.LogError("GameScreenPresenterを初期化できませんでした。", this);
                Release();
                enabled = false;
                return;
            }

            if (_titleView == null)
            {
                Debug.LogError("TitleViewが設定されていません。", this);
                Release();
                enabled = false;
                return;
            }

            _titlePresenter = new TitlePresenter(
                _titleView,
                _gameFlow,
                QuitGame);

            if (!_titlePresenter.TryInitialize())
            {
                Debug.LogError("TitlePresenterを初期化できませんでした。", this);
                Release();
                enabled = false;
                return;
            }

            if (_cpuMenuView == null)
            {
                Debug.LogError("CpuMenuViewが設定されていません。", this);
                Release();
                enabled = false;
                return;
            }

            _cpuMenuPresenter = new CpuMenuPresenter(
                _cpuMenuView,
                _gameFlow,
                CanResumeCpuCampaign,
                TryResumeBattleAsync);

            if (!_cpuMenuPresenter.TryInitialize())
            {
                Debug.LogError("CpuMenuPresenterを初期化できませんでした。", this);
                Release();
                enabled = false;
                return;
            }

            if (_cpuDeckSelectView == null)
            {
                Debug.LogError("CpuDeckSelectViewが設定されていません。", this);
                Release();
                enabled = false;
                return;
            }

            _cpuDeckSelectPresenter = new CpuDeckSelectPresenter(
                _cpuDeckSelectView,
                _gameFlow,
                MasterDataAccessor.Instance,
                _deckRuleId,
                TryStartPresetBattleAsync);

            if (!_cpuDeckSelectPresenter.TryInitialize())
            {
                Debug.LogError("CpuDeckSelectPresenterを初期化できませんでした。", this);
                Release();
                enabled = false;
                return;
            }

            if (_onlineMenuView == null)
            {
                Debug.LogError("OnlineMenuViewが設定されていません。", this);
                Release();
                enabled = false;
                return;
            }

            _onlineMenuPresenter = new OnlineMenuPresenter(_onlineMenuView, _gameFlow);

            if (!_onlineMenuPresenter.TryInitialize())
            {
                Debug.LogError("OnlineMenuPresenterを初期化できませんでした。", this);
                Release();
                enabled = false;
                return;
            }

            if (_battleView == null)
            {
                Debug.LogError("BattleViewが設定されていません。", this);
                Release();
                enabled = false;
                return;
            }

            // オフライン用の準備処理を接続
            // TODO LESSON07-01: オンライン用の準備処理を追加し、同一PCの2プロセスを接続する。
            // 第7回・1コマ目: 同一PCの別認証・別保存先の2プロセスをRelayで接続する。
            // IBattlePreparationのオンライン用実装を追加し、接続完了までローディングで待つ。
            // TODO LESSON07-02: 第7回・2コマ目で指示送信・ホストでの計算・確定結果の通知を接続する。
            // クライアントはHPを独自に確定しない。ホストの結果をModelへ反映し、同じ結果を表示する。
            // オンラインではCPUの自動行動を止め、各接続先と操作する陣営を対応させる。
            // TODO LESSON08-02: 切断通知と終了処理を接続する。
            // 第8回・2コマ目: 切断時は入力を止め、案内を出し、通信の購読とリソースを解放する。
            // タイトルへ戻る経路を用意し、途中参加・再接続・ホスト移行は今回の範囲に含めない。
            // TODO LESSON08-03: 通信受付側で送信者と陣営を照合し、重複・古い指示を拒否する。
            // 結果にも順序を識別する番号を持たせ、同じ結果の再適用と古い結果への巻き戻りを防ぐ。
            var preparation = new OfflineBattlePreparation();
            
            _battleLoading = new BattleLoadingController(_gameFlow, preparation);

            if (_campaignView == null)
            {
                Debug.LogError("CpuCampaignViewが設定されていません。", this);
                Release();
                enabled = false;
                return;
            }

            _campaignPresenter = new CpuCampaignPresenter(
                _campaignView, _gameFlow, MasterDataAccessor.Instance,
                GetCampaign, TryStartNextCampaignBattleAsync, EndCampaignToTitle);
            if (!_campaignPresenter.TryInitialize())
            {
                Debug.LogError("CpuCampaignPresenterを初期化できませんでした。", this);
                Release();
                enabled = false;
                return;
            }

            _campaignView.RetirePromptChanged += HandleCampaignRetirePrompt;

            if (_resultView == null)
            {
                Debug.LogError("ResultViewが設定されていません。", this);
                Release();
                enabled = false;
                return;
            }

            // 戦闘画面と同じFirstをプレイヤーの陣営として扱う
            _resultPresenter = new ResultPresenter(
                _resultView,
                _gameFlow,
                ContinueCampaignResultAsync,
                BattleSide.First,
                EndCampaignToTitle);

            if (!_resultPresenter.TryInitialize())
            {
                Debug.LogError("ResultPresenterを初期化できませんでした。", this);
                Release();
                enabled = false;
                return;
            }

            if (!TryRegisterUISelections())
            {
                Release();
                enabled = false;
                return;
            }

            InitializeGameAsync().Forget();
        }

        /// <summary>
        /// 終了確認後にアプリを終了。Editorでは再生を停止
        /// </summary>
        private void QuitGame()
        {
            if (_isReleased || CurrentState != GameState.Title)
            {
                return;
            }

#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        /// <summary>
        /// CPU連戦の途中データから再開できるか取得
        /// </summary>
        private bool CanResumeCpuCampaign()
        {
            return CanResumeBattle;
        }

        /// <summary>
        /// 各画面の選択管理を表示更新の順序で登録
        /// </summary>
        private bool TryRegisterUISelections()
        {
            if (_uiSelectionControllers == null || _uiSelectionControllers.Length == 0)
            {
                Debug.LogError("UI選択管理が設定されていません。", this);
                return false;
            }

            foreach (UiSelectionController controller in _uiSelectionControllers)
            {
                if (controller == null)
                {
                    Debug.LogError("UI選択管理に未設定の要素があります。", this);
                    return false;
                }

                // 戦闘処理や演出の更新後に、操作可能なUIを確認する
                if (!_scheduler.TryRegisterUpdate(controller, out var registration, UpdateOrder.Input))
                {
                    Debug.LogError("UI選択管理の更新登録に失敗しました。", this);
                    return false;
                }

                // ゲーム終了時にまとめて登録を解除
                _registrations.Add(registration);
            }

            return true;
        }

        private async UniTaskVoid InitializeGameAsync()
        {
            if (!_gameFlow.TryBeginStartup())
            {
                return;
            }

            if (!TryInitializeBattleSession()) {
                _gameFlow.TryFailStartup();
                return;
            }

            // マスタ読み込みと戦闘作成の結果
            bool succeeded = await LoadMasterDataAsync();
            
            // 待機中に破棄された場合は、そのまま終了する
            if (_isReleased)
            {
                return;
            }

            if (!succeeded)
            {
                Debug.LogError("マスタを初期化できませんでした。", this);
                _gameFlow.TryFailStartup();
                return;
            }
            
            _gameFlow.TryCompleteStartup();
        }
        
        /// <summary>
        /// 使用するマスタを登録し、読み込み完了まで待機
        /// </summary>
        private async UniTask<bool> LoadMasterDataAsync()
        {
            MasterDataAccessor accessor = MasterDataAccessor.Instance;
            if (accessor == null)
            {
                Debug.LogError("MasterDataAccessorが配置されていません。", this);
                return false;
            }
            
            // 初回だけ、このゲームで使用するマスタを登録
            if (!accessor.IsInitialized)
            {
                bool combatantsRegistered =
                    accessor.Register<BattleCombatantData, BattleCombatantDataRecord>("BattleCombatantData");
                
                bool commandRegistered = 
                    accessor.Register<BattleCommandData, BattleCommandDataRecord>("BattleCommandData");

                bool cardsRegistered =
                    accessor.Register<CardMaster, CardMasterRecord>("CardMaster");

                bool presetsRegistered =
                    accessor.Register<DeckPresetData, DeckPresetDataRecord>("DeckPresetData");

                bool deckRulesRegistered =
                    accessor.Register<DeckRuleData, DeckRuleRecord>("DeckRuleData");

                if (!combatantsRegistered || !commandRegistered || !cardsRegistered || !presetsRegistered || !deckRulesRegistered)
                {
                    Debug.LogError("マスタを登録できませんでした。登録・初期化の重複を確認してください。",this);
                    return false;
                }
            }
            
            // 初期化済みの場合も、Accessorが保持する結果を受け取る
            bool initialized = await accessor.InitializeAsync();
            if (_isReleased || accessor == null || !initialized)
            {
                return false;
            }

            return true;
        }

        /// <summary>
        /// 読み込み済みマスタから、1戦分のオブジェクトを作る。
        /// </summary>
        private bool TryComposeBattle(bool resumeSaveBattle)
        {
            // カード戦の保存・復元は第4節で接続する。
            if (resumeSaveBattle)
            {
                return false;
            }

            if (_campaign == null)
            {
                return false;
            }

            DeckValidator decks = _campaign.Decks;
            if (!_campaign.TryCreateBattle(out BattleFlowController flow, out string error))
            {
                Debug.LogError(error, this);
                return false;
            }

            _battleFlow = flow;
            _battlePresenter = new BattlePresenter(_battleView, flow, decks, BattleSide.First);
            _battlePresenter.BattleFinished += HandleBattleFinished;
            _battlePresenter.PlayerTurnReady += HandlePlayerTurnReady;
            if (!_battlePresenter.TryInitialize())
            {
                Debug.LogError("カード戦の画面を初期化できませんでした。", this);
                return false;
            }

            _battleCpu = new BattleCpuController(flow, decks, BattleSide.Second,
                _battlePresenter.TryPlayCardAsync, _battlePresenter.TryEndTurn);
            _battleCpu.Failed += HandleCpuFailed;
            if (!_scheduler.TryRegisterUpdate(_battleCpu, out _cpuRegistration, UpdateOrder.Simulation))
            {
                Debug.LogError("CPUの更新を登録できませんでした。", this);
                return false;
            }

            return true;
        }

        /// <summary>
        /// 選択したプリセットで3連戦を作り、最初の試合を開始
        /// </summary>
        /// <param name="playerPresetId">開始時のプリセットID</param>
        public UniTask<bool> TryStartPresetBattleAsync(ulong playerPresetId)
        {
            if (_isReleased || _isStartingBattle || CurrentState != GameState.CpuDeckSelect)
            {
                return UniTask.FromResult(false);
            }

            if (!CpuCampaign.TryCreate(MasterDataAccessor.Instance, _deckRuleId, playerPresetId,
                out CpuCampaign campaign, out string error))
            {
                Debug.LogError(error, this);
                return UniTask.FromResult(false);
            }

            _campaign = campaign;
            return TryBattleAsync(false);
        }

        /// <summary>
        /// 現在の連戦を取得
        /// </summary>
        private CpuCampaign GetCampaign()
        {
            return _campaign;
        }

        /// <summary>
        /// 結果画面から報酬またはクリアへ進む
        /// </summary>
        private UniTask<bool> ContinueCampaignResultAsync()
        {
            if (_isReleased || CurrentState != GameState.Result || _campaign == null)
            {
                return UniTask.FromResult(false);
            }

            if (_campaign.Phase == CampaignPhase.Reward)
            {
                return UniTask.FromResult(_gameFlow.SetupCampaignReward());
            }

            return UniTask.FromResult(_campaign.Phase == CampaignPhase.Cleared && _gameFlow.TryShowCampaignClear());
        }

        /// <summary>
        /// 報酬の確定または確定済みの次戦の再試行
        /// </summary>
        /// <param name="rewardId">交換する報酬ID。見送りはnull</param>
        /// <param name="replaceIndex">交換前のデッキ位置。見送りはnull</param>
        private UniTask<bool> TryStartNextCampaignBattleAsync(int? rewardId, int? replaceIndex)
        {
            if (_isReleased || _isStartingBattle || _campaign == null ||
                CurrentState != GameState.CampaignReward)
            {
                return UniTask.FromResult(false);
            }

            if (_campaign.Phase == CampaignPhase.Reward && !_campaign.TryAdvance(rewardId, replaceIndex))
            {
                return UniTask.FromResult(false);
            }

            if (_campaign.Phase != CampaignPhase.Battle)
            {
                return UniTask.FromResult(false);
            }

            return TryBattleAsync(false);
        }

        /// <summary>
        /// リタイア確認中はCPUの新しい行動を止める
        /// </summary>
        /// <param name="visible">リタイア確認が表示中の場合はtrue</param>
        private void HandleCampaignRetirePrompt(bool visible)
        {
            if (_isReleased)
            {
                return;
            }

            _battleCpu?.SetEnabled(!visible && CurrentState == GameState.Battle);
        }

        /// <summary>
        /// 連戦を終了し、試合のリソースを解放してタイトルへ戻る
        /// </summary>
        private void EndCampaignToTitle()
        {
            if (_isReleased || _gameFlow == null)
            {
                return;
            }

            GameState state = CurrentState;
            if (state != GameState.Battle && state != GameState.CampaignReward &&
                state != GameState.Result && state != GameState.CampaignClear)
            {
                return;
            }

            _campaign?.End();
            _campaign = null;
            ReleaseBattle();
            _battleLoading?.ReleasePreparatedResources();
            if (state == GameState.Battle || state == GameState.CampaignReward)
            {
                _gameFlow.TryReturnAfterRetire();
            }
            else
            {
                _gameFlow.TryReturnToTitle();
            }
        }

        public UniTask<bool> TryResumeBattleAsync()
        {
            return TryBattleAsync(true);
        }

        /// <summary>
        /// 開始可能な画面から、準備を経由して戦闘を開始
        /// </summary>
        /// <param name="resumeSaveBattle">保存した戦闘を再開する場合はtrue</param>
        private async UniTask<bool> TryBattleAsync(bool resumeSaveBattle)
        {
            if (_isReleased || _isStartingBattle || _gameFlow == null || _battleLoading == null)
            {
                return false;
            }

            switch (CurrentState)
            {
                case GameState.Title:
                case GameState.Result:
                case GameState.CpuDeckSelect:
                case GameState.CampaignReward:
                    break;

                case GameState.Inactive:
                case GameState.Loading:
                case GameState.Battle:
                case GameState.BattleLoading:
                case GameState.Error:
                default:
                    return false;
            }

            if (resumeSaveBattle &&
                (CurrentState != GameState.Title || !CanResumeBattle))
            {
                return false;
            }
            
            _isStartingBattle = true;
            
            // 前の戦闘の利用側を片付けてから、アセットを解放
            ReleaseBattle();

            if (!_battleLoading.ReleasePreparatedResources())
            {
                _isStartingBattle = false;
                return false;
            }

            // ローディングへ移り、戦闘に必要な準備を待つ
            bool isPrepared = await _battleLoading.TryPrepareAsync();

            if (_isReleased || !isPrepared)
            {
                _isStartingBattle = false;
                return false;
            }

            if (!TryComposeBattle(resumeSaveBattle))
            {
                ReleaseBattle();
                _battleLoading.CancelPreparation();
                _isStartingBattle = false;
                return false;
            }

            if (!_battleLoading.TryEnterBattle())
            {
                ReleaseBattle();
                _battleLoading.CancelPreparation();
                _isStartingBattle = false;
                return false;
            }

            HandlePlayerTurnReady(_battleFlow.State);

            // 戦闘画面への遷移後に、CPUの行動を許可する
            _battleCpu.SetEnabled(true);

            _isStartingBattle = false;
            return true;
        }
        
        /// <summary>
        /// ローディング中の戦闘準備に中断を指示
        /// </summary>
        public void CancelBattlePreparation()
        {
            if (_isReleased)
            {
                return;
            }

            _battleLoading?.CancelPreparation();
        }

        /// <summary>
        /// 1戦分の演出・購読・オブジェクトを片付ける
        /// </summary>
        private void ReleaseBattle()
        {
            // CPUの更新登録を先に解除
            _cpuRegistration?.Dispose();
            _cpuRegistration = null;

            // CPUの購読と参照を解放
            if (_battleCpu != null)
            {
                _battleCpu.Failed -= HandleCpuFailed;
                _battleCpu.Dispose();
                _battleCpu = null;
            }

            // 新しい画面操作を止める
            if (_battleView != null)
            {
                _battleView.SetInputEnabled(false);
            }

            // モデルの参照を外す前に、演出の中断と購読解除を行う
            if (_battlePresenter != null)
            {
                _battlePresenter.BattleFinished -= HandleBattleFinished;
                _battlePresenter.PlayerTurnReady -= HandlePlayerTurnReady;
                _battlePresenter.Dispose();
                _battlePresenter = null;
            }

            _battleFlow = null;

        }

        /// <summary>
        /// 試合結果を連戦へ反映して結果画面を開く
        /// </summary>
        /// <param name="state">現在の試合の決着状態</param>
        private void HandleBattleFinished(BattleState state)
        {
            if (_isReleased || state == null || !state.IsFinished ||
                _gameFlow.CurrentState != GameState.Battle ||
                !ReferenceEquals(state, _battleFlow?.State))
            {
                return;
            }

            if (_campaign != null && !_campaign.TryFinishBattle(state))
            {
                return;
            }

            _battleCpu?.SetEnabled(false);
            bool hasNext = _campaign != null &&
                (_campaign.Phase == CampaignPhase.Reward || _campaign.Phase == CampaignPhase.Cleared);
            string nextLabel = _campaign?.Phase == CampaignPhase.Cleared ? "連戦クリアへ" : "報酬を選ぶ";
            if (_resultPresenter == null || !_resultPresenter.TrySetResult(state, nextLabel, hasNext))
            {
                Debug.LogError("戦闘結果を設定できませんでした。", this);
                return;
            }

            _gameFlow.TryShowResult();
        }

        /// <summary>
        /// CPUが停止した原因を出力する
        /// </summary>
        private void HandleCpuFailed(string message)
        {
            if (_isReleased)
            {
                return;
            }

            Debug.LogError($"CPUの行動処理が停止しました：{message}", this);
        }

        /// <summary>
        /// 所有する更新基盤と登録を解放
        /// </summary>
        private void Release()
        {
            if (_isReleased)
            {
                return;
            }
            
            // 非同期処理が完了しても、戦闘を作り直さないようにする
            _isReleased = true;
            
            // 自分が初期化したRunnerだけを停止する
            if (_ownsRunner && _runner != null)
            {
                _runner.Shutdown();
                _ownsRunner = false;
            }

            for (int i = _registrations.Count - 1; i >= 0; i--)
            {
                _registrations[i].Dispose();
            }
            
            _registrations.Clear();
            
            // 利用側を先に終了させてから、準備処理を破棄する。
            ReleaseBattle();

            _battleLoading?.Dispose();
            _battleLoading = null;

            // 今後、画面Presenterの購読解除もここへ追加する。
            _gameScreenPresenter?.Dispose();
            _gameScreenPresenter = null;
            _titlePresenter?.Dispose();
            _titlePresenter = null;
            _cpuMenuPresenter?.Dispose();
            _cpuMenuPresenter = null;
            _cpuDeckSelectPresenter?.Dispose();
            _cpuDeckSelectPresenter = null;
            if (_campaignView != null)
            {
                _campaignView.RetirePromptChanged -= HandleCampaignRetirePrompt;
            }
            _campaignPresenter?.Dispose();
            _campaignPresenter = null;
            _campaign = null;
            _onlineMenuPresenter?.Dispose();
            _onlineMenuPresenter = null;
            _resultPresenter?.Dispose();
            _resultPresenter = null;

            _scheduler?.Dispose();
            _scheduler = null;
        }

        /// <summary>
        /// 破棄時に所有するリソースを解放
        /// </summary>
        private void OnDestroy()
        {
            SaveBattleSessionIfNeeded();
            Release();
        }

        private bool TryInitializeBattleSession()
        {
            string dirPath = Path.Combine(Application.persistentDataPath, "Save");
            ISaveStorage storage = new JsonFileSaveStorage(dirPath);
            _battleSessionService = new BattleSessionService(storage);
            if (!_battleSessionService.TryLoad())
            {
                Debug.LogError("途中のバトルを読み込めませんでした。");
                return false;
            }

            Debug.Log(_battleSessionService.HasResumeData
                ? "途中のバトルがあります。"
                : "新しいバトルで開始します。");
            return true;
        }

        private void SaveBattleSessionIfNeeded()
        {
            if (_battleSessionService == null || !_battleSessionService.HasUnsavedChanges)
            {
                return;
            }

            bool saved = _battleSessionService.TrySave();
            if (!saved)
            {
                Debug.LogWarning("途中のバトルを保存できませんでした。");
            }
        }

        private void HandlePlayerTurnReady(BattleState state)
        {
            if (_isReleased || CurrentState != GameState.Battle)
            {
                return;
            }

            if (_battleSessionService == null) {
                return;
            }

            if (_battleFlow == null || !_battleFlow.CanAcceptInput) {
                return;
            }

            if (state == null || state.IsCardBattle || state.IsFinished || state.ActionSide != BattleSide.First) {
                return;
            }

            if (!ReferenceEquals(state, _battleFlow?.State)) {
                return;
            }

            bool captured = _battleSessionService.TryCapture(state, _activeFirstCombatantId, _activeSecondCombatantId);
            Debug.Log($"[Save_3 写し取り]成功={captured}");

            if (captured) {
                SaveBattleSessionIfNeeded();
            }
        }
    }   
}
