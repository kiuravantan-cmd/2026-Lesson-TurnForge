using TF.UI.Common;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;

namespace TF.UI.CpuMenu
{
    /// <summary>
    /// プリセット1件の表示と選択通知
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class DeckPresetItemView : MonoBehaviour, ISelectHandler
    {
        /// <summary>
        /// 選択に使用する共通ボタン
        /// </summary>
        [SerializeField] private UiButton _button;

        /// <summary>
        /// プリセット名の表示
        /// </summary>
        [SerializeField] private TextMeshProUGUI _label;

        /// <summary>
        /// この項目が表すプリセットID
        /// </summary>
        private ulong _presetId;

        /// <summary>
        /// 選択されたプリセットIDの通知
        /// </summary>
        public event UnityAction<ulong> Selected;

        /// <summary>
        /// 選択管理へ登録するボタン
        /// </summary>
        public UiButton Button
        {
            get
            {
                return _button;
            }
        }

        /// <summary>
        /// クリック通知を登録
        /// </summary>
        private void OnEnable()
        {
            if (_button != null)
            {
                _button.onClick.AddListener(NotifySelected);
            }
        }

        /// <summary>
        /// クリック通知を解除
        /// </summary>
        private void OnDisable()
        {
            if (_button != null)
            {
                _button.onClick.RemoveListener(NotifySelected);
            }
        }

        /// <summary>
        /// 表示するプリセットを設定
        /// </summary>
        /// <param name="presetId">マスターのプリセットID</param>
        /// <param name="presetName">表示するプリセット名</param>
        public void Configure(ulong presetId, string presetName)
        {
            _presetId = presetId;
            _label.SetText(presetName ?? string.Empty);
        }

        /// <summary>
        /// 項目の操作可否を設定
        /// </summary>
        /// <param name="enabled">操作を受け付ける場合はtrue</param>
        public void SetInputEnabled(bool enabled)
        {
            _button.interactable = enabled;
        }

        /// <summary>
        /// パッド・キーボードでの選択を通知
        /// </summary>
        /// <param name="eventData">選択イベントの情報</param>
        public void OnSelect(BaseEventData eventData)
        {
            NotifySelected();
        }

        /// <summary>
        /// 操作可能な項目の選択を通知
        /// </summary>
        private void NotifySelected()
        {
            if (isActiveAndEnabled && _presetId > 0 && _button.IsInteractable())
            {
                Selected?.Invoke(_presetId);
            }
        }
    }
}
