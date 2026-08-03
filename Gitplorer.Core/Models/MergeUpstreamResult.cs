// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Romly

namespace Gitplorer.Core.Models;

/// <summary>
/// 上流(追跡先のリモート追跡枝)の取り込みを試みた結果の区分。成功の形(ファストフォワードかマージコミットか)と、いくつかの中止・失敗の理由を区別して、呼び出し側が状態文を出し分けられるようにする。
/// </summary>
public enum MergeUpstreamResult
{
	/// <summary>
	/// ファストフォワードで取り込んだ。現在のブランチに独自のコミットが無く、先端を上流の先端へ進めるだけで済んだ。
	/// </summary>
	FastForwarded,

	/// <summary>
	/// マージコミットを作って取り込んだ。現在のブランチと上流が分岐していたが、衝突は無かった。
	/// </summary>
	Merged,

	/// <summary>
	/// 上流に取り込むものが無く、何もしなかった。
	/// </summary>
	UpToDate,

	/// <summary>
	/// 現在のブランチが上流を持たない。detached HEAD や、追跡先を設定していないブランチ。
	/// </summary>
	NoUpstream,

	/// <summary>
	/// 取り込むと衝突することが実行前の判定で分かったため、リポジトリへ一切触れずに中止した。
	/// </summary>
	WouldConflict,

	/// <summary>
	/// 作業ツリーの未コミットの変更が取り込みで書き換わる位置にあるため、上書きを避けて中止した。リポジトリは変えていない。
	/// </summary>
	LocalChangesBlocked,

	/// <summary>
	/// user.name / user.email が未設定で、マージコミットの作者を定める署名を作れなかった。
	/// </summary>
	IdentityMissing,

	/// <summary>
	/// 実行したマージが衝突で止まり、リポジトリがマージ途中の状態で残っている。索引や作業ツリーが実行前の判定の後に書き換えられた場合に限られる。作業ツリーの変更を勝手に消さないよう、巻き戻しは行わない。
	/// </summary>
	Conflicted,

	/// <summary>
	/// 上記以外の理由で取り込みに失敗した。
	/// </summary>
	Failed,
}
