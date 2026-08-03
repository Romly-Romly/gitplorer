// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Romly

namespace Gitplorer.Core.Models;

/// <summary>
/// コミットを試みた結果の区分。成功と、いくつかの失敗の理由を区別して、呼び出し側が状態文を出し分けられるようにする。
/// </summary>
public enum CommitResult
{
	/// <summary>
	/// コミットに成功した。
	/// </summary>
	Success,

	/// <summary>
	/// 通常のコミットで、索引に載った変更が無く、コミットするものが無かった。
	/// </summary>
	NothingToCommit,

	/// <summary>
	/// user.name / user.email が未設定で、コミットの作者を定める署名を作れなかった。
	/// </summary>
	IdentityMissing,

	/// <summary>
	/// 上記以外の理由でコミットに失敗した。
	/// </summary>
	Failed,
}
