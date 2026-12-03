using System;
using System.Collections.Generic;
using TF.Battle.Commands;
using TF.Battle.Models;
using TF.MasterData;

namespace TF.Battle.Rules
{
    /// <summary>
    /// 行動を確認し、次の戦闘状態を計算
    /// </summary>
    public sealed class BattleRules
    {
        /// <summary>
        /// コマンドごとのマスタデータ
        /// </summary>
        private readonly Dictionary<BattleCommand, BattleCommandDataRecord> _commandData =
            new  Dictionary<BattleCommand, BattleCommandDataRecord>();

        /// <summary>
        /// 戦闘に必要なマスタがそろっているか
        /// </summary>
        public bool IsConfigured { get; private set; }

        /// <summary>
        /// 読み込み済みのコマンドマスタを受け取る
        /// </summary>
        /// <param name="records">コマンドのマスタ一覧</param>
        public BattleRules(IEnumerable<BattleCommandDataRecord> records)
        {
            if (records == null)
            {
                return;
            }

            // 各レコードをコマンド別に登録する
            foreach (var record in records)
            {
                if (record == null
                    || !Enum.IsDefined(typeof(BattleCommand), record.Command)
                    || record.Recovery < 0
                    || record.Damage < 0
                    || record.EnergyCost < 0
                    || record.EnergyGain < 0
                    || record.GuardDamageDivisor < 1)
                {
                    return;
                }
                
                BattleCommand command = (BattleCommand)record.Command;
                if (_commandData.ContainsKey(command) || (command == BattleCommand.Charge && record.EnergyGain == 0))
                {
                    return;
                }
                
                _commandData.Add(command, record);
            }

            // 必要なコマンドの登録漏れを確認する
            foreach (BattleCommand command in Enum.GetValues(typeof(BattleCommand)))
            {
                if (!_commandData.ContainsKey(command))
                {
                    return;
                }
            }
            
            IsConfigured = true;
        }

        /// <summary>
        /// 状態を変更せず、行動の指示が実行条件を満たすか
        /// </summary>
        /// <param name="state">判定対象の戦闘状態</param>
        /// <param name="request">確認する行動の指示</param>
        public bool CanExecute(BattleState state, BattleActionRequest request)
        {
            return CanExecute(state, request, out _);
        }
        
        /// <summary>
        /// 行動を処理
        /// 無効な場合はfalseを返し、結果を作成しない
        /// </summary>
        /// <param name="currentState">行動前の戦闘状態</param>
        /// <param name="request">実行する行動の指示</param>
        /// <param name="result">成立した行動の結果</param>
        public bool TryExecute(BattleState currentState, BattleActionRequest request, out BattleResult result)
        {
            result = null;
            if (!CanExecute(currentState, request, out var battleCommand))
            {
                return false;
            }

            CombatantState actor = GetCombatant(currentState, request.Actor);
            CombatantState target = GetCombatant(
                currentState, GetOpponentSide(request.Actor));

            // 消費してから加算し、エネルギー上限に収める。
            int nextEnergy = (int)Math.Min((long)actor.MaxEnergy,
                (long)actor.Energy - battleCommand.EnergyCost + battleCommand.EnergyGain);
            CombatantState nextActor = CopyCombatant(actor, actor.Hp, nextEnergy, false);
            CombatantState nextTarget = target;

            switch (request.Command)
            {
                case BattleCommand.Attack:
                case BattleCommand.Special:
                    nextTarget = ApplyDamage(target, battleCommand.Damage,
                        _commandData[BattleCommand.Guard].GuardDamageDivisor);
                    break;
                case BattleCommand.Guard:
                    nextActor = CopyCombatant(nextActor, nextActor.Hp, nextActor.Energy, true);
                    break;
                case BattleCommand.Charge:
                    // エネルギーの増加は共通処理で適用済み。
                    break;
                case BattleCommand.Heal:
                    nextActor = ApplyRecovery(nextActor, battleCommand.Recovery);
                    break;
                default:
                    return false;
            }

            bool isFinished = nextTarget.IsDefeated;

            int nextTurnNumber = currentState.TurnNumber;
            BattleSide nextActionSide = currentState.ActionSide;
            if (!isFinished)
            {
                if (nextTurnNumber >= int.MaxValue)
                {
                    return false;
                }

                nextActionSide = target.Side;
                nextTurnNumber++;
                // 次に行動する側の防御は、自分の番が始まる時点で解除する。
                nextTarget = CopyCombatant(nextTarget, nextTarget.Hp, nextTarget.Energy, false);
            }

            CombatantState nextFirst =
                request.Actor == BattleSide.First ? nextActor : nextTarget;
            CombatantState nextSecond =
                request.Actor == BattleSide.Second ? nextActor : nextTarget;

            BattleState nextState = new BattleState(
                nextFirst, nextSecond, nextActionSide, nextTurnNumber, isFinished);

            result = new BattleResult(request, currentState, nextState);
            return true;

        }

        /// <summary>
        /// 状態と指示を確認し、行動を実行できるか判定
        /// </summary>
        /// <param name="state">行動前の戦闘状態</param>
        /// <param name="request">確認する行動の指示</param>
        /// <param name="commandData">対応するマスタ</param>
        private bool CanExecute(
            BattleState state,
            BattleActionRequest request,
            out BattleCommandDataRecord commandData)
        {
            commandData = null;
            if (state == null || request == null)
            {
                return false;
            }

            if (!IsConfigured)
            {
                return false;
            }

            if (state.IsFinished || state.TurnNumber < 1)
            {
                return false;
            }

            if (!IsValidCombatant(state.FirstCombatant, BattleSide.First) ||
                !IsValidCombatant(state.SecondCombatant, BattleSide.Second))
            {
                return false;
            }

            if (state.ActionSide != BattleSide.First &&
                state.ActionSide != BattleSide.Second)
            {
                return false;
            }

            if (state.ActionSide != request.Actor ||
                state.TurnNumber != request.TurnNumber)
            {
                return false;
            }

            if (!_commandData.TryGetValue(request.Command, out commandData)
                || GetCombatant(state, request.Actor).Energy < commandData.EnergyCost)
            {
                return false;
            }

            CombatantState actor = GetCombatant(state, request.Actor);
            return request.Command != BattleCommand.Charge || actor.Energy < actor.MaxEnergy;

            // TODO LESSON08-01: オンラインでもホスト側でこの判定を通す。
            // 第8回・1コマ目: ホストの最新状態で陣営・番・番号・コストを確認する。
            // 送信者と陣営の対応は通信の受付側で確認する。Actorの申告だけでは信用しない。
            // 現在のターン番号と指示の番号を照合し、古い指示・二重指示を受け付けない。
        }

        /// <summary>
        /// 戦闘に使えるキャラクターの状態か判定
        /// </summary>
        /// <param name="combatant">確認する対戦者</param>
        /// <param name="expectedSide">想定する陣営</param>
        private static bool IsValidCombatant(CombatantState combatant, BattleSide expectedSide)
        {
            return combatant != null
                   && combatant.Side == expectedSide
                   && combatant.MaxHp > 0
                   && combatant.Hp > 0
                   && combatant.Hp <= combatant.MaxHp
                   && combatant.MaxEnergy >= 0
                   && combatant.Energy >= 0
                   && combatant.Energy <= combatant.MaxEnergy;
        }

        /// <summary>
        /// 識別子に対応するキャラクターを取得
        /// </summary>
        /// <param name="state">現在の戦闘状態</param>
        /// <param name="side">取得する陣営</param>
        private static CombatantState GetCombatant(BattleState state, BattleSide side)
        {
            return side == BattleSide.First ? state.FirstCombatant : state.SecondCombatant;
        }

        /// <summary>
        /// 相手側を取得
        /// </summary>
        /// <param name="side">基準の陣営</param>
        private static BattleSide GetOpponentSide(BattleSide side)
        {
            return side == BattleSide.First ? BattleSide.Second : BattleSide.First;
        }

        /// <summary>
        /// 防御による軽減を適用し、ダメージを受けた後の状態を作成
        /// </summary>
        /// <param name="target">攻撃を受ける対戦者</param>
        /// <param name="damage">軽減前のダメージ</param>
        /// <param name="guardDamageDivisor">防御中にダメージを割る値</param>
        private static CombatantState ApplyDamage(CombatantState target, int damage, int guardDamageDivisor)
        {
            int appliedDamage = target.IsGuarding ? damage / guardDamageDivisor : damage;
            int nextHp = (int)Math.Max(0L, (long)target.Hp - appliedDamage);
            return CopyCombatant(target, nextHp, target.Energy, target.IsGuarding);
        }

        /// <summary>
        /// 最大HPを超えないように回復し、新しい状態を作る。
        /// </summary>
        /// <param name="actor">回復する対戦者</param>
        /// <param name="amount">回復量</param>
        private static CombatantState ApplyRecovery(CombatantState actor, int amount)
        {
            // 加算途中で、intの上限を超えないよう、longで計算する。
            long calculatedHp = (long)actor.Hp + amount;
            int nextHp = (int)Math.Min((long)actor.MaxHp, calculatedHp);
            return CopyCombatant(actor, nextHp, actor.Energy, actor.IsGuarding);
        }

        /// <summary>
        /// キャラクターを区別する値と最大値を引き継ぎ、指定された値で状態を作成
        /// </summary>
        /// <param name="source">元の対戦者</param>
        /// <param name="hp">変更後のHP</param>
        /// <param name="energy">変更後のエネルギー</param>
        /// <param name="isGuarding">変更後の防御状態</param>
        private static CombatantState CopyCombatant(CombatantState source, int hp, int energy, bool isGuarding)
        {
            return new CombatantState(source.Side, hp, source.MaxHp, energy, source.MaxEnergy, isGuarding);
        }
    }
}
