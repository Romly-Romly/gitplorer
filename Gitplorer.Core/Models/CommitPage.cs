// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Romly

namespace Gitplorer.Core.Models;

/// <summary>
/// コミットログの一度の読み込みで得た、新しい順のコミットの一区切り。読み込めたコミットと、その先にまだ古いコミットが残っているかを併せて持つ。末尾に出す行を追加読み込みの誘いにするか、これより前が無い旨の案内にするかの判断に用いる。
/// </summary>
/// <param name="Commits">読み込んだコミット。新しい順に並ぶ。</param>
/// <param name="HasMore">読み込んだ範囲より前に、まだ古いコミットが残っているかどうか。</param>
public sealed record CommitPage(IReadOnlyList<CommitInfo> Commits, bool HasMore)
{
	/// <summary>
	/// コミットを 1 件も持たない空の一区切り。リポジトリを開けなかったときなど、コミットを読めない場合に用いる。
	/// </summary>
	public static CommitPage Empty { get; } = new([], false);
}
