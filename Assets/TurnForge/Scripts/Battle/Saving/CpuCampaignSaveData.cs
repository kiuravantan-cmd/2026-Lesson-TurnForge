using System;
using UnityEngine;
using System.Collections.Generic;
using TF.Battle.Campaign;

namespace TF.Battle.Saving
{
    /// <summary>
    /// 3連戦の進捗とカード戦をまとめて保存
    /// </summary>
    [Serializable]
    public sealed class CpuCampaignSaveData
    {
        /// <summary>
        /// 保存形式の番号
        /// </summary>
        [SerializeField] private int _version;

        /// <summary>
        /// 再開する場面
        /// </summary>
        [SerializeField] private CpuCampaignSavePoint _point;

        /// <summary>
        /// デッキ構築ルールのID
        /// </summary>
        [SerializeField] private ulong _ruleId;

        /// <summary>
        /// 開始時に選んだプリセットID
        /// </summary>
        [SerializeField] private ulong _presetId;

        /// <summary>
        /// 連戦の試合位置。0から2
        /// </summary>
        [SerializeField] private int _fightIndex;

        /// <summary>
        /// 対戦する敵プリセットの順番
        /// </summary>
        [SerializeField] private ulong[] _enemyPresetIds;

        /// <summary>
        /// 報酬交換を反映したデッキ
        /// </summary>
        [SerializeField] private int[] _playerDeck;

        /// <summary>
        /// 提示済みの報酬候補
        /// </summary>
        [SerializeField] private int[] _rewardIds;

        /// <summary>
        /// 途中の戦闘。報酬・次戦準備・終了時はnull
        /// </summary>
        [SerializeField] private CardBattleSaveData _battle;

        /// <summary>
        /// JsonUtilityが空のクラスを生成しても、戦闘の有無を区別する印
        /// </summary>
        [SerializeField] private bool _hasBattle;

        /// <summary>
        /// 保存形式の番号
        /// </summary>
        public int Version => _version;

        /// <summary>
        /// 再開する場面
        /// </summary>
        public CpuCampaignSavePoint Point => _point;

        /// <summary>
        /// デッキ構築ルールのID
        /// </summary>
        public ulong RuleId => _ruleId;

        /// <summary>
        /// 開始時に選んだプリセットID
        /// </summary>
        public ulong PresetId => _presetId;

        /// <summary>
        /// 連戦の試合位置。0から2
        /// </summary>
        public int FightIndex => _fightIndex;

        /// <summary>
        /// 対戦する敵プリセットの順番
        /// </summary>
        public ulong[] EnemyPresetIds => _enemyPresetIds;

        /// <summary>
        /// 報酬交換を反映したデッキ
        /// </summary>
        public int[] PlayerDeck => _playerDeck;

        /// <summary>
        /// 提示済みの報酬候補
        /// </summary>
        public int[] RewardIds => _rewardIds;

        /// <summary>
        /// 途中の戦闘。報酬・次戦準備・終了時はnull
        /// </summary>
        public CardBattleSaveData Battle => _hasBattle ? _battle : null;

        /// <summary>
        /// 保存する値を現在の状態から写す
        /// </summary>
        /// <param name="ruleId">デッキ構築ルールのID</param>
        /// <param name="campaign">保存する連戦。終了の記録ではnull</param>
        /// <param name="point">再開する場面、または終了の記録</param>
        /// <param name="battle">途中の戦闘。戦闘以外はnull</param>
        public CpuCampaignSaveData(ulong ruleId, CpuCampaign campaign, CpuCampaignSavePoint point, CardBattleSaveData battle)
        {
            _version = CurrentVersion;
            _point = point;
            _ruleId = ruleId;
            _presetId = campaign?.StartingPresetId ?? 0;
            _fightIndex = campaign?.FightIndex ?? 0;
            _enemyPresetIds = campaign == null ? Array.Empty<ulong>() : new List<ulong>(campaign.EnemyPresetIds).ToArray();
            _playerDeck = campaign == null ? Array.Empty<int>() : new List<int>(campaign.PlayerDeck).ToArray();
            _rewardIds = campaign == null ? Array.Empty<int>() : new List<int>(campaign.RewardIds).ToArray();
            _battle = battle;
            _hasBattle = battle != null;
        }

        /// <summary>
        /// 現在対応するカード戦の保存形式
        /// </summary>
        public const int CurrentVersion = 1;
    }
}
