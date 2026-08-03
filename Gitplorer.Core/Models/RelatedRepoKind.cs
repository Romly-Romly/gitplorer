// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Romly

namespace Gitplorer.Core.Models;

/// <summary>
/// 関連リポジトリピッカーに並べる項目の種別。ピッカーではこの種別ごとにグループを分け、アイコンと選んだときの振る舞いも種別で決める。
/// </summary>
public enum RelatedRepoKind
{
	/// <summary>
	/// サブモジュール。選ぶとそのフォルダーへ移動し、移動先でリポジトリの自動検出が働く。
	/// </summary>
	Submodule,

	/// <summary>
	/// リモート。選ぶと接続先のホスティングページをブラウザーで開く。
	/// </summary>
	Remote,
}
