// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Romly

namespace Gitplorer.Core.Models;

/// <summary>
/// コミットの署名(作者・コミッター)に使われる人の名前とメールアドレス。日時を持たない点で署名そのものとは異なり、これからのコミットにどの身元が使われるかを事前に示すために用いる。
/// </summary>
/// <param name="Name">署名の名前。</param>
/// <param name="Email">署名のメールアドレス。</param>
public sealed record CommitIdentity(string Name, string Email)
{
	/// <summary>
	/// 「名前 &lt;メール&gt;」の表示用文字列。メールアドレスが空のときは名前だけ。
	/// </summary>
	public string Display => string.IsNullOrEmpty(Email) ? Name : $"{Name} <{Email}>";
}
