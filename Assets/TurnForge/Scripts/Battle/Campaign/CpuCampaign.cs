using System;
using System.Collections.Generic;
using TF.Battle.Decks;
using TF.Battle.Flow;
using TF.Battle.Models;
using TF.MasterData;

namespace TF.Battle.Campaign
{
    /// <summary>
    /// CPU連戦の進行段階
    /// </summary>
    public enum CampaignPhase
    {
        /// <summary>
        /// 戦闘または次戦の準備
        /// </summary>
        Battle,
        /// <summary>
        /// 勝利報酬の選択
        /// </summary>
        Reward,
        /// <summary>
        /// 3戦目に勝利
        /// </summary>
        Cleared,
        /// <summary>
        /// 敗北・引き分け・リタイアで終了
        /// </summary>
        Finished
    }

    /// <summary>
    /// 3試合の進捗・デッキ・勝利報酬を保持
    /// </summary>
    public sealed class CpuCampaign
    {
        /// <summary>
        /// 共通の構築条件とカード検索
        /// </summary>
        private readonly DeckValidator _decks;

        /// <summary>
        /// 現在のプレイヤーデッキ
        /// </summary>
        private readonly List<int> _playerDeck;

        /// <summary>
        /// 順番に戦う3つの敵プリセット
        /// </summary>
        private readonly List<DeckPresetDataRecord> _enemies;

        /// <summary>
        /// 報酬として抽選するカードID
        /// </summary>
        private readonly List<int> _rewardPool;

        /// <summary>
        /// 今回提示する報酬候補
        /// </summary>
        private readonly List<int> _rewards = new List<int>();

        /// <summary>
        /// 山札と報酬の抽選
        /// </summary>
        private readonly Random _random = new Random();

        /// <summary>
        /// 最初に選んだプリセットID
        /// </summary>
        public ulong StartingPresetId { get; private set; }

        /// <summary>
        /// 現在の試合位置。0から2
        /// </summary>
        public int FightIndex { get; private set; }

        /// <summary>
        /// 現在の進行段階
        /// </summary>
        public CampaignPhase Phase { get; private set; }

        /// <summary>
        /// 戦闘に使用する構築条件
        /// </summary>
        public DeckValidator Decks
        {
            get
            {
                return _decks;
            }
        }

        /// <summary>
        /// 連戦中のデッキの読み取り
        /// </summary>
        public IReadOnlyList<int> PlayerDeck
        {
            get
            {
                return _playerDeck.AsReadOnly();
            }
        }

        /// <summary>
        /// 今回提示した報酬候補の読み取り
        /// </summary>
        public IReadOnlyList<int> RewardIds
        {
            get
            {
                return _rewards.AsReadOnly();
            }
        }

        /// <summary>
        /// 対戦相手のプリセットIDの順番
        /// </summary>
        public IReadOnlyList<ulong> EnemyPresetIds =>
            _enemies.ConvertAll(enemy => { return enemy.Id; }).AsReadOnly();

        /// <summary>
        /// 現在の敵プリセット名
        /// </summary>
        public string EnemyName
        {
            get
            {
                return _enemies[FightIndex].Name;
            }
        }

        /// <summary>
        /// 確認済みの初期デッキと敵を保持
        /// </summary>
        /// <param name="presetId">開始時のプリセットID</param>
        /// <param name="decks">構築条件とカード検索</param>
        /// <param name="playerDeck">初期デッキ</param>
        /// <param name="enemies">3人の敵プリセット</param>
        /// <param name="rewardPool">報酬カードの候補</param>
        private CpuCampaign(ulong presetId, DeckValidator decks, int[] playerDeck,
            List<DeckPresetDataRecord> enemies, List<int> rewardPool)
        {
            StartingPresetId = presetId;
            _decks = decks;
            _playerDeck = new List<int>(playerDeck);
            _enemies = enemies;
            _rewardPool = rewardPool;
            Phase = CampaignPhase.Battle;
        }

        /// <summary>
        /// マスターを確認して新しい連戦を作成
        /// </summary>
        /// <param name="master">読み込み済みのマスター</param>
        /// <param name="ruleId">構築ルールのID</param>
        /// <param name="presetId">開始時のプリセットID</param>
        /// <param name="campaign">作成した連戦</param>
        /// <param name="error">開始できない理由</param>
        public static bool TryCreate(MasterDataAccessor master, ulong ruleId, ulong presetId,
            out CpuCampaign campaign, out string error)
        {
            campaign = null;
            error = null;
            if (master == null || !master.IsInitialized ||
                !master.TryGetById(ruleId, out DeckRuleRecord rule) ||
                !master.TryGetById(presetId, out DeckPresetDataRecord selected) ||
                !selected.TryCreateCardIds(out int[] player))
            {
                error = "連戦のマスターを読み込めませんでした。";
                return false;
            }

            var decks = new DeckValidator(rule, id => { return master.GetById<CardMasterRecord>((ulong)id); });
            if (!decks.TryValidate(player, out error))
            {
                return false;
            }

            var enemies = new List<DeckPresetDataRecord>(master.GetAll<DeckPresetDataRecord>());
            enemies.Sort((first, second) => { return first.Id.CompareTo(second.Id); });
            if (enemies.Count < 3)
            {
                error = "連戦には3種類の敵プリセットが必要です。";
                return false;
            }

            enemies = enemies.GetRange(0, 3);
            foreach (DeckPresetDataRecord enemy in enemies)
            {
                if (!enemy.TryCreateCardIds(out int[] ids) || !decks.TryValidate(ids, out error))
                {
                    error = $"敵プリセット「{enemy.Name}」を確認してください。{error}";
                    return false;
                }
            }

            var pool = new List<int>();
            foreach (CardMasterRecord card in master.GetAll<CardMasterRecord>())
            {
                pool.Add(card.CardId);
            }

            pool.Sort();
            campaign = new CpuCampaign(presetId, decks, player, enemies, pool);
            return true;
        }

        /// <summary>
        /// 現在の試合を新しいHP・山札・手札で作成
        /// </summary>
        /// <param name="flow">作成した戦闘進行</param>
        /// <param name="error">開始できない理由</param>
        public bool TryCreateBattle(out BattleFlowController flow, out string error)
        {
            flow = null;
            error = null;
            if (Phase != CampaignPhase.Battle ||
                !_enemies[FightIndex].TryCreateCardIds(out int[] enemy))
            {
                error = "次の戦闘を開始できる状態ではありません。";
                return false;
            }

            return BattleFlowController.TryStartCardBattle(
                _decks, _playerDeck.ToArray(), enemy, _random, out flow, out error);
        }

        /// <summary>
        /// 1試合の決着を連戦へ一度だけ反映
        /// </summary>
        /// <param name="state">決着した戦闘状態</param>
        public bool TryFinishBattle(BattleState state)
        {
            if (Phase != CampaignPhase.Battle || state == null ||
                !state.IsFinished || state.Outcome == BattleOutcome.Playing)
            {
                return false;
            }

            _rewards.Clear();
            if (state.Outcome != BattleOutcome.FirstWin)
            {
                Phase = CampaignPhase.Finished;
                return true;
            }

            if (FightIndex == 2)
            {
                Phase = CampaignPhase.Cleared;
                return true;
            }

            Phase = CampaignPhase.Reward;
            var eligible = new List<int>();
            foreach (int id in _rewardPool)
            {
                for (int index = 0; index < _playerDeck.Count; index++)
                {
                    if (CanReplace(index, id))
                    {
                        eligible.Add(id);
                        break;
                    }
                }
            }

            while (_rewards.Count < 3 && eligible.Count > 0)
            {
                int index = _random.Next(eligible.Count);
                _rewards.Add(eligible[index]);
                eligible.RemoveAt(index);
            }

            return true;
        }

        /// <summary>
        /// 構築条件を満たす1枚交換か確認
        /// </summary>
        /// <param name="index">交換前のデッキ内位置</param>
        /// <param name="cardId">交換後のカードID</param>
        private bool CanReplace(int index, int cardId)
        {
            if (index < 0 || index >= _playerDeck.Count || _playerDeck[index] == cardId)
            {
                return false;
            }

            int[] changed = _playerDeck.ToArray();
            changed[index] = cardId;
            return _decks.TryValidate(changed, out _);
        }

        /// <summary>
        /// 提示済みの報酬と交換できるか確認
        /// </summary>
        /// <param name="index">交換前のデッキ内位置</param>
        /// <param name="cardId">選んだ報酬カードID</param>
        public bool CanExchange(int index, int cardId)
        {
            return Phase == CampaignPhase.Reward && _rewards.Contains(cardId) && CanReplace(index, cardId);
        }

        /// <summary>
        /// 交換または見送りを確定し、次戦の準備へ進む
        /// </summary>
        /// <param name="rewardId">交換する報酬ID。見送りはnull</param>
        /// <param name="replaceIndex">交換するデッキ内位置。見送りはnull</param>
        public bool TryAdvance(int? rewardId, int? replaceIndex)
        {
            if (Phase != CampaignPhase.Reward || FightIndex >= 2 ||
                rewardId.HasValue != replaceIndex.HasValue)
            {
                return false;
            }

            if (rewardId.HasValue)
            {
                if (!CanExchange(replaceIndex.Value, rewardId.Value))
                {
                    return false;
                }

                _playerDeck[replaceIndex.Value] = rewardId.Value;
            }

            FightIndex++;
            _rewards.Clear();
            Phase = CampaignPhase.Battle;
            return true;
        }

        /// <summary>
        /// 確認済みのデッキ・進捗・提示済み報酬を復元
        /// </summary>
        /// <param name="fightIndex">保存した試合位置</param>
        /// <param name="phase">戦闘または報酬選択の段階</param>
        /// <param name="deck">報酬交換を反映したデッキ</param>
        /// <param name="rewards">提示済みの報酬候補</param>
        public bool TryRestoreProgress(int fightIndex, CampaignPhase phase, int[] deck, int[] rewards)
        {
            if (fightIndex < 0 || fightIndex >= _enemies.Count ||
                (phase != CampaignPhase.Battle && phase != CampaignPhase.Reward) ||
                (phase == CampaignPhase.Reward && fightIndex == _enemies.Count - 1) ||
                rewards == null || rewards.Length > 3 ||
                (phase == CampaignPhase.Battle && rewards.Length != 0) ||
                !_decks.TryValidate(deck, out _))
            {
                return false;
            }

            var unique = new HashSet<int>();
            int[] candidate = (int[])deck.Clone();
            foreach (int id in rewards)
            {
                if (!unique.Add(id) || !_rewardPool.Contains(id))
                {
                    return false;
                }

                bool canExchange = false;
                for (int index = 0; index < candidate.Length; index++)
                {
                    int oldId = candidate[index];
                    if (oldId == id)
                    {
                        continue;
                    }
                    candidate[index] = id;
                    canExchange = _decks.TryValidate(candidate, out _);
                    candidate[index] = oldId;
                    if (canExchange)
                    {
                        break;
                    }
                }
                if (!canExchange)
                {
                    return false;
                }
            }

            _playerDeck.Clear();
            _playerDeck.AddRange(deck);
            _rewards.Clear();
            _rewards.AddRange(rewards);
            FightIndex = fightIndex;
            Phase = phase;
            return true;
        }

        /// <summary>
        /// 連戦を途中終了
        /// </summary>
        public void End()
        {
            Phase = CampaignPhase.Finished;
            _rewards.Clear();
        }
    }
}
