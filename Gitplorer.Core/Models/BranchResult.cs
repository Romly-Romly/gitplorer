// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Romly

namespace Gitplorer.Core.Models;

/// <summary>
/// ブランチの作成を試みた結果の区分。成功と、いくつかの失敗の理由を区別して、呼び出し側が状態文を出し分けられるようにする。
/// </summary>
public enum BranchResult
{
	/// <summary>
	/// 作成に成功した。
	/// </summary>
	Success,

	/// <summary>
	/// 作成しようとした名前のブランチが既にある。
	/// </summary>
	AlreadyExists,

	/// <summary>
	/// 作成しようとした名前が、git のリファレンス名として使えない。
	/// </summary>
	InvalidName,

	/// <summary>
	/// 上記以外の理由で失敗した。
	/// </summary>
	Failed,
}
