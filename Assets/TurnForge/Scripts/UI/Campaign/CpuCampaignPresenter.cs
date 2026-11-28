using System;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using TF.Battle.Campaign;
using TF.GameFlow;
using TF.MasterData;
using UnityEngine;

namespace TF.UI.Campaign
{
    /// <summary>
    /// 連戦の進捗・報酬選択・クリア・リタイアを画面へ接続
    /// </summary>
    public sealed class CpuCampaignPresenter : IDisposable
    {
        /// <summary>
        /// 連戦の画面表示と操作通知
        /// </summary>
        private readonly CpuCampaignView _view;

        /// <summary>
        /// ゲーム全体の進行管理
        /// </summary>
        private readonly GameFlowController _gameFlow;

        /// <summary>
        /// カードの表示情報の取得元
        /// </summary>
        private readonly MasterDataAccessor _master;

        /// <summary>
        /// 現在の連戦の取得処理
        /// </summary>
        private readonly Func<CpuCampaign> _getCampaign;

        /// <summary>
        /// 報酬確定と次戦開始の処理
        /// </summary>
        private readonly Func<int?, int?, UniTask<bool>> _startNextAsync;

        /// <summary>
        /// 連戦を終了してタイトルへ戻る処理
        /// </summary>
        private readonly Action _endCampaign;

        /// <summary>
        /// 選択中の報酬候補の位置
        /// </summary>
        private int _rewardIndex = -1;

        /// <summary>
        /// 交換するデッキ内位置
        /// </summary>
        private int _replaceIndex = -1;

        /// <summary>
        /// 次戦の準備を待っているか
        /// </summary>
        private bool _isStarting;

        /// <summary>
        /// 購読を開始したか
        /// </summary>
        private bool _isInitialized;

        /// <summary>
        /// 破棄済みか
        /// </summary>
        private bool _isDisposed;

        /// <summary>
        /// 終了確認でゲームを停止しているか
        /// </summary>
        private bool _isPaused;

        /// <summary>
        /// 終了確認前の時間の進み方
        /// </summary>
        private float _previousTimeScale;

        /// <summary>
        /// 画面・連戦取得・次戦開始・終了処理を受け取る
        /// </summary>
        /// <param name="view">連戦画面の表示と操作受付</param>
        /// <param name="gameFlow">ゲーム全体の進行管理</param>
        /// <param name="master">カード情報の取得元</param>
        /// <param name="getCampaign">現在の連戦の取得処理</param>
        /// <param name="startNextAsync">報酬確定と次戦開始の処理</param>
        /// <param name="endCampaign">連戦を終了してタイトルへ戻る処理</param>
        public CpuCampaignPresenter(CpuCampaignView view, GameFlowController gameFlow,
            MasterDataAccessor master, Func<CpuCampaign> getCampaign,
            Func<int?, int?, UniTask<bool>> startNextAsync, Action endCampaign)
        {
            _view = view;
            _gameFlow = gameFlow;
            _master = master;
            _getCampaign = getCampaign;
            _startNextAsync = startNextAsync;
            _endCampaign = endCampaign;
        }

        /// <summary>
        /// 操作と状態変更の購読を開始
        /// </summary>
        public bool TryInitialize()
        {
            if (_isDisposed || _view == null || _gameFlow == null || _master == null ||
                _getCampaign == null || _startNextAsync == null || _endCampaign == null)
            {
                return false;
            }

            if (_isInitialized)
            {
                return true;
            }
            _view.RewardSelected += HandleRewardSelected;
            _view.ReplacementSelected += HandleReplacementSelected;
            _view.ExchangeRequested += HandleExchange;
            _view.SkipRequested += HandleSkip;
            _view.ClearReturnRequested += HandleEnd;
            _view.RetireRequested += HandleEnd;
            _view.RetirePromptChanged += HandleRetirePrompt;
            _gameFlow.StateChanged += HandleStateChanged;
            _isInitialized = true;
            RefreshScreen();
            return true;
        }

        /// <summary>
        /// 報酬画面の操作を受け付けられるか
        /// </summary>
        private bool CanHandleReward()
        {
            return !_isDisposed && _isInitialized && !_isStarting && _view != null
                && _gameFlow.CurrentState == GameState.CampaignReward && _getCampaign() != null;
        }

        /// <summary>
        /// 状態変更に合わせて画面を更新
        /// </summary>
        /// <param name="state">変更後のゲーム状態</param>
        private void HandleStateChanged(GameState state)
        {
            if (!_isDisposed && _view != null)
            {
                RefreshScreen();
            }
        }

        /// <summary>
        /// カード名とコストの表示文を作成
        /// </summary>
        /// <param name="cardId">表示するカードID</param>
        private string CardLabel(int cardId)
        {
            CardMasterRecord card = _master.GetById<CardMasterRecord>((ulong)cardId);
            return $"{card.Name} ［{card.Rarity}／コスト {card.Cost}］";
        }

        /// <summary>
        /// 進捗と表示中の画面を更新
        /// </summary>
        private void RefreshScreen()
        {
            CpuCampaign campaign = _getCampaign();
            GameState state = _gameFlow.CurrentState;
            bool reward = campaign != null && state == GameState.CampaignReward && !_isStarting;
            bool clear = campaign != null && state == GameState.CampaignClear;
            bool retire = campaign != null && !_isStarting &&
                (state == GameState.Battle || state == GameState.CampaignReward);
            _view.SetInputEnabled(reward, clear, retire);
            if (campaign == null)
            {
                return;
            }
            _view.RenderProgress($"第{campaign.FightIndex + 1}戦 / 3　相手：{campaign.EnemyName}",
                "3人との連戦をクリアしました！");
            if (!reward)
            {
                return;
            }
            bool committed = campaign.Phase == CampaignPhase.Battle;
            var offers = new List<string>();
            foreach (int id in campaign.RewardIds)
            {
                offers.Add(CardLabel(id) + "\n" + _master.GetById<CardMasterRecord>((ulong)id).Description);
            }
            var deck = new List<string>();
            for (int i = 0; i < campaign.PlayerDeck.Count; i++)
            {
                deck.Add($"{i + 1:00}　{CardLabel(campaign.PlayerDeck[i])}");
            }

            _rewardIndex = offers.Count > 0 ? 0 : -1;
            _replaceIndex = -1;
            FindFirstReplacement();
            _view.RenderReward(committed ? $"第{campaign.FightIndex + 1}戦の準備" : $"第{campaign.FightIndex + 1}戦 勝利報酬",
                offers, deck, committed);
            UpdateSelectionMessage();
            _view.FocusReward();
        }

        /// <summary>
        /// 選んだ報酬と交換できる最初の位置を探す
        /// </summary>
        private void FindFirstReplacement()
        {
            CpuCampaign campaign = _getCampaign();
            _replaceIndex = -1;
            if (_rewardIndex < 0 || _rewardIndex >= campaign.RewardIds.Count)
            {
                return;
            }
            for (int i = 0; i < campaign.PlayerDeck.Count; i++)
            {
                if (campaign.CanExchange(i, campaign.RewardIds[_rewardIndex]))
                {
                    _replaceIndex = i;
                    break;
                }
            }
        }

        /// <summary>
        /// 報酬候補の選択を更新
        /// </summary>
        /// <param name="index">選んだ報酬候補の位置</param>
        private void HandleRewardSelected(int index)
        {
            if (!CanHandleReward() || index == _rewardIndex || index < 0 ||
                index >= _getCampaign().RewardIds.Count)
                {
                    return;
                }
            _rewardIndex = index;
            FindFirstReplacement();
            UpdateSelectionMessage();
        }

        /// <summary>
        /// 交換するデッキ位置を更新
        /// </summary>
        /// <param name="index">交換するデッキ内位置</param>
        private void HandleReplacementSelected(int index)
        {
            if (!CanHandleReward() || index < 0 || index >= _getCampaign().PlayerDeck.Count)
            {
                return;
            }
            _replaceIndex = index;
            UpdateSelectionMessage();
        }

        /// <summary>
        /// 交換内容と構築条件の確認結果を表示
        /// </summary>
        private void UpdateSelectionMessage()
        {
            CpuCampaign campaign = _getCampaign();
            if (campaign.Phase == CampaignPhase.Battle)
            {
                _view.SetRewardMessage("交換・見送りは確定済みです。次の戦闘を再試行できます。", true);
                return;
            }

            if (_rewardIndex < 0 || _replaceIndex < 0)
            {
                _view.SetRewardMessage("交換できる候補がありません。見送って次へ進めます。", false);
                return;
            }

            int rewardId = campaign.RewardIds[_rewardIndex];
            bool valid = campaign.CanExchange(_replaceIndex, rewardId);
            string message = valid
                ? $"{_replaceIndex + 1:00} {CardLabel(campaign.PlayerDeck[_replaceIndex])} → {CardLabel(rewardId)}"
                : "この交換では構築条件を満たせません。別のカードを選んでください。";
            _view.SetRewardMessage(message, valid);
        }

        /// <summary>
        /// 交換して次へ進む。確定後は再試行だけ行う
        /// </summary>
        private void HandleExchange()
        {
            if (!CanHandleReward())
            {
                return;
            }
            CpuCampaign campaign = _getCampaign();
            if (campaign.Phase == CampaignPhase.Battle)
            {
                BeginNext(null, null);
                return;
            }
            if (_rewardIndex < 0 || _rewardIndex >= campaign.RewardIds.Count ||
                !campaign.CanExchange(_replaceIndex, campaign.RewardIds[_rewardIndex]))
                {
                    return;
                }
            BeginNext(campaign.RewardIds[_rewardIndex], _replaceIndex);
        }

        /// <summary>
        /// 報酬を見送って次へ進む
        /// </summary>
        private void HandleSkip()
        {
            if (CanHandleReward() && _getCampaign().Phase == CampaignPhase.Reward)
            {
                BeginNext(null, null);
            }
        }

        /// <summary>
        /// 入力を止めて次戦の準備を開始
        /// </summary>
        /// <param name="rewardId">交換する報酬ID。見送りはnull</param>
        /// <param name="replaceIndex">交換するデッキ位置。見送りはnull</param>
        private void BeginNext(int? rewardId, int? replaceIndex)
        {
            _isStarting = true;
            _view.SetInputEnabled(false, false, false);
            StartNextAsync(rewardId, replaceIndex).Forget();
        }

        /// <summary>
        /// 次戦の開始を待ち、失敗時は再試行できる表示へ戻す
        /// </summary>
        /// <param name="rewardId">交換する報酬ID。見送りはnull</param>
        /// <param name="replaceIndex">交換するデッキ位置。見送りはnull</param>
        private async UniTaskVoid StartNextAsync(int? rewardId, int? replaceIndex)
        {
            bool started = await _startNextAsync(rewardId, replaceIndex);
            _isStarting = false;
            if (_isDisposed || _view == null)
            {
                return;
            }
            RefreshScreen();
            if (!started && _gameFlow.CurrentState == GameState.CampaignReward)
            {
                _view.SetRewardMessage("次の戦闘を開始できませんでした。確定済みの内容で再試行してください。",
                    _getCampaign().Phase == CampaignPhase.Battle);
            }
        }

        /// <summary>
        /// クリアまたは確認済みリタイアで連戦を終了
        /// </summary>
        private void HandleEnd()
        {
            if (_isDisposed || _isStarting || _getCampaign() == null)
            {
                return;
            }
            _endCampaign();
        }

        /// <summary>
        /// CPU連戦の終了確認中だけ時間を停止
        /// </summary>
        /// <param name="visible">終了確認を開いた場合はtrue</param>
        private void HandleRetirePrompt(bool visible)
        {
            if (visible && !_isPaused)
            {
                _previousTimeScale = Time.timeScale;
                _isPaused = true;
                Time.timeScale = 0;
            }
            else if (!visible && _isPaused)
            {
                Time.timeScale = _previousTimeScale;
                _isPaused = false;
            }
        }

        /// <summary>
        /// 購読を解除し、確認中の時間停止を戻す
        /// </summary>
        public void Dispose()
        {
            if (_isDisposed)
            {
                return;
            }
            _isDisposed = true;
            HandleRetirePrompt(false);
            if (!_isInitialized)
            {
                return;
            }
            _gameFlow.StateChanged -= HandleStateChanged;
            if (_view != null)
            {
                _view.RewardSelected -= HandleRewardSelected;
                _view.ReplacementSelected -= HandleReplacementSelected;
                _view.ExchangeRequested -= HandleExchange;
                _view.SkipRequested -= HandleSkip;
                _view.ClearReturnRequested -= HandleEnd;
                _view.RetireRequested -= HandleEnd;
                _view.RetirePromptChanged -= HandleRetirePrompt;
                _view.SetInputEnabled(false, false, false);
            }

            _isInitialized = false;
        }
    }
}
