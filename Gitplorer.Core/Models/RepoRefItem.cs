// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Romly

using System.Globalization;

namespace Gitplorer.Core.Models;

/// <summary>
/// 参照ピッカーに並べる参照(ブランチまたはタグ)1 件の表示用情報。名前で絞り込み、選ぶとコミットログの指す先へ跳ぶための、名前と飛び先だけを持つ軽い項目。
/// </summary>
/// <param name="Name">参照の名前。リモート追跡ブランチでは "origin/main" のように追跡元を冠した名前になる。</param>
/// <param name="Kind">参照の種別。ピッカーのグループ分けとアイコンの選び分けに用いる。</param>
/// <param name="TargetSha">参照が指すコミットの完全なハッシュ。タグは注釈オブジェクトを剥がした先のコミットを指す。</param>
/// <param name="IsHead">現在チェックアウト中のブランチ(HEAD)かどうか。真のとき、一覧で際立たせて描く。</param>
/// <param name="When">指すコミットのコミット日時。タグを新しい順に並べる基準と、ツールチップの表示に用いる。</param>
public sealed record RepoRefItem(string Name, RepoRefKind Kind, string TargetSha, bool IsHead, DateTimeOffset When)
{
	/// <summary>
	/// 指すコミットの短縮ハッシュ。一覧の行で飛び先の見当を付けるために添える。
	/// </summary>
	public string ShortSha => GitSha.Shorten(TargetSha);

	/// <summary>
	/// <see cref="When"/> をローカル時刻の表示用文字列にしたもの。ツールチップに用いる。
	/// </summary>
	public string WhenText => When.LocalDateTime.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);

	/// <summary>
	/// 一覧の行のツールチップ。名前が長くて省略されても全名を読めるよう、名前に続けて指すコミットのハッシュと日時を添える。
	/// </summary>
	public string Tooltip => $"{Name}\n{TargetSha}\n{WhenText}";
}
