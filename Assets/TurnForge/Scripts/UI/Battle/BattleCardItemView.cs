using System;
using System.Collections.Generic;
using System.Text;
using TF.UI.Common;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

namespace TF.UI.Battle
{
    /// <summary>
    /// 手札1枚の表示と選択通知
    /// </summary>
    public sealed class BattleCardItemView : MonoBehaviour, ISelectHandler
    {
        /// <summary>
        /// 同じオブジェクトに配置した共通ボタン
        /// </summary>
        [SerializeField] private UiButton _button;

        /// <summary>
        /// カード名・コスト・効果
        /// </summary>
        [SerializeField] private TextMeshProUGUI _text;

        /// <summary>
        /// 手札内の位置
        /// </summary>
        private int _index;

        /// <summary>
        /// 表示中のカードID
        /// </summary>
        private int _cardId;

        /// <summary>
        /// 選択内容の通知
        /// </summary>
        private Action<int, int> _select;

        /// <summary>
        /// 画面内の選択候補として使うボタン
        /// </summary>
        public UiButton Button => _button;

        /// <summary>
        /// クリックとSubmitの通知先を設定する
        /// </summary>
        public void Initialize(Action<int, int> select)
        {
            _select = select;
            _button.onClick.AddListener(NotifySelection);
        }

        /// <summary>
        /// 再利用するカード表示へ現在の内容を割り当てる
        /// </summary>
        public void Bind(int index, int cardId, string text)
        {
            _index = index;
            _cardId = cardId;
            _text.SetText(text);
        }

        /// <summary>
        /// パッド・キーでフォーカスしたカードも選ぶ
        /// </summary>
        public void OnSelect(BaseEventData eventData)
        {
            NotifySelection();
        }

        /// <summary>
        /// 操作可能なカードだけ選択を通知する
        /// </summary>
        private void NotifySelection()
        {
            if (isActiveAndEnabled && _button.IsInteractable())
            {
                _select?.Invoke(_index, _cardId);
            }
        }

        /// <summary>
        /// 生成したカードの購読を解除する
        /// </summary>
        private void OnDestroy ()
        {
            if (_button != null)
            {
                _button.onClick.RemoveListener(NotifySelection);
            }

            _select = null;
        }
    }
}
