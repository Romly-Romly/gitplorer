// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Romly

namespace Gitplorer.Core.Models;

/// <summary>
/// 関連リポジトリピッカーに並べる 1 件の表示用情報。現在地リポジトリから見た「別のリポジトリへの扉」で、サブモジュールならそのフォルダーへの移動、リモートなら接続先をブラウザーで開くための値を持つ。
/// </summary>
/// <param name="Name">項目の名前。サブモジュールではリポジトリルートからの相対パス、リモートでは "origin" のような登録名。</param>
/// <param name="Kind">項目の種別。グループ分け・アイコン・選んだときの振る舞いを決める。</param>
/// <param name="Detail">行の右端に添える補足。サブモジュールではチェックアウト中コミットの短縮ハッシュ(未取得ならその旨)、リモートでは接続先の URL。</param>
/// <param name="IsMuted">行を薄く描くかどうか。未取得のサブモジュールと、ブラウザーで開ける形式の URL を持たないリモートで真にし、選んでも中身へ届かないことを見た目で伝える。</param>
public sealed record RelatedRepoItem(string Name, RelatedRepoKind Kind, string Detail, bool IsMuted)
{
	/// <summary>
	/// サブモジュールを選んだときに移動するフォルダーのフルパス。リモートでは null。
	/// </summary>
	public string? NavigateTarget { get; init; }

	/// <summary>
	/// リモートを選んだときにブラウザーで開く URL。http(s) の接続先はそのまま、ssh 系の接続先はホスティングページの https へ写した値。写せない形式とサブモジュールでは null。
	/// </summary>
	public string? BrowseUrl { get; init; }

	/// <summary>
	/// 行のツールチップ。名前が長くて省略されても全体を読めるよう、名前に続けて接続先や取得状態などの詳細を添える。
	/// </summary>
	public string Tooltip { get; init; } = string.Empty;
}
