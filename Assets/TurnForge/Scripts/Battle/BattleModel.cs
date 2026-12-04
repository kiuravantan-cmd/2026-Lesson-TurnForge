using System;
using R3;
using TF.Battle.Commands;
using TF.Battle.Models;
using TF.Battle.Rules;

namespace TF.Battle
{
    /// <summary>
    /// 現在のHPや行動する番を覚えておき、行動後のデータに更新する
    /// </summary>
    public sealed class BattleModel : IDisposable
    {
        /// <summary>
        /// 行動の確認と状態の計算を担当するルール
        /// </summary>
        private readonly BattleRules _rules;
        
        /// <summary>
        /// 現在の戦闘状態
        /// </summary>
        private readonly ReactiveProperty<BattleState> _currentState;

        /// <summary>
        /// このModelが終了したか。
        /// </summary>
        private bool _isDisposed;
        
        /// <summary>
        /// 現在の戦闘状態（プロパティ）
        /// </summary>
        public BattleState CurrentState => _currentState.Value;

        /// <summary>
        /// 外から値を設定できない、状態の通知元。
        /// </summary>
        public ReadOnlyReactiveProperty<BattleState> StateChanged => _currentState;
        
        /// <summary>
        /// 戦闘ルールと初期状態を受け取る
        /// </summary>
        /// <param name="rules">行動の条件と効果を計算するルール</param>
        /// <param name="initialState">新規開始または復元済みの戦闘状態</param>
        public BattleModel(BattleRules rules, BattleState initialState)
        {
            _rules = rules;
            _currentState = new ReactiveProperty<BattleState>(initialState);
        }

        /// <summary>
        /// 現在の戦闘状態で、指定したコマンドの実行条件を満たすか
        /// </summary>
        /// <param name="actor">行動する陣営</param>
        /// <param name="command">確認するコマンド</param>
        public bool CanExecute(BattleSide actor, BattleCommand command)
        {
            if (_isDisposed || _rules == null || CurrentState == null)
            {
                return false;
            }

            // 現在のターン番号を使って確認用の指示を作成
            var request = new BattleActionRequest(actor, CurrentState.TurnNumber, command);

            return _rules.CanExecute(CurrentState, request);
        }

        /// <summary>
        /// 行動が成立した場合だけ現在状態を置き換え、購読先へ通知する。
        /// </summary>
        /// <param name="request">実行する行動の指示</param>
        /// <param name="result">成立した行動の結果</param>
        public bool TryExecute(BattleActionRequest request, out BattleResult result)
        {
            result = null;
            if (_isDisposed || request == null || _rules == null || CurrentState == null)
            {
                return false;
            }

            if (!_rules.TryExecute(CurrentState, request, out result))
            {
                return false;
            }

            // Valueの置き換えで、状態の更新と通知を行う。
            _currentState.Value = result.NextState;
            return true;
        }

        /// <summary>
        /// このModelの状態通知を終了する。
        /// </summary>
        public void Dispose()
        {
            if (_isDisposed)
            {
                return;
            }

            _isDisposed = true;
            _currentState.Dispose();
        }
    }
}
