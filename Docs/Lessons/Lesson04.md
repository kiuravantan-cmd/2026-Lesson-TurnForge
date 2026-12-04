[TurnForge 第04回]

# R3で状態の変化を画面へ届ける

## 習得目標

HP・エネルギーが変わったときに画面へ知らせ、操作できるタイミングではボタンを使えるようにします。さらに、再戦やゲーム終了で1戦分の処理を片付けるときに通知の受け取りも止め、前の表示処理が残らないようにします。

* イベント通知とR3の違いを、値を送る側・受け取る側・終了する場所から説明できる。
* 今の状態を通知し、HP・エネルギーを同じ`BattleState`から表示できる。
* HPが変わるタイミングと、次の操作ができるタイミングを分ける。
* 購読を1回だけ作り、持ち主が終わるときに`Dispose`する。
* 課題では相手のHP警告、警告ログ、双方のHP通知を実装する。

## はじめに：R3とは

**R3は、値の変化や出来事の通知を受け取り、その値を使う処理をつなげて書くための、C#用のライブラリです。** Cysharpが開発・公開しています。

ライブラリとは、よく使う機能をまとめた追加のプログラムです。この授業では、R3本体とUnityとの連携用パッケージであるR3.Unityをプロジェクトへ追加して使います。

例えば、ゲームでHPが100から80へ減ったときには、HPの文字を80へ変える必要があります。さらにHPが25以下なら文字を赤くする、HPが変わったことをログへ出す、といった処理も考えられます。R3を使うと、HPの変化を知らせる入口から、それぞれに必要な処理をつなげられます。

| 受け取るもの | その値を使って行うこと |
|---|---|
| 新しいHP | HPの文字を更新する |
| HPが25以下かという結果 | 警告色へ変える、または通常色へ戻す |
| 前回と違うHP | ログへ出す |

このように、値の変化や出来事をきっかけとして処理を動かす考え方を、**リアクティブプログラミング**と呼びます。R3は、その考え方をC#で表現するための道具の1つです。

### この授業でR3を使う目的

HP表示だけなら、表示する関数を直接呼ぶ方法でも作れます。しかし、警告やログなどが増えると、「どの値を受け取るか」「同じ値でも処理するか」「いつ受け取りを終了するか」も考える必要があります。

今回は、その接続をR3で書き、**値を知らせる側と、その値を使う側を分けて組み立てる方法**を学びます。最初から関数名を覚えるのではなく、次の3つを順に追ってください。

1. 何が変わり、どんな値が通知されるか。
2. 受け取った値から、どの情報を取り出して何をするか。
3. その受け取りを、いつ終了するか。

このバトルでは、ダメージの計算や新しい戦闘状態の作成には既存の処理を使います。R3で学ぶのは、その状態をHP・エネルギー・ボタンの表示へ届ける部分です。

## 1. 状態の変化を通知する

### 1.1 表示を更新する仕組みを考える

これまではPresenterが「今表示し直そう」と考えた場所で`Render`を呼んでいました。今回はModelが「新しい状態になった」と知らせ、Presenterがそれを受け取って`Render`へ渡します。ModelにTextMeshProやボタンの参照を持たせる必要はありません。

![状態から表示までの流れ](Images/Lesson04/01-notification.png)

HPだけを別の場所で書き換えたり、エネルギーを別の計算で更新したりはしません。これまでどおりRulesが新しい`BattleState`を作り、その中にある両者のHP・エネルギー・防御・ターンをまとめて通知します。表示が同じ時点の値になるためです。

今回の資料は、**mainの攻撃・防御・チャージ・必殺技・回復が使えるコマンドバトル**を基準にしています。R3で変更するのは、確定した状態や操作可否を画面へ届ける部分です。技の効果とセーブ／ロードは、現在の処理を使います。

| コマンド | 今回の配布版での効果 | R3で注目する値 |
|---|---|---|
| 攻撃 | 相手へ20ダメージ。防御中の相手には10 | 相手のHP |
| 防御 | 次の自分の番まで、受けるダメージを半分にする | 防御状態・ターン。HPやエネルギーが同じでも状態全体は変わる |
| チャージ | エネルギーを1増やす。上限3では選べない | 自分のエネルギー |
| 必殺技 | エネルギー2を使って40ダメージ。防御中の相手には20 | 自分のエネルギーと相手のHP |
| 回復 | 自分のHPを10回復。最大HP100を超えない | 自分のHP。最大HPなら数値は同じ |

値は現在のマスターデータによるものです。表示用にもう一度ダメージやエネルギーを計算せず、Rulesが作った状態の値を使います。

### 1.2 通知を送る側と受け取る側を分ける

スクリプトの基準フォルダーは`Assets/TurnForge/Scripts/`です。

| ファイル | 役割と今回の変更 |
|---|---|
| `Battle/BattleModel.cs` | 現在の状態を保持する。`ReactiveProperty`による状態通知と終了処理を追加する |
| `UI/Battle/BattlePresenter.cs` | 操作・状態・表示をつなぐ。状態と操作可否を購読し、購読を終了する |
| `UI/Battle/BattleView.cs` | HP・エネルギー・結果文・ボタンを表示する。重ねていた`Render`を外し、警告色を切り替える入口を追加する |
| `UI/Battle/IBattleView.cs` | Presenterが使う表示の入口。警告表示の関数を追加する |
| `Composition/GameCompositionRoot.cs` | 1戦分のModelやPresenterを作り、片付ける。Modelの通知元を終了する呼び出しを追加する |

`BattleRules`は技の計算担当、`BattleFlowController`は入力受付と演出待ちの管理担当です。この2つの既存処理は今回書き換えません。保存用クラスにもR3の型を追加しません。

イベントでは、送る側がInvokeし、受け取る側が+=で関数を登録し、-=で解除します。例えばModelの`ActionResolved`は行動結果の通知、第3回の`PlayerTurnReady`は演出後の保存タイミングの通知でした。

R3では`Subscribe`で受け取り先を登録します。戻り値の`IDisposable`を`Dispose`すると、その受け取りを終了できます。`ReactiveProperty`は現在の値も持つので、登録した直後に今の値が届きます。

イベントもR3も、複数の相手へ知らせることができます。「イベントは1対1、R3は1対多」という違いではありません。R3ではSelectなどで必要な情報を取り出したり、終了する購読をまとめて管理したりしやすくなります。短い通知には、イベントのままの方が読みやすい場合もあります。

次は比較のための説明用コードです。今のファイルへ追加するコードではありません。nextStateはRulesが作った新しい状態、`HandleStateChanged`はそれを受け取る関数だと考えます。

```csharp
// イベント：送る側の宣言と通知。
public event UnityAction<BattleState> StateChanged;
StateChanged?.Invoke(nextState);

// イベント：受け取る側が登録し、終了時に解除。
model.StateChanged += HandleStateChanged;
model.StateChanged -= HandleStateChanged;
```

```csharp
// R3：送る側が値を更新すると、購読先へ届く。
_currentState.Value = nextState;

// R3：受け取りを登録し、戻り値で終了する。
var subscription = model.StateChanged.Subscribe(HandleStateChanged);
subscription.Dispose();
```

上のイベントの`StateChanged`という名前は、通知の役割を比べるために使っています。実際の移行コードはこの後の`BattleModel`にまとめています。イベントの宣言とR3の同名プロパティを同じクラスへ両方追加しないでください。

### 1.3 R3を使うと、何をどう書けるのか

#### 1.3.1 「値を変える」と「変わったことを知らせる」

相手から攻撃を受け、自分のHPが100から80になった場面を考えます。ゲームの中では、少なくとも次の処理が必要です。

1. 攻撃のダメージを計算し、HP80の状態を作る。
2. HP表示へ80を渡す。
3. HPが少なくなったかを調べ、必要なら警告色へ変える。

最初の計算は、これまでどおり`BattleRules`が担当します。今回学ぶのは、その後の「新しい値を、必要な処理へ届ける」部分です。

普通の変数へ80を代入しても、その変数を使う画面や警告処理が自動で呼ばれるわけではありません。どこかで表示関数を呼ぶ、毎フレーム値を読みに行く、イベントで知らせる、といった接続が必要です。

**R3は、通知される値と、その値を受け取る処理をつなぐためのC#ライブラリです。** R3がHPを減らしたり、TextMeshProへ自動で文字を書いたりするわけではありません。こちらで「何を通知するか」「受け取ったら何をするか」を書きます。

今回のように、値の変化をきっかけとして処理をつなぐ考え方を、リアクティブプログラミングと呼びます。最初は「変化を知らせ、それを受け取って動く書き方」と捉えてください。

例えば、同じ状態通知から通常のHP表示と警告表示を分けられます。Modelが「HPの文字を変える相手」「警告色を変える相手」をそれぞれ覚える必要はありません。Presenterが、それぞれの受け取り方をつなぎます。

#### 1.3.2 通知を、時間に沿って並ぶ値として見る

リストの`100, 80, 25`は、すでにそろっている値です。一方、ゲーム中のHPは、最初に100、その後に攻撃を受けて80、さらに戦闘が進んで25、というように時間が進むにつれて届きます。

このような通知の流れを「ストリーム」と呼ぶことがあります。難しい特別な入れ物を想像する必要はありません。「今後、値が届く入口」と考えましょう。

| 言葉 | この授業での意味 | バトルでの例 |
|---|---|---|
| 通知元 | 値を知らせる側 | Modelが持つ`_currentState` |
| 通知される値 | そのとき受け取るデータ | 新しい`BattleState` |
| 購読 | 通知されたときに呼ぶ処理を登録すること | Presenterの`Subscribe` |
| 購読先 | 届いた値を使う処理 | `HandleStateChanged`や警告表示 |
| 購読終了 | 登録した受け取りを止めること | 購読の`Dispose` |

R3の`Observable<T>`は、T型の値を受け取る入口を表す基本の型です。例えば`Observable<int>`なら整数、`Observable<bool>`ならtrue／falseが流れます。`T`は「どの型の値を扱うか」を入れる場所です。

「通知を受け取る入口」と「値を覚える入れ物」は、同じ意味ではありません。普通の`Observable<T>`という型だけで、現在値の保持や、登録直後の通知が必ず行われるわけではありません。今回使う`ReactiveProperty<T>`には、その両方の機能があります。

> **【「攻撃された」と「今のHP」は違う】**
>
> 「攻撃された」は起きた出来事、「今のHPは80」は現在の状態です。攻撃でHPが変わらなかったとしても、攻撃が起きた事実は消えません。今回のR3は、主に現在の状態を表示へ届けるために使います。行動結果の`BattleResult`、状態の`BattleState`、演出後の区切りの`PlayerTurnReady`は、役割を分けて読みましょう。

#### 1.3.3 ReactivePropertyは、現在値と変更通知を持つ

`ReactiveProperty<int>`は、整数の現在値を持ち、その値を更新したことを知らせられる型です。次は読み方を比べるための例で、バトルのコードへ追加するものではありません。

```csharp
// 通常の変数。80を代入しても、表示処理の登録先はない。
int hp = 100;
hp = 80;

// 現在値と通知元を用意する。表示先への接続は別途必要。
var reactiveHp = new ReactiveProperty<int>(100);
reactiveHp.Value = 80;
```

`new ReactiveProperty<int>(100)`の100は最初の値、`Value`はその入れ物が持つ現在値です。`Value`へ違う値を代入すると、登録済みの購読先へその値が届きます。今回の標準的な使い方では、同じ値をもう一度代入しても通知しません。

ただし、R3が普通の変数やオブジェクトの中身を自動で見張っているわけではありません。バトルでは、`BattleRules`が作った新しい状態をModelが`_currentState.Value`へ入れることが、通知のきっかけです。

`ReactiveProperty<BattleState>`で通知する場合、受け取る値はHP1つではなく`BattleState`全体です。そこには自分と相手のHP・エネルギー・防御・ターンがまとまっています。HPが変わらない防御やチャージでも、新しい状態が作られれば状態全体は届きます。

#### 1.3.4 Subscribeは「届いたら呼ぶ関数」を登録する

次の1行では、値が届くたびに実行する処理を登録しています。これは後で書くサンプルの一部です。

```csharp
var subscription = _hp.Subscribe(hp => Debug.Log($"実験HP: {hp}"));
```

左から順に読んでみましょう。

| 記述 | 何をしているか |
|---|---|
| `_hp` | この通知元から受け取る |
| `.Subscribe(...)` | 通知されたときに呼ぶ処理を登録する |
| `hp => ...` | 届いた整数を`hp`という名前で受け取る |
| `Debug.Log(...)` | 今届いた整数をログへ出す |
| `subscription` | この受け取りを終了するための手掛かりを覚える |

`subscription`へHPが入るわけではありません。返ってくるのは`IDisposable`で、`subscription.Dispose()`を呼ぶと、この受け取りだけを終了できます。

`Subscribe(HandleStateChanged)`と書く方法もあります。これは「値が届いたら、その値を引数にして`HandleStateChanged`を呼ぶ」という登録です。ラムダで`Subscribe(state => HandleStateChanged(state))`と書くのと同じ役割です。登録したい関数名の後ろへ、自分で引数のない`()`を足す書き方とは区別してください。

`ReactiveProperty`では、**Subscribeを呼んでいる最中に現在値が1回届きます。** 最初のHP100は、攻撃された結果ではありません。購読直後に現在のHPを表示できるようにするための通知です。

例えば、購読する前にHPが100から80へ変わっていた場合、登録直後には現在値80が届きます。過去の100と、その間に起きたすべての変更を順番に再生する仕組みではありません。これが、セーブから戻したHPを初回表示できる理由です。

#### 1.3.5 イベントと比べて、どこが変わるのか

イベントでも、HP表示・警告・ログへ通知できます。R3へ変更する理由は、イベントでは通知できないからではありません。受け取った値の変換や条件、購読終了を、つながった処理として表現することを学ぶためです。

| 見る点 | C#イベント | 今回のR3の書き方 |
|---|---|---|
| 受け取りを登録 | `+=`で関数を登録 | `Subscribe`で登録 |
| 現在値を持つ | イベント自身は持たない。別途状態を読む | `ReactiveProperty`が持つ |
| 登録直後の現在値 | 自分で取得して表示する処理が必要 | `ReactiveProperty`から届く |
| 欲しい値への変換 | 受け取った関数の中などに書く | `Select`でつなげられる |
| 同じ値を省く | 前回値の保持と比較を自分で書く | `DistinctUntilChanged`でつなげられる |
| 受け取りを終了 | 同じ関数を`-=`で外す | 購読の`Dispose`を呼ぶ |

R3も、どこで購読を始め、どこで終了するかは自分で決めます。ライブラリを入れるだけで、二重登録や終了漏れがすべて解消するわけではありません。

今回も、ボタンの`CommandSelected`や、演出後の`PlayerTurnReady`はイベントのまま使います。状態通知をR3へ変えることと、プロジェクト内のイベントを全部置き換えることは別です。

#### 1.3.6 Selectで、必要な値へ変換する

Modelから届くのは`BattleState`です。しかし、HPのログだけを出したい処理には、HPの整数があれば十分です。そこで`Select`を使います。

```csharp
// 読み方の例。必須の購読は3章で実装する。
_model.StateChanged
    .Select(state => state.FirstCombatant.Hp)
    .Subscribe(hp => UnityEngine.Debug.Log($"HP通知: {hp}"))
    .AddTo(_subscriptions);
```

`state`は届いた`BattleState`、`state.FirstCombatant.Hp`はそこから取り出した自分のHPです。Selectの前は`BattleState`の通知、後ろは`int`の通知として読めます。元の状態を書き換えたり、相手のHPを削ったりする処理ではありません。

警告を作るときは、整数の代わりにboolへ変換します。条件の結果がtrueなら警告、falseなら通常表示です。つまり、同じ状態通知から「HPの整数」と「警告するかどうか」を別々に取り出せます。

#### 1.3.7 DistinctUntilChangedは、何を比べているのか

`Select`だけでは、HPが同じ状態が届いたときも、そのHPが先へ流れます。HPが同じならログを増やしたくない場合、HPを取り出した後に`DistinctUntilChanged`を置きます。

警告では、HPからboolへ変換した後に置きます。次のようにHPが変わったとしましょう。

![HPを取り出し、警告へ変換して同じ値を省く](Images/Lesson04/05-r3-stream.svg)

| 受け取ったHP | HP25以下か | 警告用DistinctUntilChangedの先へ届く値 |
|---|---|---|
| 100 | false | false。最初の値は通す |
| 80 | false | 届かない。直前と同じfalse |
| 25 | true | true。falseから変わった |
| 20 | true | 届かない。直前と同じtrue |
| 26 | false | false。trueから変わった |

ここで省いているのは、**その購読の、直前と同じ値**です。一度でも出た値をすべて記録して省く処理ではありません。最後のfalseは、最初にも出ていますが、直前のtrueと違うので届きます。

置く位置にも意味があります。`Select`でHPへ変換した後なら整数、警告へ変換した後ならboolを比べます。状態全体の前に置いても、このプロジェクトの`BattleState`のHPだけを自動で比較してくれるわけではありません。

また、通常のHP表示に使う購読と、警告用の購読は別です。HP25から20では、通常の表示は20へ変わります。警告用の購読だけが、同じtrueを省きます。

> **【同じ値を省くと困る通知もある】**
>
> 決定ボタンを2回押した事実を扱う場合、両方をtrueとして通知し、同じ値を省くと2回目を落としてしまいます。状態の「今、押されているか」と、出来事の「押した」を分けて考えましょう。今回は入力の仕組みを変更せず、状態表示の購読へ使います。

#### 1.3.8 SubscribeとAddToは、いつ動くのか

次のつながりは、値が来るたびに購読を作り直す意味ではありません。

```csharp
// 読み方の例。変換・受け取り・終了の担当を順につなぐ。
_model.StateChanged
    .Select(state => state.FirstCombatant.Hp)
    .DistinctUntilChanged()
    .Subscribe(hp => UnityEngine.Debug.Log($"HP通知: {hp}"))
    .AddTo(_subscriptions);
```

このコードを最初に実行するとき、通知元から整数へ変換し、同じ値を省き、ログへ渡す、という接続を作ります。Subscribeで登録が行われ、その返した購読をAddToで終了管理の箱へ入れます。

その後に値が届いたときは、登録済みのSelect・比較・ログ処理が動きます。通知のたびに、このコード全体を実行してSubscribeやAddToを増やす必要はありません。

| いつ | 動くこと |
|---|---|
| Presenterの初期化 | 接続を作り、Subscribeで登録し、AddToで購読を箱へ入れる |
| 登録の最中 | ReactivePropertyの現在値がSelect・比較・受け取りへ届く |
| 行動が成立した後 | 新しい状態が、すでに登録した処理へ届く |
| Presenterの終了 | 箱のDisposeで、入れていた購読をまとめて終了する |

登録直後の現在値は、Subscribeが返ってAddToへ進む前に届きます。このためPresenterでは、`_isInitialized = true;`にした後で購読を作ります。初回通知から呼ばれる表示関数も、初期化時に実行される処理として読む必要があります。

`AddTo(_subscriptions)`は「通知された後に何かを表示する関数」ではありません。受け取りをどこで終えるかを管理するための接続です。

#### 1.3.9 読み取り専用と購読終了を区別する

Modelの中では`ReactiveProperty<BattleState>`を持ち、外へは`ReadOnlyReactiveProperty<BattleState>`として公開します。ModelだけがValueを更新し、Presenterは読み取りと購読を行う、という役割を示すためです。

読み取り専用にしても、状態が永遠に同じ値になるわけではありません。Modelが状態を更新すると、新しい値は外へ届きます。外から通知元のValueを書き換える入口を見せない、という意味です。読み取り専用の入口で現在値を読むプロパティ名は`CurrentValue`です。今回の既存コードは、引き続きModelの`CurrentState`を使います。

終了についても、次の2つを分けてください。

| 終了するもの | 例 | 何が終わるか |
|---|---|---|
| 1つの購読 | `subscription.Dispose()` | その受け取りだけを終了。他の購読や通知元は使える |
| 通知元 | Modelの`_currentState.Dispose()` | その通知元を終了し、残っていた購読も終了する |

`IDisposable`は、Disposeで終了処理を呼べることを表す型です。GameObjectのDestroyや、セーブデータの削除と同じ意味ではありません。CompositeDisposableは、終了する購読をまとめて持つ箱です。4章では「Presenterが購読を終了し、その後でModelの通知元を終了する」という順序を実装します。

### 1.4 R3をプロジェクトへ追加する

R3本体とUnity用のR3.Unityは別の導入手順です。using R3;を書くだけでは使えません。講師が導入を案内するので、全員同じバージョンにそろえます。

* NuGetForUnityを導入し、NuGetの管理画面からR3 1.3.1を入れる。依存パッケージも一緒に入る。
* Package ManagerのGit URLからR3.Unityを追加する。授業用の指定URLは下に記載。
* コンパイルが終わってから作業する。R3.Unityだけを入れてR3本体を省かない。
* 開始・再開と、攻撃・防御・チャージ・必殺技・回復が動く配布版を使う。パッケージ以外の既存ファイルは授業中に編集する。

```text
NuGetForUnity（未導入の場合）
https://github.com/GlitchEnzo/NuGetForUnity.git?path=src/NuGetForUnity#v4.5.0

R3.Unity
https://github.com/Cysharp/R3.git?path=src/R3.Unity/Assets/R3.Unity#1.3.1
```

#### 1.4.1 NuGetForUnityがまだ入っていない場合

NuGetForUnityは、UnityのプロジェクトへNuGetのライブラリを入れるための道具です。この道具を入れただけでは、R3本体はまだ入りません。上部メニューにNuGetがある人は、この準備を飛ばして次へ進みます。

1. UnityのPlayモードを止め、Package Managerを開く。
2. 「＋」から「Add package from git URL...」を選ぶ。Unityの表示言語によっては「Git URLからパッケージを追加」の表記になる。
3. 上に記載したNuGetForUnityのURL（末尾が#v4.5.0のもの）を貼り付け、Addを押す。
4. ダウンロードとコンパイルが終わるまで待つ。Unityの上部メニューにNuGetが追加されたら、次の手順へ進む。

#### 1.4.2 R3コアモジュールをNuGetForUnity経由で導入する

ここで入れるパッケージ名はR3です。`ReactiveProperty`や`Subscribe`など、今回C#から使う本体に当たります。R3.UnityはUnityとの連携用で、この後に別途追加します。Visual Studio側の「NuGetパッケージの管理」ではなく、Unity Editorのメニューから操作します。

1. Unityの上部メニューで「NuGet → Manage NuGet Packages」を開く。
2. 開いた画面のOnlineタブを選び、Search欄にR3と入力する。Show Prereleaseはオフにして、正式版だけを表示する。必要ならRefreshを押し、検索結果が出るまで待つ。
3. 検索結果から、パッケージ名がR3の項目を選ぶ。名前にR3が含まれている別の拡張パッケージを選ばない。
4. Installの近くにあるバージョンの一覧から、授業で使う1.3.1を選ぶ。新しいバージョンが表示されても、この授業では指定版にそろえる。
5. Installを押す。R3が必要とする依存パッケージも導入されるので、そのまま完了を待つ。途中でUnityを閉じたり、別のパッケージを続けて追加したりしない。
6. Installedタブを開き、R3と導入したバージョン1.3.1が表示されていることを見る。既にこの版が入っている人は、入れ直さない。違う版の場合は講師に伝える。
7. Unityのコンパイルが終わるまで待ち、Consoleに赤いエラーが出ていない状態にする。これでR3コアの導入が終わる。

#### 1.4.3 続けてR3.Unityを入れる

1. Package Managerを開き、「＋」からGit URLで追加する項目を選ぶ。
2. 上に記載したR3.UnityのURL（末尾が#1.3.1のもの）を貼り付け、Addを押す。既に同じ版がある場合は追加しない。
3. 追加とコンパイルの完了を待つ。R3本体とR3.Unityの両方がそろってから、1.5節のサンプルを作る。

導入後は、この資料のR3NotificationSampleを使います。using R3;や`ReactiveProperty`<int>がエラーにならず、Play時にConsoleへ100、80が出れば、授業で使う基本的な通知を動かせています。

#### 1.4.4 メニューやパッケージが見つからないとき

* NuGetメニューがない：NuGetForUnityの追加とコンパイルが完了しているか、先に出ているConsoleの赤いエラーがないかを見る。R3の検索はPackage Managerではなく、NuGetの管理画面で行う。
* R3が検索結果に出ない：Onlineタブ、検索文字、インターネット接続を見てからRefreshする。検索先の設定を変更している場合は講師へ伝える。
* using R3;がエラーになる：R3.Unityだけでなく、NuGet側のInstalledにもR3があるかを見る。Unityがまだコンパイル中なら完了を待つ。
* 別PCで開いた後に依存パッケージがない：講師の配布方法を確認し、必要に応じてUnityの「NuGet → Restore Packages」で復元する。DLLを探して何重にもコピーしない。

> **【コードの差分について】**
>
> 既存ファイルを編集するコードはdiff形式で示します。各ブロックの直前にファイル名を記載し、@@の行で変更する関数や場所を示します。
>
> * -で始まる赤い行：今あるコードから削除する。
> * +で始まる緑の行：その位置へ追加する。
> * 先頭が空白の行：位置を探すために載せた、残すコード。
> * @@の行：変更場所の案内。C#のコードとして書かない。
>
> 先頭の+や-は差分の印なので、C#ファイルには入力しません。「-と+の組」は行の置き換えです。+だけなら追加、-だけなら削除です。掲載していない既存の処理は残します。これは授業で変更場所を探すための抜粋で、git applyに渡すパッチではありません。コメントや空白の表記が少し違う場合は、関数名と処理の行を目印にします。

### 1.5 現在値と変更通知を小さなプログラムで試す

新しいMonoBehaviourのR3NotificationSample.csを、Assets/TurnForge/Scripts/Lessonsへ作ります。既存スクリプトには書きません。Mainシーンの空のGameObjectへ付け、PlayするとConsoleへ値が出ます。終了後はこのサンプルを無効にして、バトルのログと混ざらないようにします。

```csharp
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
```

Consoleに出る値は100、80です。最初の100は攻撃の通知ではなく、購読した直後の現在値です。2回目の80は同じ値なので通知されず、60は購読を終えた後なので届きません。

hp => Debug.Log(...)のhpは届いた値を受け取る変数です。=>の右側が、その値を受け取ったときの処理になります。subscriptionは受け取りを終了するための手掛かりで、HPの値そのものではありません。

それぞれの行を実行したとき、入れ物の値と受け取りは次のように変わります。

| 実行する行 | 実行後のValue | この購読に届くもの | 理由 |
|---|---|---|---|
| `new ReactiveProperty<int>(100)` | 100 | まだ届かない | まだ受け取りを登録していない |
| `_hp.Subscribe(...)` | 100 | 100 | 登録直後の現在値 |
| `_hp.Value = 80;` | 80 | 80 | 100から違う値へ変わった |
| 2回目の`_hp.Value = 80;` | 80 | 届かない | 同じ値なので通知しない |
| `subscription.Dispose();` | 80 | 届かない | この受け取りを終了するだけで、HPは変更しない |
| `_hp.Value = 60;` | 60 | この購読には届かない | 値は変わるが、購読は終了済み |

ここでは、購読を終了した後もHPの値は60へ変わっています。「受け取りを止める」と「値を更新できなくする」は同じ操作ではありません。最後にOnDestroyで通知元の`_hp`も終了します。

> **【最初の100が出ない場合に見る場所】**
>
> 通知元の作成、Subscribeの登録、Valueへの代入の順を見てください。先に80へ変えてから購読した場合、最初に届く値は80です。また、Subscribeを何も登録していない状態でValueだけ変えても、表示やログの処理は呼ばれません。


> **【1章のまとめ】**
>
> * イベントもR3も、送る側と受け取る側を分けて通知できる。
> * `ReactiveProperty`は現在値を持ち、購読した直後にもその値を届ける。
> * `Subscribe`で受け取りを始め、戻り値の`Dispose`で受け取りを終える。

<div style="page-break-after: always"></div>

## 2. BattleModelに状態通知を追加する

`Assets/TurnForge/Scripts/Battle/BattleModel.cs`を開いてください。これから示す差分を上から順に反映してください。使っていない第4回TODOや、その下に残ったreturn falseは削除します。Rulesの計算や、差分に載っていない既存の処理は残します。

* _currentStateを`BattleState`から`ReactiveProperty`<`BattleState`>へ変更する。
* `CurrentState`はValueを返し、既存のFlow・CPU・保存処理がそのまま読めるようにする。
* `StateChanged`を追加し、Presenterが読む入口を作る。
* `ActionResolved`の宣言とInvokeを削除する。プロジェクト内で購読していた場合は、その購読も削除する。今回の例では通知元を2系統に増やさない。
* `TryExecute`の成功時だけValueへ結果を入れる。失敗した要求では通知しない。
* `IDisposable`・_isDisposed・`Dispose`を追加する。実際に呼ぶ場所は4章で接続する。

### 2.1 通知元を終了できるクラスにする

まず、Modelが持つ通知元を終了できるようにします。`BattleModel.cs`を開き、ファイル先頭とクラス宣言を次のように変更してください。`IDisposable`を付けた時点では、後で追加する`Dispose`がないというエラーが出ます。2.5節まで続けて実装します。

```diff
@@ ファイル先頭：usingを追加・削除 @@
+using System;
+using R3;
 using TF.Battle.Commands;
 using TF.Battle.Models;
 using TF.Battle.Rules;
-using UnityEngine.Events;

@@ BattleModelのクラス宣言 @@
-public sealed class BattleModel
+public sealed class BattleModel : IDisposable
```

### 2.2 現在状態を通知できる入れ物へ変更する

通知されるたびに別のHPを計算するのではなく、Rulesが作った`BattleState`を1つの入れ物に保持します。外のクラスには、読み取りと購読の入口だけを見せます。

_rulesはそのまま残します。_currentStateの型、`CurrentState`、`ActionResolved`の部分を変更します。

```diff
@@ BattleModel：クラス内のフィールド・プロパティ @@
-private BattleState _currentState;
+private readonly ReactiveProperty<BattleState> _currentState;
+
+/// <summary>
+/// このModelが終了したか。
+/// </summary>
+private bool _isDisposed;

-public BattleState CurrentState => _currentState;
+public BattleState CurrentState => _currentState.Value;

 /// <summary>
-/// 実行できる行動の結果を適用した後に通知
+/// 外から値を設定できない、状態の通知元。
 /// </summary>
-public event UnityAction<BattleResult> ActionResolved;
+public ReadOnlyReactiveProperty<BattleState> StateChanged => _currentState;
```

### 2.3 初期状態をReactivePropertyへ入れる

次に、コンストラクターを変更してください。新規開始でも再開でも、引数の`initialState`には、これから使う戦闘状態が入っています。その状態を通知元の最初の値にします。

```diff
@@ BattleModel(BattleRules rules, BattleState initialState)の中 @@
 _rules = rules;
-_currentState = initialState;
+_currentState = new ReactiveProperty<BattleState>(initialState);
```

### 2.4 行動が成立したときに状態を更新する

両方の関数にあるnullの判定を変更します。_currentStateが入れ物になるので、状態を読む場所は`CurrentState`へそろえます。

```diff
@@ CanExecute(BattleSide actor, BattleCommand command) @@
-if (_rules == null || _currentState == null)
+if (_isDisposed || _rules == null || CurrentState == null)
 {
     return false;
 }

-var request = new BattleActionRequest(actor, _currentState.TurnNumber, command);
-return _rules.CanExecute(_currentState, request);
+var request = new BattleActionRequest(actor, CurrentState.TurnNumber, command);
+return _rules.CanExecute(CurrentState, request);

@@ TryExecute(BattleActionRequest request, out BattleResult result) @@
 result = null;
-if (request == null || _rules == null || _currentState == null)
+if (_isDisposed || request == null || _rules == null || CurrentState == null)
 {
     return false;
 }

-if (!_rules.TryExecute(_currentState, request, out result))
+if (!_rules.TryExecute(CurrentState, request, out result))
 {
     return false;
 }

-_currentState = result.NextState;
-ActionResolved?.Invoke(result);
+// Valueの置き換えで、状態の更新と通知を行う。
+_currentState.Value = result.NextState;
 return true;
```

_rulesはこれまでの計算担当、initialStateは初期値または第3回で復元した状態です。コンストラクターはこの状態を入れ物へ入れます。これだけでは「保存したファイルから読む」処理を追加したことにはなりません。

`StateChanged`は入れ物を新しく作る関数ではありません。同じ_currentStateを読み取り用の型で返しています。呼ぶたびに別の通知元ができるわけではありません。

`TryExecute`はrequestという行動の指示を受け、out resultへ結果を返す既存の入口です。成功後に_currentState.Valueへ代入すると、購読中の関数がその場で呼ばれます。これは次のUpdateまで待つ処理ではありません。

今回の`BattleState`は値を書き換えず、新しいオブジェクトへ置き換えます。HPが同じでもターンが違う新しい`BattleState`なら通知されます。`ReactiveProperty`<`BattleState`>が、内部のHPまで自動で見比べてくれるわけではありません。

> **【以前のコメントも変更する】**
>
> `BattleModel.TryExecute`に、第1回の「ActionResolvedを通知する」というコメントが残っていたら削除してください。この章ではイベントを削除し、`_currentState.Value`の更新で通知する形へ変更しています。末尾に残る第4回のTODOと到達しない`return false;`も削除します。ルール呼び出しに失敗した場合の`return false;`は残してください。

### 2.5 Modelの通知元を終了する

Modelを使わなくなった後も通知元を残す必要はありません。`Dispose`を追加し、同じModelに2回呼ばれても1回だけ終了するようにします。

`TryExecute`の閉じる}の下、`BattleModel`クラスの最後の}より上へ追加します。既存の関数の中には入れません。

```diff
@@ BattleModel：TryExecuteの下へ追加 @@
+/// <summary>
+/// このModelの状態通知を終了する。
+/// </summary>
+public void Dispose()
+{
+    if (_isDisposed)
+    {
+        return;
+    }
+
+    _isDisposed = true;
+    _currentState.Dispose();
+}
```

> **【2章のまとめ】**
>
> * `CurrentState`は現在の`BattleState`を返し、既存のCPUや保存処理からも読める。
> * `StateChanged`は通知を受け取る入口。行動が成立したときだけValueを置き換える。
> * 通知元を終える`Dispose`をModelに追加した。実際の呼び出しは4章で接続する。

<div style="page-break-after: always"></div>

## 3. 状態通知を画面へつなぐ

ここからは、通知された状態をPresenterで受け取って画面へ渡します。R3へ変えることでHPの計算場所を移す必要はありません。Modelの更新、画面の表示、次の操作の受付を順に分けて考えます。

### 3.1 Presenterで通知を受け取る

Viewは文字やボタンを表示し、Modelは今の状態を持ちます。その間で「どの通知を、どの表示へ渡すか」を決めるのがPresenterです。今回もModelから`BattleView`を直接呼びません。

![状態通知・演出・保存の順序](Images/Lesson04/02-timing.png)

HPとエネルギーは同じ`StateChanged`で届き、既存の`Render`が両者の現在値と最大値を表示します。操作できるかは、HPの変更だけでは決まりません。自分の番か、演出中か、戦闘終了かも含めてPresenterの`CanAcceptPlayerInput`で決めます。

次に`Assets/TurnForge/Scripts/UI/Battle/BattlePresenter.cs`を開いてください。先頭にusing R3;を追加し、クラス内の_lifeTimeCtsのすぐ下へ次の2つを追加します。関数の中には書きません。

```diff
@@ BattlePresenter.cs：ファイル先頭 @@
+using R3;

@@ BattlePresenter：_lifeTimeCtsのすぐ下 @@
 private readonly CancellationTokenSource _lifeTimeCts = new CancellationTokenSource();
+
+/// <summary>
+/// このPresenterが受け取るR3の購読をまとめる。
+/// </summary>
+private readonly CompositeDisposable _subscriptions = new CompositeDisposable();
+
+/// <summary>
+/// この画面から今操作できるかを通知する。
+/// </summary>
+private readonly ReactiveProperty<bool> _canAcceptInput = new ReactiveProperty<bool>(false);
```

_subscriptionsはこのPresenterが作った受け取りの一覧、_canAcceptInputは今この画面から操作できるかを持つ通知元です。falseは操作不可、trueは操作可能です。技ごとの使用条件は既存の`SetCommandEnabled`で扱い、操作全体のtrueだけで全ての技を使えるようにはしません。

### 3.2 初期化時に購読を登録する

同じファイルの`TryInitialize`で、既存のイベント3つの登録と_isInitialized = true;は残します。その直後の`Render`・`SetSelectedCommand`・`RefreshInput`の3行を、次へ置き換えます。return true;は残します。

```diff
@@ BattlePresenter.TryInitialize：_isInitialized = true;の直後 @@
 _isInitialized = true;

-_view.Render(_model.CurrentState);
+// 操作可否の現在値を受け取り、以後の変化を表示へ渡す。
+_canAcceptInput
+    .Subscribe(_view.SetInputEnabled)
+    .AddTo(_subscriptions);
+
+// 最初に現在の状態を受け取り、その後も変更を受け取る。
+_model.StateChanged
+    .Subscribe(HandleStateChanged)
+    .AddTo(_subscriptions);

 _view.SetSelectedCommand(_selectedCommand);
-RefreshInput();
 return true;
```

最初に操作可否を購読し、初期値falseをViewへ渡します。次に状態を購読すると、その場で現在の`BattleState`が`HandleStateChanged`へ届きます。この関数が初回の`Render`と`RefreshInput`を行うので、別の初回`Render`を残さないようにします。

`Subscribe`(_view.`SetInputEnabled`)は「boolが届いたら、そのboolを引数として`SetInputEnabled`を呼ぶ」という書き方です。`Subscribe`(enabled => _view.`SetInputEnabled`(enabled))と同じ役割です。`AddTo`は通知の後に呼ばれる処理ではなく、返された購読を箱へ登録しています。

### 3.3 届いた状態を表示する

同じファイルで、`TryInitialize`の閉じる}の下、`HandleCommandSelected`のコメントより上へ追加します。stateは通知で届いた`BattleState`です。`Render`は既存のHP・エネルギー・ターン表示、`RefreshInput`は既存の技の条件と選択の更新です。

```diff
@@ BattlePresenter：TryInitializeの下へ追加 @@
+/// <summary>
+/// HP・エネルギー・ターンを表示し、操作の条件を更新する。
+/// </summary>
+/// <param name="state">通知された現在の戦闘状態</param>
+private void HandleStateChanged(BattleState state)
+{
+    if (_isDisposed || state == null)
+    {
+        return;
+    }
+
+    _view.Render(state);
+    RefreshInput();
+}
```

### 3.4 操作できるかどうかを通知する

同じファイルの`RefreshInput`の最後にある_view.`SetInputEnabled`(`CanAcceptPlayerInput`);を、次の1行へ置き換えます。途中の各技の条件判定、選択の解除、`SetSelectedCommand`は残します。

```diff
@@ BattlePresenter.RefreshInput：末尾の入力受付の更新 @@
 _view.SetSelectedCommand(_selectedCommand);
-_view.SetInputEnabled(CanAcceptPlayerInput);
+_canAcceptInput.Value = CanAcceptPlayerInput;
```

さらに`TryExecuteAsync`の冒頭で、_isExecuting = true;の直後にある_view.`SetInputEnabled`(false);を、次へ置き換えます。

```diff
@@ BattlePresenter.TryExecuteAsync：実行開始時 @@
 _isExecuting = true;
-_view.SetInputEnabled(false);
+_canAcceptInput.Value = false;
```

これで操作可否を変更する入口はValueへの代入になります。同じfalseを繰り返し入れても、`ReactiveProperty`<bool>は同じ値を通知し直しません。`CanAcceptPlayerInput`の条件や、演出後の`RefreshInput`呼び出しは残してください。Flowの段階が変わるだけでこのboolが自動更新されるわけではないためです。

### 3.5 同じ状態を重ねて表示する処理を外す

次の2か所を編集します。これを省くと、購読が1本でも同じ状態を何度も`Render`してしまいます。

* `BattlePresenter.TryExecuteAsync`：演出待ちの後にある_view.`Render`(_model.`CurrentState`);の1行を削除する。`TryCompleteEffects`、`RefreshInput`、BattleFinished、`PlayerTurnReady`は残す。
* `BattleView.cs`の`PlayResultAsync`：ifの中にある`Render`(result.NextState);の1行を削除する。SetText(_resultText, ...)、2秒待機、キャンセル通知は残す。

**`BattlePresenter.cs`の変更**

```diff
@@ 演出待ちの後：このRenderだけ削除する @@
-_view.Render(_model.CurrentState);

 if (!_flow.TryCompleteEffects(result))
 {
     RefreshInput();
     return false;
 }

 RefreshInput();
```

**`BattleView.cs`の変更**

```diff
@@ PlayResultAsync：ifの中のRenderだけ削除する @@
 if (!token.IsCancellationRequested && result?.NextState != null)
 {
-    Render(result.NextState);
     SetText(_resultText, message ?? string.Empty);
 }
```

2秒待機のawait UniTask.Delay(...)は、この差分の下にある既存の行です。そのまま残します。

`PlayResultAsync`は結果の文章と待機を担当します。状態の数値表示はModelからの通知で先に更新されています。攻撃後も2秒の待機がなくなるわけではありません。

`IBattleView.cs`のクラス説明に処理順を示すコメントがある場合も、次の順へ合わせてください。インターフェースの関数宣言を並べ替える作業ではありません。

```diff
@@ IBattleView.cs：先頭の「操作と表示の流れ」のコメント @@
-/// PlayResultAsync → 演出完了を待つ
+/// Modelの状態通知 → Renderで確定状態を表示
 ///    ↓
-/// Render → 確定状態を表示
+/// PlayResultAsync → 結果文を表示し、演出完了を待つ
```

### 3.6 必要な値を取り出し、同じ値を省く

HPだけを見る購読を作るなら、次の形になります。これは読み方を学ぶ例です。基本の`Render`へ追加する必須の購読ではありません。実際のHPとエネルギーの表示は、上で接続した`Render`が担当しています。

```csharp
_model.StateChanged
    .Select(state => state.FirstCombatant.Hp)
    .DistinctUntilChanged()
    .Subscribe(hp => UnityEngine.Debug.Log($"HP通知: {hp}"))
    .AddTo(_subscriptions);
```

エネルギーだけを見る場合は、Selectの右側をstate.`FirstCombatant`.Energyへ変えます。HPが同じでエネルギーだけ変わった状態では、HP用の購読先には今回の値が流れず、エネルギー用の購読先だけへ流れます。購読自体が終了するわけではありません。Selectは元の`BattleState`を変更しません。

配布版ではチャージと必殺技が使えます。チャージではエネルギーが増え、必殺技では減ります。どちらも同じ`StateChanged`で新しい`BattleState`が届き、`Render`が現在値を表示します。R3の授業で技の計算を追加する必要はありません。

ここまでのライブコーディングを終えた時点で、通常のバトルは遊べます。課題の警告やログを完成させるまで待つ必要はありません。

| 場面 | 状態全体の通知 | HPをSelectして`DistinctUntilChanged`した場合 | エネルギーをSelectして`DistinctUntilChanged`した場合 |
|---|---|---|---|
| 購読した直後 | 現在の状態が1回届く | 現在のHPが1回届く | 現在のエネルギーが1回届く |
| 自分がチャージ | 新しい状態が届く | 自分も相手も同じHPなら流さない | 自分の増えた値が届く |
| 自分が必殺技 | 新しい状態が届く | 相手の減った値が届く | 自分の減った値が届く |
| 自分が防御 | 新しい状態が届く | その行動でHPが同じなら流さない | その行動でエネルギーが同じなら流さない |
| 自分が回復 | 新しい状態が届く | 自分のHPが増えた場合に届く | 同じ値なら流さない |

表の「HP用」「エネルギー用」は、この節のSelectの例をそれぞれ書いた場合の話です。基本の画面表示は、通常表示用の1本の購読から`Render`へ渡しています。表の通りに別の数値表示を追加する作業ではありません。

自分のチャージではHPが同じでも、その後にCPUが攻撃するとHPは変わります。自分とCPUを合わせた1往復ではなく、**どちらの1行動で何が変わったか**を見てください。

### 3.7 状態の表示と操作再開の順序を読む

`BattleFlowController.TryExecute`は、Modelを呼ぶ前に進行段階を`Resolving`にします。ModelのValue更新から通知が届く時点では、Presenterの`_isExecuting`もtrueです。そのため`HandleStateChanged`から`RefreshInput`を呼んでも、操作可否はfalseになります。

```text
実行開始：_isExecuting = true、操作不可を通知
  → FlowがResolvingにする
  → Rulesの計算が成功する
  → ModelのValueを更新し、状態を通知する
  → HP・エネルギーを表示する（まだ操作不可）
  → PlayResultAsyncで結果文を表示し、2秒待つ
  → Flow.TryCompleteEffectsで次の段階へ進む
  → RefreshInputで操作可否をもう一度計算する
  → 自分の番なら操作可能、CPUの番・戦闘終了なら操作不可
```

`CanAcceptPlayerInput`は、初期化済み・未終了・演出中でない・Flowが入力受付中・戦闘継続中・自分の番、という条件をまとめた既存のプロパティです。これをそのまま使います。R3に変えても、演出後の`RefreshInput`は必要です。

> **【R3が勝手に次のフレームへ待つわけではない】**
>
> 今回のValue更新は、その呼び出し中に購読先へ届きます。「通知したから次のUpdateで表示される」「Subscribeを使えば別スレッドになる」という意味ではありません。演出の2秒待機はUniTaskの処理です。状態通知のあとも演出中は操作できないよう、FlowとPresenterが受付を管理します。

> **【3章のまとめ】**
>
> * Modelの状態通知はPresenterで受け取り、既存の`Render`へ渡す。
> * 同じ状態を何度も`Render`する既存の呼び出しは取り除く。
> * 状態の通知は計算直後、操作の再開は演出完了後。`RefreshInput`でその都度条件を計算する。
> * Selectは必要な値への変換、`DistinctUntilChanged`は変換後の同じ値を省く処理を担当する。

<div style="page-break-after: always"></div>

## 4. 購読を終了し、HPの警告を表示する

HPを表示できるようになりました。しかし、再戦のたびに受け取りが増え続けると、同じ表示処理が何度も呼ばれます。先に終了する場所を決め、その後にHP警告の購読を追加しましょう。

### 4.1 購読と通知元の持ち主を決める

![購読と通知元の寿命](Images/Lesson04/03-lifetime.png)

Presenterが終わるときには、Presenterが受け取っていた購読を終えます。Modelが終わるときには、Modelの通知元を終えます。どちらも`Dispose`という名前ですが、終わらせる対象が違います。

今回のRootは1戦ごとにModelとPresenterを作り直します。画面の表示・非表示だけのたびに、同じPresenterへ購読を追加しないでください。`TryInitialize`の_isInitializedによる二重初期化の防止も残します。

#### 同じ状態から、受け取り方を分ける

このPresenterには、通常の表示、自分の警告、課題で作る相手の警告やHPログという別々の購読があります。同じModelを使っていても、購読はそれぞれ独立しています。

| 購読 | 受け取った後に行うこと | 終了する持ち主 |
|---|---|---|
| 通常表示 | BattleStateをRenderへ渡す | Presenter |
| 自分のHP警告 | 自分のHPからboolへ変換して色を切り替える | Presenter |
| 相手のHP警告 | 相手のHPからboolへ変換して色を切り替える | Presenter |
| 双方のHPログ | 2人のHPを文字列にしてログへ出す | Presenter |

1つの購読を終了しても、ほかの購読まで一緒に消えるわけではありません。そこで、Presenterが作った購読を`_subscriptions`というCompositeDisposableへまとめます。`Subscribe(...).AddTo(_subscriptions)`は、この一覧へ1つずつ登録する書き方です。

#### 終了しないまま再戦すると何が起きるか

前のPresenterの購読が残ったまま、同じ通知元へ新しいPresenterを登録すると、1回の通知で前と後の両方の処理が呼ばれます。警告ログが2回出る、古い画面を更新しようとする、といった原因になります。

このプロジェクトでは1戦ごとにModelも作り直します。その場合も、古い通知元と購読をそのまま残さず、1戦分の終了処理で片付けます。画面を隠すことだけで、通常のC#クラスの購読が必ず終了するわけではありません。

`DistinctUntilChanged`で同じ値を省いても、二重の購読は直りません。2本あれば、それぞれが初回値を受け取り、それぞれに前回値を持ちます。対策は初期化時に1回だけ購読を作り、使い終えた購読をDisposeすることです。

#### 終了は、動作の巻き戻しではない

購読のDisposeは、その後の受け取りを止めます。すでに減ったHPや出したログを元へ戻す処理ではありません。また、すでに始めた非同期の演出を、購読終了だけで必ず止められるわけでもありません。

今回のPresenterには、演出へ渡すCancellationTokenSourceもあります。購読を止める処理と、演出へ中断を伝える処理の両方を残してください。役割が違うため、R3のDisposeを追加しても`_lifeTimeCts`のCancelは削除しません。

### 4.2 Presenterの購読をまとめて終了する

次に`Assets/TurnForge/Scripts/UI/Battle/BattlePresenter.cs`を開いてください。既存の`Dispose`の中で、イベント3つの解除と_isInitialized = false;を行うifが閉じた直後、_lifeTimeCts?.Cancel();の上へ追加します。既存の処理は残します。

```diff
@@ BattlePresenter.Dispose：イベント解除のifの後、Cancelの前 @@
+// Viewへの受け取りを先に止めてから、通知元を終了する。
+_subscriptions.Dispose();
+_canAcceptInput.Dispose();
+
 _lifeTimeCts?.Cancel();
```

`CompositeDisposable`を`Dispose`した後に、同じPresenterを再初期化する進め方にはしません。既存の_isDisposedによる判定も残します。新しいバトルには新しいPresenterを作ります。

### 4.3 RootからModelの通知元を終了する

次に`Assets/TurnForge/Scripts/Composition/GameCompositionRoot.cs`を開いてください。既存の`ReleaseBattle`の最後で、Presenterを`Dispose`して参照をnullにする処理の後、_battleFlow = null;と_battleModel = null;の直前へ次を追加します。

```diff
@@ GameCompositionRoot.ReleaseBattle：末尾 @@
+// 利用側のPresenterやCPUを終了した後に、通知元を終了する。
+_battleModel?.Dispose();
 _battleFlow = null;
 _battleModel = null;
```

下の2つの代入は既存の行です。重複して追加しないでください。`ReleaseBattle`は再戦やゲーム終了時に、1戦分の処理を片付ける既存の関数です。現在の構成では、結果画面が出た瞬間に`ReleaseBattle`を呼ぶわけではありません。次の戦闘を作る前、またはRootを終了する時点で古い購読と通知元を終了します。先にModelを終了すると、まだ使っているCPUやPresenterが古い通知元を読む可能性があるので、利用する側から終了します。

> **【セーブ／ロードのタイミング】**
>
> `StateChanged`が届くのは計算が終わった直後です。`PlayerTurnReady`が届くのは演出が終わり、次に自分が操作できる区切りです。同じ通知へまとめないでください。Rootの`HandlePlayerTurnReady`と、現在の保存・ロード処理は今回書き換えません。状態通知の購読からTrySaveを呼ぶ処理も追加しません。
>
> R3の入れ物や購読をJSONへ保存する必要もありません。これまでどおり`CurrentState`を読み、`BattleSessionSaveData`へ必要な値を写します。再開時は復元した`BattleState`からModelを作るので、購読直後の現在値として復元済みの値が表示されます。

### 4.4 HP警告を表示する関数を作る

現在値の通知を使って、HPが少なくなったことを表示してみましょう。まず表示側に、警告のON／OFFを受け取る関数を用意します。

まずライブコーディングで、既存の自分のHP・エネルギー欄を赤くします。BattleScreen.prefabには`BattleView`が付き、その_firstStatusには自分の状態を表示するTextMeshProUGUIが割り当てられています。ここを色の変更先にします。新しいTextやButtonを置く作業はありません。

`Assets/TurnForge/Scripts/UI/Battle/IBattleView.cs`を開いてください。インターフェースの`Render`の宣言のすぐ下へ追加します。インターフェースなので、中身の{}は書きません。

```diff
@@ IBattleView.cs：Renderの宣言のすぐ下 @@
 void Render(BattleState state);
+
+/// <summary>
+/// 自分のHPが少ないときの警告表示を切り替える。
+/// </summary>
+/// <param name="isLowHp">HPが少ないときにtrue</param>
+void SetLowHpWarning(bool isLowHp);
```

`Assets/TurnForge/Scripts/UI/Battle/BattleView.cs`を開いてください。_firstStatusの宣言のすぐ下へ追加します。ColorはUnityEngineの色を表す型です。

```diff
@@ BattleView.cs：_firstStatusの宣言のすぐ下 @@
 [SerializeField] private TextMeshProUGUI _firstStatus;
+
+/// <summary>
+/// 警告していないときの、自分の状態欄の色。
+/// </summary>
+private Color _normalFirstStatusColor;
```

同じ`BattleView`で、OnEnableの上へAwakeを追加します。既にAwakeがある場合は新しく増やさず、その中へifの部分を追加します。AwakeはUnityがこのコンポーネントの初期化時に呼ぶ関数です。元の色を先に覚えることで、回復したときに元へ戻せます。

```diff
@@ BattleView.cs：既存のOnEnableより上へ追加 @@
+/// <summary>
+/// 警告する前の文字色を覚える。
+/// </summary>
+private void Awake()
+{
+    if (_firstStatus != null)
+    {
+        _normalFirstStatusColor = _firstStatus.color;
+    }
+}
```

同じ`BattleView`で、`Render`の閉じる}の下、`SetInputEnabled`のコメントの上へ追加します。isLowHpは警告するかどうかです。色を決めるだけでHPの数値やマスタを変更する関数ではありません。

```diff
@@ BattleView.cs：Renderの下、SetInputEnabledより上へ追加 @@
+/// <summary>
+/// 自分のHPが少ないことを、既存のHP欄へ表示する。
+/// </summary>
+/// <param name="isLowHp">警告色に切り替えるか</param>
+public void SetLowHpWarning(bool isLowHp)
+{
+    if (_firstStatus != null)
+    {
+        _firstStatus.color = isLowHp ? Color.red : _normalFirstStatusColor;
+    }
+}
```

### 4.5 HPから警告するかどうかを求める

表示の入口だけで終わらせず、自分のHPが少ないと赤くなり、回復すると元の色へ戻るところまで一緒に作ります。相手側は課題1で作ります。

次に`Assets/TurnForge/Scripts/UI/Battle/BattlePresenter.cs`を開いてください。`TryInitialize`の通常表示用の`StateChanged`の購読のすぐ下、_view.`SetSelectedCommand`(_selectedCommand);の上へ追加します。初期化済みの判定より後なので、1つのPresenterに1回だけ登録します。

```diff
@@ BattlePresenter.TryInitialize：通常表示用の購読の下 @@
 _model.StateChanged
     .Subscribe(HandleStateChanged)
     .AddTo(_subscriptions);
+
+// 自分のHPから、警告するかどうかを取り出す。
+_model.StateChanged
+    .Select(state => state.FirstCombatant.Hp > 0
+        && (long)state.FirstCombatant.Hp * 4 <= state.FirstCombatant.MaxHp)
+    .DistinctUntilChanged()
+    .Subscribe(_view.SetLowHpWarning)
+    .AddTo(_subscriptions);

 _view.SetSelectedCommand(_selectedCommand);
```

* state => ...：届いた`BattleState`をstateという名前で受け取り、右側の計算結果を返す短い関数です。
* `FirstCombatant`：このゲームでは自分。`SecondCombatant`は相手です。Hpは現在HP、MaxHpは最大HPです。
* Hp > 0 && ...：&&の左右を両方満たしたときだけtrueになります。HP0なら警告しません。
* Hp * 4 <= MaxHp：最大HPの4分の1以下かを、小数の割り算を使わずに調べます。最大HP100ならHP25でtrue、26でfalseです。
* (long)Hp：掛け算より先に、大きな整数を扱えるlongへ変換します。計算途中の桁あふれを避けます。
* Select：状態全体から「警告するか」というboolを作ります。HPそのものは変更しません。
* `DistinctUntilChanged`：直前に渡したboolと同じなら省きます。HP25→20では両方trueなので、警告表示は呼び直しません。数値は通常の`Render`で更新されます。
* `Subscribe`(_view.`SetLowHpWarning`)：trueもfalseも表示へ渡します。trueだけを渡すと、回復後に赤が残ります。
* `AddTo`(_subscriptions)：この受け取りをPresenter.`Dispose`で終える一覧へ登録します。

ViewのisLowHp ? Color.red : _normalFirstStatusColorは「trueなら赤、falseなら覚えておいた元の色」という意味です。Awakeで元の色を覚え、ここでは元の色を上書きしません。

購読した直後には現在値も届きます。新規開始・再戦では新しいHPに合う色へ戻り、第3回の続きから始めた場合は復元済みHPに合う色になります。再開専用の色設定や、警告を保存する項目は追加しません。

### 4.6 警告の切り替わりをログに出す

同じ`TryInitialize`に今追加した自分の警告の`Subscribe`だけを置き換えます。購読をもう1本作る変更ではありません。

```diff
@@ TryInitialize：自分の警告用のSubscribeだけ変更 @@
     .DistinctUntilChanged()
-    .Subscribe(_view.SetLowHpWarning)
+    .Subscribe(isLowHp =>
+    {
+        UnityEngine.Debug.Log($"自分のHP警告: {isLowHp}");
+        _view.SetLowHpWarning(isLowHp);
+    })
     .AddTo(_subscriptions);
```

isLowHp => { ... }は、届いたboolを使って複数行の処理をする書き方です。ログを出した後に、同じ値をViewへ渡します。$"..."の{isLowHp}には、受け取った値が入ります。ログは`DistinctUntilChanged`の後なので、初回と警告が切り替わったときだけ出ます。

最大HP100でHP100→25→20→26と進む場合、警告のログはFalse→True→Falseの3回です。HP20は警告が変わらないため省かれます。通常の状態通知と警告のログは、数える対象が違います。

### 4.7 同じ値の通知と、二重の購読を区別する

`BattlePresenter.HandleStateChanged`のreturn判定の下、_view.`Render`(state);のすぐ上へ、一時的に次の行を追加します。

```diff
@@ BattlePresenter.HandleStateChanged：Renderのすぐ上へ一時追加 @@
+UnityEngine.Debug.Log($"状態通知: ターン{state.TurnNumber}");
 _view.Render(state);
 RefreshInput();
```

このログを、警告用の`Subscribe`の数と混同しないでください。`StateChanged`から数値表示へ届く回数を数えています。初回の現在値が1回、その後は成功した行動の新しい状態ごとに1回です。プレイヤーの攻撃とCPUの攻撃は別の行動なので、それぞれ1回です。1往復で2回出ること自体は重複ではありません。

警告の通知を数える場合は、その`Subscribe`の中へ別の名前のログを入れます。初回true／falseの通知と、値が変わった後の通知を分けて数えます。

![重複した値と重複した購読の違い](Images/Lesson04/04-duplicates.png)

> **【4章のまとめ】**
>
> * 購読はPresenter、状態の通知元はModelが持つ。Rootは利用側を先に終了する。
> * HP警告は状態からboolを作り、trueとfalseの両方を表示へ渡す。
> * 同じ警告の値を省くことと、`Subscribe`を二重に登録しないことは別。
> * 保存は演出後の既存の区切りを使う。R3の購読をJSONへ保存する必要はない。

<div style="page-break-after: always"></div>

## 5. R3の使い方を広げる

ここは今日の復習と、今後使える書き方の紹介です。参考の関数をすべて実装する必要はありません。今のゲームは、ここまでに書いた通知と終了処理で動きます。

### 5.1 今回使った関数を整理する

* `Subscribe`：値が届いたときに何をするかを登録する。例は`Subscribe`(`HandleStateChanged`)。戻り値は、その受け取りを終了するための`IDisposable`で、HPの値ではない。`ReactiveProperty`では登録したその場で現在値も届く。
* Select：届いた値から必要な情報を取り出す、または別の値へ変換する。例は`BattleState`からHP、警告のbool、双方のHPの文字列を作る処理。元の`BattleState`を書き換える関数ではない。
* `DistinctUntilChanged`：直前に渡した値と同じなら、先へ渡さない。HPを取り出してから置くとHPの変化、警告boolの後に置くと警告の切り替わりを見られる。別々の`Subscribe`を1本へまとめる働きはない。
* `AddTo`：`Subscribe`などで得た`IDisposable`を、終了処理をまとめる相手へ登録する。今回の`AddTo`(_subscriptions)は「このPresenterが終わるときに止める一覧へ追加する」という意味。通知が来るたびに呼ばれる処理ではない。
* `Dispose`：その`IDisposable`が持つ処理を終える。購読の`Dispose`は自分の受け取りを止め、`ReactiveProperty`の`Dispose`は通知元を終える。_subscriptions.`Dispose`()で登録した受け取りをまとめて終了する。

`ReactiveProperty`・`ReadOnlyReactiveProperty`・`CompositeDisposable`は関数名ではなく型の名前です。`ReactiveProperty`は現在値と変更通知、`ReadOnlyReactiveProperty`は外からValueを設定させない入口、`CompositeDisposable`はまとめて終了する対象を持ちます。

ラムダの中身を関数へ出しても意味は同じです。.Select(IsLowHp)は届いた`BattleState`をIsLowHpへ渡し、その戻り値を次へ流します。.`Subscribe`(`SetLowHpWarning`)は届いたboolを`SetLowHpWarning`へ渡します。関数を作っただけでは登録されないので、Selectや`Subscribe`との接続は残します。

### 5.2 必要に応じて組み合わせる関数

* Where：条件を満たす値だけを先へ渡す。例は、移動方向が一定以上の入力だけを使う場合。Where(isLowHp => isLowHp)ではfalseが届かなくなるので、今回の「回復で通常色へ戻す」警告にはそのまま使わない。
* Merge：同じ型にそろえた複数の通知を、1つの受け取り先へ集める。例は、別々の入口から来る「決定」の通知。ただし、同じ押下が2経路から届いた場合も2回流れる。二重入力を自動で消す関数ではない。
* CombineLatest：複数の通知元がそれぞれ1回以上値を出した後、どれかが変わるたびに最新値の組み合わせを使う。例は「自分の番」と「演出中ではない」を組み合わせた操作条件。今回の双方のHPは1つの`BattleState`にそろって届くので、課題3はSelectで十分。
* Observable.FromEvent：既存のC#イベントをR3の通知として扱う入口を作る。登録と解除を対で渡す。InputActionのイベントをつなぐときにも使えるが、受け取った値の種類とイベントの寿命を合わせる必要がある。

R3の関数の役割・一覧：公式README（授業で使う1.3.1）。
https://github.com/Cysharp/R3/blob/1.3.1/README.md

### 5.3 InputActionの入力と組み合わせる

相性のよい組み合わせです。InputActionは、キー・パッドなどの操作をMove・Submitのような目的へまとめます。R3はその通知を受け取り、Selectで値を取り出す、Whereで条件を付ける、Mergeで入口をそろえる、といった処理を読みやすく書けます。これは使いどころの提案で、今回の入力処理を書き直す指示ではありません。

* 方向入力の例：InputActionのperformed／canceled → そのコールバック中にReadValue<Vector2>()で値を取り出す → 方向の通知 → 必要な条件や表示へつなぐ。離したときのゼロ入力も必要ならcanceledを扱う。
* 決定入力の例：InputActionから来る決定とUIから来る決定を同じ意味の通知へそろえ、共通の処理へ渡す。ただし既存のInputSystemUIInputModuleがその入力をUIへ送っているなら、同じInputActionを別ルートでも処理して二重に決定しない。
* 操作条件の例：入力の通知と、今操作できるかという状態を分ける。決定直前には既存の`CanAcceptPlayerInput`や技の条件も確認する。R3へつなぐだけで演出中の入力が止まるわけではない。
* 寿命の例：イベントの登録・解除とR3の購読終了をそろえる。InputActionのEnable／Disableは入力そのものの受付、購読の`Dispose`は受け取りの終了で、同じ操作ではない。共有するActionを勝手にDisableしない。
* 値の例：CallbackContext自体を保存して後から読まず、コールバック中に必要なVector2やfloatを取り出す。押した回数を毎回使う決定操作と、同じ値を省きたい移動方向では、`DistinctUntilChanged`の使い方も変わる。決定を毎回trueとして同じ値を省くと、2回目以降を落としてしまう。

Unity Input System：Actionsの役割とEnable／Disable。
https://docs.unity3d.com/Packages/com.unity.inputsystem@1.11/manual/Actions.html

InputAction.CallbackContextとReadValueの説明。
https://docs.unity3d.com/Packages/com.unity.inputsystem@1.11/api/UnityEngine.InputSystem.InputAction.CallbackContext.html

### 5.4 UI・UniTask・DIと組み合わせる

* Unity UI × R3：HP・警告・操作可否の変化をPresenterから表示へ渡す。今回すでに使っている組み合わせ。Viewの見せ方とRulesの計算を分けたまま扱える。
* UniTask × R3：繰り返し届く状態の通知はR3、1回の演出やロードの完了待ちはUniTaskに任せる。今回も状態表示はR3、`PlayResultAsync`の2秒待機はUniTask。`Subscribe`の中で非同期処理を始めただけでは、次の通知や入力を待たせる仕組みにはならない。
* VContainer × R3：VContainerでModel・Presenterなどに必要な相手と寿命を組み立て、R3でその間の通知を扱う。DIは「誰を渡すか」、R3は「変わったことをどう知らせるか」。導入だけでイベント解除や購読終了がすべて自動になるわけではない。第4回では既存Rootの終了順を維持する。

UniTask公式資料：非同期処理とキャンセルの説明。
https://github.com/Cysharp/UniTask

VContainer公式資料：依存する相手の受け渡しとスコープの説明。
https://vcontainer.hadashikick.jp/

> **【5章のまとめ】**
>
> * R3へつないでも、入力を受け付ける条件や寿命の管理は必要。
> * InputActionの入力受付と、R3の購読終了は別々に管理する。
> * 連続する通知はR3、演出の完了待ちはUniTask、必要な相手の受け渡しはDIが担当する。

<div style="page-break-after: always"></div>

## 6. 課題

ライブコーディングで作ったSelect・`DistinctUntilChanged`・`Subscribe`・`AddTo`と、既存のHP表示欄を使ってコードを書きます。課題1・2を基本とし、課題全体の最後の4分の1は課題3の発展に取り組む想定です。技や保存処理の新規実装は含めません。

> **【課題01】相手のHPにも警告を追加する（基本）**
>
> * [ ] `IBattleView.cs`の`SetLowHpWarning`の宣言の下へ、相手用の`SetOpponentLowHpWarning`(bool isLowHp)を宣言する。
> * [ ] `BattleView.cs`の_secondStatusの下へ、元の色を覚える_normalSecondStatusColorを追加する。
> * [ ] 既存のAwakeで、_secondStatusがnullでないときに元の色を覚える。Awake自体は増やさない。
> * [ ] `BattleView`の`SetLowHpWarning`の下へ`SetOpponentLowHpWarning`を実装し、trueなら相手の状態欄を赤、falseなら元の色にする。
> * [ ] `BattlePresenter.TryInitialize`の自分の警告用購読の下へ、`SecondCombatant`の現在HP・最大HPを使う警告用の購読を1本追加する。
> * [ ] 相手にも「HPが0より大きく最大HPの4分の1以下」の条件を使い、`DistinctUntilChanged`、`Subscribe`、`AddTo`でつなぐ。
>
> ヒント：BattleScreen.prefabの`BattleView`では_firstStatusが自分、_secondStatusが相手のHP・エネルギー表示です。既存の欄のcolorを変えます。新しいTextや参照欄を増やす必要はありません。自分用の変数や関数を相手側から使うと、自分の色を書き換えてしまいます。`SecondCombatant`から取り出したboolを、相手用の関数へ渡してください。相手の回復行動を新しく作る必要はありません。

---

> **【課題02】相手の警告が切り替わったときにログを出す（基本）**
>
> * [ ] 課題1の相手用`Subscribe`を、ライブで書いたisLowHp => { ... }の形へ書き換える。
> * [ ] その中に「相手のHP警告: True／False」が分かるDebug.Logを追加し、`SetOpponentLowHpWarning`の呼び出しも残す。
> * [ ] ログを出すための新しい`Subscribe`は作らず、`DistinctUntilChanged`の後の既存の受け取りに追加する。
> * [ ] 自分と相手のログの名前を分け、どちらの警告が変わったか読めるコードにする。
>
> ヒント：ログは画面更新と同じboolを使います。相手のHPが25→20（最大100）になったときは、HP表示は変わっても警告のログは増えません。初回のFalseや再戦直後の1回は正常です。通常の状態通知が自分の行動・相手の行動で別々に出ることとも分けて考えます。

---

> **【課題03】双方のHPをまとめて通知する（発展）**
>
> * [ ] `BattlePresenter.TryInitialize`の相手の警告用購読の下へ、双方のHP用の購読を1本追加する。
> * [ ] Selectで`FirstCombatant.Hp`と`SecondCombatant.Hp`を1つの文字列にまとめ、「自分HP: 値 / 相手HP: 値」の形にする。
> * [ ] その後に`DistinctUntilChanged`を置き、双方のHPがどちらも同じならログを増やさないようにする。
> * [ ] `Subscribe`でその文字列をDebug.Logへ渡し、`AddTo`(_subscriptions)へ登録する。
> * [ ] 攻撃や回復でどちらかのHPが変わったときにログを出し、購読開始時にも双方の現在HPを1回出す。
>
> ヒント：Selectはboolやintだけでなく文字列も返せます。ライブで使った$"..."の中に、`{state.FirstCombatant.Hp}`と`{state.SecondCombatant.Hp}`を両方入れます。文字列が同じかどうかを`DistinctUntilChanged`に比べさせます。ターン番号や行動する側は文字列へ入れません。チャージや防御を選ぶと、その行動では双方のHPが変わらず、状態通知だけが届く場面を作れます。その後のCPU攻撃でHPが減った場合のログとは分けて見ます。新しい技や保存ファイルの手編集は不要です。

---

### 書いた購読を、自分の言葉で読む

課題のコードを読み返すときは、「通知元はどれか」「その時点で何型の値か」「どの値を比べるか」「届いたら何をするか」「誰が終了するか」の順で説明してみましょう。新しいコードを書く課題ではなく、書いた処理を理解するための見方です。

例えば相手のHP警告なら、次の順になります。

| 読む順番 | コードの部分 | 説明すること |
|---|---|---|
| 1 | `_model.StateChanged` | 相手の行動だけでなく、戦闘状態の更新を受け取る |
| 2 | `Select(...)` | SecondCombatantのHPから、警告するかというboolを作る |
| 3 | `DistinctUntilChanged()` | 直前と同じ警告のboolを省く |
| 4 | `Subscribe(...)` | 届いたboolでログと相手の色を更新する |
| 5 | `AddTo(_subscriptions)` | Presenter終了時にこの購読も終える |

HPが25から20になった場面を考え、「HPが同じだから省く」のではなく「警告のtrueが同じだから省く」と説明できれば、どの値を比べているかを読み取れています。

## 参考資料

* [R3 1.3.1公式README：ReactiveProperty・購読管理・Unityへの導入](https://github.com/Cysharp/R3/blob/1.3.1/README.md)
* [NuGetForUnity：導入とパッケージの復元](https://github.com/GlitchEnzo/NuGetForUnity)
* [構成を参考にした教材：OpenGL 3D 2023 第04回](https://github.com/tn-mai/OpenGL3D2023/blob/main/OpenGL3D_2023_04.md)
* [構成を参考にした教材：OpenGL 3D 2023 第12回](https://github.com/tn-mai/OpenGL3D2023/blob/main/OpenGL3D_2023_12.md)
* [R3 1.3.1：ReactivePropertyと読み取り専用プロパティの実装](https://github.com/Cysharp/R3/blob/1.3.1/src/R3/ReactiveProperty.cs)
* [R3 1.3.1：CompositeDisposableの実装](https://github.com/Cysharp/R3/blob/1.3.1/src/R3/CompositeDisposable.cs)
