using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace TF.MasterData
{
    /// <summary>
    /// プリセットデッキ1件分のマスターデータ
    /// </summary>
    [Serializable]
    public sealed class DeckPresetDataRecord : IMasterData
    {
        /// <summary>
        /// プリセットを識別するID
        /// </summary>
        [field: SerializeField]
        public ulong Id { get; private set; }

        /// <summary>
        /// デッキ選択や編成画面に表示する名前
        /// </summary>
        [field: SerializeField]
        public string Name { get; private set; }

        /// <summary>
        /// CSVで空白区切りにしたカードID
        /// </summary>
        [field: SerializeField]
        public string CardIds { get; private set; }

        /// <summary>
        /// 編成や連戦で使うカードIDの配列を作る
        /// </summary>
        public bool TryCreateCardIds(out int[] cardIds)
        {
            cardIds = Array.Empty<int>();

            if (string.IsNullOrWhiteSpace(CardIds))
            {
                return false;
            }

            // 連続する空白があっても、空の要素は読み飛ばす
            string[] values = CardIds.Split(' ', StringSplitOptions.RemoveEmptyEntries);

            var parsedIds = new int[values.Length];
            for (int i = 0; i < values.Length; i++)
            {
                if (!int.TryParse(values[i], NumberStyles.None, CultureInfo.InvariantCulture, out int cardId)
                    || cardId <= 0)
                {
                    return false;
                }

                parsedIds[i] = cardId;
            }

            cardIds = parsedIds;
            return true;
        }
    }

    /// <summary>
    /// CSVから生成したプリセットデッキの一覧
    /// </summary>
    public sealed class DeckPresetData : ScriptableObject, IMasterDataContainer<DeckPresetDataRecord>
    {
        /// <summary>
        /// インポーターが取り込んだプリセット一覧
        /// </summary>
        [field: SerializeField]
        public List<DeckPresetDataRecord> Records { get; private set; } = new List<DeckPresetDataRecord>();
    }
}
