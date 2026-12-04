using R3;
using UnityEngine;

/// <summary>
/// 現在値・重複・購読終了を短い順序で試す。
/// </summary>
public sealed class R3NotificationSample : MonoBehaviour
{
    /// <summary>
    /// 実験用のHP。バトルのHPとは別。
    /// </summary>
    private readonly ReactiveProperty<int> _hp = new ReactiveProperty<int>(100);

    /// <summary>
    /// 実験を始め、受け取った値をConsoleへ出す。
    /// </summary>
    private void Start()
    {
        var subscription = _hp.Subscribe(hp => Debug.Log($"実験HP: {hp}"));
        _hp.Value = 80;
        _hp.Value = 80;
        subscription.Dispose();
        _hp.Value = 60;
    }

    /// <summary>
    /// 実験の通知元を終了する。
    /// </summary>
    private void OnDestroy()
    {
        _hp.Dispose();
    }
}
