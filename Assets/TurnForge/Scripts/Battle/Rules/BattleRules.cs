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
        /// <param name="records">技のマスタ一覧</param>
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
                    || record.HitCount < 1
                    || record.CounterDamage < 0
                    || record.BreakBonusDamage < 0
                    || record.ExposedDamagePercent < 100
                    || record.Recovery < 0
                    || record.Damage < 0
                    || record.EnergyCost < 0
                    || record.EnergyGain < 0
                    || record.GuardDamageDivisor < 1)
                {
                    return;
                }
                
                BattleCommand command = (BattleCommand)record.Command;
                if (_commandData.ContainsKey(command))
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
        /// 表示とCPU判断に使う技のマスタを取得する。
        /// </summary>
        /// <param name="command">取得する技</param>
        /// <param name="data">見つかったマスタ</param>
        public bool TryGetCommandData(BattleCommand command, out BattleCommandDataRecord data)
        {
            return _commandData.TryGetValue(command, out data);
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
        /// <param name="currentState">行動前の状態</param>
        /// <param name="request">実行する指示</param>
        /// <param name="result">行動が成立した結果</param>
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

            // 連撃は通ったとき、崩しは構えを破ったときだけエネルギーを得る。
            CombatantState nextActor = CopyCombatant(actor, actor.Hp,
                actor.Energy - battleCommand.EnergyCost, false,
                counterTendency: request.Command == BattleCommand.Counter
                    ? Math.Min(3, actor.CounterTendency + 2)
                    : Math.Max(0, actor.CounterTendency - 1), lastCommand: request.Command);
            CombatantState nextTarget = target;
            switch (request.Command)
            {
                case BattleCommand.Combo:
                case BattleCommand.Special:
                    long damage = (long)battleCommand.Damage * battleCommand.HitCount;
                    if (target.IsGuarding)
                    {
                        // 多段攻撃も反撃は一度だけ。軽減後の一撃ごとに端数を切り捨てる。
                        int divisor = _commandData[BattleCommand.Counter].GuardDamageDivisor;
                        damage = (long)(battleCommand.Damage / divisor) * battleCommand.HitCount;
                    }

                    nextTarget = ApplyHit(target, damage);
                    if (request.Command == BattleCommand.Combo && !target.IsGuarding)
                    {
                        nextActor = AddEnergy(nextActor, battleCommand.EnergyGain);
                    }

                    // 倒された相手から反撃は受けない。反撃からさらに反撃は起こさない。
                    if (target.IsGuarding && !nextTarget.IsDefeated)
                    {
                        var counter = _commandData[BattleCommand.Counter];
                        nextActor = ApplyHit(nextActor, counter.CounterDamage);
                        nextTarget = AddEnergy(nextTarget, counter.EnergyGain);
                    }
                    break;
                case BattleCommand.Break:
                    long breakDamage = (long)battleCommand.Damage
                        + (target.IsGuarding ? battleCommand.BreakBonusDamage : 0);
                    int hp = (int)Math.Max(0L, (long)target.Hp - breakDamage);
                    // 崩しは反撃を受けず、弱点は連撃・必殺技・反撃が当たるまで残る。
                    nextTarget = CopyCombatant(target, hp, target.Energy, false, hp > 0);
                    if (target.IsGuarding)
                    {
                        nextActor = AddEnergy(nextActor, battleCommand.EnergyGain);
                    }
                    break;
                case BattleCommand.Counter:
                    nextActor = CopyCombatant(nextActor, nextActor.Hp, nextActor.Energy, true);
                    break;
                case BattleCommand.Heal:
                    nextActor = ApplyRecovery(nextActor, battleCommand.Recovery);
                    break;
                default:
                    return false;
            }

            bool isFinished = nextActor.IsDefeated || nextTarget.IsDefeated;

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
                // 次に行動する側の防御は、その番の開始時に終了する。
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
        /// <param name="state">行動前の状態</param>
        /// <param name="request">確認する指示</param>
        /// <param name="commandData">対応する技のマスタ</param>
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

            if (!_commandData.TryGetValue(request.Command, out commandData))
            {
                return false;
            }

            CombatantState actor = GetCombatant(state, request.Actor);
            if (actor.Energy < commandData.EnergyCost)
            {
                return false;
            }


            return request.Command != BattleCommand.Heal || actor.Hp < actor.MaxHp;

            // TODO LESSON08-01: オンラインでもホスト側でこの判定を通す。
            // 第8回・1コマ目: ホストの最新状態で陣営・番・番号・コストを確認する。
            // 送信者と陣営の対応は通信の受付側で確認する。Actorの申告だけでは信用しない。
            // 現在のターン番号と指示の番号を照合し、古い指示・二重指示を受け付けない。
        }

        /// <summary>
        /// 戦闘に使えるキャラクターの状態か判定
        /// </summary>
        /// <param name="combatant">確認するキャラクター</param>
        /// <param name="expectedSide">想定する陣営</param>
        private static bool IsValidCombatant(CombatantState combatant, BattleSide expectedSide)
        {
            return combatant != null
                   && combatant.Side == expectedSide
                   && combatant.MaxHp > 0
                   && combatant.Hp > 0
                   && combatant.Hp <= combatant.MaxHp
                   && (!combatant.LastCommand.HasValue || Enum.IsDefined(typeof(BattleCommand), combatant.LastCommand.Value))
                   && combatant.CounterTendency >= 0
                   && combatant.CounterTendency <= 3
                   && combatant.MaxEnergy >= 0
                   && combatant.Energy >= 0
                   && combatant.Energy <= combatant.MaxEnergy;
        }

        /// <summary>
        /// 識別子に対応するキャラクターを取得
        /// </summary>
        /// <param name="state">戦闘状態</param>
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
        /// 崩れによる倍率を適用し、一度の命中で弱点を消費する。
        /// </summary>
        /// <param name="target">攻撃を受ける側</param>
        /// <param name="damage">構えによる軽減後のダメージ</param>
        private CombatantState ApplyHit(CombatantState target, long damage)
        {
            long applied = damage;
            if (target.IsExposed)
            {
                // 先にHPを上限にしてから倍率を掛け、マスタの極端な値でも桁あふれを防ぐ。
                applied = Math.Min(damage, target.Hp)
                    * _commandData[BattleCommand.Break].ExposedDamagePercent / 100L;
            }

            int hp = (int)Math.Max(0L, target.Hp - applied);
            return CopyCombatant(target, hp, target.Energy, target.IsGuarding,
                damage == 0 && target.IsExposed);
        }

        /// <summary>
        /// 成功報酬のエネルギーを上限まで加える。
        /// </summary>
        /// <param name="source">変更前の状態</param>
        /// <param name="amount">獲得量</param>
        private static CombatantState AddEnergy(CombatantState source, int amount)
        {
            int energy = (int)Math.Min(source.MaxEnergy, (long)source.Energy + amount);
            return CopyCombatant(source, source.Hp, energy, source.IsGuarding);
        }

        /// <summary>
        /// 最大HPを超えないように回復し、新しい状態を作る。
        /// </summary>
        /// <param name="actor">回復する側</param>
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
        /// <param name="source">最大値を引き継ぐ状態</param>
        /// <param name="hp">変更後のHP</param>
        /// <param name="energy">変更後のエネルギー</param>
        /// <param name="isGuarding">変更後の防御状態</param>
        /// <param name="isExposed">崩れの変更値。省略時は元の値を保つ</param>
        /// <param name="counterTendency">警戒度の変更値。省略時は元の値を保つ</param>
        /// <param name="lastCommand">前の技の変更値。省略時は元の値を保つ</param>
        private static CombatantState CopyCombatant(CombatantState source, int hp, int energy, bool isGuarding, bool? isExposed = null, int? counterTendency = null, BattleCommand? lastCommand = null)
        {
            return new CombatantState(source.Side, hp, source.MaxHp, energy, source.MaxEnergy,
                isGuarding, isExposed ?? source.IsExposed, counterTendency ?? source.CounterTendency, lastCommand ?? source.LastCommand);
        }
    }
}
