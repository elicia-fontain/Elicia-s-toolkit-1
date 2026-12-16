# Elicia's-toolkit-1

Unity エディタ上で、文字列・フォント・色から 3D テキストアクセサリーを生成し、VRChat アバターに装着できる Prefab を出力するツールです。

## AI 利用について

このツールは AI を利用して作成しています。

## 動作環境

- Unity 2022.3.22f1

## 依存関係（パッケージには含まれません）

Modular Avatar と lilToon が必要です。

## パッケージに含まれないもの

- フォントファイル（`Assets/VrcTextAccessory/Fonts` 配下の `.ttf` / `.otf`）。フォルダだけ自動作成されるので、利用者が自分のフォントを入れる
- 上記の依存パッケージ（`Packages/` 配下の VRChat SDK、lilToon、Modular Avatar、NDMF など）
- TextMesh Pro Essential Resources（Unity の TMP パッケージから自動インポート）
- 生成済み Prefab（ツールで生成したプロジェクト内にのみ保存される）

## 使用方法

1. Unity プロジェクトを開き、`Elicia's-toolkit-1.unitypackage` をインポートする
2. フォント置き場 `Assets/VrcTextAccessory/Fonts` が自動作成されるので、使う `.ttf` / `.otf` を入れる
3. Unity のメニューから `Tools > Elicia's-toolkit > 1` を開く
4. テキスト・フォント・色・見た目を設定して「アクセサリーを生成」を押す
5. 生成された Prefab は `Assets/VrcTextAccessory/Prefabs` に保存される

フォント欄の右にある「フォントフォルダ」ボタンからもフォルダを開くことができます。フォントは `Assets` 配下であれば別のフォルダから指定することもできます。

## 生成した Prefab の使い方

生成された Prefab には Mesh・Material・Texture が埋め込まれており、Modular Avatar の Bone Proxy が付いています。Modular Avatar と lilToon が入っているプロジェクトで、Prefab をアバターの Hierarchy へドラッグするだけで装着できます（既定では Head に追従）。装着時にフォントは不要です。

## 注意事項

- このツールの使用により問題が発生しても、作者は責任を負いません。
- 何かあれば、X（旧 Twitter）の [@misakura253](https://x.com/misakura253) まで DM で連絡してください。
- 本ツールは GNU General Public License v3.0（GPL-3.0）でライセンスされています。改変・再配布は GPL v3 の条件に従って許可されます。詳細は [LICENSE](LICENSE) を参照してください。
- Editor 拡張ツール本体は Prefab ではなく `Elicia's-toolkit-1.unitypackage` として配布します。ツールを使うには上記の依存パッケージが必要です。
- 生成した Prefab は lilToon の `Hidden/lilToonTransparent` / `Hidden/lilToonCutout` シェーダーを使用するため、lilToon が未導入のプロジェクトではマテリアルがピンク色になります。
- Modular Avatar が未導入のプロジェクトでは Bone Proxy コンポーネントが外れます。
- 透過時は両面描画と深度書き込みオフで奥まで透けて見える設定にしています。不透明度スライダーの値は 2 層分を合成した実効値に換算されます。
- Backlight ルックは現在未検証のため UI から非表示にしています。
