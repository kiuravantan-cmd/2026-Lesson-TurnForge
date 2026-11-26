using System;
using TF.GameFlow;

namespace TF.UI.Title
{
    /// <summary>
    /// タイトルの操作を画面遷移とゲーム終了へ接続
    /// </summary>
    public sealed class TitlePresenter : IDisposable
    {
        /// <summary>
        /// タイトル画面の操作受付
        /// </summary>
        private readonly ITitleView _view;

        /// <summary>
        /// ゲーム全体の進行管理
        /// </summary>
        private readonly GameFlowController _gameFlow;

        /// <summary>
        /// 確認後に呼び出すゲーム終了処理
        /// </summary>
        private readonly Action _quitGame;

        /// <summary>
        /// 操作通知を購読しているか
        /// </summary>
        private bool _isInitialized;

        /// <summary>
        /// 破棄済みか
        /// </summary>
        private bool _isDisposed;

        /// <summary>
        /// 画面・進行管理・終了処理を受け取る
        /// </summary>
        /// <param name="view">タイトル画面の操作受付</param>
        /// <param name="gameFlow">ゲーム全体の進行管理</param>
        /// <param name="quitGame">確認後に実行するゲーム終了処理</param>
        public TitlePresenter(ITitleView view, GameFlowController gameFlow, Action quitGame)
        {
            _view = view;
            _gameFlow = gameFlow;
            _quitGame = quitGame;
        }

        /// <summary>
        /// 操作と状態変更の購読を開始
        /// </summary>
        public bool TryInitialize()
        {
            if (_isDisposed || _view == null || _gameFlow == null || _quitGame == null)
            {
                return false;
            }

            if (_isInitialized)
            {
                return true;
            }

            _view.CpuRequested += HandleCpuRequested;
            _view.OnlineRequested += HandleOnlineRequested;
            _view.DeckEditRequested += HandleDeckEditRequested;
            _view.QuitRequested += HandleQuitRequested;
            _gameFlow.StateChanged += HandleStateChanged;
            _isInitialized = true;
            RefreshInput();
            return true;
        }

        /// <summary>
        /// タイトルの操作を受け付けられるか
        /// </summary>
        private bool CanHandle()
        {
            return !_isDisposed && _isInitialized && _gameFlow.CurrentState == GameState.Title;
        }

        /// <summary>
        /// CPU対戦メニューへ進む
        /// </summary>
        private void HandleCpuRequested()
        {
            if (CanHandle())
            {
                _gameFlow.TryOpenCpuMenu();
            }
        }

        /// <summary>
        /// オンライン対戦メニューへ進む
        /// </summary>
        private void HandleOnlineRequested()
        {
            if (CanHandle())
            {
                _gameFlow.TryOpenOnlineMenu();
            }
        }

        /// <summary>
        /// デッキ編成へ進む
        /// </summary>
        private void HandleDeckEditRequested()
        {
            if (CanHandle())
            {
                _gameFlow.TryOpenDeckEdit();
            }
        }

        /// <summary>
        /// 終了確認後にゲームを終了
        /// </summary>
        private void HandleQuitRequested()
        {
            if (!CanHandle())
            {
                return;
            }

            _view.SetInputEnabled(false);
            _quitGame();
        }

        /// <summary>
        /// 状態変更に合わせて入力受付を更新
        /// </summary>
        /// <param name="state">変更後のゲーム状態</param>
        private void HandleStateChanged(GameState state)
        {
            if (!_isDisposed)
            {
                RefreshInput();
            }
        }

        /// <summary>
        /// タイトル表示中だけ入力を許可
        /// </summary>
        private void RefreshInput()
        {
            _view.SetInputEnabled(_gameFlow.CurrentState == GameState.Title);
        }

        /// <summary>
        /// 操作と状態変更の購読を解除
        /// </summary>
        public void Dispose()
        {
            if (_isDisposed)
            {
                return;
            }

            _isDisposed = true;
            if (!_isInitialized)
            {
                return;
            }

            _gameFlow.StateChanged -= HandleStateChanged;
            _view.CpuRequested -= HandleCpuRequested;
            _view.OnlineRequested -= HandleOnlineRequested;
            _view.DeckEditRequested -= HandleDeckEditRequested;
            _view.QuitRequested -= HandleQuitRequested;
            _isInitialized = false;
            _view.SetInputEnabled(false);
        }
    }
}
