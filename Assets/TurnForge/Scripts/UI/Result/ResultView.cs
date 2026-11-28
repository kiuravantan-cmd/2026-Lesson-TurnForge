using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;

namespace TF.UI.Result
{
    /// <summary>
    /// 戦闘結果の表示と、結果画面の操作通知を担当
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ResultView : MonoBehaviour, ICancelHandler
    {
        /// <summary>
        /// 勝敗を表示するテキスト
        /// </summary>
        [SerializeField] private TextMeshProUGUI _resultText;

        /// <summary>
        /// 決着したターン番号を表示するテキスト
        /// </summary>
        [SerializeField] private TextMeshProUGUI _turnText;

        /// <summary>
        /// 次へ進む操作を指示するボタン
        /// </summary>
        [SerializeField] private UnityEngine.UI.Button _retryButton;

        /// <summary>
        /// タイトルへ戻るボタン
        /// </summary>
        [SerializeField] private UnityEngine.UI.Button _returnToTitleButton;

        /// <summary>
        /// Presenterから指定された入力受付状態
        /// </summary>
        private bool _isInputEnabled;

        /// <summary>
        /// 次へ進む操作が指示されたときに通知
        /// </summary>
        public event UnityAction ContinueRequested;

        /// <summary>
        /// タイトルへ戻る操作が指示されたときに通知
        /// </summary>
        public event UnityAction ReturnToTitleRequested;

        /// <summary>
        /// ボタンの操作通知を登録し、入力受付状態を更新
        /// </summary>
        private void OnEnable()
        {
            if (_retryButton != null)
            {
                _retryButton.onClick.AddListener(HandleContinueClicked);
            }
            else
            {
                Debug.LogError("次へ進む操作ボタンが設定されていません。", this);
            }

            if (_returnToTitleButton != null)
            {
                _returnToTitleButton.onClick.AddListener(HandleReturnToTitleClicked);
            }
            else
            {
                Debug.LogError("タイトルへ戻るボタンが設定されていません。", this);
            }

            SetInputEnabled(_isInputEnabled);
        }

        /// <summary>
        /// ボタンの操作通知を解除
        /// </summary>
        private void OnDisable()
        {
            if (_retryButton != null)
            {
                _retryButton.onClick.RemoveListener(HandleContinueClicked);
            }

            if (_returnToTitleButton != null)
            {
                _returnToTitleButton.onClick.RemoveListener(HandleReturnToTitleClicked);
            }
        }

        /// <summary>
        /// 勝敗のメッセージと決着したターン番号を表示
        /// </summary>
        /// <param name="resultMessage">勝利・敗北などの表示文</param>
        /// <param name="turnNumber">決着したターン番号</param>
        public void Render(string resultMessage, int turnNumber)
        {
            if (_resultText != null)
            {
                _resultText.SetText(resultMessage ?? string.Empty);
            }

            if (_turnText != null)
            {
                _turnText.SetText($"決着ターン：{turnNumber}");
            }
        }

        /// <summary>
        /// 勝利時の次画面と、敗北・引き分け時のタイトル操作を切り替える
        /// </summary>
        /// <param name="label">次へ進むボタンの表示文</param>
        /// <param name="visible">次へ進める場合はtrue</param>
        public void SetContinueAction(string label, bool visible)
        {
            _retryButton.GetComponentInChildren<TextMeshProUGUI>(true).SetText(label ?? string.Empty);
            _retryButton.gameObject.SetActive(visible);
            _returnToTitleButton.gameObject.SetActive(!visible);
        }

        /// <summary>
        /// タイトルへ戻れる結果画面で取消入力を受け付ける
        /// </summary>
        /// <param name="eventData">取消入力のイベント情報</param>
        public void OnCancel(BaseEventData eventData)
        {
            if (eventData == null || eventData.used || !_isInputEnabled ||
                !_returnToTitleButton.gameObject.activeInHierarchy)
            {
                return;
            }

            eventData.Use();
            ReturnToTitleRequested?.Invoke();
        }

        /// <summary>
        /// 次へ進む操作とタイトルへ戻る操作の受付を切り替える
        /// </summary>
        /// <param name="enabled">操作を受け付けるか</param>
        public void SetInputEnabled(bool enabled)
        {
            _isInputEnabled = enabled;

            if (_retryButton != null)
            {
                _retryButton.interactable = enabled;
            }

            if (_returnToTitleButton != null)
            {
                _returnToTitleButton.interactable = enabled;
            }
        }

        /// <summary>
        /// 操作可能な場合に次へ進む操作指示を通知
        /// </summary>
        private void HandleContinueClicked()
        {
            if (!isActiveAndEnabled || !_isInputEnabled ||
                _retryButton == null || !_retryButton.IsInteractable())
            {
                return;
            }

            ContinueRequested?.Invoke();
        }

        /// <summary>
        /// 操作可能な場合にタイトルへ戻る指示を通知
        /// </summary>
        private void HandleReturnToTitleClicked()
        {
            if (!isActiveAndEnabled || !_isInputEnabled ||
                _returnToTitleButton == null || !_returnToTitleButton.IsInteractable())
            {
                return;
            }

            ReturnToTitleRequested?.Invoke();
        }
    }
}
