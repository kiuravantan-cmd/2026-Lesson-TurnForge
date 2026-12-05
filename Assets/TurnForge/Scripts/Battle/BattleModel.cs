using R3;
using System;
using TF.Battle.Commands;
using TF.Battle.Models;
using TF.Battle.Rules;
using UnityEngine.Events;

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
        /// 現在の戦闘状態（プロパティ）
        /// </summary>
        public BattleState CurrentState => _currentState.Value;

        public ReadOnlyReactiveProperty<BattleState> StateChanged => _currentState;

        private bool _isDisposed;

        /// <summary>
        /// 戦闘ルールと初期状態を受け取る
        /// </summary>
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

            _currentState.Value = result.NextState;
            return true;
        }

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
