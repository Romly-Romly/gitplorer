// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Romly

using Gitplorer.Core.ViewModels;

namespace Gitplorer.Core.Models;

/// <summary>
/// ファイル一覧の並び順に関する記憶の全体。まだ並び順を保存していないフォルダーへ適用する既定の並びと、フォルダーごとに明示的に選ばれた並びの対応表を持つ。永続化する記憶の入れ物として用いる。
/// </summary>
public sealed class SortPreferences
{
	/// <summary>
	/// まだ並び順を保存していないフォルダーへ適用する既定の並び。最後に並べ替えた並びを覚えておき、未保存のフォルダーはこれを引き継ぐ。
	/// </summary>
	public FileSortState Default { get; set; } = new(FileSortColumn.Name, true);

	/// <summary>
	/// フォルダーのフルパスから、そのフォルダーで明示的に選ばれた並びへの対応表。明示的に並べ替えたフォルダーだけがここに載る。
	/// </summary>
	public Dictionary<string, FileSortState> Folders { get; set; } = new();
}
