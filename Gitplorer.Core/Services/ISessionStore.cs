// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Romly

using Gitplorer.Core.ViewModels;

namespace Gitplorer.Core.Services;

/// <summary>
/// アプリのセッション状態を永続化する仕組みを提供する。現在地フォルダーやサイドバーの設えはウィンドウごとのスロット(<see cref="WindowSessionState"/>)として番号で読み書きし、隠しファイルの表示などウィンドウに依らない設定はアプリ全体で 1 つを読み書きする。保存先や保存形式は OS・環境に依存するため、Core はこのインターフェースのみを定義し、実装はガワ側に置く。
/// </summary>
public interface ISessionStore
{
	/// <summary>
	/// 記録されているウィンドウのセッション状態をすべて読み込む。起動時の復元で、この一覧の 1 つにつきウィンドウを 1 枚開く。記録がまだ無い場合や読み込みに失敗した場合は空の一覧を返す。
	/// </summary>
	/// <returns>記録されているウィンドウのセッション状態の一覧。</returns>
	IReadOnlyList<WindowSessionState> LoadWindows();

	/// <summary>
	/// ウィンドウの記録をすべて取り除く。記録を引き継がずにウィンドウを開き直すとき(フォルダーを指した起動)に使う。
	/// </summary>
	void ClearWindows();

	/// <summary>
	/// ウィンドウのセッション状態を採番して記録へ加える。渡した状態の <see cref="WindowSessionState.Id"/> へ採番した番号を書き込む。
	/// </summary>
	/// <param name="state">記録へ加えるウィンドウのセッション状態。</param>
	/// <returns>採番した番号。以降このウィンドウのスロットを指す。</returns>
	int AddWindow(WindowSessionState state);

	/// <summary>
	/// 指定した番号のウィンドウの記録を取り除く。ウィンドウを個別に閉じてセッションから抜けるときに使う。
	/// </summary>
	/// <param name="windowId">取り除くウィンドウの番号。</param>
	void RemoveWindow(int windowId);

	/// <summary>
	/// 指定したウィンドウの現在地フォルダーのフルパスを保存する。
	/// </summary>
	/// <param name="windowId">保存先のウィンドウの番号。</param>
	/// <param name="path">保存する現在地フォルダーのフルパス。</param>
	void SaveWindowLastPath(int windowId, string path);

	/// <summary>
	/// 指定したウィンドウのサイドバーの表示ペインを保存する。
	/// </summary>
	/// <param name="windowId">保存先のウィンドウの番号。</param>
	/// <param name="pane">保存するサイドバーの表示ペイン。</param>
	void SaveWindowActivePane(int windowId, SidebarPane pane);

	/// <summary>
	/// 指定したウィンドウの、サイドバーを表示するかどうかの状態を保存する。
	/// </summary>
	/// <param name="windowId">保存先のウィンドウの番号。</param>
	/// <param name="visible">サイドバーを表示するなら true、畳むなら false。</param>
	void SaveWindowSidebarVisible(int windowId, bool visible);

	/// <summary>
	/// 指定したウィンドウのサイドバーの幅(DIP)を保存する。
	/// </summary>
	/// <param name="windowId">保存先のウィンドウの番号。</param>
	/// <param name="width">保存するサイドバーの幅(DIP)。</param>
	void SaveWindowSidebarWidth(int windowId, double width);

	/// <summary>
	/// 指定したウィンドウのコミットログの変更ファイル一覧ペインの幅(DIP)を保存する。
	/// </summary>
	/// <param name="windowId">保存先のウィンドウの番号。</param>
	/// <param name="width">保存する変更ファイル一覧ペインの幅(DIP)。</param>
	void SaveWindowChangesPanelWidth(int windowId, double width);

	/// <summary>
	/// 指定したウィンドウの、分割表示でコミットログのペインが占める割合を保存する。
	/// </summary>
	/// <param name="windowId">保存先のウィンドウの番号。</param>
	/// <param name="ratio">保存する、上下の合計に対するコミットログのペインの割合(0〜1)。</param>
	void SaveWindowSplitLogRatio(int windowId, double ratio);

	/// <summary>
	/// 前回保存した、隠しファイル・隠しフォルダーを表示するかどうかの設定を読み込む。保存がまだ無い場合や読み込みに失敗した場合は null を返す。
	/// </summary>
	/// <returns>隠しファイルを表示するなら true、隠すなら false。無ければ null。</returns>
	bool? LoadShowHiddenFiles();

	/// <summary>
	/// 隠しファイル・隠しフォルダーを表示するかどうかの設定を保存する。
	/// </summary>
	/// <param name="show">隠しファイルを表示するなら true、隠すなら false。</param>
	void SaveShowHiddenFiles(bool show);

	/// <summary>
	/// 前回保存した、ファイル一覧でフォルダーをファイルより先頭にまとめて並べるかどうかの設定を読み込む。保存がまだ無い場合や読み込みに失敗した場合は null を返す。
	/// </summary>
	/// <returns>フォルダーを先頭にまとめるなら true、フォルダーとファイルを混ぜて並べるなら false。無ければ null。</returns>
	bool? LoadSortFoldersFirst();

	/// <summary>
	/// ファイル一覧でフォルダーをファイルより先頭にまとめて並べるかどうかの設定を保存する。
	/// </summary>
	/// <param name="foldersFirst">フォルダーを先頭にまとめるなら true、フォルダーとファイルを混ぜて並べるなら false。</param>
	void SaveSortFoldersFirst(bool foldersFirst);

	/// <summary>
	/// 前回保存した、お気に入りペインをツリー表示にするかどうかの設定を読み込む。保存がまだ無い場合や読み込みに失敗した場合は null を返す。
	/// </summary>
	/// <returns>ツリー表示なら true、一覧表示なら false。無ければ null。</returns>
	bool? LoadFavoritesTree();

	/// <summary>
	/// お気に入りペインをツリー表示にするかどうかの設定を保存する。
	/// </summary>
	/// <param name="show">ツリー表示なら true、一覧表示なら false。</param>
	void SaveFavoritesTree(bool show);

	/// <summary>
	/// 前回保存したアドレスバー行のボタンの表示・非表示を読み込む。保存がまだ無い場合や読み込みに失敗した場合は null を返す。
	/// </summary>
	/// <returns>アドレスバー行のボタンの表示・非表示。無ければ null。</returns>
	ToolBarLayout? LoadToolBarLayout();

	/// <summary>
	/// アドレスバー行のボタンの表示・非表示を保存する。
	/// </summary>
	/// <param name="layout">保存するアドレスバー行のボタンの表示・非表示。</param>
	void SaveToolBarLayout(ToolBarLayout layout);
}
