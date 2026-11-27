using System;
using System.Collections.Generic;
using System.Text;
using Cysharp.Threading.Tasks;
using TF.Battle.Decks;
using TF.GameFlow;
using TF.MasterData;

namespace TF.UI.CpuMenu
{
    /// <summary>
    /// マスターのプリセット選択を戦闘開始へ接続
    /// </summary>
    public sealed class CpuDeckSelectPresenter : IDisposable
    {
        /// <summary>
        /// 一覧とデッキ内容の表示・操作受付
        /// </summary>
        private readonly CpuDeckSelectView _view;

        /// <summary>
        /// ゲーム全体の進行管理
        /// </summary>
        private readonly GameFlowController _gameFlow;

        /// <summary>
        /// 読み込み済みのプリセットとカードの取得元
        /// </summary>
        private readonly MasterDataAccessor _master;

        /// <summary>
        /// 使用するデッキ構築ルールのID
        /// </summary>
        private readonly ulong _ruleId;

        /// <summary>
        /// 選んだプリセットで戦闘を開始する処理
        /// </summary>
        private readonly Func<ulong, UniTask<bool>> _startBattleAsync;

        /// <summary>
        /// 表示中のプリセット一覧
        /// </summary>
        private readonly List<DeckPresetDataRecord> _presets = new List<DeckPresetDataRecord>();

        /// <summary>
        /// 読み込み済みの構築条件の確認
        /// </summary>
        private DeckValidator _decks;

        /// <summary>
        /// 選択中のプリセットID
        /// </summary>
        private ulong _selectedPresetId;

        /// <summary>
        /// 選択中のデッキが開始条件を満たすか
        /// </summary>
        private bool _canStart;

        /// <summary>
        /// 戦闘開始処理を待っているか
        /// </summary>
        private bool _isStarting;

        /// <summary>
        /// 操作通知を購読しているか
        /// </summary>
        private bool _isInitialized;

        /// <summary>
        /// 破棄済みか
        /// </summary>
        private bool _isDisposed;

        /// <summary>
        /// 選択画面と戦闘開始に必要な処理を受け取る
        /// </summary>
        /// <param name="view">プリセット選択画面</param>
        /// <param name="gameFlow">ゲーム全体の進行管理</param>
        /// <param name="master">マスターの取得元</param>
        /// <param name="ruleId">デッキ構築ルールのID</param>
        /// <param name="startBattleAsync">プリセットIDを受け取る戦闘開始処理</param>
        public CpuDeckSelectPresenter(
            CpuDeckSelectView view,
            GameFlowController gameFlow,
            MasterDataAccessor master,
            ulong ruleId,
            Func<ulong, UniTask<bool>> startBattleAsync)
        {
            _view = view;
            _gameFlow = gameFlow;
            _master = master;
            _ruleId = ruleId;
            _startBattleAsync = startBattleAsync;
        }

        /// <summary>
        /// 操作と状態変更の購読を開始
        /// </summary>
        public bool TryInitialize()
        {
            if (_isDisposed || _view == null || _gameFlow == null ||
                _master == null || _startBattleAsync == null)
            {
                return false;
            }

            if (_isInitialized)
            {
                return true;
            }

            _view.PresetSelected += HandlePresetSelected;
            _view.StartRequested += HandleStartRequested;
            _view.BackRequested += HandleBackRequested;
            _gameFlow.StateChanged += HandleStateChanged;
            _isInitialized = true;
            HandleStateChanged(_gameFlow.CurrentState);
            return true;
        }

        /// <summary>
        /// 選択画面の操作を受け付けられるか調べる
        /// </summary>
        private bool CanHandle()
        {
            return !_isDisposed && _isInitialized && !_isStarting && _view != null
                && _gameFlow.CurrentState == GameState.CpuDeckSelect;
        }

        /// <summary>
        /// 状態変更に合わせて一覧と入力受付を更新
        /// </summary>
        /// <param name="state">変更後のゲーム状態</param>
        private void HandleStateChanged(GameState state)
        {
            if (_isDisposed || _view == null)
            {
                return;
            }

            if (state == GameState.CpuDeckSelect && !_isStarting)
            {
                LoadPresets();
            }

            RefreshInput();

            if (state == GameState.CpuDeckSelect && !_isStarting)
            {
                _view.FocusPreset(_selectedPresetId);
            }
        }

        /// <summary>
        /// マスターから一覧と構築条件を取得
        /// </summary>
        private void LoadPresets()
        {
            _view.SetInputEnabled(false);
            _presets.Clear();
            _canStart = false;
            _decks = null;
            _view.RenderDetails("プリセットを選んでください", string.Empty);

            if (!_master.IsInitialized ||
                !_master.TryGetById(_ruleId, out DeckRuleRecord rule))
            {
                _view.RenderPresets(_presets);
                _view.SetMessage("プリセットのマスターを読み込めませんでした。");
                return;
            }

            _decks = new DeckValidator(rule, FindCard);
            _presets.AddRange(_master.GetAll<DeckPresetDataRecord>());
            _presets.Sort(ComparePresets);
            _view.RenderPresets(_presets);

            if (_presets.Count == 0)
            {
                _selectedPresetId = 0;
                _view.SetMessage("選択できるプリセットがありません。");
                return;
            }

            bool found = false;
            foreach (DeckPresetDataRecord preset in _presets)
            {
                if (preset.Id == _selectedPresetId)
                {
                    found = true;
                    break;
                }
            }

            if (!found)
            {
                _selectedPresetId = _presets[0].Id;
            }

            UpdateSelection(_selectedPresetId);
        }

        /// <summary>
        /// プリセットをIDの昇順で比較
        /// </summary>
        /// <param name="first">比較元のプリセット</param>
        /// <param name="second">比較先のプリセット</param>
        private static int ComparePresets(DeckPresetDataRecord first, DeckPresetDataRecord second)
        {
            return first.Id.CompareTo(second.Id);
        }

        /// <summary>
        /// カードIDからマスターを取得
        /// </summary>
        /// <param name="cardId">取得するカードID</param>
        private CardMasterRecord FindCard(int cardId)
        {
            return _master.GetById<CardMasterRecord>((ulong)cardId);
        }

        /// <summary>
        /// 操作で選ばれたプリセットを表示
        /// </summary>
        /// <param name="presetId">選ばれたプリセットID</param>
        private void HandlePresetSelected(ulong presetId)
        {
            if (!CanHandle() || presetId == _selectedPresetId)
            {
                return;
            }

            UpdateSelection(presetId);
            RefreshInput();
        }

        /// <summary>
        /// デッキ内容を確認して表示を更新
        /// </summary>
        /// <param name="presetId">表示するプリセットID</param>
        private void UpdateSelection(ulong presetId)
        {
            _selectedPresetId = presetId;
            _canStart = false;

            if (!_master.TryGetById(presetId, out DeckPresetDataRecord preset) ||
                !preset.TryCreateCardIds(out int[] ids))
            {
                _view.RenderDetails("プリセットを読み込めません", string.Empty);
                _view.SetMessage("プリセットのカードIDを確認してください。");
                return;
            }

            if (!_decks.TryValidate(ids, out string error))
            {
                _view.RenderDetails(preset.Name, string.Empty);
                _view.SetMessage(error);
                return;
            }

            _canStart = true;
            _view.RenderDetails(preset.Name, BuildDetails(ids));
            _view.SetMessage(string.Empty);
        }

        /// <summary>
        /// 同じカードをまとめたデッキ内容の表示文を作る
        /// </summary>
        /// <param name="ids">プリセットのカードID一覧</param>
        private string BuildDetails(IReadOnlyList<int> ids)
        {
            var counts = new SortedDictionary<int, int>();
            foreach (int id in ids)
            {
                counts.TryGetValue(id, out int count);
                counts[id] = count + 1;
            }

            var text = new StringBuilder();
            text.AppendLine($"合計 {ids.Count}枚");
            foreach (KeyValuePair<int, int> entry in counts)
            {
                CardMasterRecord card = FindCard(entry.Key);
                text.AppendLine($"{card.Name} ×{entry.Value}　［{card.Rarity}／コスト{card.Cost}］");
            }

            return text.ToString();
        }

        /// <summary>
        /// 選んだデッキでの開始を要求
        /// </summary>
        private void HandleStartRequested()
        {
            if (!CanHandle() || !_canStart)
            {
                return;
            }

            _isStarting = true;
            RefreshInput();
            _view.SetMessage("戦闘の準備をしています...");
            StartBattleAsync().Forget();
        }

        /// <summary>
        /// 戦闘開始を待ち、失敗時は選択画面の操作を戻す
        /// </summary>
        private async UniTaskVoid StartBattleAsync()
        {
            bool started = await _startBattleAsync(_selectedPresetId);
            _isStarting = false;

            if (_isDisposed || _view == null)
            {
                return;
            }

            RefreshInput();
            if (!started && _gameFlow.CurrentState == GameState.CpuDeckSelect)
            {
                _view.SetMessage("戦闘を開始できませんでした。もう一度開始してください。");
                _view.FocusPreset(_selectedPresetId);
            }
        }

        /// <summary>
        /// CPUメニューへ戻る
        /// </summary>
        private void HandleBackRequested()
        {
            if (CanHandle())
            {
                _gameFlow.TryBackFromMenu();
            }
        }

        /// <summary>
        /// 開始条件と表示状態を入力受付へ反映
        /// </summary>
        private void RefreshInput()
        {
            _view.SetStartAvailable(_canStart);
            _view.SetInputEnabled(!_isStarting && _gameFlow.CurrentState == GameState.CpuDeckSelect);
        }

        /// <summary>
        /// 操作と状態変更の購読を解除
        /// </summary>
        public void Dispose()
        {
            if (_isDisposed)
            {
                return;
            }

            _isDisposed = true;
            if (!_isInitialized)
            {
                return;
            }

            _gameFlow.StateChanged -= HandleStateChanged;
            if (_view != null)
            {
                _view.PresetSelected -= HandlePresetSelected;
                _view.StartRequested -= HandleStartRequested;
                _view.BackRequested -= HandleBackRequested;
                _view.SetInputEnabled(false);
            }

            _isInitialized = false;
        }
    }
}
