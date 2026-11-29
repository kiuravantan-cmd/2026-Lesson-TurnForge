using System;
using UnityEngine;
using System.Collections.Generic;
using TF.Battle.Models;

namespace TF.Battle.Saving
{
    /// <summary>
    /// カード戦の対戦者1人分をJSONへ保存
    /// </summary>
    [Serializable]
    public sealed class CardCombatantSaveData
    {
        /// <summary>
        /// 現在のHP
        /// </summary>
        [SerializeField] private int _hp;

        /// <summary>
        /// 現在のエネルギー
        /// </summary>
        [SerializeField] private int _energy;

        /// <summary>
        /// 残っているシールド
        /// </summary>
        [SerializeField] private int _shield;

        /// <summary>
        /// 次の手番に加わるエネルギー
        /// </summary>
        [SerializeField] private int _nextEnergy;

        /// <summary>
        /// 戦闘開始時のデッキ
        /// </summary>
        [SerializeField] private int[] _openingDeck;

        /// <summary>
        /// まだ引いていないカードの順番
        /// </summary>
        [SerializeField] private int[] _deck;

        /// <summary>
        /// 現在の手札の順番
        /// </summary>
        [SerializeField] private int[] _hand;

        /// <summary>
        /// 捨て札の順番
        /// </summary>
        [SerializeField] private int[] _discard;

        /// <summary>
        /// 現在のHP
        /// </summary>
        public int Hp => _hp;

        /// <summary>
        /// 現在のエネルギー
        /// </summary>
        public int Energy => _energy;

        /// <summary>
        /// 残っているシールド
        /// </summary>
        public int Shield => _shield;

        /// <summary>
        /// 次の手番に加わるエネルギー
        /// </summary>
        public int NextEnergy => _nextEnergy;

        /// <summary>
        /// 戦闘開始時のデッキ
        /// </summary>
        public int[] OpeningDeck => _openingDeck;

        /// <summary>
        /// まだ引いていないカードの順番
        /// </summary>
        public int[] Deck => _deck;

        /// <summary>
        /// 現在の手札の順番
        /// </summary>
        public int[] Hand => _hand;

        /// <summary>
        /// 捨て札の順番
        /// </summary>
        public int[] Discard => _discard;

        /// <summary>
        /// 保存する値を現在の状態から写す
        /// </summary>
        /// <param name="state">写し取る対戦者の状態</param>
        public CardCombatantSaveData(CombatantState state)
        {
            _hp = state.Hp;
            _energy = state.Energy;
            _shield = state.Shield;
            _nextEnergy = state.NextEnergy;
            _openingDeck = new List<int>(state.OpeningDeck).ToArray();
            _deck = new List<int>(state.Deck).ToArray();
            _hand = new List<int>(state.Hand).ToArray();
            _discard = new List<int>(state.Discard).ToArray();
        }

        /// <summary>
        /// 確認済みの値を対戦者の状態へ戻す
        /// </summary>
        /// <param name="initial">マスターから作った初期状態</param>
        internal CombatantState Restore(CombatantState initial)
        {
            return new CombatantState(initial.Side, Hp, initial.MaxHp, Energy, initial.MaxEnergy,
                Shield, NextEnergy, OpeningDeck, Deck, Hand, Discard);
        }
    }
}
