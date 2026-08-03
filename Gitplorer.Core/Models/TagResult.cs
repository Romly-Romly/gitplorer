// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Romly

namespace Gitplorer.Core.Models;

/// <summary>
/// タグの作成・削除を試みた結果の区分。成功と、いくつかの失敗の理由を区別して、呼び出し側が状態文を出し分けられるようにする。作成と削除で起こりうる理由は重ならないため、区分は一つにまとめて扱う。
/// </summary>
public enum TagResult
{
	/// <summary>
	/// 作成・削除に成功した。
	/// </summary>
	Success,

	/// <summary>
	/// 作成しようとした名前のタグが既にある。
	/// </summary>
	AlreadyExists,

	/// <summary>
	/// 作成しようとした名前が、git のリファレンス名として使えない。
	/// </summary>
	InvalidName,

	/// <summary>
	/// user.name / user.email が未設定で、注釈付きタグに要る「貼った人」の署名を作れなかった。軽量タグは署名を持たないため、この理由では失敗しない。
	/// </summary>
	IdentityMissing,

	/// <summary>
	/// 削除しようとしたタグが無い。
	/// </summary>
	NotFound,

	/// <summary>
	/// 上記以外の理由で失敗した。
	/// </summary>
	Failed,
}
