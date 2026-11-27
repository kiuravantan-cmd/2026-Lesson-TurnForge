using Cysharp.Threading.Tasks;
using System;
using TF.GameFlow;

namespace TF.UI.CpuMenu
{
    /// <summary>
    /// CPUメニューの操作を画面遷移と連戦の再開へ接続
    /// </summary>
    public sealed class CpuMenuPresenter : IDisposable
    {
        /// <summary>
        /// CPUメニューの操作受付と表示
        /// </summary>
        private readonly CpuMenuView _view;

        /// <summary>
        /// ゲーム全体の進行管理
        /// </summary>
        private readonly GameFlowController _gameFlow;

        /// <summary>
        /// 保存した連戦を再開できるか調べる処理
        /// </summary>
        private readonly Func<bool> _canResume;

        /// <summary>
        /// 保存した連戦を復元して画面へ進む処理
        /// </summary>
        private readonly Func<UniTask<bool>> _resumeCampaignAsync;

        /// <summary>
        /// 操作通知を購読しているか
        /// </summary>
        private bool _isInitialized;

        /// <summary>
        /// 連戦の再開処理を待っているか
        /// </summary>
        private bool _isResuming;

        /// <summary>
        /// 破棄済みか
        /// </summary>
        private bool _isDisposed;

        /// <summary>
        /// 画面・進行管理・再開処理を受け取る
        /// </summary>
        /// <param name="view">CPUメニューの操作受付と表示</param>
        /// <param name="gameFlow">ゲーム全体の進行管理</param>
        /// <param name="canResume">再開できるか調べる処理</param>
        /// <param name="resumeCampaignAsync">連戦を再開する処理</param>
        public CpuMenuPresenter (
            CpuMenuView view,
            GameFlowController gameFlow,
            Func<bool> canResume,
            Func<UniTask<bool>> resumeCampaignAsync)
        {
            _view = view;
            _gameFlow = gameFlow;
            _canResume = canResume;
            _resumeCampaignAsync = resumeCampaignAsync;
        }

        /// <summary>
        /// 操作と状態変更の購読を開始
        /// </summary>
        public bool TryInitialize()
        {
            if (_isDisposed || _view == null || _gameFlow == null || _canResume == null || _resumeCampaignAsync == null)
            {
                return false;
            }

            if (_isInitialized)
            {
                return true;
            }

            _view.NewGameRequested += HandleNewGameRequested;
            _view.ResumeRequested += HandleResumeRequested;
            _view.BackRequested += HandleBackRequested;
            _gameFlow.StateChanged += HandleStateChanged;
            _isInitialized = true;

            _view.SetMessage(string.Empty);
            RefreshInput();
            return true;
        }

        /// <summary>
        /// CPUメニューの操作を受け付けられるか調べる
        /// </summary>
        private bool CanHandle()
        {
            return !_isDisposed
                && _isInitialized
                && _view != null
                && !_isResuming
                && _gameFlow.CurrentState == GameState.CpuMenu;
        }

        /// <summary>
        /// 新しい連戦のプリセット選択へ進む
        /// </summary>
        private void HandleNewGameRequested()
        {
            if (!CanHandle())
            {
                return;
            }

            _view.SetMessage(string.Empty);
            _gameFlow.TryOpenCpuDeckSelect();
        }

        /// <summary>
        /// 保存した連戦の再開を開始
        /// </summary>
        private void HandleResumeRequested()
        {
            if (!CanHandle())
            {
                return;
            }

            if (!_canResume())
            {
                RefreshInput();
                _view.SetMessage("再開できる連戦データがありません。");
                return;
            }

            _isResuming = true;
            RefreshInput();
            _view.SetMessage("保存データを読み込んでいます。");
            ResumeAsync().Forget();

        }

        /// <summary>
        /// 再開処理を待ち、失敗時は操作を戻す
        /// </summary>
        private async UniTaskVoid ResumeAsync()
        {
            bool resumed = await _resumeCampaignAsync();
            _isResuming = false;

            if (_isDisposed || _view == null)
            {
                return;
            }

            RefreshInput();
            
            if (!resumed && _gameFlow.CurrentState == GameState.CpuMenu)
            {
                _view.SetMessage("連戦を再開できませんでした。保存データを確認してください。");
            }
        }

        /// <summary>
        /// タイトルへ戻る
        /// </summary>
        private void HandleBackRequested()
        {
            if (!CanHandle())
            {
                return;
            }

            _gameFlow.TryBackFromMenu();
        }

        /// <summary>
        /// 状態変更に合わせて案内文と入力受付を更新
        /// </summary>
        /// <param name="state">変更後のゲーム状態</param>
        private void HandleStateChanged(GameState state)
        {
            if (_isDisposed || _view == null)
            {
                return;
            }

            if (state == GameState.CpuMenu && !_isResuming)
            {
                _view.SetMessage(string.Empty);
            }

            RefreshInput();
        }

        /// <summary>
        /// 表示中かつ再開処理中でない場合だけ操作を許可
        /// </summary>
        private void RefreshInput()
        {
            _view.SetResumeAvailable(_canResume());
            _view.SetInputEnabled(!_isResuming && _gameFlow.CurrentState == GameState.CpuMenu);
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

            if (_gameFlow != null)
            {
                _gameFlow.StateChanged -= HandleStateChanged;
            }

            if (_view != null)
            {
                _view.NewGameRequested -= HandleNewGameRequested;
                _view.ResumeRequested -= HandleResumeRequested;
                _view.BackRequested -= HandleBackRequested;
                _view.SetInputEnabled(false);
            }

            _isInitialized = false;
        }
    }
}
