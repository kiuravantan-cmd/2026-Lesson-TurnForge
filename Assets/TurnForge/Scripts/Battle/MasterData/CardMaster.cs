using System;
using System.Collections.Generic;
using UnityEngine;

namespace TF.MasterData
{
    /// <summary>
    /// カードのレアリティ
    /// </summary>
    public enum CardRarity
    {
        C,
        R,
        SR
    }

    /// <summary>
    /// カード使用時に選ぶ演出の種類
    /// </summary>
    public enum CardEffectType
    {
        Shot,
        HeavyShot,
        Burst,
        ArcShot,
        Shield,
        Charge,
        Support,
        Repair
    }

    /// <summary>
    /// カード1種類分のルールと表示用データ
    /// </summary>
    [Serializable]
    public sealed class CardMasterRecord : IMasterData
    {
        /// <summary>
        /// デッキや保存データから参照する整数ID
        /// </summary>
        [field: SerializeField]
        public int CardId { get; private set; }

        /// <summary>
        /// 既存のマスター検索に使うID
        /// </summary>
        ulong IMasterData.Id => CardId > 0 ? (ulong)CardId : 0UL;

        /// <summary>
        /// 画面に表示するカード名
        /// </summary>
        [field: SerializeField]
        public string Name { get; private set; }

        /// <summary>
        /// デッキの構築条件に使うレアリティ
        /// </summary>
        [field: SerializeField]
        public CardRarity Rarity { get; private set; }

        /// <summary>
        /// 使用時に消費するエネルギー
        /// </summary>
        [field: SerializeField]
        public int Cost { get; private set; }

        /// <summary>
        /// 1ヒットあたりのダメージ
        /// </summary>
        [field: SerializeField]
        public int Damage { get; private set; }

        /// <summary>
        /// 攻撃のヒット数
        /// </summary>
        [field: SerializeField]
        public int HitCount { get; private set; }

        /// <summary>
        /// CSV上の貫通フラグ。0は通常、1は貫通
        /// </summary>
        [field: SerializeField]
        public int Pierce { get; private set; }

        /// <summary>
        /// シールドを無視する攻撃か
        /// </summary>
        public bool IsPiercing => Pierce == 1;

        /// <summary>
        /// 自分に付与するシールド量
        /// </summary>
        [field: SerializeField]
        public int Shield { get; private set; }

        /// <summary>
        /// 追加で引くカードの枚数
        /// </summary>
        [field: SerializeField]
        public int Draw { get; private set; }

        /// <summary>
        /// 次の自分の番に加えるエネルギー
        /// </summary>
        [field: SerializeField]
        public int NextEnergy { get; private set; }

        /// <summary>
        /// 自分のHPを回復する量
        /// </summary>
        [field: SerializeField]
        public int Heal { get; private set; }

        /// <summary>
        /// カード使用時に再生する演出の種類
        /// </summary>
        [field: SerializeField]
        public CardEffectType EffectType { get; private set; }

        /// <summary>
        /// 編成画面や手札に表示する効果の説明
        /// </summary>
        [field: SerializeField]
        public string Description { get; private set; }

        /// <summary>
        /// カード表示用PrefabのAddressable名
        /// </summary>
        [field: SerializeField]
        public string CardPrefabAddress { get; private set; }

        /// <summary>
        /// 演出用PrefabのAddressable名。空欄なら生成を省く
        /// </summary>
        [field: SerializeField]
        public string EffectPrefabAddress { get; private set; }
    }

    /// <summary>
    /// CSVから生成したカードの一覧
    /// </summary>
    public sealed class CardMaster : ScriptableObject, IMasterDataContainer<CardMasterRecord>
    {
        /// <summary>
        /// すべてのカードレコード
        /// </summary>
        [field: SerializeField]
        public List<CardMasterRecord> Records { get; private set; } =
            new List<CardMasterRecord>();
    }
}