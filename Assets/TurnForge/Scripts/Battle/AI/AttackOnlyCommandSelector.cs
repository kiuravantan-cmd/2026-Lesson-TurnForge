using TF.Battle.Commands;
using TF.Battle.Models;
using TF.Battle.Rules;

namespace TF.Battle.AI
{
    /// <summary>
    /// 基本のCPUとして、実行できる連撃または回復を選ぶ。
    /// </summary>
    public sealed class AttackOnlyCommandSelector : IBattleCommandSelector
    {
        /// <summary>
        /// 技の実行条件を確認するルール。
        /// </summary>
        private readonly BattleRules _rules;

        /// <summary>
        /// 技の条件を確認するルールを受け取る。
        /// </summary>
        /// <param name="rules">戦闘ルール</param>
        public AttackOnlyCommandSelector(BattleRules rules)
        {
            _rules = rules;
        }

        /// <summary>
        /// HPが減り、使用可能なら回復し、それ以外は連撃を選ぶ。
        /// </summary>
        /// <param name="state">現在の戦闘状態</param>
        /// <param name="actor">操作する陣営</param>
        /// <param name="command">選んだ技</param>
        public bool TrySelectCommand(BattleState state, BattleSide actor, out BattleCommand command)
        {
            command = default;
            if (_rules == null || state == null || state.IsFinished
                || (actor != BattleSide.First && actor != BattleSide.Second)
                || state.ActionSide != actor)
            {
                return false;
            }

            CombatantState self = actor == BattleSide.First
                ? state.FirstCombatant : state.SecondCombatant;
            if (self == null || self.MaxHp <= 0)
            {
                return false;
            }

            var heal = new BattleActionRequest(actor, state.TurnNumber, BattleCommand.Heal);
            command = self.Hp <= self.MaxHp / 2 && _rules.CanExecute(state, heal)
                ? BattleCommand.Heal : BattleCommand.Combo;
            return _rules.CanExecute(
                state, new BattleActionRequest(actor, state.TurnNumber, command));
        }
    }
}
