// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Romly

namespace Gitplorer.Core.Models;

/// <summary>
/// 項目の改名を試みて失敗した理由の区分。呼び出し側が利用者へ理由を示し分けられるようにする。
/// </summary>
public enum RenameFailure
{
	/// <summary>
	/// 失敗していない(改名に成功した)。
	/// </summary>
	None,

	/// <summary>
	/// 新しい名前に、ファイル名として使えない文字が含まれている。
	/// </summary>
	InvalidName,

	/// <summary>
	/// 新しい名前と同名の項目が同じフォルダーに既にある。
	/// </summary>
	AlreadyExists,

	/// <summary>
	/// ファイルシステム操作が失敗した。他のプロセスが対象を使用中の場合など。OS が報せた詳細メッセージが付く。
	/// </summary>
	Error,
}
