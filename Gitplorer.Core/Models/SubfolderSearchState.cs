// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Romly

namespace Gitplorer.Core.Models;

/// <summary>
/// ファイル名検索を現在地のサブフォルダーへ広げる検索の進み具合。
/// </summary>
public enum SubfolderSearchState
{
	/// <summary>
	/// サブフォルダーの検索を開始していない。
	/// </summary>
	Idle,

	/// <summary>
	/// サブフォルダーを検索している最中。
	/// </summary>
	Searching,

	/// <summary>
	/// サブフォルダーを最後まで検索し終えた。
	/// </summary>
	Completed,

	/// <summary>
	/// 一致した項目の数が上限に達したため、検索を途中で打ち切った。
	/// </summary>
	Truncated,
}
