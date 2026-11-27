using TF.UI.Common;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;

namespace TF.UI.OnlineMenu
{
    /// <summary>
    /// オンライン対戦メニューの戻る操作を通知
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class OnlineMenuView : MonoBehaviour, ICancelHandler
    {
        /// <summary>
        /// タイトルへ戻るボタン
        /// </summary>
        [SerializeField] private UiButton _backButton;

        /// <summary>
        /// Presenterから指定された入力受付状態
        /// </summary>
        private bool _isInputEnabled;

        /// <summary>
        /// タイトルへ戻る要求
        /// </summary>
        public event UnityAction BackRequested;

        /// <summary>
        /// 戻るボタンの操作通知を登録
        /// </summary>
        private void OnEnable()
        {
            if (_backButton == null)
            {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                Debug.LogError(
                    $"{nameof(OnlineMenuView)}の戻るボタンを設定してください。",
                    this);
#endif
                return;
            }

            _backButton.onClick.AddListener(HandleBackClicked);
            _backButton.interactable = _isInputEnabled;
        }

        /// <summary>
        /// 戻るボタンの操作通知を解除
        /// </summary>
        private void OnDisable()
        {
            if (_backButton != null)
            {
                _backButton.onClick.RemoveListener(HandleBackClicked);
            }
        }

        /// <summary>
        /// 戻る操作の入力受付を設定
        /// </summary>
        /// <param name="enabled">入力を受け付ける場合はtrue</param>
        public void SetInputEnabled(bool enabled)
        {
            _isInputEnabled = enabled;

            if (_backButton != null)
            {
                _backButton.interactable = enabled;
            }
        }

        /// <summary>
        /// 戻る操作を受け付けられるか調べる
        /// </summary>
        private bool CanHandle()
        {
            return isActiveAndEnabled
                && _isInputEnabled
                && _backButton != null
                && _backButton.IsInteractable();
        }

        /// <summary>
        /// タイトルへ戻る要求を通知
        /// </summary>
        private void HandleBackClicked()
        {
            if (CanHandle())
            {
                BackRequested?.Invoke();
            }
        }

        /// <summary>
        /// パッド・キーボードの取消を戻る操作へ接続
        /// </summary>
        /// <param name="eventData">取消入力のイベント情報</param>
        public void OnCancel(BaseEventData eventData)
        {
            if (eventData == null || eventData.used)
            {
                return;
            }

            if (!CanHandle())
            {
                return;
            }

            eventData.Use();
            BackRequested?.Invoke();
        }
    }
}
