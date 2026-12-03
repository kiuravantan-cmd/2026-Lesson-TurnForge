namespace TF.Battle.AI
{
    /// <summary>
    /// CPUが重視する戦い方。
    /// </summary>
    public enum CpuBattleStyle
    {
        /// <summary>
        /// 連撃で攻め、大技を準備する。
        /// </summary>
        Aggressive,
        /// <summary>
        /// 定期的に構え、攻撃を誘って反撃する。
        /// </summary>
        Counter
    }
}
