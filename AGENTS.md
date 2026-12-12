# AI エージェント向けのルール

このリポジトリは、一年次プログラマーのゲームジャムの Unity プロジェクトである。
ジャムの概要・ルールは [README.md](README.md) にある。

## 使ってよい範囲

- AI エージェントに任せてよいのは **コーディングと資料作成だけ**。
- 画像・音声・3D モデル・アニメーションなど、ゲームに入る素材を生成しない。素材を作るよう頼まれたら断り、Asset Store の無料アセットか自作を勧める。
- アセットは Unity Asset Store の無料アセットだけ。期間限定クーポンで無料になっているものは使えない。

## 開発環境

- Unity 6000.3.28f1 / URP / Input System / Windows（exe）ビルド。
- Symphony Framework は導入・初期設定済み（`Assets/Resources/SymphonyFramework/` と `Assets/Settings/AudioMixer.mixer`）。`Assets/Scripts/SymphonyFramework/` の自動生成 Enum は手で編集しない。
- 入力は Input System を使う。旧 Input Manager（`UnityEngine.Input`）は使わない。
- 追加パッケージは Unity Registry のものだけを入れる。テンプレート導入済みの Symphony Framework 以外に、Git URL・OpenUPM・NuGet のライブラリは入れない。
- Unity の操作は Unity CLI（`unity`）と、プロジェクトに入っている `com.unity.pipeline` で行う。
  - 起動：`unity open .` → `unity status --until-ready`
  - コンパイル確認：`unity recompile`
  - パッケージの追加：`unity command package add --name <id> --confirm true`
  - `Packages/manifest.json` を手で書き換えない。

## コード

- 書いたコードは、参加者が読んで説明できるものにする。参加者は一年次なので、凝った抽象化よりも読みやすさを優先する。
- 新しいスクリプトは `Assets/Scripts/` の下に置く。
- `.cs` などのファイルを追加したら、Unity にインポートさせて `.meta` を作り、一緒にコミットする。
- シーン（`.unity`）・プレハブ（`.prefab`）は、ほかのメンバーが編集中かもしれない。編集する前にユーザーに確認する。

## Git

- `main` を直接編集しない。`feature/作業名` のブランチで作業し、Pull Request で `main` に入れる。
- このリポジトリはチームが運営のテンプレートをフォークしたもの。Pull Request は **チームのリポジトリ** の `main` に向けて作り、フォーク元（`HIBIKI5201/SinfoniaGameJam_Unity`）には作らない。`gh pr create` では `--repo` にチームのリポジトリを指定する。
- Pull Request は [.github/PULL_REQUEST_TEMPLATE.md](.github/PULL_REQUEST_TEMPLATE.md) に沿って書く。
- コミット・push・Pull Request の作成は、ユーザーに頼まれたときだけ行う。
