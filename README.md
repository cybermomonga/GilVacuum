# SalvageCourier

潜水艦で手に入る沈没船アイテム (指輪 / 腕輪 / 耳飾り / 首飾り、高級含む) を、複数キャラから1キャラへトレードで集める Dalamud プラグイン。

送り手と受け手の2つのクライアントを同じ PC で起動して使います。

## 必要なもの
- [AutoRetainer](https://github.com/PunishXIV/AutoRetainer) (送り手側のキャラ切り替え)
- [Lifestream](https://github.com/NightmareXIV/Lifestream) (受け手側のワールド移動)
- [vnavmesh](https://github.com/awgil/ffxiv_navmesh) (任意: 集合地点まで歩く場合)

## インストール

`/xlsettings` → 試験的機能 (Experimental) → カスタムプラグインリポジトリ に以下を追加し、`/xlplugins` からインストールしてください。

```
https://raw.githubusercontent.com/cybermomonga/DalamudPlugins/main/repo.json
```

## 使い方
1. `/salvage` でウィンドウを開く
2. 送り手側で巡回するキャラを登録し、リムサ・ロミンサ：下甲板層で集合地点を設定
3. 受け手側で「受け手として開始」、送り手側で「送り手として開始」

コマンド: `/salvage start sender` / `/salvage start receiver` / `/salvage stop`

## 注意
- AutoRetainer のマルチモードはオフにしてください

## クレジット
[ECommons](https://github.com/NightmareXIV/ECommons) (MIT License) を使用しています。
