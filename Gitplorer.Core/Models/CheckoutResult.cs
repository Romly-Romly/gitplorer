// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Romly

namespace Gitplorer.Core.Models;

/// <summary>
/// ブランチへの切り替え(チェックアウト)を試みた結果の区分。成功と、いくつかの失敗の理由を区別して、呼び出し側が状態文を出し分けられるようにする。
/// </summary>
public enum CheckoutResult
{
	/// <summary>
	/// 切り替えに成功した。
	/// </summary>
	Success,

	/// <summary>
	/// 未コミットの変更が切り替えで書き換わる位置にあり、上書きせずに退いた。リポジトリには何も書き込んでいない。
	/// </summary>
	LocalChangesBlocked,

	/// <summary>
	/// 切り替え先のローカルブランチが無い。
	/// </summary>
	NotFound,

	/// <summary>
	/// 上記以外の理由で失敗した。
	/// </summary>
	Failed,
}
