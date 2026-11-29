using System.Collections.Generic;
using TF.UI.Common;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;

namespace TF.UI.Campaign
{
    /// <summary>
    /// 連戦の進捗・報酬・クリア・終了確認を表示
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CpuCampaignView : MonoBehaviour, ICancelHandler
    {
        /// <summary>
        /// 報酬と交換先に使う共通項目
        /// </summary>
        [SerializeField] private CampaignChoiceItemView _itemPrefab;

        /// <summary>
        /// 報酬候補のスクロール
        /// </summary>
        [SerializeField] private UnityEngine.UI.ScrollRect _rewardScroll;

        /// <summary>
        /// 交換前デッキのスクロール
        /// </summary>
        [SerializeField] private UnityEngine.UI.ScrollRect _deckScroll;

        /// <summary>
        /// 報酬画面の選択補助
        /// </summary>
        [SerializeField] private UiSelectionController _rewardSelection;

        /// <summary>
        /// 交換して進むボタン
        /// </summary>
        [SerializeField] private UiButton _exchangeButton;

        /// <summary>
        /// 交換を見送るボタン
        /// </summary>
        [SerializeField] private UiButton _skipButton;

        /// <summary>
        /// 次へ進むボタンの表示文
        /// </summary>
        [SerializeField] private TextMeshProUGUI _exchangeLabel;

        /// <summary>
        /// 報酬画面の進捗表示
        /// </summary>
        [SerializeField] private TextMeshProUGUI _rewardHeading;

        /// <summary>
        /// 選択内容と失敗理由の表示
        /// </summary>
        [SerializeField] private TextMeshProUGUI _rewardMessage;

        /// <summary>
        /// クリア画面の案内
        /// </summary>
        [SerializeField] private TextMeshProUGUI _clearSummary;

        /// <summary>
        /// クリア後にタイトルへ戻るボタン
        /// </summary>
        [SerializeField] private UiButton _clearReturnButton;

        /// <summary>
        /// 戦闘画面の何戦目かの表示
        /// </summary>
        [SerializeField] private TextMeshProUGUI _battleProgress;

        /// <summary>
        /// 戦闘中と報酬画面のリタイアボタン
        /// </summary>
        [SerializeField] private UiButton[] _retireButtons;

        /// <summary>
        /// リタイア確認の表示ルート
        /// </summary>
        [SerializeField] private GameObject _retireConfirmation;

        /// <summary>
        /// リタイアを確定するボタン
        /// </summary>
        [SerializeField] private UiButton _confirmRetireButton;

        /// <summary>
        /// リタイアを取り消すボタン
        /// </summary>
        [SerializeField] private UiButton _cancelRetireButton;

        /// <summary>
        /// 確認パネル内の選択補助
        /// </summary>
        [SerializeField] private UiSelectionController _confirmationSelection;

        /// <summary>
        /// 確認中に止める背面画面の選択補助
        /// </summary>
        [SerializeField] private UiSelectionController[] _blockedSelections;

        /// <summary>
        /// 戦闘・報酬画面の保存して終了するボタン
        /// </summary>
        [SerializeField] private UiButton[] _saveButtons = new UiButton[0];

        /// <summary>
        /// 保存に失敗した理由の案内
        /// </summary>
        [SerializeField] private TextMeshProUGUI _saveStatusText;

        /// <summary>
        /// 現在の区切りで保存できるか
        /// </summary>
        private bool _saveAvailable;

        /// <summary>
        /// 保存してタイトルへ戻る要求
        /// </summary>
        public event UnityAction SaveRequested;

        /// <summary>
        /// 演出・CPU行動中以外で保存を受け付ける
        /// </summary>
        /// <param name="available">現在の状態を保存できる場合はtrue</param>
        public void SetSaveAvailable(bool available)
        {
            _saveAvailable = available;
            RefreshInput();
        }

        /// <summary>
        /// 保存失敗の案内を表示し、空文字なら非表示にする
        /// </summary>
        /// <param name="message">画面へ表示する案内</param>
        public void ShowSaveMessage(string message)
        {
            if (_saveStatusText != null)
            {
                _saveStatusText.SetText(message ?? string.Empty);
                _saveStatusText.gameObject.SetActive(!string.IsNullOrEmpty(message));
            }
        }

        /// <summary>
        /// 保存できる区切りだけ保存して終了する要求を通知
        /// </summary>
        private void HandleSave()
        {
            if (_saveAvailable && _retireInput && !_isConfirming)
            {
                SaveRequested?.Invoke();
            }
        }

        /// <summary>
        /// 生成済みの報酬項目
        /// </summary>
        private readonly List<CampaignChoiceItemView> _rewardItems = new List<CampaignChoiceItemView>();

        /// <summary>
        /// 生成済みの交換先項目
        /// </summary>
        private readonly List<CampaignChoiceItemView> _deckItems = new List<CampaignChoiceItemView>();

        /// <summary>
        /// 報酬画面の操作受付
        /// </summary>
        private bool _rewardInput;

        /// <summary>
        /// クリア画面の操作受付
        /// </summary>
        private bool _clearInput;

        /// <summary>
        /// リタイア操作の受付
        /// </summary>
        private bool _retireInput;

        /// <summary>
        /// 選択した交換が可能か
        /// </summary>
        private bool _canExchange;

        /// <summary>
        /// 報酬を確定済みで次戦の再試行だけ行うか
        /// </summary>
        private bool _isCommitted;

        /// <summary>
        /// リタイア確認を表示しているか
        /// </summary>
        private bool _isConfirming;

        /// <summary>
        /// 確認前の選択補助の有効状態
        /// </summary>
        private bool[] _previousSelectionStates;

        /// <summary>
        /// 報酬候補の選択通知
        /// </summary>
        public event UnityAction<int> RewardSelected;

        /// <summary>
        /// 交換するデッキ位置の選択通知
        /// </summary>
        public event UnityAction<int> ReplacementSelected;

        /// <summary>
        /// 交換または確定済み次戦の開始要求
        /// </summary>
        public event UnityAction ExchangeRequested;

        /// <summary>
        /// 報酬を見送る要求
        /// </summary>
        public event UnityAction SkipRequested;

        /// <summary>
        /// クリア後にタイトルへ戻る要求
        /// </summary>
        public event UnityAction ClearReturnRequested;

        /// <summary>
        /// 確認済みの連戦終了要求
        /// </summary>
        public event UnityAction RetireRequested;

        /// <summary>
        /// 終了確認の開閉通知
        /// </summary>
        public event UnityAction<bool> RetirePromptChanged;

        /// <summary>
        /// 操作通知を登録
        /// </summary>
        private void OnEnable()
        {
            foreach (UiButton button in _saveButtons)
            {
                if (button != null)
                {
                    button.onClick.AddListener(HandleSave);
                }
            }
            _exchangeButton.onClick.AddListener(HandleExchange);
            _skipButton.onClick.AddListener(HandleSkip);
            _clearReturnButton.onClick.AddListener(HandleClearReturn);
            _confirmRetireButton.onClick.AddListener(HandleConfirmRetire);
            _cancelRetireButton.onClick.AddListener(HandleCancelRetire);
            foreach (UiButton button in _retireButtons)
            {
                button.onClick.AddListener(HandleOpenRetire);
            }

            RefreshInput();
        }

        /// <summary>
        /// 操作通知を解除
        /// </summary>
        private void OnDisable()
        {
            foreach (UiButton button in _saveButtons)
            {
                if (button != null)
                {
                    button.onClick.RemoveListener(HandleSave);
                }
            }
            if (_exchangeButton != null)
            {
                _exchangeButton.onClick.RemoveListener(HandleExchange);
            }
            if (_skipButton != null)
            {
                _skipButton.onClick.RemoveListener(HandleSkip);
            }
            if (_clearReturnButton != null)
            {
                _clearReturnButton.onClick.RemoveListener(HandleClearReturn);
            }
            if (_confirmRetireButton != null)
            {
                _confirmRetireButton.onClick.RemoveListener(HandleConfirmRetire);
            }
            if (_cancelRetireButton != null)
            {
                _cancelRetireButton.onClick.RemoveListener(HandleCancelRetire);
            }
            foreach (UiButton button in _retireButtons)
            {
                if (button != null)
                {
                    button.onClick.RemoveListener(HandleOpenRetire);
                }
            }

            SetRetirePrompt(false);
        }

        /// <summary>
        /// 項目の購読を解除して一覧を作り直す
        /// </summary>
        /// <param name="items">作り直す項目</param>
        /// <param name="scroll">項目を配置するスクロール</param>
        /// <param name="labels">表示する文字列</param>
        /// <param name="selected">項目が選ばれたときの通知</param>
        private void BuildItems(List<CampaignChoiceItemView> items, UnityEngine.UI.ScrollRect scroll,
            IReadOnlyList<string> labels, UnityAction<int> selected)
        {
            foreach (CampaignChoiceItemView item in items)
            {
                item.Selected -= selected;
                item.gameObject.SetActive(false);
                Destroy(item.gameObject);
            }

            items.Clear();
            for (int i = 0; i < labels.Count; i++)
            {
                CampaignChoiceItemView item = Instantiate(_itemPrefab, scroll.content);
                item.GetComponent<UnityEngine.UI.LayoutElement>().preferredHeight = scroll == _rewardScroll ? 124f : 60f;
                item.Configure(i, labels[i]);
                item.Selected += selected;
                items.Add(item);
            }

            scroll.verticalNormalizedPosition = 1f;
        }

        /// <summary>
        /// 報酬と交換先の一覧を表示
        /// </summary>
        /// <param name="heading">何戦目の報酬かの表示</param>
        /// <param name="rewards">報酬候補の表示文</param>
        /// <param name="deck">交換前の20枚の表示文</param>
        /// <param name="committed">交換を確定済みの場合はtrue</param>
        public void RenderReward(string heading, IReadOnlyList<string> rewards, IReadOnlyList<string> deck, bool committed)
        {
            _rewardHeading.SetText(heading);
            _isCommitted = committed;
            BuildItems(_rewardItems, _rewardScroll, rewards, HandleRewardSelected);
            BuildItems(_deckItems, _deckScroll, deck, HandleReplacementSelected);
            var choices = new List<UnityEngine.UI.Selectable>();
            foreach (CampaignChoiceItemView item in _rewardItems)
            {
                choices.Add(item.Button);
            }
            foreach (CampaignChoiceItemView item in _deckItems)
            {
                choices.Add(item.Button);
            }
            choices.Add(_exchangeButton);
            choices.Add(_skipButton);
            choices.Add(_retireButtons[1]);
            choices.Add(_saveButtons[1]);
            _rewardSelection.SetSelectables(choices);
            _exchangeLabel.SetText(committed ? "次の戦闘を再試行" : "交換して次へ");
            _skipButton.gameObject.SetActive(!committed);
            RefreshInput();
        }

        /// <summary>
        /// 選択内容と操作可能な交換かを表示
        /// </summary>
        /// <param name="message">選択内容または失敗理由</param>
        /// <param name="canExchange">交換して進める場合はtrue</param>
        public void SetRewardMessage(string message, bool canExchange)
        {
            _rewardMessage.SetText(message ?? string.Empty);
            _canExchange = canExchange;
            RefreshInput();
        }

        /// <summary>
        /// 戦闘中とクリア時の進捗を表示
        /// </summary>
        /// <param name="progress">戦闘中の進捗</param>
        /// <param name="clearSummary">クリア結果</param>
        public void RenderProgress(string progress, string clearSummary)
        {
            _battleProgress.SetText(progress ?? string.Empty);
            _clearSummary.SetText(clearSummary ?? string.Empty);
        }

        /// <summary>
        /// 各画面の操作受付を設定
        /// </summary>
        /// <param name="reward">報酬画面を操作できる場合はtrue</param>
        /// <param name="clear">クリア画面を操作できる場合はtrue</param>
        /// <param name="retire">連戦をリタイアできる場合はtrue</param>
        public void SetInputEnabled(bool reward, bool clear, bool retire)
        {
            _rewardInput = reward;
            _clearInput = clear;
            _retireInput = retire;
            if (!retire)
            {
                SetRetirePrompt(false);
            }
            RefreshInput();
        }

        /// <summary>
        /// 各ボタンと項目の操作受付を反映
        /// </summary>
        private void RefreshInput()
        {
            foreach (UiButton button in _saveButtons)
            {
                if (button != null)
                {
                    button.interactable = _saveAvailable && _retireInput && !_isConfirming;
                }
            }
            bool reward = _rewardInput && !_isConfirming;
            foreach (CampaignChoiceItemView item in _rewardItems)
            {
                if (item != null)
                {
                    item.SetInputEnabled(reward && !_isCommitted);
                }
            }
            foreach (CampaignChoiceItemView item in _deckItems)
            {
                if (item != null)
                {
                    item.SetInputEnabled(reward && !_isCommitted);
                }
            }
            if (_exchangeButton != null)
            {
                _exchangeButton.interactable = reward && (_canExchange || _isCommitted);
            }
            if (_skipButton != null)
            {
                _skipButton.interactable = reward && !_isCommitted;
            }
            if (_clearReturnButton != null)
            {
                _clearReturnButton.interactable = _clearInput;
            }
            foreach (UiButton button in _retireButtons)
            {
                if (button != null)
                {
                    button.interactable = _retireInput && !_isConfirming;
                }
            }
            if (_confirmRetireButton != null)
            {
                _confirmRetireButton.interactable = _retireInput && _isConfirming;
            }
            if (_cancelRetireButton != null)
            {
                _cancelRetireButton.interactable = _retireInput && _isConfirming;
            }
        }

        /// <summary>
        /// 選択項目をスクロール内へ入れる
        /// </summary>
        /// <param name="scroll">対象のスクロール</param>
        /// <param name="item">選択された項目</param>
        private void EnsureVisible(UnityEngine.UI.ScrollRect scroll, CampaignChoiceItemView item)
        {
            Canvas.ForceUpdateCanvases();
            Bounds bounds = RectTransformUtility.CalculateRelativeRectTransformBounds(scroll.viewport, item.transform);
            Vector2 position = scroll.content.anchoredPosition;
            if (bounds.max.y > scroll.viewport.rect.yMax)
            {
                position.y -= bounds.max.y - scroll.viewport.rect.yMax;
            }
            else if (bounds.min.y < scroll.viewport.rect.yMin)
            {
                position.y += scroll.viewport.rect.yMin - bounds.min.y;
            }
            position.y = Mathf.Clamp(position.y, 0, Mathf.Max(0, scroll.content.rect.height - scroll.viewport.rect.height));
            scroll.content.anchoredPosition = position;
        }

        /// <summary>
        /// 最初の報酬項目または再試行へフォーカスを合わせる
        /// </summary>
        public void FocusReward()
        {
            if (!_rewardInput || _isConfirming)
            {
                return;
            }
            if (_isCommitted || _rewardItems.Count == 0)
            {
                _exchangeButton.Select();
            }
            else
            {
                _rewardItems[0].Button.Select();
            }
        }

        /// <summary>
        /// 報酬候補の選択を通知
        /// </summary>
        /// <param name="index">報酬候補の位置</param>
        private void HandleRewardSelected(int index)
        {
            if (_rewardInput && !_isConfirming && !_isCommitted)
            {
                EnsureVisible(_rewardScroll, _rewardItems[index]);
                RewardSelected?.Invoke(index);
            }
        }

        /// <summary>
        /// 交換先の選択を通知
        /// </summary>
        /// <param name="index">交換するデッキ内位置</param>
        private void HandleReplacementSelected(int index)
        {
            if (_rewardInput && !_isConfirming && !_isCommitted)
            {
                EnsureVisible(_deckScroll, _deckItems[index]);
                ReplacementSelected?.Invoke(index);
            }
        }

        /// <summary>
        /// 交換または次戦の再試行を通知
        /// </summary>
        private void HandleExchange()
        {
            if (_rewardInput && !_isConfirming && (_canExchange || _isCommitted))
            {
                ExchangeRequested?.Invoke();
            }
        }

        /// <summary>
        /// 報酬の見送りを通知
        /// </summary>
        private void HandleSkip()
        {
            if (_rewardInput && !_isConfirming && !_isCommitted)
            {
                SkipRequested?.Invoke();
            }
        }

        /// <summary>
        /// クリア後のタイトルへ戻る操作を通知
        /// </summary>
        private void HandleClearReturn()
        {
            if (_clearInput)
            {
                ClearReturnRequested?.Invoke();
            }
        }

        /// <summary>
        /// リタイアの確認を開く
        /// </summary>
        private void HandleOpenRetire()
        {
            if (_retireInput && !_isConfirming)
            {
                SetRetirePrompt(true);
            }
        }

        /// <summary>
        /// リタイア確認を閉じる
        /// </summary>
        private void HandleCancelRetire()
        {
            if (_isConfirming)
            {
                SetRetirePrompt(false);
            }
        }

        /// <summary>
        /// 確認済みのリタイアを通知
        /// </summary>
        private void HandleConfirmRetire()
        {
            if (_retireInput && _isConfirming)
            {
                RetireRequested?.Invoke();
            }
        }

        /// <summary>
        /// 確認表示と背面画面の選択補助を切り替える
        /// </summary>
        /// <param name="visible">終了確認を表示する場合はtrue</param>
        private void SetRetirePrompt(bool visible)
        {
            if (_isConfirming == visible)
            {
                return;
            }
            _isConfirming = visible;
            if (visible)
            {
                _previousSelectionStates = new bool[_blockedSelections.Length];
                for (int i = 0; i < _blockedSelections.Length; i++)
                {
                    _previousSelectionStates[i] = _blockedSelections[i].enabled;
                    _blockedSelections[i].enabled = false;
                }
            }
            else
            {
                for (int i = 0; i < _blockedSelections.Length; i++)
                {
                    if (_blockedSelections[i] != null)
                    {
                        _blockedSelections[i].enabled = _previousSelectionStates[i];
                    }
                }
            }

            if (_retireConfirmation != null)
            {
                _retireConfirmation.SetActive(visible);
            }
            if (_confirmationSelection != null)
            {
                _confirmationSelection.enabled = visible;
            }
            RefreshInput();
            RetirePromptChanged?.Invoke(visible);
            if (visible)
            {
                _cancelRetireButton.Select();
            }
        }

        /// <summary>
        /// 確認中の取消入力で確認パネルを閉じる
        /// </summary>
        /// <param name="eventData">取消入力のイベント情報</param>
        public void OnCancel(BaseEventData eventData)
        {
            if (eventData != null && !eventData.used && _isConfirming)
            {
                eventData.Use();
                SetRetirePrompt(false);
            }
        }
    }
}
