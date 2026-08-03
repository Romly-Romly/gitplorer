// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Romly

using Gitplorer.Core.ViewModels;

namespace Gitplorer.Core.Models;

/// <summary>
/// ファイル一覧の表示モードに関する記憶の全体。まだ表示モードを保存していないフォルダーへ適用する既定のモードと、フォルダーごとに明示的に選ばれたモードの対応表を持つ。永続化する記憶の入れ物として用いる。
/// </summary>
public sealed class FileViewPreferences
{
	/// <summary>
	/// まだ表示モードを保存していないフォルダーへ適用する既定のモード。最後に切り替えたモードを覚えておき、未保存のフォルダーはこれを引き継ぐ。
	/// </summary>
	public FileViewMode Default { get; set; } = FileViewMode.Details;

	/// <summary>
	/// フォルダーのフルパスから、そのフォルダーで明示的に選ばれた表示モードへの対応表。明示的に切り替えたフォルダーだけがここに載る。
	/// </summary>
	public Dictionary<string, FileViewMode> Folders { get; set; } = new();
}
