// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Romly

namespace Gitplorer.Core.ViewModels;

/// <summary>
/// クライアント領域に表示するビューの種類。リポジトリのフォルダーではこれをタブで切り替える。
/// </summary>
public enum ClientView
{
	/// <summary>
	/// コミットログ。
	/// </summary>
	Log,

	/// <summary>
	/// 現在地フォルダー直下のファイル一覧。
	/// </summary>
	Files,

	/// <summary>
	/// コミットログとファイル一覧を上下に並べた分割表示。
	/// </summary>
	Split
}
