using System;
using UnityEngine;
using TF.Battle.Models;

namespace TF.Battle.Saving
{
    /// <summary>
    /// 入力待ちのカード戦をJSONへ保存
    /// </summary>
    [Serializable]
    public sealed class CardBattleSaveData
    {
        /// <summary>
        /// 先攻のカードとステータス
        /// </summary>
        [SerializeField] private CardCombatantSaveData _first;

        /// <summary>
        /// 後攻のカードとステータス
        /// </summary>
        [SerializeField] private CardCombatantSaveData _second;

        /// <summary>
        /// 行動する側
        /// </summary>
        [SerializeField] private BattleSide _actionSide;

        /// <summary>
        /// 現在のターン番号
        /// </summary>
        [SerializeField] private int _turnNumber;

        /// <summary>
        /// 最終ラウンドか
        /// </summary>
        [SerializeField] private bool _isFinalRound;

        /// <summary>
        /// 選択した手札位置。未選択は-1
        /// </summary>
        [SerializeField] private int _selectedIndex;

        /// <summary>
        /// 持ち越す手札位置。指定なしは-1
        /// </summary>
        [SerializeField] private int _keepIndex;

        /// <summary>
        /// 先攻のカードとステータス
        /// </summary>
        public CardCombatantSaveData First => _first;

        /// <summary>
        /// 後攻のカードとステータス
        /// </summary>
        public CardCombatantSaveData Second => _second;

        /// <summary>
        /// 行動する側
        /// </summary>
        public BattleSide ActionSide => _actionSide;

        /// <summary>
        /// 現在のターン番号
        /// </summary>
        public int TurnNumber => _turnNumber;

        /// <summary>
        /// 最終ラウンドか
        /// </summary>
        public bool IsFinalRound => _isFinalRound;

        /// <summary>
        /// 選択した手札位置。未選択は-1
        /// </summary>
        public int SelectedIndex => _selectedIndex;

        /// <summary>
        /// 持ち越す手札位置。指定なしは-1
        /// </summary>
        public int KeepIndex => _keepIndex;

        /// <summary>
        /// 保存する値を現在の状態から写す
        /// </summary>
        /// <param name="state">写し取る戦闘状態</param>
        /// <param name="selectedIndex">選択した手札位置。未選択は-1</param>
        /// <param name="keepIndex">持ち越す手札位置。指定なしは-1</param>
        public CardBattleSaveData(BattleState state, int selectedIndex, int keepIndex)
        {
            _first = new CardCombatantSaveData(state.FirstCombatant);
            _second = new CardCombatantSaveData(state.SecondCombatant);
            _actionSide = state.ActionSide;
            _turnNumber = state.TurnNumber;
            _isFinalRound = state.IsFinalRound;
            _selectedIndex = selectedIndex;
            _keepIndex = keepIndex;
        }
    }
}
