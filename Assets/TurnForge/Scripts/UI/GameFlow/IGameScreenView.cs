namespace TF.UI.GameFlow
{
    /// <summary>
    /// ゲーム全体の画面表示を切り替える
    /// </summary>
    public interface IGameScreenView
    {
        /// <summary>
        /// 全ての画面を非表示
        /// </summary>
        void HideAll();

        /// <summary>
        /// ローディング画面表示
        /// </summary>
        /// <param name="message">案内文</param>
        void ShowLoading(string message);

        /// <summary>
        /// タイトル画面表示
        /// </summary>
        void ShowTitle();

        /// <summary>
        /// CPU連戦の新規開始・再開画面を表示
        /// </summary>
        void ShowCpuMenu();

        /// <summary>
        /// 連戦用プリセットの選択画面を表示
        /// </summary>
        void ShowCpuDeckSelect();

        /// <summary>
        /// オンライン対戦メニュー画面を表示
        /// </summary>
        void ShowOnlineMenu();

        /// <summary>
        /// ルーム作成画面を表示
        /// </summary>
        void ShowCreateRoom();

        /// <summary>
        /// ルーム入室画面を表示
        /// </summary>
        void ShowJoinRoom();

        /// <summary>
        /// 対戦相手との待機画面を表示
        /// </summary>
        void ShowRoomLobby();

        /// <summary>
        /// デッキ編成画面を表示
        /// </summary>
        void ShowDeckEdit();

        /// <summary>
        /// 連戦の報酬選択画面を表示
        /// </summary>
        void ShowCampaignReward();

        /// <summary>
        /// 連戦クリア画面を表示
        /// </summary>
        void ShowCampaignClear();
        
        /// <summary>
        /// 戦闘画面表示
        /// </summary>
        void ShowBattle();

        /// <summary>
        /// 結果画面表示
        /// </summary>
        void ShowResult();

        /// <summary>
        /// エラー画面表示
        /// </summary>
        /// <param name="message">エラーメッセージ</param>
        void ShowError(string message);
    }
}