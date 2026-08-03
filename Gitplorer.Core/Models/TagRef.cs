// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Romly

using System.Globalization;

namespace Gitplorer.Core.Models;

/// <summary>
/// コミットに付くタグ 1 件の表示用情報。コミットログでメッセージの前に付す色付きの札の元にする。注釈付きタグは中身(メッセージ・貼った人・日時)を持つ第一級オブジェクトで、軽量タグはコミットを指すだけのポインタのため、札の見た目を分けられるようこの区別を持つ。注釈付きのときは、札のホバーで見せる中身も併せて持つ。
/// </summary>
/// <param name="Name">タグ名。</param>
/// <param name="IsAnnotated">注釈付きタグかどうか。真なら注釈付き、偽なら軽量タグ。</param>
public sealed record TagRef(string Name, bool IsAnnotated)
{
	/// <summary>
	/// 注釈付きタグのメッセージ。軽量タグや、メッセージの無い注釈付きタグでは null。
	/// </summary>
	public string? Message { get; init; }

	/// <summary>
	/// 注釈付きタグを貼った人の名前。軽量タグでは null。
	/// </summary>
	public string? TaggerName { get; init; }

	/// <summary>
	/// 注釈付きタグを貼った人のメールアドレス。軽量タグでは null。
	/// </summary>
	public string? TaggerEmail { get; init; }

	/// <summary>
	/// 注釈付きタグを貼った日時。軽量タグでは null。
	/// </summary>
	public DateTimeOffset? When { get; init; }

	/// <summary>
	/// <see cref="When"/> をローカル時刻の表示用文字列にしたもの。日時が無いときは空。
	/// </summary>
	public string WhenText => When.HasValue ? When.Value.LocalDateTime.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) : string.Empty;

	/// <summary>
	/// 貼った人を「名前 &lt;メール&gt;」の形にまとめた表示用文字列。メールアドレスが空のときは名前のみ、名前も空のときは空を返す。
	/// </summary>
	public string TaggerDisplay => string.IsNullOrEmpty(TaggerEmail) ? TaggerName ?? string.Empty : $"{TaggerName} <{TaggerEmail}>";

	/// <summary>
	/// 札のホバーで見せる、注釈付きタグの中身。タグ名を見出しに、メッセージ、貼った人と日時を空行で区切って数行へまとめる。空の要素は挟まず、軽量タグでは中身が無いため空を返す。
	/// </summary>
	public string AnnotationTooltip
	{
		get
		{
			if (!IsAnnotated)
			{
				return string.Empty;
			}

			// 貼った人と日時は 1 行にまとめる。片方だけのときはその片方だけを出す。
			string meta;
			if (string.IsNullOrEmpty(TaggerDisplay))
			{
				meta = WhenText;
			}
			else if (string.IsNullOrEmpty(WhenText))
			{
				meta = TaggerDisplay;
			}
			else
			{
				meta = $"{TaggerDisplay}  •  {WhenText}";
			}

			// タグ名を見出しに、メッセージ、メタ情報を空行で区切って積む。中身の無い段は挟まない。
			var lines = new List<string> { Name };
			if (!string.IsNullOrEmpty(Message))
			{
				lines.Add(string.Empty);
				lines.Add(Message);
			}

			if (!string.IsNullOrEmpty(meta))
			{
				lines.Add(string.Empty);
				lines.Add(meta);
			}

			return string.Join("\n", lines);
		}
	}
}
