// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Romly

namespace Gitplorer.Core.Models;

/// <summary>
/// コミットログのグループの区分。見出しを描くのは期間のグループだけで、他の 2 つはコミットログの先頭と末尾に置く単独の行を収めるための器として用いる。
/// </summary>
public enum CommitGroupKind
{
	/// <summary>
	/// 作業ツリーの WIP 行を収める、コミットログ先頭のグループ。
	/// </summary>
	WorkingTree,

	/// <summary>
	/// 日付の新しさで束ねた期間のグループ。期間ラベルと件数の見出しを持つ。
	/// </summary>
	Period,

	/// <summary>
	/// 読み込み済みの範囲の終わりを示す行を収める、コミットログ末尾のグループ。
	/// </summary>
	Footer,
}
