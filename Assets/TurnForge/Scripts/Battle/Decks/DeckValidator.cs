using System;
using System.Collections.Generic;
using System.Text;
using TF.MasterData;

namespace TF.Battle.Decks
{
    /// <summary>
    /// デッキの構築条件を確認する
    /// </summary>
    public sealed class DeckValidator
    {
        private readonly DeckRuleRecord _rule;
        private readonly Func<int, CardMasterRecord> _findCard;

        /// <summary>
        /// 編成画面で表示する総枚数と各条件
        /// </summary>
        public DeckRuleRecord Rule => _rule;

        /// <summary>
        /// 読み込み済みの構築ルールとカード検索を受け取る
        /// </summary>
        public DeckValidator(DeckRuleRecord rule, Func<int, CardMasterRecord> findCard)
        {
            _rule = rule;
            _findCard = findCard;
        }

        /// <summary>
        /// カードIDに対応するマスターを取得する
        /// </summary>
        public CardMasterRecord FindCard(int id)
        {
            return id > 0 ? _findCard(id) : null;
        }

        /// <summary>
        /// 対戦や保存に使える完成デッキか確認する
        /// </summary>
        public bool TryValidate(IReadOnlyList<int> ids, out string error)
        {
            return TryValidateCore(ids, true, out error);
        }

        /// <summary>
        /// 総枚数の下限を除き、編集中も上限を確認する
        /// </summary>
        public bool TryValidateDraft(IReadOnlyList<int> ids, out string error)
        {
            return TryValidateCore(ids, false, out error);
        }

        /// <summary>
        /// 総枚数、カードID、レアリティ別と同名の上限を確認する
        /// </summary>
        /// <param name="ids">デッキのカードID</param>
        /// <param name="requireComplete">枚数がルール通りでない場合にエラーにするか</param>
        /// <param name="error">エラーメッセージ</param>
        private bool TryValidateCore(IReadOnlyList<int> ids, bool requireComplete, out string error)
        {
            error = null;
            if (_rule == null || !_rule.IsValid)
            {
                error = "無効なデッキ構築ルールです。";
                return false;
            }

            if (ids == null || ids.Count > _rule.DeckSize || (requireComplete && ids.Count != _rule.DeckSize))
            {
                error = requireComplete
                    ? $"デッキは{_rule.DeckSize}枚にしてください。"
                    : $"デッキは{_rule.DeckSize}枚までです。";
                return false;
            }

            var copies = new Dictionary<int, int>();
            var rarityCounts = new Dictionary<CardRarity, int>();
            foreach (var id in ids)
            {
                var card = FindCard(id);
                if (card == null)
                {
                    error = $"カードID{id}が不正です。";
                    return false;
                }

                if (!_rule.TryGetLimits(card.Rarity, out int totalLimit, out int copyLimit))
                {
                    error = $"カードID{id}のレアリティが不正です。";
                    return false;
                }

                copies.TryGetValue(id, out int count);
                copies[id] = ++count;
                if (count > copyLimit)
                {
                    error = $"{card.Name}は同名{copyLimit}枚までです。";
                    return false;
                }

                rarityCounts.TryGetValue(card.Rarity, out int rarityCount);
                rarityCounts[card.Rarity] = ++rarityCount;
                if (totalLimit > 0 && rarityCount > totalLimit)
                {
                    error = $"{card.Rarity}は合計{totalLimit}枚までです。";
                    return false;
                }
            }

            return true;
        }
    }
}
