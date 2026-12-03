# Roguelite

# 命名規則 (Naming Conventions)

本プロジェクトにおけるC#コードの命名規則は、原則として[Microsoftの公式ガイドライン](https://learn.microsoft.com/ja-jp/dotnet/csharp/fundamentals/coding-style/identifier-names)に準拠します。

## 一覧表

| 対象 | 適用ルール | 具体例 | 備考 |
|---|---|---|---|
| クラス・構造体 | PascalCase | `PlayerController`, `GameManager` | |
| インターフェイス | `I` + PascalCase | `IWorkerQueue`, `IEquippable` | 先頭に `I` を付与 |
| メソッド (関数) | PascalCase | `StartGame()`, `CalculateDamage()` | |
| プロパティ | PascalCase | `HitPoints`, `IsActive` | |
| イベント (event) | PascalCase | `EventProcessing`, `PlayerDied` | 状態変化を表す動詞(過去形/進行形等)を推奨 |
| メンバ変数 (private) | `_` + camelCase | `_playerSpeed`, `_weaponData` | |
| メンバ変数 (static) | `s_` + camelCase | `s_maxPlayers`, `s_instance` | |
| ローカル変数 | camelCase | `currentIndex`, `resultValue` | |
| 定数 | PascalCase | `MaxHealth`, `DefaultSpeed` | |
| 列挙型 (Enum) | PascalCase | `GameState`, `WeaponType` | |

## C#コンソール演習（10問）

[プロジェクト作成手順・問題一覧](Docs/CSharpPractice10/01/README.md)

## カード戦のR3講義資料

* [R3編01：値の変化を画面へ届けよう](Docs/Lessons/TurnForge_R3_01.md)
* [提示コードの全文・変更差分](Docs/Lessons/TurnForge_R3_01_Code.md)
* [資料・図・コードの一式をダウンロード](Docs/Lessons/Downloads/TurnForge_R3_01.zip)

カード戦・CPU3連戦・保存と再開を用意したプロジェクト向けの資料です。
