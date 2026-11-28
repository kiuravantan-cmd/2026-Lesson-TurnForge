using System;

namespace TF.GameFlow
{
    /// <summary>
    /// ゲーム全体の状態と、許可された画面遷移を管理
    /// </summary>
    public sealed class GameFlowController
    {
        /// <summary>
        /// 状態変更を通知しているか
        /// </summary>
        private bool _isNotifying = false;

        /// <summary>
        /// 戦闘準備を中断したときの戻り先
        /// </summary>
        private GameState _battleLoadingOrigin = GameState.Title;

        /// <summary>
        /// 現在の進行段階
        /// </summary>
        public GameState CurrentState { get; private set; } = GameState.Inactive;
        
        /// <summary>
        /// 状態が変更された後に通知するイベント
        /// </summary>
        public event Action<GameState> StateChanged;

        /// <summary>
        /// 起動時に読み込みを開始
        /// </summary>
        public bool TryBeginStartup()
        {
            return TryTransition(GameState.Inactive, GameState.Loading);
        }
        
        /// <summary>
        /// 起動準備を完了し、タイトルへ進む
        /// </summary>
        public bool TryCompleteStartup()
        {
            return TryTransition(GameState.Loading, GameState.Title);
        }

        /// <summary>
        /// 起動準備の失敗を確定する
        /// </summary>
        public bool TryFailStartup()
        {
            return TryTransition(GameState.Loading, GameState.Error);
        }

        /// <summary>
        /// タイトルからCPU対戦メニューを開く
        /// </summary>
        /// <returns></returns>
        public bool TryOpenCpuMenu()
        {
            return TryTransition(GameState.Title, GameState.CpuMenu);
        }

        /// <summary>
        /// CPUメニューから新しい連戦のプリセット選択へ進む
        /// </summary>
        public bool TryOpenCpuDeckSelect()
        {
            return TryTransition(GameState.CpuMenu, GameState.CpuDeckSelect);
        }

        /// <summary>
        /// タイトルからオンライン対戦メニューを開く
        /// </summary>
        public bool TryOpenOnlineMenu()
        {
            return TryTransition(GameState.Title, GameState.OnlineMenu);
        }

        /// <summary>
        /// ルーム作成の設定を開く
        /// </summary>
        public bool TryOpenRoomCreation()
        {
            return TryTransition(GameState.OnlineMenu, GameState.CreateRoom);
        }

        /// <summary>
        /// 参加コードの入力を開く
        /// </summary>
        public bool TryOpenRoomJoin()
        {
            return TryTransition(GameState.OnlineMenu, GameState.JoinRoom);
        }

        /// <summary>
        /// ルームへの接続成功後に待機画面へ進む
        /// </summary>
        public bool TryEnterLobby()
        {
            switch (CurrentState)
            {
                case GameState.CreateRoom:
                case GameState.JoinRoom:
                    return TryTransition(CurrentState, GameState.RoomLobby);

                default:
                    break;
            }

            return false;
        }

        /// <summary>
        /// 開始できる画面から戦闘の準備へ進む
        /// </summary>
        public bool TryBeginBattleLoading()
        {
            if (_isNotifying)
            {
                return false;
            }

            switch (CurrentState)
            {
                // 既存の開始・再戦を、メニュー接続の変更まで維持する。
                case GameState.Title:
                case GameState.Result:

                // 保存した戦闘の再開。
                case GameState.CpuMenu:

                // 新しい連戦の開始。
                case GameState.CpuDeckSelect:

                // 報酬確定後の次の戦闘。
                case GameState.CampaignReward:

                // オンライン対戦の開始。
                case GameState.RoomLobby:
                    _battleLoadingOrigin = CurrentState;
                    return TryTransition(CurrentState, GameState.BattleLoading);

                default:
                    break;
            }

            return false;
        }

        /// <summary>
        /// 準備完了後に戦闘画面へ進む
        /// </summary>
        public bool TryCompleteBattleLoading()
        {
            return TryTransition(GameState.BattleLoading, GameState.Battle);
        }

        /// <summary>
        /// 準備を中断した場合は、開始前の画面へ戻る
        /// </summary>
        public bool TryCancelBattleLoading()
        {
            return TryTransition(GameState.BattleLoading, _battleLoadingOrigin);
        }

        /// <summary>
        /// 戦闘と最後の演出が終わった後、結果を表示する
        /// </summary>
        public bool TryShowResult()
        {
            return TryTransition(GameState.Battle, GameState.Result);
        }

        /// <summary>
        /// 結果から連戦の報酬選択へ進む
        /// </summary>
        public bool SetupCampaignReward()
        {
            return TryTransition(GameState.Result, GameState.CampaignReward);
        }

        /// <summary>
        /// 結果から連戦クリアへ進む
        /// </summary>
        public bool TryShowCampaignClear()
        {
            return TryTransition(GameState.Result, GameState.CampaignClear);
        }

        /// <summary>
        /// 保存した連戦を復元した後、CPUメニューから報酬画面へ進む
        /// </summary>
        public bool TryResumeCampaignReward()
        {
            return TryTransition(GameState.CpuMenu, GameState.CampaignReward);
        }

        /// <summary>
        /// 結果または連戦クリアからタイトルへ戻る
        /// </summary>
        public bool TryReturnToTitle()
        {
            switch (CurrentState)
            {
                case GameState.Result:
                case GameState.CampaignClear:
                    return TryTransition(CurrentState, GameState.Title);

                default:
                    break;
            }

            return false;
        }

        /// <summary>
        /// 途中保存が成功した後にタイトルへ戻る
        /// </summary>
        public bool TryReturnAfterSave()
        {
            switch (CurrentState)
            {
                case GameState.Battle:
                case GameState.CampaignReward:
                    return TryTransition(CurrentState, GameState.Title);

                default:
                    break;
            }

            return false;
        }

        /// <summary>
        /// リタイアが確定した連戦からタイトルへ戻る
        /// </summary>
        public bool TryReturnAfterRetire()
        {
            if (CurrentState == GameState.Battle || CurrentState == GameState.CampaignReward)
            {
                return TryTransition(CurrentState, GameState.Title);
            }

            return false;
        }

        /// <summary>
        /// 各メニューから一つ前の画面へ戻る
        /// </summary>
        public bool TryBackFromMenu()
        {
            switch (CurrentState)
            {
                case GameState.CpuDeckSelect:
                    return TryTransition(CurrentState, GameState.CpuMenu);

                case GameState.CreateRoom:
                case GameState.JoinRoom:
                case GameState.RoomLobby:
                    return TryTransition(CurrentState, GameState.OnlineMenu);

                case GameState.CpuMenu:
                case GameState.OnlineMenu:
                case GameState.CampaignClear:
                    return TryTransition(CurrentState, GameState.Title);

                default:
                    break;
            }

            return false;
        }

        /// <summary>
        /// 現在の状態を照合して変更し、通知する
        /// </summary>
        private bool TryTransition(GameState expectedState, GameState nextState)
        {
            if (_isNotifying || CurrentState != expectedState)
            {
                return false;
            }
            
            CurrentState = nextState;
            _isNotifying = true;

            try
            {
                StateChanged?.Invoke(CurrentState);
            }
            finally
            {
                // 通知先で問題が起きた場合も、通知中のフラグを戻す。
                _isNotifying = false;
            }

            return true;
        }
    }
}