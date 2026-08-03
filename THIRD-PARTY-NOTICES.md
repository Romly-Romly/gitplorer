# Third-Party Notices

Gitplorer は以下の第三者ソフトウェアを利用しています。各ソフトウェアのライセンスと著作権表示をここに集約します。MIT ライセンスのコンポーネントが複数あるため、MIT License 本文は末尾の「MIT License 全文」に一度だけ掲載し、各項目からはそれを参照します。

---

## 1. Windows App SDK (Microsoft.WindowsAppSDK)

WinUI 3 のランタイムおよびフレームワーク。本アプリの UI 基盤として全面的に利用しており、self-contained 配置で関連 DLL を同梱しています。

- バージョン: 2.2.0
- 著作権者: Microsoft Corporation
- ソース: https://github.com/microsoft/WindowsAppSDK
- ライセンス: Microsoft Software License Terms (Microsoft Windows App SDK)
- ライセンス本文: 同梱の [THIRD-PARTY-NOTICES-WINDOWSAPPSDK.TXT](THIRD-PARTY-NOTICES-WINDOWSAPPSDK.TXT) を参照

NuGet パッケージによってアプリへ配置 (binplace) されるファイルは、同ライセンスの DISTRIBUTABLE CODE 条項により再配布が許諾されています。WebView2 ランタイムの相互運用アセンブリなど、同パッケージが伴って配置するコンポーネントもこれに含まれます。

---

## 2. .NET 10 Runtime (Self-Contained 同梱)

CoreCLR・基本クラスライブラリ・Windows Desktop ランタイムを self-contained 配置で同梱しています。

- 著作権者: .NET Foundation and Contributors
- ソース: https://github.com/dotnet/runtime
- ライセンス: MIT License — 本文は末尾参照

ランタイム内部には Unicode・ICU・zlib 等の第三者コンポーネントを含みます。それらの著作権・許諾表示は、同梱の [THIRD-PARTY-NOTICES-DOTNET.TXT](THIRD-PARTY-NOTICES-DOTNET.TXT) (dotnet/runtime の THIRD-PARTY-NOTICES.TXT のコピー) を参照してください。

---

## 3. LibGit2Sharp

git リポジトリの読み書きを行う .NET ライブラリ。コミットログ・差分・参照の取得から、ステージやコミットに至るまで、本アプリの git 機能全般を担っています。

- バージョン: 0.31.0
- 著作権者: LibGit2Sharp contributors
- ソース: https://github.com/libgit2/libgit2sharp
- ライセンス: MIT License (Copyright (c) LibGit2Sharp contributors) — 本文は末尾参照

---

## 4. libgit2 (ネイティブライブラリ)

LibGit2Sharp が呼び出す git の実装本体。LibGit2Sharp.NativeBinaries パッケージ経由で `git2-*.dll` として同梱しています。

- パッケージ: LibGit2Sharp.NativeBinaries 2.0.323
- 著作権者: the libgit2 contributors
- ソース: https://github.com/libgit2/libgit2
- ライセンス: GNU General Public License version 2 with a linking exception
- ライセンス本文: 同梱の [THIRD-PARTY-NOTICES-LIBGIT2.TXT](THIRD-PARTY-NOTICES-LIBGIT2.TXT) を参照

libgit2 のライセンスには linking exception が付されており、コンパイル済みライブラリを他のプログラムと組み合わせて配布することが無制限に許諾されています。この例外により、GPL-3 の本アプリと組み合わせて配布できます。

---

## 5. Windows Community Toolkit

設定画面のカード型レイアウト (SettingsCard / SettingsExpander)、ペイン分割 (GridSplitter 等)、コミットログとファイル一覧の切り替えに使うセグメント表示に利用しています。CommunityToolkit.WinUI.Controls.SettingsControls・Sizers・Segmented を含みます。

- バージョン: 8.2.251219
- 著作権者: .NET Foundation and Contributors
- ソース: https://github.com/CommunityToolkit/Windows
- ライセンス: MIT License — 本文は末尾参照

---

## 6. CommunityToolkit.Mvvm (MVVM Toolkit)

ViewModel の実装に用いる MVVM ライブラリ。プロパティ変更通知とコマンドのソース生成を利用しています。

- バージョン: 8.4.2
- 著作権者: .NET Foundation and Contributors
- ソース: https://github.com/CommunityToolkit/dotnet
- ライセンス: MIT License — 本文は末尾参照

---

## 7. Microsoft.Extensions.DependencyInjection

依存関係の注入コンテナ。サービスと ViewModel の登録・解決に利用しています。

- バージョン: 10.0.9
- 著作権者: .NET Foundation and Contributors
- ソース: https://github.com/dotnet/runtime
- ライセンス: MIT License — 本文は末尾参照

---

## 8. Octicons

GitHub のアイコンセット。アドレスバーのパンくずで、リポジトリの根とサブモジュールの根に添える枝形の印に、git-branch アイコンのパスデータを利用しています。

- 著作権者: GitHub Inc.
- ソース: https://github.com/primer/octicons
- ライセンス: MIT License (Copyright (c) GitHub Inc.) — 本文は末尾参照

---

## MIT License 全文

上記のうち MIT License と記載したコンポーネント (.NET 10 Runtime・LibGit2Sharp・Windows Community Toolkit・CommunityToolkit.Mvvm・Microsoft.Extensions.DependencyInjection・Octicons) に共通して適用されるライセンス本文です。著作権表示は各項目に記載のものを参照してください。

```
MIT License

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.
```
