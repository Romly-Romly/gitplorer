// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Romly

namespace Gitplorer.Core.Models;

/// <summary>
/// コミットを指すブランチ 1 件の表示用情報。コミットログでメッセージの前に、タグの札に先立って色付きの札として表示する。札の色は指すコミットの節点の色に合わせ、グラフのどのレーンがどのブランチかを目で辿れるようにする。ローカルとリモート追跡枝、そして現在チェックアウト中のブランチ(HEAD)で札の見た目を分けられるよう、その区別を持つ。
/// </summary>
/// <param name="Name">ブランチ名。リモート追跡枝では "origin/main" のように追跡元を冠した名前になる。</param>
/// <param name="IsRemote">リモート追跡枝かどうか。真ならリモート、偽ならローカル。</param>
/// <param name="IsHead">現在チェックアウト中のブランチ(HEAD)かどうか。真のとき、他のブランチと見分けられるよう際立たせて描く。</param>
public sealed record BranchRef(string Name, bool IsRemote, bool IsHead)
{
	/// <summary>
	/// 札の色を選ぶ色番号。指すコミットの節点の色番号に合わせ、グラフのレーンと札の色をひも付ける。色番号はグラフのレイアウトが済んで初めて定まるため、割り当て前は既定値の 0 で、レイアウト後に指すコミットの節点の色番号で埋める。
	/// </summary>
	public int ColorIndex { get; set; }
}
