using System.Collections.Generic;
using TF.MasterData;
using TF.UI.Common;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;

namespace TF.UI.CpuMenu
{
    /// <summary>
    /// プリセット一覧とデッキ内容の表示・操作受付
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CpuDeckSelectView : MonoBehaviour, ICancelHandler
    {
        /// <summary>
        /// 一覧に生成する項目のPrefab
        /// </summary>
        [SerializeField] private DeckPresetItemView _itemPrefab;

        /// <summary>
        /// 項目を配置する一覧の親
        /// </summary>
        [SerializeField] private RectTransform _listContent;

        /// <summary>
        /// プリセット一覧のスクロール
        /// </summary>
        [SerializeField] private UnityEngine.UI.ScrollRect _presetScroll;

        /// <summary>
        /// 一覧と操作ボタンの選択補助
        /// </summary>
        [SerializeField] private UiSelectionController _selection;

        /// <summary>
        /// 選んだデッキで戦闘を始めるボタン
        /// </summary>
        [SerializeField] private UiButton _startButton;

        /// <summary>
        /// CPUメニューへ戻るボタン
        /// </summary>
        [SerializeField] private UiButton _backButton;

        /// <summary>
        /// 選択中のプリセット名
        /// </summary>
        [SerializeField] private TextMeshProUGUI _selectedName;

        /// <summary>
        /// デッキに含まれるカードの一覧
        /// </summary>
        [SerializeField] private TextMeshProUGUI _deckDetails;

        /// <summary>
        /// 開始状況や失敗理由の案内
        /// </summary>
        [SerializeField] private TextMeshProUGUI _message;

        /// <summary>
        /// 生成済みのプリセット項目
        /// </summary>
        private readonly List<DeckPresetItemView> _items = new List<DeckPresetItemView>();

        /// <summary>
        /// 項目に対応するプリセットID
        /// </summary>
        private readonly List<ulong> _presetIds = new List<ulong>();

        /// <summary>
        /// 画面全体の入力受付状態
        /// </summary>
        private bool _isInputEnabled;

        /// <summary>
        /// 選択中のデッキで開始できるか
        /// </summary>
        private bool _isStartAvailable;

        /// <summary>
        /// プリセットが選ばれた通知
        /// </summary>
        public event UnityAction<ulong> PresetSelected;

        /// <summary>
        /// 選んだプリセットでの開始要求
        /// </summary>
        public event UnityAction StartRequested;

        /// <summary>
        /// CPUメニューへ戻る要求
        /// </summary>
        public event UnityAction BackRequested;

        /// <summary>
        /// 操作ボタンの通知を登録
        /// </summary>
        private void OnEnable()
        {
            _startButton.onClick.AddListener(HandleStartClicked);
            _backButton.onClick.AddListener(HandleBackClicked);
            RefreshInput();
        }

        /// <summary>
        /// 操作ボタンの通知を解除
        /// </summary>
        private void OnDisable()
        {
            if (_startButton != null)
            {
                _startButton.onClick.RemoveListener(HandleStartClicked);
            }

            if (_backButton != null)
            {
                _backButton.onClick.RemoveListener(HandleBackClicked);
            }
        }

        /// <summary>
        /// 一覧項目の購読を解除
        /// </summary>
        private void OnDestroy()
        {
            foreach (DeckPresetItemView item in _items)
            {
                if (item != null)
                {
                    item.Selected -= HandlePresetSelected;
                }
            }
        }

        /// <summary>
        /// マスターのプリセットから一覧を作り直す
        /// </summary>
        /// <param name="presets">表示するプリセット一覧</param>
        public void RenderPresets(IReadOnlyList<DeckPresetDataRecord> presets)
        {
            foreach (DeckPresetItemView item in _items)
            {
                item.Selected -= HandlePresetSelected;
                item.gameObject.SetActive(false);
                Destroy(item.gameObject);
            }

            _items.Clear();
            _presetIds.Clear();
            var selectables = new List<UnityEngine.UI.Selectable>();

            foreach (DeckPresetDataRecord preset in presets)
            {
                DeckPresetItemView item = Instantiate(_itemPrefab, _listContent);
                item.Configure(preset.Id, preset.Name);
                item.Selected += HandlePresetSelected;
                item.SetInputEnabled(_isInputEnabled);
                _items.Add(item);
                _presetIds.Add(preset.Id);
                selectables.Add(item.Button);
            }

            selectables.Add(_startButton);
            selectables.Add(_backButton);
            _selection.SetSelectables(selectables);
            Canvas.ForceUpdateCanvases();
            _presetScroll.verticalNormalizedPosition = 1f;
        }

        /// <summary>
        /// 選んだデッキの名前と内容を表示
        /// </summary>
        /// <param name="presetName">選択中のプリセット名</param>
        /// <param name="details">カード一覧の表示文</param>
        public void RenderDetails(string presetName, string details)
        {
            _selectedName.SetText(presetName ?? string.Empty);
            _deckDetails.SetText(details ?? string.Empty);
        }

        /// <summary>
        /// 案内文を表示
        /// </summary>
        /// <param name="message">表示する案内文</param>
        public void SetMessage(string message)
        {
            _message.SetText(message ?? string.Empty);
        }

        /// <summary>
        /// 選択中のデッキで開始できるか設定
        /// </summary>
        /// <param name="available">開始できる場合はtrue</param>
        public void SetStartAvailable(bool available)
        {
            _isStartAvailable = available;
            RefreshInput();
        }

        /// <summary>
        /// 画面全体の入力受付を設定
        /// </summary>
        /// <param name="enabled">操作を受け付ける場合はtrue</param>
        public void SetInputEnabled(bool enabled)
        {
            _isInputEnabled = enabled;
            RefreshInput();
        }

        /// <summary>
        /// 一覧と開始・戻るボタンの入力受付を反映
        /// </summary>
        private void RefreshInput()
        {
            foreach (DeckPresetItemView item in _items)
            {
                item.SetInputEnabled(_isInputEnabled);
            }

            if (_startButton != null)
            {
                _startButton.interactable = _isInputEnabled && _isStartAvailable;
            }

            if (_backButton != null)
            {
                _backButton.interactable = _isInputEnabled;
            }
        }

        /// <summary>
        /// 指定したプリセットへフォーカスを合わせる
        /// </summary>
        /// <param name="presetId">選択するプリセットID</param>
        public void FocusPreset(ulong presetId)
        {
            if (!isActiveAndEnabled || !_isInputEnabled)
            {
                return;
            }

            int index = _presetIds.IndexOf(presetId);
            if (index >= 0)
            {
                _items[index].Button.Select();
                EnsureVisible(index);
            }
        }

        /// <summary>
        /// 選択中の項目を一覧の表示範囲へ入れる
        /// </summary>
        /// <param name="index">表示する項目の位置</param>
        private void EnsureVisible(int index)
        {
            Canvas.ForceUpdateCanvases();
            RectTransform viewport = _presetScroll.viewport;
            Bounds bounds = RectTransformUtility.CalculateRelativeRectTransformBounds(
                viewport, _items[index].transform);
            Vector2 position = _listContent.anchoredPosition;

            if (bounds.max.y > viewport.rect.yMax)
            {
                position.y -= bounds.max.y - viewport.rect.yMax;
            }
            else if (bounds.min.y < viewport.rect.yMin)
            {
                position.y += viewport.rect.yMin - bounds.min.y;
            }

            float maximum = Mathf.Max(0f, _listContent.rect.height - viewport.rect.height);
            position.y = Mathf.Clamp(position.y, 0f, maximum);
            _listContent.anchoredPosition = position;
        }

        /// <summary>
        /// 項目の選択を通知
        /// </summary>
        /// <param name="presetId">選ばれたプリセットID</param>
        private void HandlePresetSelected(ulong presetId)
        {
            if (isActiveAndEnabled && _isInputEnabled)
            {
                int index = _presetIds.IndexOf(presetId);
                if (index >= 0)
                {
                    EnsureVisible(index);
                    PresetSelected?.Invoke(presetId);
                }
            }
        }

        /// <summary>
        /// 開始操作を通知
        /// </summary>
        private void HandleStartClicked()
        {
            if (isActiveAndEnabled && _isInputEnabled && _isStartAvailable)
            {
                StartRequested?.Invoke();
            }
        }

        /// <summary>
        /// 戻る操作を通知
        /// </summary>
        private void HandleBackClicked()
        {
            if (isActiveAndEnabled && _isInputEnabled)
            {
                BackRequested?.Invoke();
            }
        }

        /// <summary>
        /// 取消入力をCPUメニューへ戻る操作につなぐ
        /// </summary>
        /// <param name="eventData">取消入力のイベント情報</param>
        public void OnCancel(BaseEventData eventData)
        {
            if (eventData == null || eventData.used || !isActiveAndEnabled || !_isInputEnabled)
            {
                return;
            }

            eventData.Use();
            BackRequested?.Invoke();
        }
    }
}
