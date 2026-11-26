using TF.UI.Common;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.Serialization;
using UnityEngine.UI;

namespace TF.UI.Title
{
    /// <summary>
    /// タイトルのボタン操作と終了確認を表示
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(UiSelectionController))]
    public sealed class TitleView : MonoBehaviour, ITitleView, ICancelHandler
    {
        /// <summary>
        /// CPU対戦メニューを開くボタン
        /// </summary>
        [FormerlySerializedAs("_startButton")]
        [SerializeField] private Button _cpuButton;

        /// <summary>
        /// オンライン対戦メニューを開くボタン
        /// </summary>
        [FormerlySerializedAs("_resumeButton")]
        [SerializeField] private Button _onlineButton;

        /// <summary>
        /// デッキ編成を開くボタン
        /// </summary>
        [SerializeField] private Button _deckEditButton;

        /// <summary>
        /// 終了確認を開くボタン
        /// </summary>
        [SerializeField] private Button _quitButton;

        /// <summary>
        /// 終了確認パネル
        /// </summary>
        [SerializeField] private GameObject _quitConfirmation;

        /// <summary>
        /// 終了を確定するボタン
        /// </summary>
        [SerializeField] private Button _confirmQuitButton;

        /// <summary>
        /// 終了を取り消すボタン
        /// </summary>
        [SerializeField] private Button _cancelQuitButton;

        /// <summary>
        /// 終了確認内の選択補助
        /// </summary>
        [SerializeField] private UiSelectionController _quitSelection;

        /// <summary>
        /// タイトルメニューの選択補助
        /// </summary>
        private UiSelectionController _menuSelection;

        /// <summary>
        /// Presenterから指定された入力受付状態
        /// </summary>
        private bool _isInputEnabled;

        /// <summary>
        /// 終了確認を表示しているか
        /// </summary>
        private bool _isConfirmingQuit;

        /// <summary>
        /// CPU対戦メニューを開く通知
        /// </summary>
        public event UnityAction CpuRequested;

        /// <summary>
        /// オンライン対戦メニューを開く通知
        /// </summary>
        public event UnityAction OnlineRequested;

        /// <summary>
        /// デッキ編成を開く通知
        /// </summary>
        public event UnityAction DeckEditRequested;

        /// <summary>
        /// 終了確認で終了が選ばれた通知
        /// </summary>
        public event UnityAction QuitRequested;

        /// <summary>
        /// タイトルメニューの選択補助を取得
        /// </summary>
        private void Awake()
        {
            _menuSelection = GetComponent<UiSelectionController>();
        }

        /// <summary>
        /// クリック通知を登録し、確認パネルを閉じる
        /// </summary>
        private void OnEnable()
        {
            if (!HasRequiredReferences())
            {
                Debug.LogError("TitleViewのボタン・終了確認・選択補助を設定してください。", this);
                return;
            }

            _cpuButton.onClick.AddListener(HandleCpuClicked);
            _onlineButton.onClick.AddListener(HandleOnlineClicked);
            _deckEditButton.onClick.AddListener(HandleDeckEditClicked);
            _quitButton.onClick.AddListener(HandleQuitClicked);
            _confirmQuitButton.onClick.AddListener(HandleConfirmQuitClicked);
            _cancelQuitButton.onClick.AddListener(HandleCancelQuitClicked);
            SetQuitConfirmationVisible(false);
        }

        /// <summary>
        /// クリック通知を解除し、終了確認を閉じる
        /// </summary>
        private void OnDisable()
        {
            if (_cpuButton != null)
            {
                _cpuButton.onClick.RemoveListener(HandleCpuClicked);
            }

            if (_onlineButton != null)
            {
                _onlineButton.onClick.RemoveListener(HandleOnlineClicked);
            }

            if (_deckEditButton != null)
            {
                _deckEditButton.onClick.RemoveListener(HandleDeckEditClicked);
            }

            if (_quitButton != null)
            {
                _quitButton.onClick.RemoveListener(HandleQuitClicked);
            }

            if (_confirmQuitButton != null)
            {
                _confirmQuitButton.onClick.RemoveListener(HandleConfirmQuitClicked);
            }

            if (_cancelQuitButton != null)
            {
                _cancelQuitButton.onClick.RemoveListener(HandleCancelQuitClicked);
            }

            SetQuitConfirmationVisible(false);
        }

        /// <summary>
        /// 必要な参照がそろっているか調べる
        /// </summary>
        private bool HasRequiredReferences()
        {
            return _cpuButton != null
                && _onlineButton != null
                && _deckEditButton != null
                && _quitButton != null
                && _quitConfirmation != null
                && _confirmQuitButton != null
                && _cancelQuitButton != null
                && _menuSelection != null
                && _quitSelection != null;
        }

        /// <summary>
        /// 入力受付を更新し、受付終了時は確認パネルも閉じる
        /// </summary>
        /// <param name="enabled">入力を受け付ける場合はtrue</param>
        public void SetInputEnabled(bool enabled)
        {
            _isInputEnabled = enabled;

            if (!enabled)
            {
                SetQuitConfirmationVisible(false);
                return;
            }

            RefreshButtons();
        }

        /// <summary>
        /// メニューと終了確認の入力受付を反映
        /// </summary>
        private void RefreshButtons()
        {
            bool menuEnabled = _isInputEnabled && !_isConfirmingQuit;
            bool confirmationEnabled = _isInputEnabled && _isConfirmingQuit;

            if (_cpuButton != null)
            {
                _cpuButton.interactable = menuEnabled;
            }

            if (_onlineButton != null)
            {
                _onlineButton.interactable = menuEnabled;
            }

            if (_deckEditButton != null)
            {
                _deckEditButton.interactable = menuEnabled;
            }

            if (_quitButton != null)
            {
                _quitButton.interactable = menuEnabled;
            }

            if (_confirmQuitButton != null)
            {
                _confirmQuitButton.interactable = confirmationEnabled;
            }

            if (_cancelQuitButton != null)
            {
                _cancelQuitButton.interactable = confirmationEnabled;
            }
        }

        /// <summary>
        /// 終了確認の表示と選択補助を切り替える
        /// </summary>
        /// <param name="visible">終了確認を表示する場合はtrue</param>
        private void SetQuitConfirmationVisible(bool visible)
        {
            bool wasConfirming = _isConfirmingQuit;
            _isConfirmingQuit = visible;

            if (_quitConfirmation != null)
            {
                _quitConfirmation.SetActive(visible);
            }

            if (_menuSelection != null)
            {
                _menuSelection.enabled = !visible;
            }

            if (_quitSelection != null)
            {
                _quitSelection.enabled = visible;
            }

            RefreshButtons();

            if (!isActiveAndEnabled || !_isInputEnabled)
            {
                return;
            }

            // 確認を開いた直後の連打で終了しないよう、取消を選択する。
            if (visible && _cancelQuitButton != null)
            {
                _cancelQuitButton.Select();
            }
            else if (wasConfirming && _quitButton != null)
            {
                _quitButton.Select();
            }
        }

        /// <summary>
        /// 指定したボタンの操作を受け付けられるか調べる
        /// </summary>
        /// <param name="button">操作されたボタン</param>
        /// <param name="confirmation">終了確認内の操作の場合はtrue</param>
        private bool CanHandle(Button button, bool confirmation)
        {
            return isActiveAndEnabled
                && _isInputEnabled
                && _isConfirmingQuit == confirmation
                && button != null
                && button.IsInteractable();
        }

        /// <summary>
        /// CPU対戦メニューを開く操作を通知
        /// </summary>
        private void HandleCpuClicked()
        {
            if (CanHandle(_cpuButton, false))
            {
                CpuRequested?.Invoke();
            }
        }

        /// <summary>
        /// オンライン対戦メニューを開く操作を通知
        /// </summary>
        private void HandleOnlineClicked()
        {
            if (CanHandle(_onlineButton, false))
            {
                OnlineRequested?.Invoke();
            }
        }

        /// <summary>
        /// デッキ編成を開く操作を通知
        /// </summary>
        private void HandleDeckEditClicked()
        {
            if (CanHandle(_deckEditButton, false))
            {
                DeckEditRequested?.Invoke();
            }
        }

        /// <summary>
        /// 終了確認を開く
        /// </summary>
        private void HandleQuitClicked()
        {
            if (CanHandle(_quitButton, false))
            {
                SetQuitConfirmationVisible(true);
            }
        }

        /// <summary>
        /// 確認済みの終了操作を通知
        /// </summary>
        private void HandleConfirmQuitClicked()
        {
            if (CanHandle(_confirmQuitButton, true))
            {
                QuitRequested?.Invoke();
            }
        }

        /// <summary>
        /// 終了を取り消してタイトルメニューへ戻る
        /// </summary>
        private void HandleCancelQuitClicked()
        {
            if (CanHandle(_cancelQuitButton, true))
            {
                SetQuitConfirmationVisible(false);
            }
        }

        /// <summary>
        /// パッド・キーボードの取消で終了確認を閉じる
        /// </summary>
        /// <param name="eventData">取消入力のイベント情報</param>
        public void OnCancel(BaseEventData eventData)
        {
            if (eventData == null || eventData.used)
            {
                return;
            }

            if (!CanHandle(_cancelQuitButton, true))
            {
                return;
            }

            SetQuitConfirmationVisible(false);
            eventData.Use();
        }
    }
}
