using System;
using TF.GameFlow;

namespace TF.UI.OnlineMenu
{
    /// <summary>
    /// オンライン対戦メニューの戻る操作を画面遷移へ接続
    /// </summary>
    public sealed class OnlineMenuPresenter : IDisposable
    {
        /// <summary>
        /// オンライン対戦メニューの操作受付
        /// </summary>
        private readonly OnlineMenuView _view;

        /// <summary>
        /// ゲーム全体の進行管理
        /// </summary>
        private readonly GameFlowController _gameFlow;

        /// <summary>
        /// 操作通知を購読しているか
        /// </summary>
        private bool _isInitialized;

        /// <summary>
        /// 破棄済みか
        /// </summary>
        private bool _isDisposed;

        /// <summary>
        /// メニューと進行管理を受け取る
        /// </summary>
        /// <param name="view">オンライン対戦メニューの操作受付</param>
        /// <param name="gameFlow">ゲーム全体の進行管理</param>
        public OnlineMenuPresenter(OnlineMenuView view, GameFlowController gameFlow)
        {
            _view = view;
            _gameFlow = gameFlow;
        }

        /// <summary>
        /// 操作と状態変更の購読を開始
        /// </summary>
        public bool TryInitialize()
        {
            if (_isDisposed || _view == null || _gameFlow == null)
            {
                return false;
            }

            if (_isInitialized)
            {
                return true;
            }

            _view.BackRequested += HandleBackRequested;
            _gameFlow.StateChanged += HandleStateChanged;
            _isInitialized = true;
            RefreshInput();
            return true;
        }

        /// <summary>
        /// オンライン対戦メニューからタイトルへ戻る
        /// </summary>
        private void HandleBackRequested()
        {
            if (_isDisposed || !_isInitialized || _view == null ||
                _gameFlow.CurrentState != GameState.OnlineMenu)
            {
                return;
            }

            _gameFlow.TryBackFromMenu();
        }

        /// <summary>
        /// 状態変更に合わせて入力受付を更新
        /// </summary>
        /// <param name="state">変更後のゲーム状態</param>
        private void HandleStateChanged(GameState state)
        {
            if (_isDisposed || _view == null)
            {
                return;
            }

            RefreshInput();
        }

        /// <summary>
        /// オンライン対戦メニュー表示中だけ操作を許可
        /// </summary>
        private void RefreshInput()
        {
            _view.SetInputEnabled(_gameFlow.CurrentState == GameState.OnlineMenu);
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

            if (_view != null)
            {
                _view.BackRequested -= HandleBackRequested;
                _view.SetInputEnabled(false);
            }

            _isInitialized = false;
        }
    }
}
