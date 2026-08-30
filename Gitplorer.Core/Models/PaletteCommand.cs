// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Romly

using CommunityToolkit.Mvvm.ComponentModel;

namespace Gitplorer.Core.Models;

/// <summary>
/// コマンドパレットに並ぶ 1 項目。掲げる名前と、選ばれたときに走らせる処理を持つ。処理の中身はクリップボードや外部プロセスの起動など OS 依存の操作を含みうるため、Core は実体を持たずデリゲートとして受け取る。
/// </summary>
/// <remarks>
/// 値の等価性で比べる意味を持たないためレコードではなくクラスにする。一覧の項目としては参照で足り、絞り込みのたびに同じ実体が残る側と外れる側へ振り分けられる。
/// </remarks>
public sealed partial class PaletteCommand : ObservableObject
{
	/// <summary>
	/// パレットに掲げる名前。表示言語に従う。
	/// </summary>
	public required string Title { get; init; }

	/// <summary>
	/// 名前の下に併記する英語の名前。表示言語が英語以外でも英語の綴りで探せるようにするためのもので、絞り込みの照合は <see cref="Title"/> とこの文字列の双方に対して行う。併記しないなら空文字列。
	/// </summary>
	public string TitleEn { get; init; } = string.Empty;

	/// <summary>
	/// 英語の名前を併記するかどうか。表示言語が英語のときは名前と同じ文字列になるため、同じ行を二度掲げないよう併記しない。
	/// </summary>
	public bool HasTitleEn => TitleEn.Length > 0 && !string.Equals(TitleEn, Title, StringComparison.Ordinal);

	/// <summary>
	/// 名前の右へ添える補足。その項目にだけあてはまる情報を載せ、一覧のどの項目にも共通する情報は載せない。お気に入りは項目ごとに行き先が違うためフルパスを載せ、現在地に対して働くコマンドは対象が共通するため載せない。絞り込みの照合には用いない。添えないなら空文字列。
	/// </summary>
	public string Detail { get; init; } = string.Empty;

	/// <summary>
	/// グループ分けと、グループの並び順を決める種別。
	/// </summary>
	public required PaletteCommandKind Kind { get; init; }

	/// <summary>
	/// 行に掲げるアイコン。文字列をどう解釈して絵にするかはガワ側に委ねる。掲げないなら空文字列。
	/// </summary>
	public string IconGlyph { get; init; } = string.Empty;

	/// <summary>
	/// 実行できる状態かを判じる。null なら常に実行できる。
	/// </summary>
	public Func<bool>? CanExecute { get; init; }

	/// <summary>
	/// 選ばれたときに走らせる処理。同期の処理も、完了済みのタスクを返す形にして口を一本化する。
	/// </summary>
	public required Func<Task> ExecuteAsync { get; init; }

	/// <summary>
	/// 実行できる状態かどうか。パレットを開くたびに <see cref="CanExecute"/> で評価し直す。実行できない項目は隠さず薄く見せ、選択の移動では飛ばす。
	/// </summary>
	[ObservableProperty]
	public partial bool IsEnabled { get; set; } = true;

	/// <summary>
	/// ヒット箇所の強調に用いる検索語。絞り込みのたびに、一覧へ残った項目へ書き込む。
	/// </summary>
	[ObservableProperty]
	public partial string MatchQuery { get; set; } = string.Empty;










	/// <summary>
	/// <see cref="CanExecute"/> を評価し直し、その結果を <see cref="IsEnabled"/> へ反映する。
	/// </summary>
	internal void RefreshEnabled()
	{
		IsEnabled = CanExecute?.Invoke() ?? true;
	}
}
