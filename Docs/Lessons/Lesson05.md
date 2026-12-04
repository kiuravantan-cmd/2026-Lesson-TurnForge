[TurnForge 第05回]

# DIで必要な相手を渡し、CPUの選び方を差し替える

## 習得目標

* 「依存する」「外から渡す」を、現在のバトルのコードで説明できる。
* IoCの考え方、DIという実装方法、DIPという設計原則の違いを説明できる。
* 注入方法の違いと、今回コンストラクター注入を選ぶ理由を説明できる。
* SOLIDの5つの原則を、クラスの役割や変更の例と結び付けられる。
* VContainerへ作り方を登録し、必要な相手を渡したCPUを取得できる。
* 1戦分のスコープを作成・終了し、再戦時に使い回さない構成にできる。

## はじめに：DIとは

**DIは、あるクラスが必要とする相手を、そのクラスの外から渡す方法です。** Dependency Injectionの略で、日本語では「依存性の注入」と呼びます。

例えば、CPUが次の行動を決めるには、コマンドを選ぶ処理が必要です。CPU自身がその選択処理を決めて作る代わりに、作成時の引数で受け取ります。「注入」という名前でも、まずは普通のC#の引数で相手を渡す話です。

今のプロジェクトも、すでに手動でDIを使っています。今回はその書き方を読み取り、CPUの選択処理の生成・接続をVContainerへ任せます。VContainerは、DIを手助けするUnity向けのライブラリです。

到達点は、**CPUの実行処理を変更せず、登録を変えることで攻撃・回復型のCPUと、チャージ・必殺技型のCPUを切り替えられること**です。

> **【今回のプロジェクトと実装範囲】**
>
> 第4回のR3実装を終え、攻撃・防御・チャージ・必殺技・回復が使える配布版を使います。今回のVContainerへの登録対象は、CPUの選択処理と、その選択処理へ渡す既存のBattleRulesです。Model・Flow・Presenterの生成と、第4回で書いた購読終了は現在のRootの処理を使います。

## 1. 「依存する」と「渡す」をコードから読む

### 1.1 相手の機能を使うことが依存

ここでいう依存は「その相手の型や機能を使って、自分の処理を行うこと」です。例えば、BattlePresenterは画面へ表示を頼むためにIBattleViewを使い、CPUの実行担当であるBattleCpuControllerは、技を決めるためにIBattleCommandSelectorを使います。

依存があること自体が問題なのではありません。役割を分けるには、ほかのクラスへ仕事を頼む必要があります。考えるのは「相手の何を知る必要があるか」「誰が相手を作るか」です。

| 使う側 | 必要な相手 | 頼むこと |
|---|---|---|
| BattleModel | BattleRules | 行動の条件判定と次の状態の計算 |
| BattlePresenter | IBattleView | 数値・警告・ボタンの表示 |
| BattleCpuController | IBattleCommandSelector | CPUが使う技の選択 |

### 1.2 中で作る場合と、外から受け取る場合

次は比較用です。今のファイルへ追加しません。CPUの中に`new AttackOnlyCommandSelector()`を書けば、そのCPUは「このクラスを作って使う」という決定まで持ちます。

```csharp
// 比較用：このフィールドを持つクラス自身が、選択方法を固定して作る。
private readonly IBattleCommandSelector _selector = new AttackOnlyCommandSelector();
```

現在のBattleCpuControllerでは、コンストラクターの引数`IBattleCommandSelector selector`で受け取り、`_selector = selector;`でフィールドへ覚えています。次の節で、実際に渡している場所を見てみましょう。

選び方を変えたい場合、渡す相手を変更できます。CPUの実行担当は、渡された相手の`TrySelectCommand`を呼びます。これがコンストラクターによるDIです。

### 1.3 すでに書いている手動DIを見つける

`Assets/TurnForge/Scripts/Composition/GameCompositionRoot.cs`の`TryComposeBattle`を開いてください。現在は、おおむね次の順で組み立てています。ここも読むための抜粋です。

```csharp
IBattleCommandSelector selector = new AttackOnlyCommandSelector();

_battleCpu = new BattleCpuController(
    _battleModel,
    _battleFlow,
    selector,
    BattleSide.Second,
    _battlePresenter.TryExecuteAsync);
```

Rootが作ったselectorを、BattleCpuControllerへ渡しています。ライブラリを使っていなくてもDIです。

`_battlePresenter.TryExecuteAsync`も、実行する関数として渡しています。この引数を受け取る型は`Func<BattleActionRequest, UniTask<bool>>`で、「指示を受け、非同期の成功・失敗を返す関数」という意味です。今回この実行経路は変更しません。

オブジェクトの生成と接続をまとめる場所を、**Composition Root**と呼びます。このプロジェクトのGameCompositionRootが、その役割を担当しています。

### 1.4 インターフェースは、何を頼めるかを表す

`Battle/AI/IBattleCommandSelector.cs`には、次の関数が定義されています。

```csharp
bool TrySelectCommand(BattleState state, BattleSide actor, out BattleCommand command);
```

これは「現在の状態と行動する側を渡すと、技を選んでもらえる」という約束です。成功ならtrueとcommand、選べない場合はfalseを返します。

| 引数・戻り値 | 役割 |
|---|---|
| state | 今のHP・エネルギー・番などを持つBattleState |
| actor | 今、技を選ぶ側。FirstまたはSecond |
| out command | 選んだBattleCommandを呼び出し元へ返す |
| boolの戻り値 | 技を選べたかどうか |

AttackOnlyCommandSelectorは、この約束を実装したクラスです。現在の中身は、HPが半分以下なら回復、それ以外なら攻撃を選びます。名前だけを見て、毎回攻撃しか選ばないクラスだと思わず、中身も読んでください。

### 1.5 コンストラクター注入を使う理由

必要な相手が引数に並ぶため、何がないと動かないクラスかを読み取れます。また、作成した後は同じ相手を使うので、フィールドをreadonlyにできます。

DIにはメソッドやプロパティで受け取る方法もあります。今回は通常のC#クラスへコンストラクターで渡す方法に集中します。MonoBehaviourはUnityが作るため、同じ感覚で`new BattleView()`とは書きません。

> **【DIにインターフェースは必須か】**
>
> 必須ではありません。BattleModelへ具体的なBattleRulesを渡すこともDIです。インターフェースは、必要な機能を約束として表し、別の実装へ差し替えるために使います。「外から渡す」と「抽象へ依存する」は、分けて考えましょう。

### 1.6 注入方法は、何を通して渡すかで分かれる

DIは、コンストラクターだけで行うものではありません。作成時に必要な相手を受け取るか、作成後に渡すかによって、使う入口が変わります。

| 方法 | 渡す入口 | 向いている場面 | 考えること |
|---|---|---|---|
| コンストラクター注入 | コンストラクターの引数 | 作成時から必要な相手を持つ、通常のC#クラス | 必要な相手が引数に表れ、readonlyへ保持できる |
| メソッド注入 | 専用の初期化関数などの引数 | 作成後に相手を渡す場合。Unityが作るMonoBehaviourなど | 注入される前に、その相手を使わない順序が必要 |
| プロパティ注入 | プロパティのsetter | 作成後にプロパティ経由で相手を渡す場合 | コンストラクターを見ただけでは必要な相手が分かりにくい |
| フィールド注入 | フィールド | コンテナからフィールドへ直接渡す場合 | 渡される時期と、変更できる場所を把握する必要がある |

次の例は、**注入方法を比べるためのクラス内の記述**です。本文のCPUへ重ねて追加するコードではありません。VContainer導入後に`using VContainer;`と、IBattleCommandSelectorの名前空間を指定したクラスで使う形です。それぞれ別の例として読んでください。

#### メソッド注入

```csharp
/// <summary>
/// 作成後に受け取る、技の選択担当。
/// </summary>
private IBattleCommandSelector _selector;

/// <summary>
/// 必要な相手を作成後に受け取る。
/// </summary>
/// <param name="selector">技を選ぶ担当</param>
[Inject]
public void Construct(IBattleCommandSelector selector)
{
    _selector = selector;
}
```

Constructという名前の関数へ相手を渡しています。この名前は例として選んだもので、VContainerのメソッド注入では、Injectを付けた関数が対象です。Constructという名前だけでUnityが自動的に呼ぶわけではありません。

この例の_selectorは、コンストラクターの外から代入するためreadonlyにしていません。通常のC#クラスなら、まずコンストラクターで必要な相手をそろえる方法を考えます。

#### プロパティ注入

```csharp
/// <summary>
/// 作成後にプロパティから受け取る選択担当。
/// </summary>
[Inject]
public IBattleCommandSelector Selector { get; set; }
```

VContainerからsetterを通して相手を渡す形です。この例はpublicなsetterなので、ほかのコードからも変更できます。後から渡せる便利さと、必要な相手が設定されていない状態を作れることの両方を考えます。

#### フィールド注入

```csharp
/// <summary>
/// 作成後にフィールドへ注入される選択担当。
/// </summary>
[Inject]
private IBattleCommandSelector _selector;
```

こちらは、プロパティのsetterではなくフィールドへ直接渡す形です。Injectは「この場所へ渡す」という印であり、画面上のすべてのコンポーネントを検索して自動で埋める命令ではありません。VContainerがその対象へ注入する経路も必要です。

### 1.7 Unityの生成と、コンテナの注入を分けて考える

通常のC#クラスは、必要な相手をコンストラクターへ渡して作れます。一方、MonoBehaviourはUnityがGameObjectのコンポーネントとして作成します。そのため、コンストラクターで独自の引数を受け取る方法を、そのまま使うわけにはいきません。

VContainerには、既存コンポーネントの登録や、GameObjectへの注入を行うためのAPIがあります。そのような経路で、メソッド注入などを使います。今回は通常のC#クラスである選択担当へコンストラクター注入を使うため、Viewをメソッド注入へ変更する作業は行いません。

> **【Awakeと注入の順序を決め付けない】**
>
> UnityのAwakeと、コンテナが相手を渡す処理は別です。対象を作成・登録する経路によっては、Awake時点ではまだ注入されていません。メソッド注入を使う場合、相手が必要な初期化処理を、注入が終わってから行う設計にします。また、RegisterInstanceで渡したオブジェクトへ、メソッド注入が自動実行されるとは限りません。VContainerのRegisterInstanceでは、自動のメソッド注入は行われません。

今回の選択クラスでは、必要なRulesを作成時に受け取り、その後は同じ相手を使います。この使い方に合うため、コンストラクター注入を選びます。

> **【1章のまとめ】**
>
> * DIは、必要な相手を外から渡す方法。VContainerを入れる前から使える。
> * コンストラクターは、クラスが必要とする相手を示す入口になる。
> * 作成後に渡す方法もある。入口と注入の時期を区別する。
> * インターフェースは、頼める機能の約束を表す。

<div style="page-break-after: always"></div>

## 2. DIPとSOLIDから、差し替えやすさを考える

### 2.1 DIPとは

**DIPは、具体的な作り方へ直接結び付けるのではなく、必要な機能の抽象へ依存する、という設計原則です。** Dependency Inversion Principleの略で、「依存性逆転の原則」と呼びます。

上位の方針を持つ側も、具体的な実装も、抽象に基づいて組み立てます。このプロジェクトなら、CPUの実行を進める側が、特定の技選択クラスへ直接依存しない形で考えられます。

![CPUの実行担当と選択担当をインターフェースでつなぐ](Images/Lesson05/01-di-dip.svg)

BattleCpuControllerはIBattleCommandSelectorへ技の選択を頼みます。AttackOnlyCommandSelectorと、今回作るChargeAndSpecialCommandSelectorは、どちらもその約束を実装します。

「逆転」は、関数を呼ぶ順番が逆になる意味ではありません。ソースコード上の依存先を見てください。CPUの実行担当から特定の選択クラスへ向ける代わりに、実行担当と選択クラスの双方を、共通の約束へ結び付けます。

### 2.2 DIとDIPは同じものではない

| 言葉 | 問い | このプロジェクトでの例 |
|---|---|---|
| DI | 必要な相手をどう受け取るか | コンストラクターの引数でselectorを受け取る |
| DIP | どの型の機能へ依存するか | 具体的な選択クラスではなくIBattleCommandSelectorを使う |
| DIコンテナ | 誰が作成と接続を手助けするか | VContainerへ選択クラスの作り方を登録する |

DIだけを使い、具体的な型を外から渡す設計もあります。また、インターフェース型の変数を用意していても、その中で具体的なクラスを固定して作っていれば、差し替える場所は残ります。

Rootが具体的なクラス名を知ることは自然です。最終的に、どの実装を使うかを決める場所が必要だからです。今回の目標は「どのファイルからも具体的な名前を消す」ことではなく、選択方法の決定を組み立てる場所へ集めることです。

### 2.3 IoCとは：誰が作成や呼び出しを制御するか

**IoCはInversion of Controlの略で、「制御の反転」と呼びます。** 自分のコードがすべての作成や実行の流れを決める代わりに、その一部をフレームワークや外側の組み立て処理へ任せる考え方です。

身近な例はUnityです。自分で大きなループを書いて、毎回StartやUpdateを呼ぶのではなく、Unityが決めたタイミングで、自分の書いた処理が呼ばれます。呼び出しの主導をフレームワークが持つ例として捉えられます。このことだけでDIを使っている、という意味にはなりません。

今回のDIでは、クラスが「使う相手を作る方法」を内部へ固定する代わりに、Rootやコンテナが相手を用意して渡します。**DIは、依存する相手の用意という部分で、IoCを実現する方法の1つです。**

| 見る点 | クラス自身で決める形 | 今回の形 |
|---|---|---|
| 使う選択クラス | CPUの中で具体的なクラスを作る | Rootの登録で選ぶ |
| 必要なRulesの用意 | 選択クラスの中で作る | 外側で用意したものを渡す |
| 選択クラスの生成 | 利用側のコードに作り方を書く | VContainerが登録から生成する |
| 実行のタイミング | 今のゲームの実行経路で管理 | 引き続き既存の更新管理で実行する |

VContainerへ登録しただけで、そのクラスの関数が何でも自動で毎フレーム実行されるわけではありません。今回も技を選ぶ関数を呼ぶのはBattleCpuController、CPUを更新するのは既存の更新管理です。「相手を作って渡す仕組み」と「ゲーム中に呼ぶ順序」を分けて読みましょう。

#### IoC・DI・DIPを一言ずつ区別する

| 言葉 | この授業で押さえること |
|---|---|
| IoC | 作成や呼び出しの制御の一部を、外側やフレームワークへ任せる考え方 |
| DI | 必要な相手を外から渡す具体的な方法 |
| DIP | 具体的な実装への直結を避け、抽象への依存を考える設計原則 |
| DIコンテナ | 登録に従い、生成・接続・寿命管理を手助けする道具 |

IoCを「インターフェースへ依存すること」、DIPを「VContainerを導入すること」と覚えないようにしてください。3つは関係しますが、答えようとしている問いが違います。

### 2.4 SOLIDとは

**SOLIDは、変更しやすいオブジェクト指向の設計を考えるための、5つの原則の頭文字です。** C#の文法や、入れれば動くライブラリの名前ではありません。

| 頭文字 | 名前 | 今回のコードで考えること |
|---|---|---|
| S | Single Responsibility Principle／単一責任の原則 | ダメージ計算、画面表示、CPUの技選択を、それぞれの変更理由で分ける |
| O | Open–Closed Principle／開放・閉鎖の原則 | 実行担当を書き換えず、選択クラスの追加で別のCPUを用意する |
| L | Liskov Substitution Principle／リスコフの置換原則 | 同じ約束として差し替えても、呼び出し側が期待する使い方を壊さない |
| I | Interface Segregation Principle／インターフェース分離の原則 | 技を選ぶ相手へ、不要な画面表示や保存の関数まで要求しない |
| D | Dependency Inversion Principle／依存性逆転の原則 | 技を選ぶ具体的クラスではなく、IBattleCommandSelectorへ依存する |

まずは名前を暗記するより、「この変更は、どの役割に置くと分かりやすいか」をコードと結び付けてください。今回の実装では、とくにS・O・Dを読み取り、L・Iも差し替えの条件として考えます。

### 2.5 単一責任は、関数を1つにする意味ではない

BattleRulesを変更するのは、技の条件やダメージ計算を変えたいときです。BattleViewを変更するのは、文字や色の見せ方を変えたいときです。CPUの技選択を変えるときは、選択クラスを変更します。

これらは、変更する理由が違います。1つに混ぜると、CPUの好みを変えただけなのに表示やダメージ計算まで影響しやすくなります。

同じ役割の中で複数の関数を持つことは問題ありません。今回の選択クラスも、技を決めるTrySelectCommandと、候補が使えるかを調べるCanUseを持ちます。

### 2.6 拡張する場所と、差し替えてよい条件

新しいCPUを作るたびに、BattleCpuControllerの中へCPUの種類ごとのifを増やす方法もあります。しかし、技を選ぶ仕事を別クラスへ分ければ、実行担当を保ったまま追加できます。選択クラスを作り、Rootの登録を変更する場所はあります。「既存のコードを一行も変えてはいけない」という意味ではありません。

差し替えた選択クラスには、約束を守る必要があります。例えば、エネルギー不足の必殺技を選んでtrueを返すと、後の実行で拒否され、CPUの進行が止まる原因になります。同じインターフェースを実装しただけで、正しく差し替えられるとは限りません。

そこで今回も、使えるかどうかをBattleRulesへ確認します。技の必要エネルギーをCPU側へ数字で書き直しません。

### 2.7 インターフェースを増やす前に考える

IBattleCommandSelectorは「技を選ぶ」という、CPUが必要な機能を表しています。この約束へ、HP表示、JSON保存、画面遷移まで追加すると、選択だけを行うクラスにも不要な実装を求めることになります。

一方で、すべてのクラスへ機械的にインターフェースを作ればよいわけでもありません。どの利用側が、どの機能を必要としているかを見て境界を決めます。

> **【2章のまとめ】**
>
> * IoCは制御の考え方、DIは相手を渡す方法、DIPは依存先についての設計原則。
> * SOLIDは、変更理由、拡張、差し替えの約束、必要な機能の範囲、依存先を考える指針。
> * 今回は技の選択を分け、実行担当を保ったままCPUを追加する。

<div style="page-break-after: always"></div>

## 3. VContainerは何をするのか

### 3.1 作り方の登録から、必要な相手を用意する

**VContainerは、必要な相手を登録内容から用意し、コンストラクターなどへ渡すDIコンテナです。**

今回の新しいCPUには、BattleRulesが必要です。VContainerへ「このRulesを使う」「IBattleCommandSelectorを求められたら、このクラスを作る」と登録します。取得するとき、VContainerがコンストラクターの引数を調べ、登録されたRulesを渡します。

| 処理 | 手動DI | 今回のVContainer |
|---|---|---|
| Rulesを選ぶ | Rootが用意する | Rootが用意したRulesを登録する |
| 選択クラスを作る | `new ChargeAndSpecialCommandSelector(rules)` | 型と寿命を登録しておく |
| CPUの実行担当へ渡す相手を取得 | 作った変数を使う | `Resolve<IBattleCommandSelector>()`で取得する |

作成の手助けを任せても、「どのクラスを使うか」「いつ使い終えるか」を設計する必要はあります。VContainerがゲームに最適な設計を自動で決めるわけではありません。

### 3.2 Register、RegisterInstance、As、Resolve

次は読み方の説明です。実際に入力する場所は5章で示します。

```csharp
builder.RegisterInstance(rules);
builder.Register<ChargeAndSpecialCommandSelector>(Lifetime.Scoped)
    .As<IBattleCommandSelector>();
```

| 記述 | 今回の役割 |
|---|---|
| builder | 作り方や使う相手を登録するためのもの |
| RegisterInstance(rules) | Rootがすでに作ったRulesを使うと登録 |
| Register<クラス>(寿命) | そのクラスの作り方と寿命を登録 |
| As<IBattleCommandSelector>() | インターフェースを要求されたときに、この登録を使う |
| Resolve<IBattleCommandSelector>() | 登録を使って、必要な相手を取得 |

通常の型登録では、Registerしただけで毎フレームクラスを作るわけではありません。今回の選択クラスは、最初にResolveされるときに作られます。ルールの登録がなければ、必要な引数をそろえられません。

Resolveは、今回のRootのような組み立ての場所で使います。CPUの内部で何度もコンテナへ取りに行くと、何が必要なクラスなのかがコンストラクターから読みにくくなります。取得した相手を、既存の引数でCPUへ渡しましょう。

### 3.3 LifetimeとLifetimeScope

Lifetimeは、同じ登録から作るインスタンスを、どの範囲で共有するかの指定です。LifetimeScopeは、その登録とコンテナの範囲を持つUnityのコンポーネントです。

| 寿命 | 基本的な意味 |
|---|---|
| Singleton | その登録について1つを共有。親子コンテナでは登録元の共有範囲に従う |
| Scoped | 同じスコープ内で1つを共有。別スコープでは別のものになる |
| Transient | 要求に応じて新しく作る |

Singletonを指定しても、どのプロジェクトからもアクセスできるstatic変数になるわけではありません。また、Scopedの「範囲」はC#の波かっこではなく、コンテナのスコープです。

今回は1戦ごとにLifetimeScopeを作り、選択クラスをScopedで登録します。同じ戦闘内で同じ登録をResolveすれば同じものを使い、再戦では新しいスコープから新しく作ります。

### 3.4 コンテナが所有するものを区別する

スコープで作られたScopedのオブジェクトがIDisposableを実装していれば、スコープ終了時にDisposeが呼ばれます。一方、RegisterInstanceで外から渡したものは、その外側で寿命を管理します。

今回のRulesはRootが作って渡し、選択クラスはコンテナが作ります。RulesはIDisposableを実装していません。Model・Presenter・CPU本体も、今回のコンテナへ移す対象には含めていません。第4回までのRootの終了処理をそのまま使います。

| 対象 | 作成・終了を担当する場所 |
|---|---|
| BattleRules | 既存のRoot。作成済みのものを登録 |
| ChargeAndSpecialCommandSelector | 今回のスコープ。コンストラクターへRulesを渡して作成 |
| BattleModel・BattlePresenter・BattleCpuController | 既存のRoot。現在の順序で初期化・Dispose |
| R3の購読 | 第4回で実装したPresenter.Dispose |

### 3.5 VContainer以外にもDIの道具はある

DIの考え方は、特定のライブラリだけに属するものではありません。ここでは名前と用途を知るために、ほかの選択肢を紹介します。比較のために全部を導入する作業は行いません。

| 方法・ライブラリ | 主な利用場面や特徴 | 今回の教材とのつながり |
|---|---|---|
| 手動DI | 自分でnewし、コンストラクターなどへ渡す | 現在のRootも使っている。少数のクラスなら関係を直接読める |
| VContainer | Unity向け。コンストラクター注入、スコープ、Unityの実行処理との連携を持つ | 今回は選択クラスの登録・取得と1戦分のスコープを学ぶ |
| Zenject／Extenject | Unity向け。Installerによる登録や、SceneContext・ProjectContextなどで構成を分ける | 同じ「作成と利用を分ける」考え方を、異なるAPIで表す |
| Microsoft.Extensions.DependencyInjection | .NETアプリで使われるDIの標準的な仕組み。サービスの登録と取得、寿命を扱う | Unity以外のC#でもDIを使う例になる |
| Autofac | .NET向けDIコンテナ。型の登録、モジュール、スコープなどを扱う | 登録と寿命管理という共通点を持つ、別の道具 |

ExtenjectはZenjectから派生したプロジェクトです。資料にZenjectの名前や名前空間が出てくる場合があります。同じ系列でも、使う版の説明を読む必要があります。

MicrosoftのDIやAutofacを追加しても、UnityのGameObjectやMonoBehaviourの扱いまで、そのまますべて連携するわけではありません。対応する実行環境や、Unityとの接続方法は別途考えます。表は人気順や性能の順位ではありません。

#### この授業でVContainerを使う理由

Unity向けのスコープを使い、今のCPUへ必要なRulesを渡す例を、少数の登録で作れるためです。クラスの設計だけでなく、1戦ごとの生成と片付けにも結び付けられます。

大切なのは、RegisterやAsという綴りだけを覚えることではありません。別のDIコンテナでも、「何を登録するか」「何を要求するか」「誰がいつ片付けるか」を読み取れるようにします。

> **【R3とVContainerも、役割が違う】**
>
> R3は、値の変化や出来事を知らせて処理へつなぐためのライブラリです。VContainerは、使う相手の作成と接続を手助けするDIコンテナです。今回も、VContainerへ変えたことだけでR3の購読が自動で管理されるわけではありません。どのクラスをコンテナが所有し、どこでDisposeするかを確認します。

### 3.6 VContainerを導入する

この教材では、APIをそろえるためVContainer 1.19.0を使います。UnityのPlayモードを止め、Package Managerの「＋」から「Git URLでパッケージを追加」を選び、次のURLを指定してください。

```text
https://github.com/hadashiA/VContainer.git?path=VContainer/Assets/VContainer#1.19.0
```

導入後のパッケージ名は`jp.hadashikick.vcontainer`です。ダウンロードとコンパイルの完了を待ちます。R3を入れたNuGetの画面へ、このGit URLを入力する手順ではありません。

`using VContainer;`で登録や属性、`using VContainer.Unity;`でLifetimeScopeを使います。usingは、導入済みの型を短い名前で書くための宣言です。usingを書くだけでライブラリをダウンロードするわけではありません。

> **【3章のまとめ】**
>
> * Registerで作り方、RegisterInstanceで用意済みの相手を登録する。
> * Asで要求する型との対応を決め、Resolveで取得する。
> * 寿命と所有者を決め、スコープへ登録したものと外側のものを区別する。

<div style="page-break-after: always"></div>

## 4. Rulesを受け取るCPUを作る

### 4.1 今回編集するファイル

スクリプトの基準フォルダーは`Assets/TurnForge/Scripts/`です。

| ファイル | 作業と役割 |
|---|---|
| `Battle/AI/ChargeAndSpecialCommandSelector.cs` | 新規作成。技を選ぶ。Rulesをコンストラクターで受け取る |
| `Composition/GameCompositionRoot.cs` | 変更。スコープの作成、登録、取得、終了を接続する |
| `Battle/AI/IBattleCommandSelector.cs` | 読む。技を選ぶ約束 |
| `Battle/AI/BattleCpuController.cs` | 読む。選択した技を共通のPresenterへ渡す |
| `Battle/Rules/BattleRules.cs` | 読む。CanExecuteで使用条件を確認する |

新しいCPUは、使えるなら必殺技、そうでなければチャージ、それもできなければ攻撃を選びます。攻撃・回復型との違いが、プレイ中にも見えるようにします。

### 4.2 新しい選択クラスを追加する

`Battle/AI`フォルダーに`ChargeAndSpecialCommandSelector.cs`を作り、次のコードを記述してください。**新規ファイルの全体**です。

```csharp
using TF.Battle.Commands;
using TF.Battle.Models;
using TF.Battle.Rules;
using VContainer;

namespace TF.Battle.AI
{
    /// <summary>
    /// チャージでエネルギーをため、必殺技を優先するCPU。
    /// </summary>
    public sealed class ChargeAndSpecialCommandSelector : IBattleCommandSelector
    {
        /// <summary>
        /// 技の使用条件を確認するルール。
        /// </summary>
        private readonly BattleRules _rules;

        /// <summary>
        /// 技の条件判定に使う相手を受け取る。
        /// </summary>
        /// <param name="rules">読み込み済みマスタを持つ戦闘ルール</param>
        [Inject]
        public ChargeAndSpecialCommandSelector(BattleRules rules)
        {
            _rules = rules;
        }

        /// <summary>
        /// 使える技を、必殺技・チャージ・攻撃の順に選ぶ。
        /// </summary>
        /// <param name="state">現在の戦闘状態</param>
        /// <param name="actor">技を選ぶ側</param>
        /// <param name="command">選んだ技</param>
        public bool TrySelectCommand(
            BattleState state, BattleSide actor, out BattleCommand command)
        {
            command = default;
            if (_rules == null || state == null || state.IsFinished
                || (actor != BattleSide.First && actor != BattleSide.Second)
                || state.ActionSide != actor)
            {
                return false;
            }

            if (CanUse(state, actor, BattleCommand.Special))
            {
                command = BattleCommand.Special;
                return true;
            }

            if (CanUse(state, actor, BattleCommand.Charge))
            {
                command = BattleCommand.Charge;
                return true;
            }

            if (CanUse(state, actor, BattleCommand.Attack))
            {
                command = BattleCommand.Attack;
                return true;
            }

            return false;
        }

        /// <summary>
        /// 今の番で候補の技を使えるか確認する。
        /// </summary>
        /// <param name="state">現在の戦闘状態</param>
        /// <param name="actor">行動する側</param>
        /// <param name="command">候補の技</param>
        private bool CanUse(BattleState state, BattleSide actor, BattleCommand command)
        {
            var request = new BattleActionRequest(actor, state.TurnNumber, command);
            return _rules.CanExecute(state, request);
        }
    }
}
```

### 4.3 コンストラクターとreadonlyを読む

`_rules`は、Rootが用意したルールを覚えるフィールドです。コンストラクターで受け取ったものを使い、このクラスの中で別のRulesを作りません。readonlyは、作成後にそのフィールドへ別のRulesを代入しないことを示します。

`[Inject]`は、VContainerへ注入に使うコンストラクターを示す属性です。1つだけのコンストラクターは属性なしでも解決できますが、ここでは実行ファイルのビルドで必要なコンストラクターを残す目的も含めて付けています。属性があっても、`new ChargeAndSpecialCommandSelector(rules)`で手動作成できます。

### 4.4 行動する側と実行担当を確認する

このクラスでは、Firstを自分、Secondを相手と決め付けていません。actorで渡された側の技を選びます。通常の対戦ではRootがSecondをCPUへ渡します。

TrySelectCommandは、渡されたstateを読みます。自分でHPを減らしたり、ターンを進めたりはしません。`command = ...;`で候補を決め、trueを返した後、既存のBattleCpuControllerが実行を依頼します。

### 4.5 CanUseは、既存のCanExecuteを呼ぶ補助関数

CanUseは今回このクラスへ追加したprivate関数です。stateとactorと候補の技からBattleActionRequestを作り、Rulesへ「実行できるか」を尋ねます。

BattleActionRequestのactorは指示を出す側、TurnNumberは今の番の番号、commandは技です。BattleRules.CanExecuteは状態を変えず、コスト不足や番の不一致などを調べます。

| CPUのエネルギー | 現在のマスタでの選択 | 考え方 |
|---|---|---|
| 0 | チャージ | 必殺技は使えず、チャージは使える |
| 1 | チャージ | まだ必殺技のコストに届かない |
| 2 | 必殺技 | 必要なエネルギーを持っている |
| 3 | 必殺技 | チャージより先に必殺技を調べる |

この表の2という値は現在のマスタです。選択クラスには`energy >= 2`と書かず、Rulesの判定を使っています。マスタのコストを変更しても、CPUの中の数字を別途合わせる必要がありません。

> **【4章のまとめ】**
>
> * 新しいCPUも、同じIBattleCommandSelectorの約束を実装する。
> * Rulesを受け取り、技を使えるかを尋ねる。
> * CPUは候補だけを選ぶ。計算・実行・R3の表示通知は既存の流れを使う。

<div style="page-break-after: always"></div>

## 5. VContainerでCPUの選択方法を接続する

### 5.1 usingとスコープのフィールドを追加する

`Composition/GameCompositionRoot.cs`を開いてください。既存ファイルの変更はdiffで示します。`+`は追加、`-`は削除、`@@`は変更位置の案内です。印をC#へ入力しないでください。

まず、ファイル先頭のusingの並びへ次を追加します。

```diff
@@ GameCompositionRoot.cs：ファイル先頭のusing一覧 @@
+using VContainer;
+using VContainer.Unity;
```

次に、クラス内の`_battleCpu`の宣言のすぐ下へ、今回のスコープを保持するフィールドを追加します。関数内には書きません。

```diff
@@ GameCompositionRoot：_battleCpuの宣言の下 @@
 private BattleCpuController _battleCpu;
+
+/// <summary>
+/// 1戦分のCPU選択処理を組み立てるスコープ。
+/// </summary>
+private LifetimeScope _battleScope;
```

### 5.2 用意済みのRulesと、選択クラスを登録する

同じファイルの`TryComposeBattle`で、`IBattleCommandSelector selector = new AttackOnlyCommandSelector();`を探してください。その行と直前のCPU選択についてのコメントを、次へ置き換えます。**この変更ブロックの全体**を示しています。

```diff
@@ TryComposeBattle：PresenterのTryInitialize成功後、CPUの生成より前 @@
-// CPUは通常攻撃を選択
-IBattleCommandSelector selector = new AttackOnlyCommandSelector();
+// 1戦分の選択処理を組み立てる。
+_battleScope = LifetimeScope.Create(builder =>
+{
+    builder.RegisterInstance(rules);
+    builder.Register<ChargeAndSpecialCommandSelector>(Lifetime.Scoped)
+        .As<IBattleCommandSelector>();
+}, "BattleScope");
+
+IBattleCommandSelector selector =
+    _battleScope.Container.Resolve<IBattleCommandSelector>();
```

rulesは、同じTryComposeBattleの前半で作成済みの変数です。現在のRootには、RulesのIsConfiguredを調べ、正しくない場合はfalseを返す処理もあります。それを残してください。

LifetimeScope.Createは、その場でスコープ用のGameObjectを作り、登録内容を使ってコンテナを組み立てます。`"BattleScope"`はHierarchyに表示される名前です。今回はコードで作るため、Editorで別のLifetimeScopeを手作業で配置する作業はありません。

`builder => { ... }`は、登録に使うbuilderを受け取るラムダです。Create時に実行され、毎フレーム呼ばれる処理ではありません。

### 5.3 登録からコンストラクターまでを追う

![1戦分のスコープで生成し、CPUへ渡す](Images/Lesson05/02-scope.svg)

1. RegisterInstanceで、同じ戦闘に使うrulesを登録する。
2. RegisterとAsで、インターフェースに対応する選択クラスを登録する。
3. ResolveでIBattleCommandSelectorを要求する。
4. VContainerが選択クラスのコンストラクターに必要なBattleRulesを調べる。
5. 登録済みのrulesを渡して、選択クラスを作る。
6. 取得した相手を、既存のBattleCpuControllerへ渡す。

取得したselectorを使う、次の既存部分はそのまま残します。

```csharp
// 既存部分。二重に追加しない。
_battleCpu = new BattleCpuController(
    _battleModel,
    _battleFlow,
    selector,
    BattleSide.Second,
    _battlePresenter.TryExecuteAsync);
```

ここは引き続き手動のコンストラクター注入です。選択クラスを作る部分はVContainerが担当し、CPU本体へ渡す部分は現在のRootが担当します。CPUの更新登録や、SetEnabledを呼ぶタイミングも残します。

### 5.4 再戦で前のスコープを終了する

同じファイルの`ReleaseBattle`へ進みます。最初に更新登録を外し、その下で`_battleCpu`をDisposeしてnullへ戻す既存のifがあります。そのifが閉じた直後へ、次を追加してください。

```diff
@@ ReleaseBattle：_battleCpuを終了するifの後、Viewの操作停止より前 @@
     _battleCpu.Dispose();
     _battleCpu = null;
 }
+
+// 利用するCPUを停止してから、選択処理のスコープを終了する。
+_battleScope?.Dispose();
+_battleScope = null;

 // 新しい画面操作を止める
```

`?.`は、スコープがまだ作られていない場合は呼び出しを行わない書き方です。途中までしか準備できなかった場合にも使います。Disposeを呼ぶとコンテナが終了し、スコープのGameObjectも破棄されます。

この後に続くPresenterのイベント解除・Dispose、第4回で追加したModelのDisposeは残してください。今回のスコープはそれらを作っていないため、代わりに終了してくれるものではありません。

### 5.5 登録内容を変えると、どこが変わるのか

今回の切り替えで、BattleCpuControllerのTrySelectCommand呼び出し、Presenterの実行、Rulesのダメージ計算、R3の表示処理を書き換えていません。変わったのは、CPUが技を頼む相手です。

これはDIとDIPを組み合わせた例です。コンテナの登録が具体的なクラスを選び、利用側にはIBattleCommandSelectorとして渡します。

同じスコープで同じ登録をResolveし直すと、Scopedの選択クラスは共有されます。再戦ではReleaseBattleの後に新しいスコープを作るため、別の選択クラスになります。今回の選択クラスには行動履歴を持たせませんが、今後1戦分の状態を持つ場合にも、範囲の区切りが重要になります。

### 5.6 登録の不足で動かない場合

| 症状 | 見る場所 |
|---|---|
| VContainerの型が見つからない | パッケージの導入完了と、ファイル先頭のusing |
| IBattleCommandSelectorを取得できない | Registerの後にAsで対応を登録したか |
| 選択クラスのBattleRulesを用意できない | 同じスコープのRegisterInstance(rules) |
| 新しいCPUへ変わらない | 手動のnewを残していないか。ResolveしたselectorをCPUへ渡しているか |
| 再戦のたびにBattleScopeが残る | ReleaseBattleのDisposeとnullへの代入 |
| CPUの行動だけ止まる | その技をCanUseで調べたか。既存のCPU更新登録を残したか |

登録不足は、組み立て方の間違いとして例外になることがあります。ここでtry/catchを増やして、欠けた相手のまま戦闘を続ける処理は作りません。どの型を用意できなかったかを読み、登録とコンストラクターを合わせます。

> **【5章のまとめ】**
>
> * Rootが1戦分のスコープを作り、既存のRulesとCPUの選択クラスを登録する。
> * Resolveした相手を、インターフェースとして既存のCPUへ渡す。
> * 更新登録とR3の寿命は現在の仕組みを使い、スコープは戦闘終了処理で片付ける。

<div style="page-break-after: always"></div>

## 6. 問題

以下はコードを書く問題です。本文で使った型・関数・既存の技の範囲で取り組みます。問題01・02を基本とし、問題全体の最後の4分の1は問題03の発展に使う想定です。

> **【問題01】登録を変え、以前のCPUへ差し替える（基本）**
>
> * [ ] TryComposeBattleのRegisterを、既存のAttackOnlyCommandSelectorを作る登録へ変更する。
> * [ ] Lifetime.ScopedとAs<IBattleCommandSelector>()は維持する。
> * [ ] BattleCpuControllerへ渡す型は、IBattleCommandSelectorのままにする。
> * [ ] 変更した登録のコメントに、CPU本体のコードを変更しなくてよい理由を1文書く。
>
> ヒント：AttackOnlyCommandSelectorは、現在のプロジェクトにある攻撃・回復型です。コンストラクター引数はありません。新しいクラスを作らず、Registerの型の指定を変えます。取り組んだ後は、問題02のためチャージ・必殺技型の登録へ戻してください。

---

> **【問題02】チャージ・必殺技型へ、回復の優先判断を加える（基本）**
>
> * [ ] ChargeAndSpecialCommandSelector.TrySelectCommandの引数チェックの後、必殺技の判定より前へ、自分の状態を取り出す処理を追加する。
> * [ ] actorがFirstならFirstCombatant、SecondならSecondCombatantを使う。
> * [ ] 自分のHPが最大HPの半分以下で、CanUseにHealを渡して使えると分かった場合は、回復を選んでtrueを返す。
> * [ ] 回復を選ばなかった場合は、本文の必殺技・チャージ・攻撃の順へ進む。
> * [ ] なぜ回復量や消費エネルギーの数字をここへ書かないかを、コメントに1文書く。
>
> ヒント：自分の状態を取り出す書き方は、既存のAttackOnlyCommandSelectorでも使っています。CanUseは4章で作った「条件をRulesへ尋ねる関数」です。今回の条件なら、`self.Hp <= self.MaxHp / 2`で半分以下を調べられます。回復量やHPの加算は、既存のBattleRulesが担当します。

---

> **【問題03】Inspectorの設定で、登録するCPUを切り替える（発展）**
>
> * [ ] GameCompositionRootの_secondCombatantIdの宣言の下へ、SerializeField付きのboolフィールド_useSpecialCpuを追加し、初期値をtrueにする。
> * [ ] フィールドへ、どちらのCPUを使う設定か分かるsummaryコメントを書く。
> * [ ] LifetimeScope.Createのラムダ内で、_useSpecialCpuがtrueならチャージ・必殺技型、falseなら攻撃・回復型を登録するif／elseを書く。
> * [ ] どちらの分岐もLifetime.ScopedとAs<IBattleCommandSelector>()を使い、同じスコープで2種類を同時登録しない。
> * [ ] RegisterInstance(rules)は分岐の外に1回だけ残し、ResolveとBattleCpuControllerの生成部分は共通にする。
>
> ヒント：SerializeFieldは、今のRootのキャラクターIDやViewの参照と同じ書き方です。if／elseの中で変えるのはRegisterするクラスです。実行中のコンテナを作り直す機能は追加しません。Playを止めて設定した値を、次にスコープを作るときに使う形にします。

---

## 参考資料

* [VContainer：DIとは](https://vcontainer.hadashikick.jp/about/what-is-di)
* [VContainer：コンストラクター注入](https://vcontainer.hadashikick.jp/resolving/constructor-injection)
* [VContainer：型と作成済みインスタンスの登録](https://vcontainer.hadashikick.jp/registering/register-type)
* [VContainer：寿命とスコープ](https://vcontainer.hadashikick.jp/scoping/lifetime-overview)
* [VContainer：導入方法](https://vcontainer.hadashikick.jp/getting-started/installation)
* [VContainer 1.19.0：LifetimeScope.CreateとDisposeの実装](https://github.com/hadashiA/VContainer/blob/1.19.0/VContainer/Assets/VContainer/Runtime/Unity/LifetimeScope.cs)
* [Robert C. Martin：SOLIDの原則について](https://blog.cleancoder.com/uncle-bob/2020/10/18/Solid-Relevance.html)
* [章立てと説明の構成を参考にした教材](https://github.com/tn-mai/OpenGL3D2023/blob/main/OpenGL3D_2023_04.md)
* [Martin Fowler：IoCとDependency Injection](https://martinfowler.com/articles/injection.html)
* [VContainer：メソッド注入](https://vcontainer.hadashikick.jp/resolving/method-injection)
* [VContainer：プロパティ・フィールド注入](https://vcontainer.hadashikick.jp/resolving/property-field-injection)
* [Extenject：Zenjectから派生したUnity向けDI](https://github.com/Mathijs-Bakker/Extenject)
* [Microsoft：.NETのDI](https://learn.microsoft.com/en-us/dotnet/core/extensions/dependency-injection/overview)
* [Autofac：公式導入資料](https://autofac.readthedocs.io/en/latest/getting-started/index.html)
