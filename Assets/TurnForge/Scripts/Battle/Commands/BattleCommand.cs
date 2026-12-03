namespace TF.Battle.Commands
{
    /// <summary>
    /// 読み合いに使う技。数値は旧コマンドと同じ番号を保つ。
    /// </summary>
    public enum BattleCommand
    {
        /// <summary>
        /// 無防備な相手に強い連続攻撃。
        /// </summary>
        Combo = 0,
        /// <summary>
        /// 攻撃を軽減して反撃する構え。
        /// </summary>
        Counter = 1,
        /// <summary>
        /// 構えを破り、次の一撃への弱点を作る。
        /// </summary>
        Break = 2,
        /// <summary>
        /// エネルギーを消費する大技。
        /// </summary>
        Special = 3,
        /// <summary>
        /// 大技用のエネルギーを使って立て直す。
        /// </summary>
        Heal = 4
    }
}
