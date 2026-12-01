using TF.Battle.Commands;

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
        /// カウンターの構えが有効か。保存済みの名前との互換性を保つ
        /// </summary>
        public bool IsGuarding { get; init; }

        /// <summary>
        /// 崩されており、次に受ける連撃・必殺技・反撃が強くなるか。
        /// </summary>
        public bool IsExposed { get; init; }

        /// <summary>
        /// 最近の構えへの警戒度。構えで2増え、ほかの行動で1減る。範囲は0〜3。
        /// </summary>
        public int CounterTendency { get; init; }

        /// <summary>
        /// このキャラクターが前の番に選んだ技。開始時は未選択。
        /// </summary>
        public BattleCommand? LastCommand { get; init; }

        /// <summary>
        /// 体力が0以下になっているか
        /// </summary>
        public bool IsDefeated => Hp <= 0;

        /// <summary>
        /// 対戦者の識別子と戦闘状態を設定
        /// </summary>
        /// <param name="side">陣営</param>
        /// <param name="hp">現在のHP</param>
        /// <param name="maxHp">最大HP</param>
        /// <param name="energy">現在のエネルギー</param>
        /// <param name="maxEnergy">最大エネルギー</param>
        /// <param name="isGuarding">カウンターの構え中か</param>
        /// <param name="isExposed">崩されているか</param>
        /// <param name="counterTendency">最近の構えへの警戒度</param>
        /// <param name="lastCommand">前の番に選んだ技</param>
        public CombatantState(BattleSide side, int hp, int maxHp, int energy, int maxEnergy, bool isGuarding, bool isExposed = false, int counterTendency = 0, BattleCommand? lastCommand = null)
        {
            Side = side;
            Hp = hp;
            MaxHp = maxHp;
            Energy = energy;
            MaxEnergy = maxEnergy;
            IsGuarding = isGuarding;
            IsExposed = isExposed;
            CounterTendency = counterTendency;
            LastCommand = lastCommand;
        }
    }
}