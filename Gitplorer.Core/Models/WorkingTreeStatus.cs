// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Romly

using Gitplorer.Core.Helpers;

namespace Gitplorer.Core.Models;

/// <summary>
/// 作業ツリーの未コミットの変更を種別ごとに数えた集計。コミットログ先頭のWIP行に出す要約の元になる。各ファイルは種別を1つに定めて1回だけ数える。
/// </summary>
/// <param name="Modified">内容が変わった追跡済みファイルの数。型変更・名前変更・競合もここに含める。</param>
/// <param name="Added">新規に加わったファイルの数。ステージ済みの新規と未追跡の両方を数える。</param>
/// <param name="Deleted">削除されたファイルの数。</param>
public sealed record WorkingTreeStatus(int Modified, int Added, int Deleted)
{
	/// <summary>
	/// 変更が一件も無い状態を表す集計。git 管理下でないフォルダーや、状態の読み取りに失敗したときの既定値に用いる。
	/// </summary>
	public static WorkingTreeStatus Empty { get; } = new(0, 0, 0);

	/// <summary>
	/// 未コミットの変更が一件でもあるかどうか。WIP行を出すかどうかの判定に用いる。
	/// </summary>
	public bool HasChanges => Modified > 0 || Added > 0 || Deleted > 0;

	/// <summary>
	/// WIP行のキャプションに出す要約文。件数が 0 の種別は省き、「変更3 追加1 削除2」のように種別と件数を並べる。変更が無いときは空文字を返す。
	/// </summary>
	public string Summary
	{
		get
		{
			var parts = new List<string>(3);
			if (Modified > 0)
			{
				parts.Add(CoreLoc.Format("WipModified", Modified));
			}

			if (Added > 0)
			{
				parts.Add(CoreLoc.Format("WipAdded", Added));
			}

			if (Deleted > 0)
			{
				parts.Add(CoreLoc.Format("WipDeleted", Deleted));
			}

			return string.Join(" ", parts);
		}
	}
}
