using TF.Battle.Commands;
using TF.MasterData;

namespace TF.Battle.Models
{
    /// <summary>
    /// 実行できる行動によって確定した戦闘結果
    /// </summary>
    public sealed class BattleResult
    {
        /// <summary>
        /// 実行した行動の指示
        /// </summary>
        public BattleActionRequest Request { get; init; }
        
        /// <summary>
        /// 行動前の戦闘状態
        /// </summary>
        public BattleState PreviousState { get; init; }
        
        /// <summary>
        /// 行動後の戦闘状態
        /// </summary>
        public BattleState NextState { get; init; }

        /// <summary>
        /// 行動した対戦者
        /// </summary>
        public BattleSide Actor => PreviousState.ActionSide;

        /// <summary>
        /// 使用したカード。ターン終了や従来のコマンドにはカードがない
        /// </summary>
        public CardMasterRecord Card { get; }

        /// <summary>
        /// 相手のHPを減らした量
        /// </summary>
        public int Damage { get; }

        /// <summary>
        /// シールドが受け止めたダメージ
        /// </summary>
        public int Blocked { get; }

        /// <summary>
        /// 実行した行動と、その前後の状態を設定
        /// </summary>
        public BattleResult(BattleActionRequest request, BattleState previousState, BattleState nextState)
        {
            Request = request;
            PreviousState = previousState;
            NextState = nextState;
        }

        /// <summary>
        /// カード使用、またはターン終了による結果を作る
        /// </summary>
        internal BattleResult(BattleState previousState, BattleState nextState,
            CardMasterRecord card = null, int damage = 0, int blocked = 0)
        {
            PreviousState = previousState;
            NextState = nextState;
            Card = card;
            Damage = damage;
            Blocked = blocked;
        }
    }
}