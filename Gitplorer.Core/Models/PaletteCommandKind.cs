// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Romly

namespace Gitplorer.Core.Models;

/// <summary>
/// コマンドパレットの項目の種別。パレットの一覧を見出し付きのグループへ分けるためと、グループの並び順を決めるために用いる。並び順は宣言の順に従う。
/// </summary>
public enum PaletteCommandKind
{
	/// <summary>
	/// アプリの機能を呼ぶコマンド。表示の切り替え、パスのコピー、現在地を外部アプリで開くことなど、実行できる操作はすべてこれにあたる。
	/// </summary>
	Command,

	/// <summary>
	/// お気に入りに登録されたフォルダーへの移動。
	/// </summary>
	Favorite
}
