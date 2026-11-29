using System.IO;
using Cysharp.Threading.Tasks;
using TF.Battle.Campaign;
using TF.Battle.Models;
using TF.Battle.Saving;
using TF.GameFlow;
using TF.Infrastructure.Saving;
using TF.MasterData;
using UnityEngine;

namespace TF.Composition
{
    /// <summary>
    /// カード戦の保存・復元をゲームの進行へ接続
    /// </summary>
    public partial class GameCompositionRoot
    {
        /// <summary>
        /// カード戦と連戦の保存状態
        /// </summary>
        private CpuCampaignSessionService _campaignSession;

        /// <summary>
        /// ローディング完了後に戻す戦闘状態
        /// </summary>
        private BattleState _resumeBattleState;

        /// <summary>
        /// 再開時の手札選択。未選択は-1
        /// </summary>
        private int _resumeSelectedIndex = -1;

        /// <summary>
        /// 再開時の持ち越し指定。指定なしは-1
        /// </summary>
        private int _resumeKeepIndex = -1;

        /// <summary>
        /// 保存ボタンと、保存可能な区切りの通知を購読
        /// </summary>
        private void InitializeCampaignSaveUI()
        {
            _campaignView.SaveRequested += HandleSaveAndExit;
            _gameFlow.StateChanged += HandleCampaignSaveStateChanged;
        }

        /// <summary>
        /// マスター読み込み後に保存データを読み込む
        /// </summary>
        private bool TryInitializeBattleSession()
        {
            string directory = Path.Combine(Application.persistentDataPath, "Save");
            _campaignSession = new CpuCampaignSessionService(new JsonFileSaveStorage(directory),
                MasterDataAccessor.Instance, _deckRuleId);
            if (!_campaignSession.TryLoad())
            {
                // 壊れたデータがあっても、新しい連戦は開始できる。
                Debug.LogWarning(_campaignSession.LoadMessage ?? "保存先を初期化できませんでした。", this);
            }

            return _campaignSession.IsInitialized;
        }

        /// <summary>
        /// 保存して終了できる操作待ちか調べる
        /// </summary>
        private bool CanSaveCampaign()
        {
            if (_isReleased || _isStartingBattle || _campaign == null || _campaignSession == null)
            {
                return false;
            }

            return CurrentState == GameState.CampaignReward ||
                (CurrentState == GameState.Battle && _campaign.Phase == CampaignPhase.Battle &&
                 _battlePresenter != null && _battlePresenter.CanSave);
        }

        /// <summary>
        /// 現在の区切りを保存する。報酬確定後は次戦準備として記録
        /// </summary>
        private bool TrySaveCampaignProgress()
        {
            if (_campaignSession == null || _campaign == null)
            {
                return false;
            }

            bool battle = CurrentState == GameState.Battle;
            if (battle && (_battlePresenter == null || !_battlePresenter.CanSave))
            {
                return false;
            }

            return _campaignSession.TrySave(_campaign, battle ? _battleFlow.State : null,
                battle ? _battlePresenter.SelectedIndex : -1, battle ? _battlePresenter.KeepIndex : -1);
        }

        /// <summary>
        /// 保存が成功した後にだけ戦闘を片付けてタイトルへ戻る
        /// </summary>
        private void HandleSaveAndExit()
        {
            if (!CanSaveCampaign())
            {
                return;
            }

            if (!TrySaveCampaignProgress())
            {
                ReportCampaignSaveFailure();
                return;
            }

            ReleaseBattle();
            _battleLoading?.ReleasePreparatedResources();
            _campaign = null;
            _resumeBattleState = null;
            _gameFlow.TryReturnAfterSave();
        }

        /// <summary>
        /// CPUメニューから保存した場面へ戻る
        /// </summary>
        public UniTask<bool> TryResumeBattleAsync()
        {
            if (_isReleased || _isStartingBattle || CurrentState != GameState.CpuMenu ||
                _campaignSession == null ||
                !_campaignSession.TryRestore(out CpuCampaign campaign, out BattleState state, out string error))
            {
                return UniTask.FromResult(false);
            }

            _campaign = campaign;
            _resumeBattleState = state;
            CardBattleSaveData battle = _campaignSession.CurrentData.Battle;
            _resumeSelectedIndex = battle?.SelectedIndex ?? -1;
            _resumeKeepIndex = battle?.KeepIndex ?? -1;
            if (_campaignSession.CurrentData.Point == CpuCampaignSavePoint.Reward)
            {
                ReleaseBattle();
                return UniTask.FromResult(_gameFlow.TryResumeCampaignReward());
            }

            return TryBattleAsync(true);
        }

        /// <summary>
        /// 自分の入力待ちで自動保存する
        /// </summary>
        /// <param name="state">現在の戦闘状態</param>
        private void HandlePlayerTurnReady(BattleState state)
        {
            if (!CanSaveCampaign() || CurrentState != GameState.Battle ||
                !ReferenceEquals(state, _battleFlow?.State))
            {
                return;
            }

            if (!TrySaveCampaignProgress())
            {
                ReportCampaignSaveFailure();
            }
            RefreshCampaignSaveInput();
        }

        /// <summary>
        /// 勝利報酬または連戦終了を記録して、古い戦闘への巻き戻りを防ぐ
        /// </summary>
        private void SaveCampaignResult()
        {
            bool saved = _campaign.Phase == CampaignPhase.Reward
                ? _campaignSession.TrySave(_campaign, null)
                : _campaignSession.TryFinish();
            if (!saved)
            {
                ReportCampaignSaveFailure();
            }
        }

        /// <summary>
        /// 終了時に安全な操作待ち、または失敗した書き込みだけを再保存
        /// </summary>
        private void SaveBattleSessionIfNeeded()
        {
            if (_campaignSession == null)
            {
                return;
            }

            bool saved = CanSaveCampaign() ? TrySaveCampaignProgress() : _campaignSession.TrySavePending();
            if (!saved)
            {
                Debug.LogWarning("連戦の状態を保存できませんでした。", this);
            }
        }

        /// <summary>
        /// カードの処理中は保存ボタンを閉じる
        /// </summary>
        private void HandleCampaignBattleStateChanged()
        {
            RefreshCampaignSaveInput();
        }

        /// <summary>
        /// 画面に合わせて保存の受付と読み込み失敗の案内を更新
        /// </summary>
        /// <param name="state">変更後のゲーム状態</param>
        private void HandleCampaignSaveStateChanged(GameState state)
        {
            if (_campaignView != null)
            {
                _campaignView.ShowSaveMessage(string.Empty);
            }
            if (state == GameState.CpuMenu && _campaignSession != null && _cpuMenuView != null &&
                !string.IsNullOrEmpty(_campaignSession.LoadMessage))
            {
                _cpuMenuView.SetMessage(_campaignSession.LoadMessage);
            }
            RefreshCampaignSaveInput();
        }

        /// <summary>
        /// 保存可能な区切りだけ保存ボタンを有効にする
        /// </summary>
        private void RefreshCampaignSaveInput()
        {
            if (!_isReleased && _campaignView != null)
            {
                _campaignView.SetSaveAvailable(CanSaveCampaign());
            }
        }

        /// <summary>
        /// 保存できなかった場合は画面を閉じず、再試行を案内
        /// </summary>
        private void ReportCampaignSaveFailure()
        {
            if (_campaignView != null)
            {
                _campaignView.ShowSaveMessage("保存できませんでした。空き容量と保存先を確認して、もう一度試してください。");
            }
            Debug.LogWarning("連戦の状態を保存できませんでした。", this);
        }

        /// <summary>
        /// 保存UIの通知と復元待ちの参照を解除
        /// </summary>
        private void ReleaseCampaignSaveUI()
        {
            if (_campaignView != null)
            {
                _campaignView.SaveRequested -= HandleSaveAndExit;
            }
            if (_gameFlow != null)
            {
                _gameFlow.StateChanged -= HandleCampaignSaveStateChanged;
            }
            _resumeBattleState = null;
        }
    }
}
