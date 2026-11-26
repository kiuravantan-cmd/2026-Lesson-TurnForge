using UnityEngine.Events;

namespace TF.UI.Title
{
    /// <summary>
    /// タイトル画面の操作通知と入力受付
    /// </summary>
    public interface ITitleView
    {
        /// <summary>
        /// CPU対戦メニューを開く通知
        /// </summary>
        event UnityAction CpuRequested;

        /// <summary>
        /// オンライン対戦メニューを開く通知
        /// </summary>
        event UnityAction OnlineRequested;

        /// <summary>
        /// デッキ編成を開く通知
        /// </summary>
        event UnityAction DeckEditRequested;

        /// <summary>
        /// 終了確認で終了が選ばれた通知
        /// </summary>
        event UnityAction QuitRequested;

        /// <summary>
        /// タイトル画面の入力受付を設定
        /// </summary>
        /// <param name="enabled">入力を受け付ける場合はtrue</param>
        void SetInputEnabled(bool enabled);
    }
}
