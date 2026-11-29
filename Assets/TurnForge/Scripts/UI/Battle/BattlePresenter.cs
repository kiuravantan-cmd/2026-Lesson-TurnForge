using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using TF.Battle.Decks;
using TF.Battle.Flow;
using TF.Battle.Models;
using UnityEngine.Events;

namespace TF.UI.Battle
{
    /// <summary>
    /// カード操作・表示・演出とターン進行を接続する
    /// </summary>
    public sealed class BattlePresenter : IDisposable
    {
        /// <summary>
        /// 戦闘画面
        /// </summary>
        private readonly BattleView _view;

        /// <summary>
        /// 行動受付と戦闘状態
        /// </summary>
        private readonly BattleFlowController _flow;

        /// <summary>
        /// カードマスターの検索
        /// </summary>
        private readonly DeckValidator _decks;

        /// <summary>
        /// プレイヤーが操作する側
        /// </summary>
        private readonly BattleSide _player;

        /// <summary>
        /// 終了時に演出を中断する
        /// </summary>
        private readonly CancellationTokenSource _lifetime = new CancellationTokenSource();

        /// <summary>
        /// 選択した手札の位置
        /// </summary>
        private int? _selected;

        /// <summary>
        /// 持ち越す手札の位置
        /// </summary>
        private int? _keep;

        /// <summary>
        /// 選択したカードのID、
        /// </summary>
        private int _selectedId;

        /// <summary>
        /// 入力を購読済みか
        /// </summary>
        private bool _initialized;

        /// <summary>
        /// 行動と演出の実行中か
        /// </summary>
        private bool _executing;

        /// <summary>
        /// 破棄済みか
        /// </summary>
        private bool _disposed;

        /// <summary>
        /// 演出まで終了した勝敗を通知する
        /// </summary>
        public event UnityAction<BattleState> BattleFinished;

        /// <summary>
        /// プレイヤーの入力待ちを通知する
        /// </summary>
        public event UnityAction<BattleState> PlayerTurnReady;

        /// <summary>
        /// プレイヤーの操作を受け付けられるか
        /// </summary>
        private bool CanInput =>
            _initialized
            && !_disposed
            && !_executing
            && _flow.CanAcceptInput
            && _flow.State.ActionSide == _player;

        /// <summary>
        /// プレイヤー自身の戦闘状態
        /// </summary>
        private CombatantState Own => _player == BattleSide.First
            ? _flow.State.FirstCombatant
            : _flow.State.SecondCombatant;

        /// <summary>
        /// 演出中でなく、自分の操作を待っているか
        /// </summary>
        public bool CanSave => CanInput && !_flow.State.IsFinished;

        /// <summary>
        /// 選択した手札位置。未選択は-1
        /// </summary>
        public int SelectedIndex => _selected ?? -1;

        /// <summary>
        /// 持ち越す手札位置。指定なしは-1
        /// </summary>
        public int KeepIndex => _keep ?? -1;

        /// <summary>
        /// 再開時の選択と持ち越し指定を手札へ戻す
        /// </summary>
        /// <param name="selectedIndex">選択した位置。未選択は-1</param>
        /// <param name="keepIndex">持ち越す位置。指定なしは-1</param>
        public bool TryRestoreSelection(int selectedIndex, int keepIndex)
        {
            if (!CanSave || selectedIndex < -1 || selectedIndex >= Own.Hand.Count ||
                keepIndex < -1 || keepIndex >= Own.Hand.Count || (_flow.State.IsFinalRound && keepIndex != -1))
            {
                return false;
            }

            _selected = selectedIndex < 0 ? null : (int?)selectedIndex;
            _keep = keepIndex < 0 ? null : (int?)keepIndex;
            _selectedId = selectedIndex < 0 ? 0 : Own.Hand[selectedIndex];
            Refresh();
            return true;
        }

        /// <summary>
        /// 表示後の自動選択で復元した選択が変わらないようにする
        /// </summary>
        public void FocusSelection()
        {
            if (CanSave)
            {
                _view.FocusCard(SelectedIndex);
            }
        }

        /// <summary>
        /// 画面と開始済みのカード戦を受け取る
        /// </summary>
        /// <param name="view">戦闘画面の操作受付と表示</param>
        /// <param name="flow">開始済みの戦闘進行</param>
        /// <param name="decks">カード情報とデッキ構築ルール</param>
        /// <param name="player">プレイヤーが操作する陣営</param>
        public BattlePresenter(BattleView view, BattleFlowController flow, DeckValidator decks, BattleSide player)
        {
            _view = view;
            _flow = flow;
            _decks = decks;
            _player = player;
        }

        /// <summary>
        /// 入力を購読し、最初の手札を表示する
        /// </summary>
        public bool TryInitialize()
        {
            if (_disposed
                || _view == null
                || _flow?.State == null
                || _decks == null
                || !_flow.CanAcceptInput
                || !_flow.State.IsCardBattle
                || (_player != BattleSide.First && _player != BattleSide.Second))
            {
                return false;
            }

            if (_initialized)
            {
                return true;
            }

            _view.CardSelected += Select;
            _view.ConfirmRequested += Confirm;
            _view.CancelRequested += Cancel;
            _view.KeepRequested += Keep;
            _view.EndTurnRequested += EndTurn;

            _initialized = true;
            Refresh();
            return true;
        }

        /// <summary>
        /// 現在の手札とIDが一致したときだけ選択する
        /// </summary>
        private void Select(int index, int id)
        {
            if (!CanInput)
            {
                return;
            }

            var hand = Own.Hand;
            if (index < 0
                || index >= hand.Count
                || hand[index] != id
                || _selected == index)
            {
                return;
            }

            _selected = index;
            _selectedId = id;
            Refresh();
        }

        /// <summary>
        /// 画面から選択済みカードを使う
        /// </summary>
        private void Confirm()
        {
            if (CanInput && _selected.HasValue)
            {
                TryPlayCardAsync(_player, _selected.Value, _selectedId).Forget();
            }
        }

        /// <summary>
        /// 選択と持ち越し指定を消す
        /// </summary>
        private void Cancel()
        {
            if (!CanInput)
            {
                return;
            }

            _selected = null;
            _keep = null;
            Refresh();
        }

        /// <summary>
        /// 選んだ1枚を持ち越し対象にする
        /// </summary>
        private void Keep()
        {
            if (!CanInput || !_selected.HasValue || _flow.State.IsFinalRound)
            {
                return;
            }

            _keep = _keep == _selected ? null : _selected;
            Refresh();
        }

        /// <summary>
        /// 画面からターン終了を指示する
        /// </summary>
        private void EndTurn()
        {
            if (CanInput)
            {
                TryEndTurn(_player, _keep);
            }
        }

        /// <summary>
        /// 画面とCPUが共通の経路でカードを使う
        /// </summary>
        public async UniTask<bool> TryPlayCardAsync(BattleSide actor, int index, int cardId)
        {
            if (_disposed || !_initialized || _executing || !_flow.CanAcceptInput)
            {
                return false;
            }

            _executing = true;
            _view.SetInputEnabled(false);
            BattleResult result = null;
            try
            {
                if (!_flow.TryPlayCard(actor, index, cardId, out result))
                {
                    return false;
                }

                if (actor == _player)
                {
                    // 使ったカードより後ろの手札位置を詰める。
                    if (_keep == index)
                    {
                        _keep = null;
                    }
                    else if (_keep > index)
                    {
                        _keep--;
                    }

                    _selected = null;
                }

                Refresh();

                string message =
                    $"{result.Card.Name}"
                    + $" / ダメージ {result.Damage}"
                    + $" / 軽減 {result.Blocked}";

                bool canceled = await _view.PlayResultAsync(
                    result,
                    message,
                    _lifetime.Token).SuppressCancellationThrow();
                if (canceled || _disposed)
                {
                    return false;
                }
            }
            finally
            {
                _executing = false;
                if (_disposed)
                {
                    _lifetime.Dispose();
                }
                else
                {
                    if (result != null)
                    {
                        _flow.TryCompleteEffects(result);
                    }

                    Refresh();
                }
            }

            NotifyReady();
            return true;
        }

        /// <summary>
        /// 持ち越す位置を指定してターンを終了する
        /// </summary>
        public bool TryEndTurn(BattleSide actor, int? keepIndex)
        {
            if (_disposed || !_initialized || _executing || !_flow.TryEndCardTurn(actor, keepIndex))
            {
                return false;
            }

            _selected = null;
            _keep = null;
            Refresh();
            NotifyReady();
            return true;
        }

        /// <summary>
        /// 手札と使用条件を表示する
        /// </summary>
        private void Refresh()
        {
            if (_disposed)
            {
                return;
            }

            // 最終ラウンドでは、指定済みの持ち越しも解除する
            if (_flow.State.IsFinalRound)
            {
                _keep = null;
            }

            _view.Render(_flow.State, _decks, _player, _selected, _keep);
            var card = _selected.HasValue ? _decks.FindCard(_selectedId) : null;
            _view.SetActionsEnabled(card != null && Own.Energy >= card.Cost,
                _selected.HasValue || _keep.HasValue, _selected.HasValue && !_flow.State.IsFinalRound);
            _view.SetInputEnabled(CanInput);
        }

        /// <summary>
        /// 勝敗またはプレイヤーの入力待ちを通知する
        /// </summary>
        private void NotifyReady()
        {
            if (_flow.State.IsFinished)
            {
                BattleFinished?.Invoke(_flow.State);
            }
            else if (CanInput)
            {
                PlayerTurnReady?.Invoke(_flow.State);
            }
        }

        /// <summary>
        /// 入力購読を解除し、再生中の演出を中断する
        /// </summary>
        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            if (_initialized)
            {
                _view.CardSelected -= Select;
                _view.ConfirmRequested -= Confirm;
                _view.CancelRequested -= Cancel;
                _view.KeepRequested -= Keep;
                _view.EndTurnRequested -= EndTurn;
            }

            _lifetime.Cancel();
            if (!_executing)
            {
                _lifetime.Dispose();
            }

            _view.SetInputEnabled(false);
            BattleFinished = null;
            PlayerTurnReady = null;
        }
    }
}
