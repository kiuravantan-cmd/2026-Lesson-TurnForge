using UnityEngine;

namespace TF.UI.GameFlow
{
    [DisallowMultipleComponent]
    public sealed class GameScreenView : MonoBehaviour, IGameScreenView
    {
        /// <summary>
        /// ローディング画面のルート
        /// </summary>
        [SerializeField] private GameObject _loadingScreen;
        
        /// <summary>
        /// タイトル画面のルート
        /// </summary>
        [SerializeField] private GameObject _titleScreen;

        /// <summary>
        /// CPU連戦の新規開始・再開画面のルート
        /// </summary>
        [SerializeField] private GameObject _cpuMenuScreen;

        /// <summary>
        /// 連戦用プリセットの選択画面のルート
        /// </summary>
        [SerializeField] private GameObject _cpuDeckSelectScreen;

        /// <summary>
        /// オンライン対戦メニュー画面のルート
        /// </summary>
        [SerializeField] private GameObject _onlineMenuScreen;

        /// <summary>
        /// ルーム作成画面のルート
        /// </summary>
        [SerializeField] private GameObject _createRoomScreen;

        /// <summary>
        /// ルーム入室画面のルート
        /// </summary>
        [SerializeField] private GameObject _joinRoomScreen;

        /// <summary>
        /// 対戦相手との待機画面のルート
        /// </summary>
        [SerializeField] private GameObject _roomLobbyScreen;

        /// <summary>
        /// デッキ編成画面のルート
        /// </summary>
        [SerializeField] private GameObject _deckEditScreen;

        /// <summary>
        /// 連戦の報酬選択画面のルート
        /// </summary>
        [SerializeField] private GameObject _campaignRewardScreen;

        /// <summary>
        /// 連戦クリア画面のルート
        /// </summary>
        [SerializeField] private GameObject _campaignClearScreen;
        
        /// <summary>
        /// 戦闘画面のルート
        /// </summary>
        [SerializeField] private GameObject _battleScreen;
        
        /// <summary>
        /// リザルト画面のルート
        /// </summary>
        [SerializeField] private GameObject _resultScreen;
        
        /// <summary>
        /// エラー画面のルート
        /// </summary>
        [SerializeField] private GameObject _errorScreen;
        
        /// <summary>
        /// ローディングの案内文
        /// </summary>
        [SerializeField] private TMPro.TextMeshProUGUI _loadingMessage;
        
        /// <summary>
        /// エラーメッセージ
        /// </summary>
        [SerializeField] private TMPro.TextMeshProUGUI _errorMessage;

        /// <summary>
        /// 全ての画面を非表示
        /// </summary>
        public void HideAll()
        {
            ShowOnly(null);
        }

        /// <summary>
        /// ローディング画面表示
        /// </summary>
        /// <param name="message">案内文</param>
        public void ShowLoading(string message)
        {
            if (_loadingMessage != null)
            {
                var text = message ?? string.Empty;
                _loadingMessage.SetText(text);
            }
            
            ShowOnly(_loadingScreen);
        }

        /// <summary>
        /// タイトル画面表示
        /// </summary>
        public void ShowTitle()
        {
            ShowOnly(_titleScreen);
        }

        /// <summary>
        /// CPU連戦の新規開始・再開画面を表示
        /// </summary>
        public void ShowCpuMenu()
        {
            ShowOnly(_cpuMenuScreen);
        }

        /// <summary>
        /// 連戦用プリセットの選択画面を表示
        /// </summary>
        public void ShowCpuDeckSelect()
        {
            ShowOnly(_cpuDeckSelectScreen);
        }

        /// <summary>
        /// オンライン対戦メニュー画面を表示
        /// </summary>
        public void ShowOnlineMenu()
        {
            ShowOnly(_onlineMenuScreen);
        }

        /// <summary>
        /// ルーム作成画面を表示
        /// </summary>
        public void ShowCreateRoom()
        {
            ShowOnly(_createRoomScreen);
        }

        /// <summary>
        /// ルーム入室画面を表示
        /// </summary>
        public void ShowJoinRoom()
        {
            ShowOnly(_joinRoomScreen);
        }

        /// <summary>
        /// 対戦相手との待機画面を表示
        /// </summary>
        public void ShowRoomLobby()
        {
            ShowOnly(_roomLobbyScreen);
        }

        /// <summary>
        /// デッキ編成画面を表示
        /// </summary>
        public void ShowDeckEdit()
        {
            ShowOnly(_deckEditScreen);
        }

        /// <summary>
        /// 連戦の報酬選択画面を表示
        /// </summary>
        public void ShowCampaignReward()
        {
            ShowOnly(_campaignRewardScreen);
        }

        /// <summary>
        /// 連戦クリア画面を表示
        /// </summary>
        public void ShowCampaignClear()
        {
            ShowOnly(_campaignClearScreen);
        }

        /// <summary>
        /// 戦闘画面表示
        /// </summary>
        public void ShowBattle()
        {
            ShowOnly(_battleScreen);
        }
        
        /// <summary>
        /// 結果画面表示
        /// </summary>
        public void ShowResult()
        {
            ShowOnly(_resultScreen);
        }

        /// <summary>
        /// エラー画面を表示
        /// </summary>
        /// <param name="message">エラーメッセージ</param>
        public void ShowError(string message)
        {
            if (_errorMessage != null)
            {
                var text = message ?? string.Empty;
                _errorMessage.SetText(text);
            }
            
            ShowOnly(_errorScreen);
        }

        /// <summary>
        /// 指定した画面だけを表示する。nullなら全て非表示
        /// </summary>
        private void ShowOnly(GameObject target)
        {
            // 先に対象外の画面を閉じる
            HideIfDifferent(_loadingScreen, target);
            HideIfDifferent(_titleScreen, target);
            HideIfDifferent(_cpuMenuScreen, target);
            HideIfDifferent(_cpuDeckSelectScreen, target);
            HideIfDifferent(_onlineMenuScreen, target);
            HideIfDifferent(_createRoomScreen, target);
            HideIfDifferent(_joinRoomScreen, target);
            HideIfDifferent(_roomLobbyScreen, target);
            HideIfDifferent(_deckEditScreen, target);
            HideIfDifferent(_campaignRewardScreen, target);
            HideIfDifferent(_campaignClearScreen, target);
            HideIfDifferent(_battleScreen, target);
            HideIfDifferent(_resultScreen, target);
            HideIfDifferent(_errorScreen, target);

            // 表示中の画面を再指定しても、無効化と再有効化を行わない
            if (target != null && !target.activeSelf)
            {
                target.SetActive(true);
            }
        }

        /// <summary>
        /// 表示対象ではない画面を非表示にする
        /// </summary>
        private static void HideIfDifferent(GameObject screen, GameObject target)
        {
            if (screen != null && screen != target && screen.activeSelf)
            {
                screen.SetActive(false);
            }
        }
    }
}