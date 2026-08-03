// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Romly

namespace Gitplorer.Core.ViewModels;

/// <summary>
/// サイドバーに表示するペインの種類。ツールバーのボタンで切り替える。
/// </summary>
public enum SidebarPane
{
	/// <summary>
	/// フォルダーツリー。
	/// </summary>
	Tree,

	/// <summary>
	/// お気に入り一覧。
	/// </summary>
	Favorites,

	/// <summary>
	/// 履歴一覧。
	/// </summary>
	History,

	/// <summary>
	/// OS があらかじめ用意しているフォルダーの一覧。
	/// </summary>
	Places
}
