# Elicia's-toolkit-1

Unity エディタ上で、文字列・フォント・色から 3D テキストアクセサリーを生成し、VRChat アバターに装着できる Prefab を出力するツールです。

## AI 利用について

このツールは AI を利用して作成しています。

## ダウンロード

- [Elicia's-toolkit-1.unitypackage をダウンロード](https://github.com/elicia-fontain/Elicia-s-toolkit-1/raw/main/Elicia%27s-toolkit-1.unitypackage)

## 使用例

<p>
  <img src="images/example-hearts.png" alt="ハートの使用例" width="49%">
  <img src="images/example-nadenna.png" alt="「撫でんな」の使用例" width="49%">
</p>

![アバターに装着した例](images/example-avatar.png)

使用例で使用したフォント：
- x0y0pxFreeFont 様「x8y12pxDenkiChip」 — https://hicchicc.github.io/00ff/
- lavsic 様「怪聞書」 — https://booth.pm/ja/items/8356578

## 依存関係

Modular Avatar と lilToon が必要です。

## 使用方法

1. Unity プロジェクトを開き、`Elicia's-toolkit-1.unitypackage` をインポートする
2. フォント置き場 `Assets/VrcTextAccessory/Fonts` が自動作成されるので、使う `.ttf` / `.otf` を入れる
3. Unity のメニューから `Tools > Elicia's-toolkit > 1` を開く
4. テキスト・フォント・色・見た目を設定して「アクセサリーを生成」を押す
5. 生成された Prefab は `Assets/VrcTextAccessory/Prefabs` に保存される

## 注意事項

- このツールの使用により問題が発生しても、作者は責任を負いません。
- 何かあれば、X（旧 Twitter）の [@misakura253](https://x.com/misakura253) まで DM で連絡してください。
- 本ツールは GNU General Public License v3.0（GPL-3.0）でライセンスされています。改変・再配布は GPL v3 の条件に従って許可されます。詳細は [LICENSE](LICENSE) を参照してください。
- フォントは各自のプロジェクトに追加してください。フォントファイルは公開リポジトリにも配布パッケージにも含めていません。
- 生成した Prefab を配布する場合、使用フォントのライセンス条件を確認してください。
- `Backlight` ルックは現在未検証のため UI から非表示にしています。
