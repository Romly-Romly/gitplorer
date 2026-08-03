// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Romly

namespace Gitplorer_App.Controls;

/// <summary>
/// コミットグラフのセルが描く内容の区分。行の種類に応じて描き分ける。
/// </summary>
public enum GraphCellMode
{
	/// <summary>
	/// コミット行。節点と、その行の線分を描く。
	/// </summary>
	Commit,

	/// <summary>
	/// グループ見出し行。見出しを貫く通過レーンだけを縦に描く。
	/// </summary>
	Header,

	/// <summary>
	/// WIP 行。作業ツリーの変更を示す中空の節点を描く。
	/// </summary>
	WorkingTree,
}
