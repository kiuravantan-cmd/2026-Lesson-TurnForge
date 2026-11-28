using TF.UI.Common;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;

namespace TF.UI.CpuMenu
{
    /// <summary>
    /// CPUメニューの操作通知と案内表示
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CpuMenuView : MonoBehaviour, ICancelHandler
    {
        /// <summary>
        /// 新しい連戦を始めるボタン
        /// </summary>
        [SerializeField] private UiButton _newGameButton;

        /// <summary>
        /// 保存した連戦を再開するボタン
        /// </summary>
        [SerializeField] private UiButton _resumeButton;

        /// <summary>
        /// タイトルへ戻るボタン
        /// </summary>
        [SerializeField] private UiButton _backButton;

        /// <summary>
        /// 読み込み状況や失敗理由の表示
        /// </summary>
        [SerializeField] private TextMeshProUGUI _message;

        /// <summary>
        /// メニュー全体の入力受付状態
        /// </summary>
        private bool _isInputEnabled;

        /// <summary>
        /// 保存した連戦を再開できるか
        /// </summary>
        private bool _isResumeAvailable;

        /// <summary>
        /// 新しい連戦の開始要求
        /// </summary>
        public event UnityAction NewGameRequested;

        /// <summary>
        /// 保存した連戦の再開要求
        /// </summary>
        public event UnityAction ResumeRequested;

        /// <summary>
        /// タイトルへ戻る要求
        /// </summary>
        public event UnityAction BackRequested;

        /// <summary>
        /// ボタンの操作通知を登録
        /// </summary>
        private void OnEnable()
        {
            if (_newGameButton == null || _resumeButton == null
                || _backButton == null || _message == null)
            {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                Debug.LogError(
                    $"{nameof(CpuMenuView)}のボタンと案内文を設定してください。",
                    this);
#endif
                return;
            }

            _newGameButton.onClick.AddListener(HandleNewGameClicked);
            _resumeButton.onClick.AddListener(HandleResumeClicked);
            _backButton.onClick.AddListener(HandleBackClicked);

            RefreshButtons();
        }

        /// <summary>
        /// ボタンの操作通知を解除
        /// </summary>
        private void OnDisable()
        {
            if (_newGameButton != null)
            {
                _newGameButton.onClick.RemoveListener(HandleNewGameClicked);
            }

            if (_resumeButton != null)
            {
                _resumeButton.onClick.RemoveListener(HandleResumeClicked);
            }

            if (_backButton != null)
            {
                _backButton.onClick.RemoveListener(HandleBackClicked);
            }
        }

        /// <summary>
        /// メニュー全体の入力受付を設定
        /// </summary>
        /// <param name="enabled">入力を受け付ける場合は true</param>
        public void SetInputEnabled(bool enabled)
        {
            _isInputEnabled = enabled;
            RefreshButtons();
        }

        /// <summary>
        /// 保存した連戦を再開できるか設定
        /// </summary>
        /// <param name="available">再開できる場合は true</param>
        public void SetResumeAvailable(bool available)
        {
            _isResumeAvailable = available;
            RefreshButtons();
        }

        /// <summary>
        /// 案内文を表示
        /// </summary>
        /// <param name="message">表示する案内文</param>
        public void SetMessage(string message)
        {
            if (_message != null)
            {
                _message.SetText(message);
            }
        }

        /// <summary>
        /// 入力受付と再開可否を各ボタンへ反映
        /// </summary>
        private void RefreshButtons()
        {
            if (_newGameButton != null)
            {
                _newGameButton.interactable = _isInputEnabled;
            }

            if (_resumeButton != null)
            {
                _resumeButton.interactable = _isInputEnabled && _isResumeAvailable;
            }

            if (_backButton != null)
            {
                _backButton.interactable = _isInputEnabled;
            }
        }

        /// <summary>
        /// ボタンの操作を受け付けられるか調べる
        /// </summary>
        /// <param name="button">操作されたボタン</param>
        private bool CanHandle(UiButton button)
        {
            return isActiveAndEnabled && _isInputEnabled
                && button != null && button.IsInteractable();
        }

        /// <summary>
        /// 新しい連戦の開始要求を通知
        /// </summary>
        private void HandleNewGameClicked()
        {
            if (CanHandle(_newGameButton))
            {
                NewGameRequested?.Invoke();
            }
        }

        /// <summary>
        /// 保存した連戦の再開要求を通知
        /// </summary>
        private void HandleResumeClicked()
        {
            if (_isResumeAvailable && CanHandle(_resumeButton))
            {
                ResumeRequested?.Invoke();
            }
        }

        /// <summary>
        /// タイトルへ戻る要求を通知
        /// </summary>
        public void HandleBackClicked()
        {
            if (CanHandle(_backButton))
            {
                BackRequested?.Invoke();
            }
        }

        /// <summary>
        /// 取消入力をタイトルへ戻るボタンの要求につなぐ
        /// </summary>
        /// <param name="eventData">取消入力のイベント情報</param>
        public void OnCancel(BaseEventData eventData)
        {
            if (eventData == null || eventData.used)
            {
                return;
            }

            if (!CanHandle(_backButton))
            {
                return;
            }

            eventData.Use();
            BackRequested?.Invoke();
        }
    }
}
