namespace TF.GameFlow
{
    /// <summary>ゲーム全体の進行段階</summary>
    public enum GameState
    {
        /// <summary>
        /// 初期化前
        /// </summary>
        Inactive = 0,

        /// <summary>
        /// 起動に必要なデータの読み込み中
        /// </summary>
        Loading = 1,

        /// <summary>
        /// タイトル
        /// </summary>
        Title = 2,

        /// <summary>
        /// 戦闘中
        /// </summary>
        Battle = 3,

        /// <summary>
        /// 戦闘結果
        /// </summary>
        Result = 4,

        /// <summary>
        /// 戦闘の準備中
        /// </summary>
        BattleLoading = 5,

        /// <summary>
        /// CPU連戦の新規開始・再開を選ぶ画面
        /// </summary>
        CpuMenu = 10,

        /// <summary>
        /// 新しい連戦で使用するプリセットの選択画面
        /// </summary>
        CpuDeckSelect = 12,

        /// <summary>
        /// ルーム作成・入室の選択
        /// </summary>
        OnlineMenu = 13,

        /// <summary>
        /// ルーム作成の設定
        /// </summary>
        CreateRoom = 14,

        /// <summary>
        /// 参加コードの入力
        /// </summary>
        JoinRoom = 15,

        /// <summary>
        /// 対戦相手と準備完了を待つ画面
        /// </summary>
        RoomLobby = 16,

        /// <summary>
        /// デッキ編成
        /// </summary>
        DeckEdit = 17,

        /// <summary>
        /// 連戦の報酬選択
        /// </summary>
        CampaignReward = 18,

        /// <summary>
        /// 連戦クリア
        /// </summary>
        CampaignClear = 19,

        /// <summary>
        /// 初期化などの失敗
        /// </summary>
        Error = 99,
    }
}