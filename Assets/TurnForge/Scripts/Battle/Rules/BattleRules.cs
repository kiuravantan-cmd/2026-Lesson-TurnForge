using System;
using System.Collections.Generic;
using TF.Battle.Commands;
using TF.Battle.Decks;
using TF.Battle.Models;
using TF.MasterData;
using UnityEngine;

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

        private const int CardMaxHp = 60;
        private const int CardMaxEnergy = 4;
        private const int OpeningHandSize = 5;
        private const int FinalPenalty = 3;

        /// <summary>
        /// カードマスターの参照とデッキ検証
        /// </summary>
        private readonly DeckValidator _decks;

        /// <summary>
        /// カード戦で使うデッキ検証を受け取る
        /// </summary>
        internal BattleRules(DeckValidator decks)
        {
            _decks = decks;
            IsConfigured = decks != null && decks.Rule != null && decks.Rule.IsValid;
        }

        /// <summary>
        /// 読み込み済みのコマンドマスタを受け取る
        /// </summary>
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

            CombatantState nextActor = actor;
            CombatantState nextTarget = target;

            switch (request.Command)
            {
                case BattleCommand.Attack:
                    nextTarget = ApplyDamage(target, battleCommand.Damage, 1);
                    break;
                case BattleCommand.Heal:
                    nextActor = ApplyRecovery(actor, battleCommand.Recovery);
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
            }

            CombatantState nextFirst =
                request.Actor == BattleSide.First ? nextActor : nextTarget;
            CombatantState nextSecond =
                request.Actor == BattleSide.Second ? nextActor : nextTarget;

            BattleState nextState = new BattleState(
                nextFirst, nextSecond, nextActionSide, nextTurnNumber, isFinished);

            result = new BattleResult(request, currentState, nextState);
            return true;

            // TODO LESSON06-01: 防御・チャージ・必殺技、コストとエネルギー上限を追加する。
            // 第6回・1コマ目: マスタのEnergyCostを引き、EnergyGainを加え、MaxEnergy以下に収める。
            // 防御は自分のIsGuardingを立て、次の自分の番開始時に解除する。
            // 通常攻撃・必殺技は相手へダメージを与え、チャージはエネルギーを増やす。
            // 加算は longなどで中間計算し、上限を適用してからintへ戻す。
            // 防御は次の自分の番開始時に解除する。計算値の桁あふれにも対応する。
        }

        /// <summary>
        /// 状態と指示を確認し、行動を実行できるか判定
        /// </summary>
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

            if (state.IsCardBattle || state.IsFinished || state.TurnNumber < 1)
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

            if (request.Command != BattleCommand.Attack &&
                request.Command != BattleCommand.Heal)
            {
                return false;
            }

            if (state.ActionSide != request.Actor ||
                state.TurnNumber != request.TurnNumber)
            {
                return false;
            }

            return _commandData.TryGetValue(request.Command, out commandData);

            // TODO LESSON06-02: 技のコスト不足・チャージ上限を確認する。
            // 第6回・1コマ目: マスタのコスト以上のエネルギーがあるかを調べる。
            // エネルギー最大時のチャージを拒否し、ターン開始時の防御解除と条件をそろえる。
            // TODO LESSON08-01: オンラインでもホスト側でこの判定を通す。
            // 第8回・1コマ目: ホストの最新状態で陣営・番・番号・コストを確認する。
            // 送信者と陣営の対応は通信の受付側で確認する。Actorの申告だけでは信用しない。
            // 現在のターン番号と指示の番号を照合し、古い指示・二重指示を受け付けない。
        }

        /// <summary>
        /// 戦闘に使えるキャラクターの状態か判定
        /// </summary>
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
        private static CombatantState GetCombatant(BattleState state, BattleSide side)
        {
            return side == BattleSide.First ? state.FirstCombatant : state.SecondCombatant;
        }

        /// <summary>
        /// 相手側を取得
        /// </summary>
        private static BattleSide GetOpponentSide(BattleSide side)
        {
            return side == BattleSide.First ? BattleSide.Second : BattleSide.First;
        }

        /// <summary>
        /// 防御による軽減を適用し、ダメージを受けた後の状態を作成
        /// </summary>
        private static CombatantState ApplyDamage(CombatantState target, int damage, int guardDamageDivisor)
        {
            int nextHP = Mathf.Max(0, target.Hp - damage);
            return CopyCombatant(target, nextHP, target.Energy, target.IsGuarding);

            // TODO LESSON06-03: 防御中は guardDamageDivisor で整数除算してから適用する。
            // 第6回・1コマ目: 防御中だけ damage を除数で割り、端数を切り捨ててからHPへ適用する。
        }

        /// <summary>
        /// 最大HPを超えないように回復し、新しい状態を作る。
        /// </summary>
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
        private static CombatantState CopyCombatant(CombatantState source, int hp, int energy, bool isGuarding)
        {
            return new CombatantState(source.Side, hp, source.MaxHp, energy, source.MaxEnergy, isGuarding);
        }

        /// <summary>
        /// 完成デッキを検証し、先攻の初回ドローまで行う
        /// </summary>
        internal bool TryCreateCardState(int[] first, int[] second, System.Random random,
            out BattleState state, out string error)
        {
            state = null;
            if (!IsConfigured || random == null)
            {
                error = "対戦の初期化に必要なデッキルールと乱数を用意してください。";
                return false;
            }

            if (!_decks.TryValidate(first, out error) || !_decks.TryValidate(second, out error))
            {
                return false;
            }

            CombatantState firstCombatant = BeginCardTurn(
                CreateCardCombatant(BattleSide.First, first, random), 2);
            CombatantState secondCombatant = CreateCardCombatant(BattleSide.Second, second, random);
            state = new BattleState(firstCombatant, secondCombatant, BattleSide.First, 1, false)
            {
                IsFinalRound = firstCombatant.Deck.Count == 0,
            };
            return true;
        }

        /// <summary>
        /// 選ばれたカードを確認し、カード使用後の状態を計算する
        /// </summary>
        internal bool TryPlayCard(BattleState state, BattleSide actor, int index, int expectedId,
            out BattleResult result)
        {
            result = null;
            if (!CanActInCardBattle(state, actor))
            {
                return false;
            }

            CombatantState own = GetCombatant(state, actor);
            if (index < 0 || index >= own.Hand.Count || own.Hand[index] != expectedId)
            {
                return false;
            }

            CardMasterRecord card = _decks.FindCard(expectedId);
            if (card == null || own.Energy < card.Cost)
            {
                return false;
            }

            CombatantState target = GetCombatant(state, GetOpponentSide(actor));
            var hand = new List<int>(own.Hand);
            var discard = new List<int>(own.Discard) { expectedId };
            var deck = new List<int>(own.Deck);
            hand.RemoveAt(index);

            long attack = (long)card.Damage * card.HitCount;
            int blocked = card.IsPiercing ? 0 : (int)Math.Min(target.Shield, attack);
            int damage = (int)Math.Min(target.Hp, attack - blocked);
            int targetHp = target.Hp - damage;
            int shield = own.Shield;
            int hp = own.Hp;
            int nextEnergy = own.NextEnergy;
            BattleOutcome outcome = BattleOutcome.Playing;

            if (targetHp == 0)
            {
                outcome = actor == BattleSide.First ? BattleOutcome.FirstWin : BattleOutcome.SecondWin;
            }
            else
            {
                shield = (int)Math.Min(int.MaxValue, (long)shield + card.Shield);
                hp = (int)Math.Min(own.MaxHp, (long)hp + card.Heal);
                nextEnergy = (int)Math.Min(1, (long)nextEnergy + card.NextEnergy);
                DrawCards(deck, hand, card.Draw);
            }

            CombatantState nextOwn = CopyCardCombatant(own, hp, own.Energy - card.Cost,
                shield, nextEnergy, deck, hand, discard);
            CombatantState nextTarget = CopyCardCombatant(target, targetHp, target.Energy,
                target.Shield - blocked, target.NextEnergy, target.Deck, target.Hand, target.Discard);
            BattleState nextState = CreateCardState(nextOwn, nextTarget, actor, state.TurnNumber,
                state.IsFinalRound || nextOwn.Deck.Count == 0, outcome);
            result = new BattleResult(state, nextState, card, damage, blocked);
            return true;
        }

        /// <summary>
        /// 手札を捨て、次の手番または最終ラウンドの判定へ進む
        /// </summary>
        internal bool TryEndCardTurn(BattleState state, BattleSide actor, int? keepIndex,
            out BattleResult result)
        {
            result = null;
            if (!CanActInCardBattle(state, actor))
            {
                return false;
            }

            CombatantState own = GetCombatant(state, actor);
            if (keepIndex.HasValue &&
                (state.IsFinalRound || keepIndex.Value < 0 || keepIndex.Value >= own.Hand.Count))
            {
                return false;
            }

            var hand = new List<int>();
            var discard = new List<int>(own.Discard);
            for (int i = own.Hand.Count - 1; i >= 0; i--)
            {
                if (i == keepIndex)
                {
                    hand.Add(own.Hand[i]);
                }
                else
                {
                    discard.Add(own.Hand[i]);
                }
            }

            CombatantState nextOwn = CopyCardCombatant(own, own.Hp, own.Energy,
                own.Shield, own.NextEnergy, own.Deck, hand, discard);
            CombatantState target = GetCombatant(state, GetOpponentSide(actor));
            BattleState nextState;

            if (actor == BattleSide.Second && state.IsFinalRound)
            {
                int firstScore = target.Hp;
                int secondScore = own.Hp - FinalPenalty;
                BattleOutcome outcome = firstScore == secondScore ? BattleOutcome.Draw
                    : firstScore > secondScore ? BattleOutcome.FirstWin : BattleOutcome.SecondWin;
                nextState = CreateCardState(nextOwn, target, actor, state.TurnNumber, true, outcome);
            }
            else
            {
                CombatantState nextActor = BeginCardTurn(target, 3);
                nextState = CreateCardState(nextActor, nextOwn, target.Side, state.TurnNumber + 1,
                    state.IsFinalRound || nextActor.Deck.Count == 0, BattleOutcome.Playing);
            }

            result = new BattleResult(state, nextState);
            return true;
        }

        /// <summary>
        /// 入力した側がプレイ中のカード戦で手番を持つか
        /// </summary>
        private bool CanActInCardBattle(BattleState state, BattleSide actor)
        {
            return _decks != null && state != null && state.IsCardBattle &&
                !state.IsFinished && state.ActionSide == actor;
        }

        /// <summary>
        /// 元のデッキを保存し、山札だけをシャッフルする
        /// </summary>
        private static CombatantState CreateCardCombatant(BattleSide side, int[] ids, System.Random random)
        {
            var deck = new List<int>(ids);
            for (int i = deck.Count - 1; i > 0; i--)
            {
                int j = random.Next(i + 1);
                (deck[i], deck[j]) = (deck[j], deck[i]);
            }

            return new CombatantState(side, CardMaxHp, CardMaxHp, 0, CardMaxEnergy,
                0, 0, ids, deck, Array.Empty<int>(), Array.Empty<int>());
        }

        /// <summary>
        /// シールドを外し、エネルギーと手札を補充する
        /// </summary>
        private static CombatantState BeginCardTurn(CombatantState fighter, int baseEnergy)
        {
            var deck = new List<int>(fighter.Deck);
            var hand = new List<int>(fighter.Hand);
            DrawCards(deck, hand, OpeningHandSize - hand.Count);
            return CopyCardCombatant(fighter, fighter.Hp, baseEnergy + fighter.NextEnergy,
                0, 0, deck, hand, fighter.Discard);
        }

        /// <summary>
        /// 山札の末尾から引ける枚数だけ手札に加える
        /// </summary>
        private static void DrawCards(List<int> deck, List<int> hand, int count)
        {
            while (count > 0 && deck.Count > 0)
            {
                int last = deck.Count - 1;
                hand.Add(deck[last]);
                deck.RemoveAt(last);
                count--;
            }
        }

        /// <summary>
        /// 更新された対戦者の状態を作る
        /// </summary>
        private static CombatantState CopyCardCombatant(CombatantState fighter, int hp, int energy,
            int shield, int nextEnergy, IEnumerable<int> deck, IEnumerable<int> hand, IEnumerable<int> discard)
        {
            return new CombatantState(fighter.Side, hp, fighter.MaxHp, energy, fighter.MaxEnergy,
                shield, nextEnergy, fighter.OpeningDeck, deck, hand, discard);
        }

        /// <summary>
        /// 対戦者を陣営順に並べて、新しいバトル状態を作る
        /// </summary>
        private static BattleState CreateCardState(CombatantState actor, CombatantState opponent,
            BattleSide actionSide, int turnNumber, bool isFinalRound, BattleOutcome outcome)
        {
            CombatantState first = actor.Side == BattleSide.First ? actor : opponent;
            CombatantState second = actor.Side == BattleSide.Second ? actor : opponent;
            return new BattleState(first, second, actionSide, turnNumber, outcome != BattleOutcome.Playing)
            {
                IsFinalRound = isFinalRound,
                Outcome = outcome,
            };
        }
    }
}
