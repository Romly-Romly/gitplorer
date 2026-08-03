// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Romly

namespace Gitplorer.Core.Models;

/// <summary>
/// 変更ファイル 1 件の変更の種別。一覧に添える記号や色分けの元にする。
/// </summary>
public enum DiffChangeKind
{
	/// <summary>
	/// 内容の変更。
	/// </summary>
	Modified,

	/// <summary>
	/// 新規追加。
	/// </summary>
	Added,

	/// <summary>
	/// 削除。
	/// </summary>
	Deleted,

	/// <summary>
	/// 改名。
	/// </summary>
	Renamed,

	/// <summary>
	/// ファイル種別(実行属性・シンボリックリンク等)の変更。
	/// </summary>
	TypeChanged,

	/// <summary>
	/// コピー。
	/// </summary>
	Copied,

	/// <summary>
	/// マージ競合。
	/// </summary>
	Conflicted,
}
