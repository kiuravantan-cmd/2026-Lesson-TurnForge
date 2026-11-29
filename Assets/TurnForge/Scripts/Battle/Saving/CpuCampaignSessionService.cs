using System.Linq;
using TF.Battle.Campaign;
using TF.Battle.Models;
using TF.Infrastructure.Saving;
using TF.MasterData;

namespace TF.Battle.Saving
{
    /// <summary>
    /// カード戦と連戦の保存・復元を担当
    /// </summary>
    public sealed class CpuCampaignSessionService
    {
        /// <summary>
        /// 従来の授業用セーブと分けた保存キー
        /// </summary>
        public const string SaveKey = "cpu_campaign";

        /// <summary>
        /// JSONの読み書きを頼む相手
        /// </summary>
        private readonly ISaveStorage _storage;

        /// <summary>
        /// カードとプリセットの取得元
        /// </summary>
        private readonly MasterDataAccessor _master;

        /// <summary>
        /// 使用するデッキ構築ルール
        /// </summary>
        private readonly ulong _ruleId;

        /// <summary>
        /// 書き込みを再試行する最新のデータ
        /// </summary>
        private CpuCampaignSaveData _pending;

        /// <summary>
        /// ファイルへ保存できた最新のデータ
        /// </summary>
        public CpuCampaignSaveData CurrentData { get; private set; }

        /// <summary>
        /// 初回読み込みを行ったか
        /// </summary>
        public bool IsInitialized { get; private set; }

        /// <summary>
        /// 保存に失敗した変更が残っているか
        /// </summary>
        public bool HasUnsavedChanges => _pending != null;

        /// <summary>
        /// 再開できる保存データを持つか
        /// </summary>
        public bool HasResumeData => IsInitialized && CurrentData != null
            && CurrentData.Point != CpuCampaignSavePoint.Completed;

        /// <summary>
        /// 読み込みに失敗した理由の案内
        /// </summary>
        public string LoadMessage { get; private set; }

        /// <summary>
        /// 保存先と読み込み済みマスターを受け取る
        /// </summary>
        /// <param name="storage">保存先</param>
        /// <param name="master">読み込み済みマスター</param>
        /// <param name="ruleId">使用する構築ルールのID</param>
        public CpuCampaignSessionService(ISaveStorage storage, MasterDataAccessor master, ulong ruleId)
        {
            _storage = storage;
            _master = master;
            _ruleId = ruleId;
        }

        /// <summary>
        /// 初回読み込みを行い、復元できるデータだけを保持
        /// </summary>
        public bool TryLoad()
        {
            if (IsInitialized)
            {
                return true;
            }

            if (_storage == null || _master == null || !_master.IsInitialized)
            {
                return false;
            }

            IsInitialized = true;
            if (!_storage.TryLoad(SaveKey, out CpuCampaignSaveData data, out SaveLoadStatus status))
            {
                if (status == SaveLoadStatus.NotFound)
                {
                    return true;
                }

                LoadMessage = "セーブデータを読み込めませんでした。新しく始めることはできます。";
                return false;
            }

            if (data == null || data.Version != CpuCampaignSaveData.CurrentVersion)
            {
                LoadMessage = "この保存形式には対応していません。新しく始めてください。";
                return false;
            }

            if (data.Point != CpuCampaignSavePoint.Completed &&
                !TryRestoreData(data, out _, out _, out string error))
            {
                LoadMessage = "セーブデータを再開できません。" + error;
                return false;
            }

            CurrentData = data;
            return true;
        }

        /// <summary>
        /// 現在の連戦を写し取り、保存する
        /// </summary>
        /// <param name="campaign">保存する連戦</param>
        /// <param name="state">自分の入力待ちの戦闘。報酬と次戦準備はnull</param>
        /// <param name="selectedIndex">選択した手札位置。未選択は-1</param>
        /// <param name="keepIndex">持ち越す手札位置。指定なしは-1</param>
        public bool TrySave(CpuCampaign campaign, BattleState state, int selectedIndex = -1, int keepIndex = -1)
        {
            if (!IsInitialized || campaign == null ||
                (campaign.Phase != CampaignPhase.Battle && campaign.Phase != CampaignPhase.Reward))
            {
                return false;
            }

            CpuCampaignSavePoint point = campaign.Phase == CampaignPhase.Reward
                ? CpuCampaignSavePoint.Reward
                : state == null ? CpuCampaignSavePoint.NextBattle : CpuCampaignSavePoint.Battle;
            if (state != null && (point != CpuCampaignSavePoint.Battle || state.IsFinished ||
                state.Outcome != BattleOutcome.Playing || state.ActionSide != BattleSide.First ||
                state.FirstCombatant == null || state.SecondCombatant == null || !state.IsCardBattle))
            {
                return false;
            }

            CardBattleSaveData battle = state == null ? null : new CardBattleSaveData(state, selectedIndex, keepIndex);
            var data = new CpuCampaignSaveData(_ruleId, campaign, point, battle);
            if (!TryRestoreData(data, out _, out _, out _))
            {
                return false;
            }

            _pending = data;
            return TrySavePending();
        }

        /// <summary>
        /// 連戦終了の印を保存して、以前の途中データからの再開を止める
        /// </summary>
        public bool TryFinish()
        {
            if (!IsInitialized)
            {
                return false;
            }

            _pending = new CpuCampaignSaveData(_ruleId, null, CpuCampaignSavePoint.Completed, null);
            return TrySavePending();
        }

        /// <summary>
        /// 書き込み成功後にだけ現在データを更新
        /// </summary>
        public bool TrySavePending()
        {
            if (_pending == null)
            {
                return true;
            }

            if (_storage == null || !_storage.TrySave(SaveKey, _pending))
            {
                return false;
            }

            CurrentData = _pending;
            _pending = null;
            LoadMessage = null;
            return true;
        }

        /// <summary>
        /// 保存した連戦と、山札を引き直さない戦闘状態を作る
        /// </summary>
        /// <param name="campaign">復元した連戦</param>
        /// <param name="state">復元した戦闘。報酬と次戦準備はnull</param>
        /// <param name="error">再開できない理由</param>
        public bool TryRestore(out CpuCampaign campaign, out BattleState state, out string error)
        {
            campaign = null;
            state = null;
            error = "再開できるセーブデータがありません。";
            return HasResumeData && TryRestoreData(CurrentData, out campaign, out state, out error);
        }

        /// <summary>
        /// マスターと保存値を確認し、読み取り専用の状態へ戻す
        /// </summary>
        /// <param name="data">確認する保存データ</param>
        /// <param name="campaign">復元した連戦</param>
        /// <param name="state">復元した戦闘。戦闘以外はnull</param>
        /// <param name="error">再開できない理由</param>
        private bool TryRestoreData(CpuCampaignSaveData data, out CpuCampaign campaign,
            out BattleState state, out string error)
        {
            campaign = null;
            state = null;
            error = "保存されたカードや進捗を確認してください。";
            if (data == null || data.Version != CpuCampaignSaveData.CurrentVersion || data.RuleId != _ruleId ||
                (data.Point != CpuCampaignSavePoint.Battle && data.Point != CpuCampaignSavePoint.Reward &&
                 data.Point != CpuCampaignSavePoint.NextBattle) ||
                !CpuCampaign.TryCreate(_master, _ruleId, data.PresetId, out CpuCampaign restored, out error))
            {
                return false;
            }

            CampaignPhase phase = data.Point == CpuCampaignSavePoint.Reward ? CampaignPhase.Reward : CampaignPhase.Battle;
            if (data.EnemyPresetIds == null || !data.EnemyPresetIds.SequenceEqual(restored.EnemyPresetIds) ||
                !restored.TryRestoreProgress(data.FightIndex, phase, data.PlayerDeck, data.RewardIds))
            {
                error = "デッキ構成、報酬、対戦相手または試合数が一致しません。";
                return false;
            }

            if (data.Point == CpuCampaignSavePoint.Battle)
            {
                CardBattleSaveData battle = data.Battle;
                if (battle == null || battle.ActionSide != BattleSide.First || battle.TurnNumber < 1 ||
                    battle.TurnNumber >= int.MaxValue || battle.TurnNumber % 2 != 1 ||
                    !restored.TryCreateBattle(out var initial, out error) ||
                    !IsValidCombatant(battle.First, initial.State.FirstCombatant) ||
                    !IsValidCombatant(battle.Second, initial.State.SecondCombatant))
                {
                    error = "戦闘中のカードやステータスが正しくありません。";
                    return false;
                }

                int handCount = battle.First.Hand.Length;
                if (battle.IsFinalRound != (battle.First.Deck.Length == 0 || battle.Second.Deck.Length == 0) ||
                    battle.SelectedIndex < -1 || battle.SelectedIndex >= handCount ||
                    battle.KeepIndex < -1 || battle.KeepIndex >= handCount ||
                    (battle.IsFinalRound && battle.KeepIndex != -1))
                {
                    error = "最終ラウンドまたは手札の指定が正しくありません。";
                    return false;
                }

                state = new BattleState(battle.First.Restore(initial.State.FirstCombatant),
                    battle.Second.Restore(initial.State.SecondCombatant), battle.ActionSide, battle.TurnNumber, false)
                {
                    IsFinalRound = battle.IsFinalRound,
                    Outcome = BattleOutcome.Playing
                };
            }
            else if (data.Battle != null)
            {
                error = "保存した場面と戦闘データが一致しません。";
                return false;
            }

            campaign = restored;
            error = null;
            return true;
        }

        /// <summary>
        /// ステータスの範囲と、カードの消失・増殖がないことを確認
        /// </summary>
        /// <param name="saved">保存した対戦者</param>
        /// <param name="initial">マスターから作った初期状態</param>
        private static bool IsValidCombatant(CardCombatantSaveData saved, CombatantState initial)
        {
            if (saved == null || saved.Hp <= 0 || saved.Hp > initial.MaxHp ||
                saved.Energy < 0 || saved.Energy > initial.MaxEnergy || saved.Shield < 0 ||
                saved.NextEnergy < 0 || saved.NextEnergy > 1 || saved.OpeningDeck == null ||
                saved.Deck == null || saved.Hand == null || saved.Discard == null ||
                saved.OpeningDeck.Length != initial.OpeningDeck.Count ||
                (long)saved.Deck.Length + saved.Hand.Length + saved.Discard.Length != saved.OpeningDeck.Length)
            {
                return false;
            }

            return saved.OpeningDeck.OrderBy(id => { return id; }).SequenceEqual(initial.OpeningDeck.OrderBy(id => { return id; }))
                && saved.Deck.Concat(saved.Hand).Concat(saved.Discard).OrderBy(id => { return id; })
                    .SequenceEqual(saved.OpeningDeck.OrderBy(id => { return id; }));
        }
    }
}
