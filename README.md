<img src="https://raw.githubusercontent.com/cybermomonga/DalamudPlugins/main/images/GilVacuum.png" width="96" align="right" alt="GilVacuum icon">

# GilVacuum

潜水艦で手に入る沈没船アイテム（指輪・腕輪・耳飾り・首飾り、高級を含む）とギルを、複数のキャラから1人のキャラにトレードで集める Dalamud プラグインです。

送り手と受け手の2つのクライアントを同じ PC で起動して使います。送り手はキャラを切り替えながら順に巡回し、受け手は集合地点で待ってトレードを受け取ります。

## 主な機能

- 送り手: 登録したキャラを順に巡回し、集合地点まで移動してトレード
- 受け手: 送り手のワールドへ移動し、集合地点で待ってトレードを受け取る
- **ギルの集約**（任意）: 各キャラに指定した額を残し、残りを受け手へ送る（1回のトレードで最大100万ギルずつ、受け手の所持上限を超えないよう調整）
- 前回確認で送るものがなかったキャラは、ログインせずに飛ばす
- トレード後に送り手を FC ハウスへ帰してから次のキャラへ（任意、Lifestream を使用）
- 全部終わったら、受け手はホームワールドに戻る（設定で変更可）
- キャラごとの所持数・所持ギルとトレードした数の表示

## 必要なプラグイン

| プラグイン | 用途 | |
|---|---|---|
| [AutoRetainer](https://github.com/PunishXIV/AutoRetainer) | 送り手のキャラ切り替え | 必須 |
| [Lifestream](https://github.com/NightmareXIV/Lifestream) | 受け手のワールド移動、送り手の FC ハウス帰還 | 必須 |
| [vnavmesh](https://github.com/awgil/ffxiv_navmesh) | 集合地点まで歩く | 任意 |

## 使い方

| コマンド | 内容 |
|---|---|
| `/gilvac` | ウィンドウを開く |
| `/gilvac start sender` | 送り手として開始 |
| `/gilvac start receiver` | 受け手として開始 |
| `/gilvac stop` | 停止 |

1. 送り手のクライアントで、巡回するキャラを登録します。
2. 設定タブで集合場所の都市（リムサ・ロミンサ / グリダニア / ウルダハ）を選びます。待ち合わせの位置を決めたいときは、その都市のエーテライトがあるエリアで「現在地を集合地点にする」を押します。
3. 受け手のクライアントで「受け手として開始」を押します。
4. 送り手のクライアントで「送り手として開始」を押します。

## インストール

1. [XIVLauncher](https://github.com/goatcorp/FFXIVQuickLauncher) でゲームを起動し、Dalamud を有効にしておきます。
2. チャットで `/xlsettings` と入力して Dalamud の設定を開きます。
3. 「試験的機能 (Experimental)」タブを開きます。
4. 「カスタムプラグインリポジトリ (Custom Plugin Repositories)」に以下の URL を貼り付け、＋ボタンで追加します。
   ```
   https://raw.githubusercontent.com/cybermomonga/DalamudPlugins/main/repo.json
   ```
5. 「保存して閉じる」を押します。
6. `/xlplugins` でプラグインインストーラーを開き、「すべてのプラグイン」から検索してインストールします。

## 注意事項

> [!WARNING]
> Dalamud を含むサードパーティツールの使用は、FINAL FANTASY XIV の利用規約に違反します。
> このプラグインの使用は自己責任でお願いします。
> AutoRetainer のマルチモードはオフにしてください。

## サポート

不具合の報告や要望は [Issues](https://github.com/cybermomonga/GilVacuum/issues) へどうぞ。

## クレジット

- [ECommons](https://github.com/NightmareXIV/ECommons) (MIT License)
- アイコン: [Noto Emoji](https://github.com/googlefonts/noto-emoji) (Apache License 2.0)
