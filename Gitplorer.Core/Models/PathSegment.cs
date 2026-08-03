// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Romly

namespace Gitplorer.Core.Models;

/// <summary>
/// アドレスバーのパンくず 1 片。パスの 1 階層を表し、表示名とその階層までのフルパスを持つ。
/// </summary>
/// <param name="Name">パンくずに表示する名前。ドライブ直下では "C:" のようなルート表記になる。</param>
/// <param name="FullPath">その階層までのフルパス。クリック時の移動先となる。</param>
/// <param name="RootKind">この階層が git リポジトリの根であるときの根の種類。コミットログは根に立ったときだけ表示するため、パスのどこに根があるかを印で示し、あわせてサブモジュール等の種類を見分けた印にできるようにする。根でなければ <see cref="RepositoryRootKind.None"/>。</param>
public sealed record PathSegment(string Name, string FullPath, RepositoryRootKind RootKind = RepositoryRootKind.None)
{
	/// <summary>
	/// この階層が、種類を問わず git リポジトリの根かどうか。
	/// </summary>
	public bool IsRepositoryRoot => RootKind != RepositoryRootKind.None;
}
