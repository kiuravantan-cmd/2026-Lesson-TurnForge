using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using TF.Battle.Commands;
using TF.Battle.Decks;
using TF.Battle.Models;
using UnityEngine.Events;

namespace TF.UI.Battle
{
    /// <summary>
    /// 手札の操作通知と戦闘表示
    /// </summary>
    public interface IBattleView
    {
        /// <summary>
        /// 選んだ手札の位置とカードID
        /// </summary>
        event Action<int, int> CardSelected;

        /// <summary>
        /// 選んだカードを使う
        /// </summary>
        event Action ConfirmRequested;
        
        /// <summary>
        /// 選択と持ち越しを取り消す
        /// </summary>
        event Action CancelRequested;

        /// <summary>
        /// 選んだカードの持ち越しを切り替える
        /// </summary>
        event Action KeepRequested;

        /// <summary>
        /// 自分のターンを終える
        /// </summary>
        event Action EndTurnRequested;

        /// <summary>
        /// 状態と選択内容を表示する
        /// </summary>
        void Render(BattleState state, DeckValidator decks, BattleSide player, int? selected, int? keep);
        
        /// <summary>
        /// 手札とターン終了の操作を切り替える
        /// </summary>
        void SetInputEnabled(bool isEnabled);

        /// <summary>
        /// 決定・取消・持ち越しの操作を切り替える
        /// </summary>
        void SetActionsEnabled(bool isPlay, bool isCancel, bool isKeep);

        /// <summary>
        /// 確定した行動の表示が終わるまで待つ
        /// </summary>
        UniTask PlayResultAsync(BattleResult result, string message, CancellationToken token);
    }
}