// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Romly

using System.Globalization;

namespace Gitplorer.Core.Models;

/// <summary>
/// コミットログで選択した 1 件のコミットの詳細。コミットログの各行が持つ <see cref="CommitInfo"/> は行の描画に要る値だけを抜き出しているため、本文・コミッター・完全なハッシュのように選択した 1 件でしか要らない値はこちらへ分け、選択のたびに読み直す。
/// </summary>
/// <param name="Sha">完全なコミットハッシュ。</param>
/// <param name="ShortSha">短縮コミットハッシュ。</param>
/// <param name="Subject">コミットメッセージの先頭行(件名)。</param>
/// <param name="Body">コミットメッセージの本文。件名に続く空行より後の全体で、本文が無いときは空。</param>
/// <param name="AuthorName">作者名。</param>
/// <param name="AuthorEmail">作者のメールアドレス。</param>
/// <param name="AuthorWhen">作者がコミットの内容を作った日時。</param>
/// <param name="CommitterName">コミッター名。</param>
/// <param name="CommitterEmail">コミッターのメールアドレス。</param>
/// <param name="CommitterWhen">コミッターがコミットを作った日時。</param>
/// <param name="ParentShas">親コミットの完全なハッシュ。マージコミットでは複数、ルートコミットでは空。詳細ではこれを短縮形のリンクとして並べ、押されたらそのハッシュで飛び先のコミットを引き当てる。</param>
public sealed record CommitDetail(
	string Sha,
	string ShortSha,
	string Subject,
	string Body,
	string AuthorName,
	string AuthorEmail,
	DateTimeOffset AuthorWhen,
	string CommitterName,
	string CommitterEmail,
	DateTimeOffset CommitterWhen,
	IReadOnlyList<string> ParentShas)
{
	/// <summary>
	/// 本文を持つかどうか。件名だけのコミットでは false になり、詳細表示から本文の行を落とすために用いる。
	/// </summary>
	public bool HasBody => Body.Length > 0;

	/// <summary>
	/// 作者を「名前 &lt;メール&gt; 日時」の形にまとめた表示用文字列。
	/// </summary>
	public string AuthorDisplay => FormatSignature(AuthorName, AuthorEmail, AuthorWhen);

	/// <summary>
	/// コミッターを「名前 &lt;メール&gt; 日時」の形にまとめた表示用文字列。
	/// </summary>
	public string CommitterDisplay => FormatSignature(CommitterName, CommitterEmail, CommitterWhen);

	/// <summary>
	/// コミッターが作者と異なるかどうか。rebase や cherry-pick、amend を経たコミットで true になる。同じであれば同じ内容を二度並べることになるため、詳細表示ではこれが true のときにだけコミッターの行を出す。
	/// </summary>
	public bool HasDistinctCommitter =>
		!string.Equals(CommitterName, AuthorName, StringComparison.Ordinal) ||
		!string.Equals(CommitterEmail, AuthorEmail, StringComparison.Ordinal) ||
		CommitterWhen != AuthorWhen;

	/// <summary>
	/// 親コミットを持つかどうか。ルートコミットでは false になり、詳細表示から親の行を落とすために用いる。
	/// </summary>
	public bool HasParents => ParentShas.Count > 0;




	/// <summary>
	/// 署名(作者・コミッター)を「名前 &lt;メール&gt; 日時」の表示用文字列にまとめる。メールアドレスが空のときは名前と日時だけを並べる。日時はローカル時刻へ直して秒まで示す。
	/// </summary>
	/// <param name="name">署名の名前。</param>
	/// <param name="email">署名のメールアドレス。</param>
	/// <param name="when">署名の日時。</param>
	/// <returns>表示用にまとめた文字列。</returns>
	private static string FormatSignature(string name, string email, DateTimeOffset when)
	{
		var whenText = when.LocalDateTime.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
		return string.IsNullOrEmpty(email) ? $"{name}  {whenText}" : $"{name} <{email}>  {whenText}";
	}
}
