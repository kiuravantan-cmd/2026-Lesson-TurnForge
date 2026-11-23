using System;
using Cysharp.Threading.Tasks;
using TF.Battle.Decks;
using TF.Battle.Flow;
using TF.Battle.Models;
using TF.Infrastructure.Updating;
using UnityEngine.Events;

namespace TF.Battle.AI
{
    /// <summary>
    /// CPUの手番でカードを使い、使えなければターンを終える
    /// </summary>
    public sealed class BattleCpuController : IUpdateTickable, IDisposable
    {
        /// <summary>
        /// 戦闘進行
        /// </summary>
        private readonly BattleFlowController _flow;

        /// <summary>
        /// カードマスターの検索
        /// </summary>
        private readonly DeckValidator _decks;

        /// <summary>
        /// CPUが操作する側
        /// </summary>
        private readonly BattleSide _side;

        /// <summary>
        /// Presenterのカード使用処理
        /// </summary>
        private readonly Func<BattleSide, int, int, UniTask<bool>> _play;

        /// <summary>
        /// Presenterのターン終了処理
        /// </summary>
        private readonly Func<BattleSide, int?, bool> _end;

        /// <summary>
        /// カードと演出の実行中か
        /// </summary>
        private bool _executing;

        /// <summary>
        /// 破棄済みか
        /// </summary>
        private bool _disposed;

        /// <summary>
        /// 戦闘画面へ入ってから有効にする
        /// </summary>
        public bool IsEnabled { get; private set; }

        /// <summary>
        /// 行動できなかった理由を通知する
        /// </summary>
        public event UnityAction<string> Failed;

        /// <summary>
        /// 戦闘と共通の実行先を受け取る
        /// </summary>
        public BattleCpuController(BattleFlowController flow, DeckValidator decks, BattleSide side,
            Func<BattleSide, int, int, UniTask<bool>> play, Func<BattleSide, int?, bool> end)
        {
            _flow = flow;
            _decks = decks;
            _side = side;
            _play = play;
            _end = end;
        }

        /// <summary>
        /// 使える手札を順に選び、演出完了を待つ
        /// </summary>
        public void Tick(UpdateContext context)
        {
            if (_disposed
                || !IsEnabled
                || _executing
                || !_flow.CanAcceptInput
                || _flow.State.IsFinished
                || _flow.State.ActionSide != _side)
            {
                return;
            }

            var own = _side == BattleSide.First ? _flow.State.FirstCombatant : _flow.State.SecondCombatant;
            for (int i = 0; i < own.Hand.Count; i++)
            {
                var card = _decks.FindCard(own.Hand[i]);
                if (card == null || card.Cost > own.Energy)
                {
                    continue;
                }

                _executing = true;
                PlayAsync(i, own.Hand[i]).Forget();
                return;
            }

            // 最終ラウンド以外では、残った手札の先頭を1枚持ち越す。
            int? keep = !_flow.State.IsFinalRound && own.Hand.Count > 0 ? 0 : (int?)null;
            if (!_end(_side, keep))
            {
                Stop("CPUがターンを終了できませんでした。");
            }
        }

        /// <summary>
        /// 演出中は次のカードを使わない
        /// </summary>
        private async UniTaskVoid PlayAsync(int index, int id)
        {
            bool succeeded;
            try
            {
                succeeded = await _play(_side, index, id);
            }
            finally
            {
                _executing = false;
            }

            if (!_disposed && IsEnabled && !succeeded)
            {
                Stop("CPUのカード使用に失敗しました。");
            }
        }

        /// <summary>
        /// 失敗後の毎フレーム再試行を止める
        /// </summary>
        private void Stop(string message)
        {
            IsEnabled = false;
            Failed?.Invoke(message);
        }

        /// <summary>
        /// 更新による行動開始を切り替える
        /// </summary>
        public void SetEnabled(bool enabled)
        {
            IsEnabled = enabled;
        }

        /// <summary>
        /// 新しい行動を止め、通知先を解除する
        /// </summary>
        public void Dispose()
        {
            _disposed = true;
            IsEnabled = false;
            Failed = null;
        }
    }
}
