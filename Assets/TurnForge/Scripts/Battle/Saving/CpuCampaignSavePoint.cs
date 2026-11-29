namespace TF.Battle.Saving
{
    /// <summary>
    /// 保存データから再開する場面
    /// </summary>
    public enum CpuCampaignSavePoint
    {
        /// <summary>
        /// プレイヤーが操作を待っている戦闘
        /// </summary>
        Battle,

        /// <summary>
        /// 提示済みの勝利報酬を選ぶ画面
        /// </summary>
        Reward,

        /// <summary>
        /// 報酬確定後、または新しい連戦の最初の戦闘準備
        /// </summary>
        NextBattle,

        /// <summary>
        /// 終了済みのため再開しない記録
        /// </summary>
        Completed
    }
}
