using System;
using System.Collections.Generic;
using UnityEngine;

namespace TF.MasterData
{
    /// <summary>
    /// デッキ1組の構築条件
    /// </summary>
    [Serializable]
    public sealed class DeckRuleRecord : IMasterData
    {
        /// <summary>
        /// 構築ルールの識別子
        /// </summary>
        [field: SerializeField]
        public ulong Id { get; private set; }

        /// <summary>
        /// 完成したデッキに必要な枚数
        /// </summary>
        [field: SerializeField] public int DeckSize { get; private set; }
        
        /// <summary>
        /// Cの合計上限。0は上限なし
        /// </summary>
        [field: SerializeField] public int CommonTotalLimit { get; private set; }

        /// <summary>
        /// Rの合計上限。0は上限なし
        /// </summary>
        [field: SerializeField] public int RareTotalLimit { get; private set; }
        
        /// <summary>
        /// SRの合計上限。0は上限なし
        /// </summary>
        [field: SerializeField] public int SuperRareTotalLimit { get; private set; }
        
        /// <summary>
        /// Cの同名上限
        /// </summary>
        [field: SerializeField] public int CommonCopyLimit { get; private set; }
        
        /// <summary>
        /// Rの同名上限
        /// </summary>
        [field: SerializeField] public int RareCopyLimit { get; private set; }
        
        /// <summary>
        /// SRの同名上限
        /// </summary>
        [field: SerializeField] public int SuperRareCopyLimit { get; private set; }

        /// <summary>
        /// 読み込んだ構築ルールを使用できるか
        /// </summary>
        public bool IsValid => 
            Id > 0 && DeckSize > 0 &&
            CommonTotalLimit >= 0 && RareTotalLimit >= 0 && SuperRareTotalLimit >= 0 &&
            CommonCopyLimit >= 0 && RareCopyLimit >= 0 && SuperRareCopyLimit >= 0;

        /// <summary>
        /// 指定したレアリティの合計条件と同名条件を取得
        /// </summary>
        public bool TryGetLimits(CardRarity rarity, out int total, out int copies)
        {
            switch (rarity)
            {
                case CardRarity.C:
                {
                    total = CommonTotalLimit;
                    copies = CommonCopyLimit;
                    return true;
                }

                case CardRarity.R:
                {
                    total = RareTotalLimit;
                    copies = RareCopyLimit;
                    return true;
                }

                case CardRarity.SR:
                {
                    total = SuperRareTotalLimit;
                    copies = SuperRareCopyLimit;
                    return true;
                }

                default:
                {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                    Debug.LogError($"未対応のレアリティ: {rarity}");
#endif
                    break;
                }
            }

            total = 0;
            copies = 0;
            return false;
        }
    }

    /// <summary>
    /// CSVから取り込んだデッキ構築ルールを保持
    /// </summary>
    public sealed class DeckRuleData : ScriptableObject, IMasterDataContainer<DeckRuleRecord>
    {
        [field: SerializeField]
        public List<DeckRuleRecord> Records { get; private set; } = new List<DeckRuleRecord>();
    }
}
