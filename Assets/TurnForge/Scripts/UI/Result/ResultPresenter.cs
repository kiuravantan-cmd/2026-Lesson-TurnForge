using System;
using Cysharp.Threading.Tasks;
using TF.Battle;
using TF.Battle.Models;
using TF.GameFlow;

namespace TF.UI.Result
{
    /// <summary>
    /// 戦闘結果の表示と、次画面への進行・タイトルへの遷移を接続
    /// </summary>
    public sealed class ResultPresenter : IDisposable
    {
        /// <summary>
        /// 結果画面の表示と操作通知
        /// </summary>
        private readonly ResultView _view;

        /// <summary>
        /// ゲーム全体の進行管理
        /// </summary>
        private readonly GameFlowController _gameFlow;

        /// <summary>
        /// ローディングを経由して戦闘を開始する処理
        /// </summary>
        private readonly Func<UniTask<bool>> _continueAsync;

        /// <summary>
        /// 勝敗表示の基準となるプレイヤーの陣営
        /// </summary>
        private readonly BattleSide _playerSide;

        /// <summary>
        /// 結果から連戦を終了してタイトルへ戻る処理
        /// </summary>
        private readonly Action _returnToTitle;

        /// <summary>
        /// イベントを購読しているか
        /// </summary>
        private bool _isInitialized;

        /// <summary>
        /// 表示する結果が設定されているか
        /// </summary>
        private bool _hasResult;

        /// <summary>
        /// 次画面への進行の開始処理が進行中か
        /// </summary>
        private bool _isStarting;

        /// <summary>
        /// このPresenterが破棄されたか
        /// </summary>
        private bool _isDisposed;

        /// <summary>
        /// 結果画面の操作を受け付けられるか
        /// </summary>
        private bool CanAcceptInput =>
            _isDisposed == false &&
            _isInitialized &&
            _hasResult &&
            _isStarting == false &&
            _gameFlow != null &&
            _gameFlow.CurrentState == GameState.Result;

        /// <summary>
        /// 表示・進行管理・次画面への進行処理・プレイヤーの陣営を受け取る
        /// </summary>
        /// <param name="view">結果画面の操作受付と表示</param>
        /// <param name="gameFlow">ゲーム全体の進行管理</param>
        /// <param name="continueAsync">次画面への進行を開始する処理</param>
        /// <param name="playerSide">プレイヤーが操作する陣営</param>
        /// <param name="returnToTitle">連戦を終了してタイトルへ戻る処理</param>
        public ResultPresenter (
            ResultView view,
            GameFlowController gameFlow,
            Func<UniTask<bool>> continueAsync,
            BattleSide playerSide,
            Action returnToTitle)
        {
            _view = view;
            _gameFlow = gameFlow;
            _continueAsync = continueAsync;
            _playerSide = playerSide;
            _returnToTitle = returnToTitle;
        }

        /// <summary>
        /// 結果操作と画面遷移の通知を購読
        /// </summary>
        public bool TryInitialize()
        {
            if (_isDisposed ||
                _view == null ||
                _gameFlow == null ||
                _continueAsync == null || _returnToTitle == null)
            {
                return false;
            }

            if (_playerSide != BattleSide.First && _playerSide != BattleSide.Second)
            {
                return false;
            }

            if (_isInitialized)
            {
                return true;
            }

            _view.ContinueRequested += HandleContinueRequested;
            _view.ReturnToTitleRequested += HandleReturnToTitleRequested;
            _gameFlow.StateChanged += HandleStateChanged;
            _isInitialized = true;

            RefreshInput();
            return true;
        }

        /// <summary>
        /// バトル終了時の勝敗とターン番号を画面に表示する
        /// </summary>
        /// <param name="state">決着した戦闘状態</param>
        /// <param name="continueLabel">次へ進むボタンの表示文</param>
        /// <param name="canContinue">報酬またはクリアへ進める場合はtrue</param>
        public bool TrySetResult(BattleState state, string continueLabel, bool canContinue)
        {
            if (_isDisposed ||
                _isInitialized == false ||
                state == null ||
                state.IsFinished == false ||
                state.FirstCombatant == null ||
                state.SecondCombatant == null)
            {
                return false;
            }

            // 戦闘終了時または結果画面でのみ設定を受け付ける
            switch (_gameFlow.CurrentState)
            {
                case GameState.Battle:
                case GameState.Result:
                    break;

                default:
                    return false;
            }

            if (state.Outcome == BattleOutcome.Playing)
            {
                return false;
            }
            BattleOutcome playerWin = _playerSide == BattleSide.First
                ? BattleOutcome.FirstWin : BattleOutcome.SecondWin;
            string resultMessage = state.Outcome == BattleOutcome.Draw
                ? "引き分け" : state.Outcome == playerWin ? "勝利" : "敗北";

            _view.Render(resultMessage, state.TurnNumber);
            _view.SetContinueAction(continueLabel, canContinue);
            _hasResult = true;

            RefreshInput();
            return true;
        }

        /// <summary>
        /// 結果画面からの次画面への進行指示を受け付ける
        /// </summary>
        private void HandleContinueRequested()
        {
            if (!CanAcceptInput)
            {
                return;
            }

            // 非同期処理の開始前に両方のボタンを無効
            _isStarting = true;
            RefreshInput();

            StartBattleAsync().Forget();
        }

        /// <summary>
        /// 次画面への進行処理の完了後、現在の状態に合わせて入力を更新
        /// </summary>
        private async UniTaskVoid StartBattleAsync()
        {
            // 成功・失敗に伴う画面遷移は開始処理側が担当
            await _continueAsync();

            _isStarting = false;

            if (_isDisposed || _view == null)
            {
                return;
            }

            RefreshInput();
        }

        /// <summary>
        /// 結果画面からタイトルへ戻る
        /// </summary>
        private void HandleReturnToTitleRequested()
        {
            if (!CanAcceptInput)
            {
                return;
            }

            _returnToTitle();
        }

        /// <summary>
        /// 画面遷移に合わせて結果の有効性と入力受付を更新
        /// </summary>
        private void HandleStateChanged(GameState state)
        {
            if (_isDisposed)
            {
                return;
            }

            // タイトルへ戻った場合や次の戦闘開始時に古い結果を無効化
            switch (state)
            {
                case GameState.Title:
                case GameState.Battle:
                    _hasResult = false;
                    break;
            }

            RefreshInput();
        }

        /// <summary>
        /// 結果設定済みで、次画面への進行処理中でない場合だけ操作を許可
        /// </summary>
        private void RefreshInput()
        {
            _view.SetInputEnabled(CanAcceptInput);
        }

        /// <summary>
        /// 操作を停止し、イベントの購読を解除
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
                _view.ContinueRequested -= HandleContinueRequested;
                _view.ReturnToTitleRequested -= HandleReturnToTitleRequested;
                _view.SetInputEnabled(false);
            }

            _isInitialized = false;
        }

    }
}
