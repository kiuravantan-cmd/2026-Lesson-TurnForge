using System;
using System.Collections.Generic;

namespace TF.Battle.Models
{
    /// <summary>
    /// 対戦者1人分の戦闘状態
    /// </summary>
    public sealed class CombatantState
    {
        /// <summary>
        /// 対戦者の識別子
        /// </summary>
        public BattleSide Side { get; init; }
        
        /// <summary>
        /// 現在の体力
        /// </summary>
        public int Hp { get; init; }
        
        /// <summary>
        /// 最大体力
        /// </summary>
        public int MaxHp { get; init; }
        
        /// <summary>
        /// 現在のエネルギー
        /// </summary>
        public int Energy { get; init; }
        
        /// <summary>
        /// 最大エネルギー
        /// </summary>
        public int MaxEnergy { get; init; }
        
        /// <summary>
        /// 防御状態が有効か
        /// </summary>
        public bool IsGuarding { get; init; }

        /// <summary>
        /// カードで得たシールド
        /// </summary>
        public int Shield { get; private set; }

        /// <summary>
        /// 次の自分の手番に加わるエネルギー
        /// </summary>
        public int NextEnergy { get; private set; }

        /// <summary>
        /// 対戦開始時のデッキ
        /// </summary>
        public IReadOnlyList<int> OpeningDeck { get; private set; } = Array.Empty<int>();

        /// <summary>
        /// まだ引いていないカード。末尾から引く
        /// </summary>
        public IReadOnlyList<int> Deck { get; private set; } = Array.Empty<int>();

        /// <summary>
        /// 現在の手札
        /// </summary>
        public IReadOnlyList<int> Hand { get; private set; } = Array.Empty<int>();

        /// <summary>
        /// 使用済み、または捨てたカード
        /// </summary>
        public IReadOnlyList<int> Discard { get; private set; } = Array.Empty<int>();

        /// <summary>
        /// 体力が0以下になっているか
        /// </summary>
        public bool IsDefeated => Hp <= 0;

        /// <summary>
        /// 対戦者の識別子と戦闘状態を設定
        /// </summary>
        public CombatantState(BattleSide side, int hp, int maxHp, int energy, int maxEnergy, bool isGuarding)
        {
            Side = side;
            Hp = hp;
            MaxHp = maxHp;
            Energy = energy;
            MaxEnergy = maxEnergy;
            IsGuarding = isGuarding;
        }

        /// <summary>
        /// カード戦で使う状態を読み取り専用のスナップショットとして作る
        /// </summary>
        internal CombatantState(BattleSide side, int hp, int maxHp, int energy, int maxEnergy,
            int shield, int nextEnergy, IEnumerable<int> openingDeck, IEnumerable<int> deck,
            IEnumerable<int> hand, IEnumerable<int> discard)
            : this(side, hp, maxHp, energy, maxEnergy, shield > 0)
        {
            Shield = shield;
            NextEnergy = nextEnergy;
            OpeningDeck = new List<int>(openingDeck).AsReadOnly();
            Deck = new List<int>(deck).AsReadOnly();
            Hand = new List<int>(hand).AsReadOnly();
            Discard = new List<int>(discard).AsReadOnly();
        }
    }
}