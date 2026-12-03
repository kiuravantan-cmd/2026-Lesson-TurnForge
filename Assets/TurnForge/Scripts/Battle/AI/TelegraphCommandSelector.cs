using TF.Battle.Commands;
using TF.Battle.Models;
using TF.Battle.Rules;

namespace TF.Battle.AI
{
    /// <summary>
    /// 自分の番より前に次の行動を決め、画面の予告どおりに動くCPU。
    /// </summary>
    public sealed class TelegraphCommandSelector : IBattleCommandSelector
    {
        /// <summary>
        /// 技の条件と効果を調べるルール。
        /// </summary>
        private readonly BattleRules _rules;

        /// <summary>
        /// CPUが操作する陣営。
        /// </summary>
        private readonly BattleSide _side;

        /// <summary>
        /// CPUが好む攻め方。
        /// </summary>
        private readonly CpuBattleStyle _style;

        /// <summary>
        /// 画面に表示するCPUの特徴。
        /// </summary>
        public string StyleName => _style == CpuBattleStyle.Aggressive ? "連撃型CPU" : "反撃型CPU";

        /// <summary>
        /// どの警戒度から過去の構えに対応するか。0は対応を無効にする。
        /// </summary>
        private readonly int _counterResponseThreshold;

        /// <summary>
        /// 予告した行動を行う番の番号。
        /// </summary>
        private int _plannedTurn;

        /// <summary>
        /// 予告した行動。プレイヤーの選択を見て変更しない。
        /// </summary>
        private BattleCommand _plannedCommand;

        /// <summary>
        /// 判断に使うルールと陣営を受け取る。
        /// </summary>
        /// <param name="rules">戦闘ルール</param>
        /// <param name="side">CPUの陣営</param>
        /// <param name="style">CPUが好む攻め方</param>
        /// <param name="counterResponseThreshold">過去の構えに対応する警戒度。0で無効</param>
        public TelegraphCommandSelector(BattleRules rules, BattleSide side, CpuBattleStyle style = CpuBattleStyle.Aggressive, int counterResponseThreshold = 2)
        {
            _rules = rules;
            _side = side;
            _style = style;
            _counterResponseThreshold = System.Math.Max(0, System.Math.Min(3, counterResponseThreshold));
        }

        /// <summary>
        /// 次の行動を予告する。同じ番の予告は固定する。
        /// </summary>
        /// <param name="state">現在の戦闘状態</param>
        /// <param name="command">予告する技</param>
        public bool TryGetIntent(BattleState state, out BattleCommand command)
        {
            command = default;
            if (_rules == null || state == null || state.IsFinished
                || state.TurnNumber >= int.MaxValue)
            {
                return false;
            }

            int turn = state.TurnNumber + (state.ActionSide == _side ? 0 : 1);
            if (turn != _plannedTurn)
            {
                // 現在の情報だけで次の自分の番を見積もる。
                var upcoming = new BattleState(state.FirstCombatant, state.SecondCombatant, _side, turn, false);
                _plannedCommand = Choose(upcoming);
                _plannedTurn = turn;
            }

            command = _plannedCommand;
            return true;
        }

        /// <summary>
        /// 自分の番に、先に予告した技を返す。
        /// </summary>
        /// <param name="state">現在の戦闘状態</param>
        /// <param name="actor">行動する陣営</param>
        /// <param name="command">実行する技</param>
        public bool TrySelectCommand(BattleState state, BattleSide actor, out BattleCommand command)
        {
            command = default;
            if (actor != _side || state == null || state.ActionSide != actor
                || !TryGetIntent(state, out command))
            {
                return false;
            }

            return _rules.CanExecute(state, new BattleActionRequest(actor, state.TurnNumber, command));
        }

        /// <summary>
        /// 決着、回復、防御、大技の準備の順で行動を選ぶ。
        /// </summary>
        /// <param name="state">CPUの番として見積もった状態</param>
        private BattleCommand Choose(BattleState state)
        {
            CombatantState self = _side == BattleSide.First ? state.FirstCombatant : state.SecondCombatant;
            CombatantState target = _side == BattleSide.First ? state.SecondCombatant : state.FirstCombatant;
            foreach (BattleCommand command in new[] { BattleCommand.Combo, BattleCommand.Special })
            {
                var request = new BattleActionRequest(_side, state.TurnNumber, command);
                if (_rules.TryExecute(state, request, out BattleResult result) && ( _side == BattleSide.First ? result.NextState.SecondCombatant.IsDefeated : result.NextState.FirstCombatant.IsDefeated))
                {
                    return command;
                }
            }

            if (target.IsGuarding)
            {
                return BattleCommand.Break;
            }

            // 次の手の予告は、前の番までに見えた構えから決める。
            // 今から選ぶプレイヤーの行動を見て差し替えることはしない。
            if (_counterResponseThreshold > 0 && target.CounterTendency >= _counterResponseThreshold)
            {
                if (target.IsExposed && CanUse(state, BattleCommand.Special))
                {
                    return BattleCommand.Special;
                }

                // 構えの継続と、構え・崩しの交互使用には崩しで対応する。
                // 回復や連撃へ切り替えた後は、できた隙を連撃で突く。
                bool keepsStance = target.LastCommand == BattleCommand.Counter
                    || target.LastCommand == BattleCommand.Break;
                return keepsStance ? BattleCommand.Break : BattleCommand.Combo;
            }

            if (self.Hp <= self.MaxHp / 3 && CanUse(state, BattleCommand.Heal))
            {
                return BattleCommand.Heal;
            }

            if (CanUse(state, BattleCommand.Special))
            {
                // 大技の前に一度崩す。崩しの連打はしない。
                return target.IsExposed ? BattleCommand.Special : BattleCommand.Break;
            }

            int ownTurn = (state.TurnNumber + 1) / 2;
            if (ownTurn % 4 == 0 && !target.IsExposed)
            {
                return BattleCommand.Break;
            }

            if (_style == CpuBattleStyle.Counter
                && (target.LastCommand == BattleCommand.Combo || ownTurn % 3 == 1))
            {
                return BattleCommand.Counter;
            }

            if (_rules.TryGetCommandData(BattleCommand.Special, out var special)
                && target.Energy >= special.EnergyCost && ownTurn % 3 == 0)
            {
                return BattleCommand.Counter;
            }

            return BattleCommand.Combo;
        }

        /// <summary>
        /// マスタと現在値から技を使えるか調べる。
        /// </summary>
        /// <param name="state">判断する状態</param>
        /// <param name="command">調べる技</param>
        private bool CanUse(BattleState state, BattleCommand command)
        {
            return _rules.CanExecute(state, new BattleActionRequest(_side, state.TurnNumber, command));
        }
    }
}
