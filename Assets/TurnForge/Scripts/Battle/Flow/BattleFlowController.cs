using System;
using TF.Battle.Commands;
using TF.Battle.Decks;
using TF.Battle.Models;
using TF.Battle.Rules;

namespace TF.Battle.Flow
{
    /// <summary>
    /// 行動の受付と演出待ちを含む戦闘の進行を管理
    ///
    /// 【Presenterからの呼び出しの流れ】
    /// TryStartBattle()
    ///     ↓
    /// プレイヤーまたはCPUが行動を選択
    ///     ↓
    /// TryExecute(request, out result)
    ///     ├─ false → 行動できなかった場合
    ///     └─ true  → resultを使って演出を開始
    ///                    ↓
    ///                演出が完了
    /// </summary>
    public sealed class BattleFlowController
    {
        /// <summary>
        /// 戦闘状態の更新を担当するモデル
        /// </summary>
        private readonly BattleModel _model;
        
        /// <summary>
        /// 現在の進行段階
        /// </summary>
        private BattleActionState _actionState;

        /// <summary>
        /// 演出完了を待っている行動結果
        /// </summary>
        private BattleResult _pendingResult;
        
        /// <summary>
        /// 現在の進行段階（プロパティ）
        /// </summary>
        public BattleActionState ActionState => _actionState;
        
        /// <summary>
        /// 行動の指示を受け付けられるか
        /// </summary>
        public bool CanAcceptInput => !_isNotifying && _actionState == BattleActionState.WaitingForInput;

        /// <summary>
        /// 現在の戦闘状態
        /// </summary>
        public BattleState State => _model?.CurrentState;

        /// <summary>
        /// カード戦の状態や入力受付の切り替えを通知する
        /// </summary>
        public event Action StateChanged;

        /// <summary>
        /// カード戦の状態を通知中か
        /// </summary>
        private bool _isNotifying;

        /// <summary>
        /// 使用するモデルを受け取り、開始前の状態にする
        /// </summary>
        public BattleFlowController(BattleModel model)
        {
            _model = model;
            _actionState = BattleActionState.Inactive;
        }

        /// <summary>
        /// 初期状態に応じて、入力受付または終了状態へ進む
        /// </summary>
        public bool TryStartBattle()
        {
            if (_actionState != BattleActionState.Inactive)
            {
                return false;
            }

            if (_model?.CurrentState == null)
            {
                return false;
            }

            _actionState = _model.CurrentState.IsFinished
                ? BattleActionState.Finished
                : BattleActionState.WaitingForInput;
            
            return true;
        }

        /// <summary>
        /// 受付中の行動を処理し、成功した場合は演出待ちにする。
        /// </summary>
        public bool TryExecute(BattleActionRequest request, out BattleResult result)
        {
            result = null;

            if (!CanAcceptInput)
            {
                return false;
            }
            
            // モデルの通知中にも次の指示が入らないように先に閉じる
            _actionState = BattleActionState.Resolving;

            if (!_model.TryExecute(request, out result))
            {
                _actionState = BattleActionState.WaitingForInput;
                return false;
            }

            BeginEffects(result);
            return true;
        }

        /// <summary>
        /// 対応する結果の演出が完了したら、次の受付または終了へ進む。
        /// </summary>
        public bool TryCompleteEffects(BattleResult result)
        {
            if (_isNotifying || _actionState != BattleActionState.PlayingEffects)
            {
                return false;
            }

            // 過去の演出や別の結果からの完了通知を受付ない
            if (result == null || !ReferenceEquals(result, _pendingResult))
            {
                return false;
            }

            _pendingResult = null;

            _actionState = result.NextState.IsFinished
                ? BattleActionState.Finished
                : BattleActionState.WaitingForInput;
            if (result.NextState.IsCardBattle)
            {
                NotifyStateChanged();
            }

            return true;
        }

        /// <summary>
        /// デッキから新しいカード戦を開始する
        /// </summary>
        public static bool TryStartCardBattle(DeckValidator decks, int[] first, int[] second,
            Random random, out BattleFlowController flow, out string error)
        {
            flow = null;
            var rules = new BattleRules(decks);
            if (!rules.TryCreateCardState(first, second, random, out var state, out error))
            {
                return false;
            }

            flow = new BattleFlowController(new BattleModel(rules, state));
            return flow.TryStartBattle();
        }

        /// <summary>
        /// 検証済みのカード戦の状態から進行を再開する
        /// </summary>
        public static bool TryResumeCardBattle(DeckValidator decks, BattleState state,
            out BattleFlowController flow)
        {
            flow = null;
            var rules = new BattleRules(decks);
            if (!rules.IsConfigured || state == null || !state.IsCardBattle)
            {
                return false;
            }

            flow = new BattleFlowController(new BattleModel(rules, state));
            return flow.TryStartBattle();
        }

        /// <summary>
        /// 手札の位置とIDを確認してカードを使い、演出を待つ
        /// </summary>
        public bool TryPlayCard(BattleSide actor, int index, int expectedId, out BattleResult result)
        {
            result = null;
            if (!CanAcceptInput)
            {
                return false;
            }

            _actionState = BattleActionState.Resolving;
            if (!_model.TryPlayCard(actor, index, expectedId, out result))
            {
                _actionState = BattleActionState.WaitingForInput;
                return false;
            }

            BeginEffects(result);
            NotifyStateChanged();
            return true;
        }

        /// <summary>
        /// 指定された手札を1枚残し、自分のターンを終える
        /// </summary>
        public bool TryEndCardTurn(BattleSide actor, int? keepIndex)
        {
            if (!CanAcceptInput)
            {
                return false;
            }

            _actionState = BattleActionState.Resolving;
            if (!_model.TryEndCardTurn(actor, keepIndex))
            {
                _actionState = BattleActionState.WaitingForInput;
                return false;
            }

            _actionState = State.IsFinished ? BattleActionState.Finished : BattleActionState.WaitingForInput;
            NotifyStateChanged();
            return true;
        }

        /// <summary>
        /// 再生する演出の結果を一時保存する
        /// </summary>
        private void BeginEffects(BattleResult result)
        {
            _pendingResult = result;
            _actionState = BattleActionState.PlayingEffects;
        }

        /// <summary>
        /// 通知している間は次の行動を受け付けない
        /// </summary>
        private void NotifyStateChanged()
        {
            _isNotifying = true;
            try
            {
                StateChanged?.Invoke();
            }
            finally
            {
                _isNotifying = false;
            }
        }
    }
}