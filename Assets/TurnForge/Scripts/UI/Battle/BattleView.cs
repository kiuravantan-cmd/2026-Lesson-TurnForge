using Cysharp.Threading.Tasks;
using System;
using System.Collections.Generic;
using System.Threading;
using TF.Battle.Commands;
using TF.Battle.Decks;
using TF.Battle.Models;
using TF.UI.Common;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace TF.UI.Battle
{
    /// <summary>
    /// 戦闘状態と手札を表示し、入力を通知する
    /// </summary>
    public sealed class BattleView : MonoBehaviour, ICancelHandler
    {
        /// <summary>
        /// 先攻の状態表示
        /// </summary>
        [SerializeField] private TextMeshProUGUI _firstStatus;

        /// <summary>
        /// 後攻の状態表示
        /// </summary>
        [SerializeField] private TextMeshProUGUI _secondStatus;

        /// <summary>
        /// ラウンドの手番の表示
        /// </summary>
        [SerializeField] private TextMeshProUGUI _turnText;

        /// <summary>
        /// 持ち越し指定の表示
        /// </summary>
        [SerializeField] private TextMeshProUGUI _selectionText;

        /// <summary>
        /// 行動結果の表示
        /// </summary>
        [SerializeField] private TextMeshProUGUI _resultText;

        /// <summary>
        /// カードを使用するボタン
        /// </summary>
        [SerializeField] private Button _confirmButton;

        /// <summary>
        /// 選択を取り消すボタン
        /// </summary>
        [SerializeField] private Button _cancelButton;

        /// <summary>
        /// 持ち越しを切り替えるボタン
        /// </summary>
        [SerializeField] private Button _keepButton;

        /// <summary>
        /// ターンを終了するボタン
        /// </summary>
        [SerializeField] private Button _endTurnButton;

        /// <summary>
        /// 戦闘画面から連戦を終了する選択項目
        /// </summary>
        [SerializeField] private Button _retireButton;

        /// <summary>
        /// 保存してタイトルへ戻る選択項目
        /// </summary>
        [SerializeField] private Button _saveAndExitButton;

        /// <summary>
        /// 手札の生成先
        /// </summary>
        [SerializeField] private Transform _handRoot;

        /// <summary>
        /// カード1枚のプレハブ
        /// </summary>
        [SerializeField] private BattleCardItemView _cardPrefab;

        /// <summary>
        /// 動的な手札を選択候補に登録する
        /// </summary>
        [SerializeField] private UiSelectionController _selectionController;

        /// <summary>
        /// 生成済みのカードを表示
        /// </summary>
        private readonly List<BattleCardItemView> _items = new List<BattleCardItemView>();

        /// <summary>
        /// 選択状態を受け付けるか
        /// </summary>
        private bool _isInput;

        /// <summary>
        /// 選択中のカードを使用できるか
        /// </summary>
        private bool _isPlay;

        /// <summary>
        /// 選択を取り消せるか
        /// </summary>
        private bool _isCancel;

        /// <summary>
        /// 持ち越しを指定できるか
        /// </summary>
        private bool _isKeep;

        public event Action<int, int> CardSelected;
        public event Action ConfirmRequested;
        public event Action CancelRequested;
        public event Action KeepRequested;
        public event Action EndTurnRequested;

        /// <summary>
        /// 表示時に操作を購読する
        /// </summary>
        private void OnEnable ()
        {
            _confirmButton.onClick.AddListener(Confirm);
            _cancelButton.onClick.AddListener(Cancel);
            _keepButton.onClick.AddListener(Keep);
            _endTurnButton.onClick.AddListener(EndTurn);

            _resultText.SetText(string.Empty);
            RefreshControls();
        }

        /// <summary>
        /// 非表示時に購読を解除する
        /// </summary>
        private void OnDisable()
        {
            _confirmButton.onClick.RemoveListener(Confirm);
            _cancelButton.onClick.RemoveListener(Cancel);
            _keepButton.onClick.RemoveListener(Keep);
            _endTurnButton.onClick.RemoveListener(EndTurn);
        }

        /// <summary>
        /// 状態と手札の表示を更新する
        /// </summary>
        public void Render(BattleState state, DeckValidator decks, BattleSide player, int? selected, int? keep)
        {
            _firstStatus.SetText(Format(state.FirstCombatant));
            _secondStatus.SetText(Format(state.SecondCombatant));

            // 決着するまでは、最終ラウンドでも現在の手番を表示する。
            _turnText.SetText(state.IsFinished
                ? "戦闘終了"
                : $"ラウンド {state.Round} / {state.ActionSide}の番"
                   + (state.IsFinalRound ? " / 最終ラウンド" : ""));

            CombatantState own = player == BattleSide.First
                ? state.FirstCombatant
                : state.SecondCombatant;

            // 手札が増えた場合も、全カードを表示領域に収める。
            var grid = _handRoot.GetComponent<GridLayoutGroup>();
            if (grid != null)
            {
                int rows = Mathf.Max(1, Mathf.CeilToInt(own.Hand.Count / 5f));
                float areaHeight = ((RectTransform)_handRoot).rect.height;
                float cellHeight = Mathf.Min(240f, (areaHeight - grid.spacing.y * (rows - 1)) / rows);
                grid.cellSize = new Vector2(grid.cellSize.x, cellHeight);
            }

            var controls = new List<Selectable>();

            for (int i = 0; i < own.Hand.Count; i++)
            {
                if (i == _items.Count)
                {
                    BattleCardItemView item = Instantiate(_cardPrefab, _handRoot);

                    item.Initialize(SelectedCard);
                    _items.Add(item);
                }

                var card = decks.FindCard(own.Hand[i]);
                string marker = (selected == i ? "選択 " : string.Empty)
                              + (keep == i ? "持ち越し " : string.Empty);

                _items[i].Bind(i,
                               own.Hand[i],
                               $"{marker}{card.Name}\nコスト {card.Cost}\n{card.Description}");

                _items[i].gameObject.SetActive(true);
                controls.Add(_items[i].Button);
            }

            for (int i = own.Hand.Count; i < _items.Count; i++)
            {
                _items[i].gameObject.SetActive(false);
            }

            controls.AddRange(new[] { _confirmButton, _cancelButton, _keepButton, _endTurnButton });

            if (_retireButton != null)
            {
                controls.Add(_retireButton);
            }

            if (_saveAndExitButton != null)
            {
                controls.Add(_saveAndExitButton);
            }
            _selectionController.SetSelectables(controls);
            _selectionText.SetText(keep.HasValue ? "持ち越すカードを1枚指定中" : "持ち越しなし");

            RefreshControls();
        }

        /// <summary>
        /// 復元した手札へフォーカスを合わせる
        /// </summary>
        /// <param name="index">選択した手札位置。未選択は-1</param>
        public void FocusCard(int index)
        {
            if (index >= 0 && index < _items.Count)
            {
                _items[index].Button.Select();
            }
            else
            {
                _endTurnButton.Select();
            }
        }

        /// <summary>
        /// 戦闘操作全体の受付を切り替える
        /// </summary>
        public void SetInputEnabled(bool isEnabled)
        {
            _isInput = isEnabled;
            RefreshControls();
        }

        /// <summary>
        /// 各操作の使用条件を受け取る
        /// </summary>
        public void SetActionsEnabled(bool isPlay, bool isCancel, bool isKeep)
        {
            _isPlay = isPlay;
            _isCancel = isCancel;
            _isKeep = isKeep;
            RefreshControls();
        }

        /// <summary>
        /// 結果を表示し、2秒待つ
        /// </summary>
        public async UniTask PlayResultAsync(BattleResult result, string message, CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            _resultText.SetText(message);

            // TODO LESSON06-04: 演出の待機とキャンセルを追加する。
            // 第6回・2コマ目: 必要なDOTween・UniTaskで演出完了を待ち、終了時はtokenで中断する。
            // 演出の前に結果は確定済み。中断でHP・エネルギー・番を巻き戻さない。
            // 結果は確定済みのため、演出が中断されても戦闘状態を巻き戻さない。
            await UniTask.Delay(TimeSpan.FromSeconds(2), cancellationToken: token);
        }

        /// <summary>
        /// 受付と使用条件をボタンへ反映する
        /// </summary>
        private void RefreshControls()
        {
            foreach (BattleCardItemView item in _items)
            {
                // シーン終了時はカードが先に破棄されている場合がある。
                if (item != null && item.Button != null)
                {
                    item.Button.interactable = _isInput;
                }
            }

            if (_confirmButton != null)
            {
                _confirmButton.interactable = _isInput && _isPlay;
            }
            if (_cancelButton != null)
            {
                _cancelButton.interactable = _isInput && _isCancel;
            }
            if (_keepButton != null)
            {
                _keepButton.interactable = _isInput && _isKeep;
            }
            if (_endTurnButton != null)
            {
                _endTurnButton.interactable = _isInput;
            }
        }

        /// <summary>
        /// カード選択を共通の通知へ渡す
        /// </summary>
        private void SelectedCard(int index, int cardId)
        {
            if (_isInput)
            {
                CardSelected?.Invoke(index, cardId);
            }
        }

        /// <summary>
        /// カードの使用を指示する
        /// </summary>
        private void Confirm()
        {
            if (_isInput && _isPlay)
            {
                ConfirmRequested?.Invoke();
            }
        }

        /// <summary>
        /// 選択と持ち越しを取り消す
        /// </summary>
        private void Cancel()
        {
            if (_isInput && _isCancel)
            {
                CancelRequested?.Invoke();
            }
        }

        /// <summary>
        /// 持ち越しを切り替える
        /// </summary>
        private void Keep()
        {
            if (_isInput && _isKeep)
            {
                KeepRequested?.Invoke();
            }
        }

        /// <summary>
        /// 自分のターンを終える
        /// </summary>
        private void EndTurn()
        {
            if (_isInput)
            {
                EndTurnRequested?.Invoke();
            }
        }

        /// <summary>
        /// UiButtonから届く取消を受け取る
        /// </summary>
        public void OnCancel(BaseEventData eventData)
        {
            if (eventData == null || eventData.used || !_isInput || !_isCancel)
            {
                return;
            }

            eventData.Use();
            Cancel();
        }

        /// <summary>
        /// 対戦者の状態を表示分にする
        /// </summary>
        private static string Format(CombatantState fighter)
        {
            if (fighter == null)
            {
                return string.Empty;
            }

            return $"HP {fighter.Hp} / {fighter.MaxHp}"
                + $" / エネルギー {fighter.Energy}\n"
                + $"シールド {fighter.Shield}"
                + $" / 山札 {fighter.Deck.Count}"
                + $" / 手札 {fighter.Hand.Count}";
        }

        /// <summary>
        /// コマンドの表示名を取得
        /// </summary>
        private static string GetCommandName (BattleCommand command)
        {
            return command switch
            {
                BattleCommand.Attack => "攻撃",
                BattleCommand.Guard => "防御",
                BattleCommand.Charge => "チャージ",
                BattleCommand.Special => "必殺技",
                BattleCommand.Heal => "回復",
                _ => "不明"
            };
        }

        /// <summary>
        /// テキストが設定されている場合に表示を更新
        /// </summary>
        private static void SetText(TextMeshProUGUI target, string text)
        {
            if (target != null)
            {
                target.SetText(text);
            }
        }

        /// <summary>
        /// ボタンが設定されている場合に操作できるかどうかを更新
        /// </summary>
        private static void SetInteractable (Button button, bool interactable)
        {
            if (button != null)
            {
                button.interactable = interactable;
            }
        }

        /// <summary>
        /// 指定したボタンのクリック購読を切り替える
        /// </summary>
        private static void SetListener(Button button, UnityAction listener, bool subscribe)
        {
            if (button == null)
            {
                return;
            }

            if (subscribe)
            {

                button.onClick.AddListener(listener);
            }
            else
            {
                button.onClick.RemoveListener(listener);
            }
        }
    }
}
