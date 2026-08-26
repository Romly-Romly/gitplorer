// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Romly

namespace Gitplorer.Core.ViewModels;

/// <summary>
/// ファイル一覧で並び替えの基準にする列。詳細表示の列見出しのクリックか、空欄の右クリックメニューの並び替えで切り替える。掲げる列は通常のフォルダーとごみ箱で異なるため、どちらか一方でしか意味を持たない値も含む。
/// </summary>
public enum FileSortColumn
{
	/// <summary>
	/// 名前。
	/// </summary>
	Name,

	/// <summary>
	/// 更新日時。
	/// </summary>
	Modified,

	/// <summary>
	/// 作成日時。
	/// </summary>
	Created,

	/// <summary>
	/// アクセス日時。
	/// </summary>
	Accessed,

	/// <summary>
	/// サイズ。
	/// </summary>
	Size,

	/// <summary>
	/// 種類。
	/// </summary>
	Type,

	/// <summary>
	/// 元の場所。ごみ箱でのみ掲げる。
	/// </summary>
	OriginalLocation,

	/// <summary>
	/// 削除日時。ごみ箱でのみ掲げる。
	/// </summary>
	DeletedAt
}
