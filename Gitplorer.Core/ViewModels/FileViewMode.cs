// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Romly

namespace Gitplorer.Core.ViewModels;

/// <summary>
/// ファイル一覧の表示モード。ファイル専用ツールバーの表示切り替えで選ぶ。
/// </summary>
public enum FileViewMode
{
	/// <summary>
	/// 詳細表示。列見出しの下に一行一項目で、名前・日時・サイズを列で並べる。
	/// </summary>
	Details,

	/// <summary>
	/// サムネイル表示。項目をタイル状に敷き詰め、シェルが縮小画像を作れる種類はその縮小画像を、作れない種類は関連付けアイコンを大きく表示する。
	/// </summary>
	Thumbnails
}
