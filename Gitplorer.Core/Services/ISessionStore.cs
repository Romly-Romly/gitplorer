// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Romly

using Gitplorer.Core.ViewModels;

namespace Gitplorer.Core.Services;

/// <summary>
/// アプリのセッション状態(前回表示していた現在地フォルダーやサイドバーの表示ペインなど)を永続化する仕組みを提供する。保存先や保存形式は OS・環境に依存するため、Core はこのインターフェースのみを定義し、実装はガワ側に置く。
/// </summary>
public interface ISessionStore
{
	/// <summary>
	/// 前回保存した現在地フォルダーのフルパスを読み込む。保存がまだ無い場合や読み込みに失敗した場合は null を返す。
	/// </summary>
	/// <returns>現在地フォルダーのフルパス。無ければ null。</returns>
	string? LoadLastPath();

	/// <summary>
	/// 現在地フォルダーのフルパスを保存する。
	/// </summary>
	/// <param name="path">保存する現在地フォルダーのフルパス。</param>
	void SaveLastPath(string path);

	/// <summary>
	/// 前回保存したサイドバーの表示ペインを読み込む。保存がまだ無い場合や読み込みに失敗した場合は null を返す。
	/// </summary>
	/// <returns>サイドバーの表示ペイン。無ければ null。</returns>
	SidebarPane? LoadActivePane();

	/// <summary>
	/// サイドバーの表示ペインを保存する。
	/// </summary>
	/// <param name="pane">保存するサイドバーの表示ペイン。</param>
	void SaveActivePane(SidebarPane pane);

	/// <summary>
	/// 前回保存した、サイドバーを表示するかどうかの状態を読み込む。保存がまだ無い場合や読み込みに失敗した場合は null を返す。
	/// </summary>
	/// <returns>サイドバーを表示するなら true、畳むなら false。無ければ null。</returns>
	bool? LoadSidebarVisible();

	/// <summary>
	/// サイドバーを表示するかどうかの状態を保存する。
	/// </summary>
	/// <param name="visible">サイドバーを表示するなら true、畳むなら false。</param>
	void SaveSidebarVisible(bool visible);

	/// <summary>
	/// 前回保存したサイドバーの幅(DIP)を読み込む。保存がまだ無い場合や読み込みに失敗した場合は null を返す。
	/// </summary>
	/// <returns>サイドバーの幅(DIP)。無ければ null。</returns>
	double? LoadSidebarWidth();

	/// <summary>
	/// サイドバーの幅(DIP)を保存する。
	/// </summary>
	/// <param name="width">保存するサイドバーの幅(DIP)。</param>
	void SaveSidebarWidth(double width);

	/// <summary>
	/// 前回保存したコミットログの変更ファイル一覧ペインの幅(DIP)を読み込む。保存がまだ無い場合や読み込みに失敗した場合は null を返す。
	/// </summary>
	/// <returns>変更ファイル一覧ペインの幅(DIP)。無ければ null。</returns>
	double? LoadChangesPanelWidth();

	/// <summary>
	/// コミットログの変更ファイル一覧ペインの幅(DIP)を保存する。
	/// </summary>
	/// <param name="width">保存する変更ファイル一覧ペインの幅(DIP)。</param>
	void SaveChangesPanelWidth(double width);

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
