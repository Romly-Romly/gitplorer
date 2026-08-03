// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Romly

namespace Gitplorer.Core.Models;

/// <summary>
/// 変更ファイル一覧に並べる 1 件分の差分ファイル。リポジトリのルートからの相対パスと変更の種別を持つ。改名のときは改名前のパスも持つ。
/// </summary>
/// <param name="Path">リポジトリのルートからの相対パス。改名では改名後のパス。</param>
/// <param name="ChangeKind">この変更の種別。</param>
/// <param name="OldPath">改名前のリポジトリルートからの相対パス。改名・コピー以外では null。</param>
/// <param name="Side">作業ツリーの変更のとき、この変更が未ステージ・ステージ済みのどちらに属するか。ステージ・ステージ解除の対象を定める。コミットの差分では区別が無いため null。</param>
public sealed record DiffFileEntry(string Path, DiffChangeKind ChangeKind, string? OldPath = null, WorkingTreeSide? Side = null)
{
	/// <summary>
	/// 変更の種別を 1 文字で表す記号。追加は A、変更は M、削除は D、改名は R、種別変更は T、コピーは C、競合は !。
	/// </summary>
	public string StatusGlyph => ChangeKind switch
	{
		DiffChangeKind.Added => "A",
		DiffChangeKind.Deleted => "D",
		DiffChangeKind.Renamed => "R",
		DiffChangeKind.TypeChanged => "T",
		DiffChangeKind.Copied => "C",
		DiffChangeKind.Conflicted => "!",
		_ => "M",
	};

	/// <summary>
	/// 一覧に表示するキャプション。通常はリポジトリルートからの相対パス。改名・コピーのときは「改名前 → 改名後」の形で示す。
	/// </summary>
	public string DisplayPath => OldPath is null ? Path : $"{OldPath} → {Path}";
}
