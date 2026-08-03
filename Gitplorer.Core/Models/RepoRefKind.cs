// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Romly

namespace Gitplorer.Core.Models;

/// <summary>
/// 参照ピッカーに並べる参照の種別。ピッカーではこの種別ごとにグループを分け、アイコンと見た目も種別で選ぶ。
/// </summary>
public enum RepoRefKind
{
	/// <summary>
	/// ローカルブランチ。
	/// </summary>
	LocalBranch,

	/// <summary>
	/// リモート追跡ブランチ。"origin/main" のように追跡元を冠した名前を持つ。
	/// </summary>
	RemoteBranch,

	/// <summary>
	/// タグ。注釈付き・軽量のいずれも含む。
	/// </summary>
	Tag,
}
