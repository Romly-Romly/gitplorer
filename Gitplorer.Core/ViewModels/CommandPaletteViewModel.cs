// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Romly

using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using Gitplorer.Core.Helpers;
using Gitplorer.Core.Models;
using Gitplorer.Core.Services;

namespace Gitplorer.Core.ViewModels;

/// <summary>
/// コマンドパレットの ViewModel。呼べる機能を一つの一覧に束ね、打ち込まれた検索語で絞り込み、見出し付きのグループへ並べる。
/// </summary>
/// <remarks>
/// 何が載るかはアプリごとの事情のため、この ViewModel は顔ぶれを自ら知らず、<see cref="Register"/> で渡された供給元を開くたびに呼んで組み直す。項目の実行も <see cref="PaletteCommand.ExecuteAsync"/> のデリゲート越しに委ねるため、OS 依存の操作を Core へ持ち込まずに済む。
/// </remarks>
public sealed partial class CommandPaletteViewModel : ObservableObject
{
	/// <summary>
	/// 項目の供給元。パレットを開くたびにすべて呼び、その時点の顔ぶれを組み直す。
	/// </summary>
	private readonly List<Func<IEnumerable<PaletteCommand>>> providers = new();

	/// <summary>
	/// 開いた時点で供給元から集めた全項目。絞り込みの有無に依らず保持する原本で、検索はこの並び順を崩さずヒットした項目だけを <see cref="Groups"/> へ写す。
	/// </summary>
	private readonly List<PaletteCommand> commands = new();

	/// <summary>
	/// 一覧に見えている項目を、グループの区切りを取り払って表示順に並べたもの。
	/// </summary>
	private readonly List<PaletteCommand> visible = new();

	/// <summary>
	/// 現在の絞り込みの検索語。前後の空白は落として保持する。空のときは絞り込みを行わない。
	/// </summary>
	private string query = string.Empty;

	/// <summary>
	/// 一覧へ流す、見出し付きのグループ。同一インスタンスを保ったまま中身を入れ替えるため、ビューとの結線は一度で済む。
	/// </summary>
	public ObservableCollection<PaletteGroup> Groups { get; } = new();

	/// <summary>
	/// 一覧に見えている項目の表示順の並び。グループ表示の一覧では選択の位置を索引で辿れないため、選択の移動はこの平らな並びの上で行う。
	/// </summary>
	public IReadOnlyList<PaletteCommand> Visible => visible;

	/// <summary>
	/// 絞り込みの結果、1 件も該当しないかどうか。該当なしの案内の出し分けに用いる。
	/// </summary>
	[ObservableProperty]
	public partial bool IsEmpty { get; set; }










	/// <summary>
	/// 項目の供給元を加える。供給元はパレットを開くたびに呼ばれるため、そのときどきの現在地やお気に入りに応じた顔ぶれを返してよい。
	/// </summary>
	/// <param name="provider">パレットに載せる項目を返す供給元。</param>
	public void Register(Func<IEnumerable<PaletteCommand>> provider)
	{
		providers.Add(provider);
	}










	/// <summary>
	/// パレットを開くのに先立ち、供給元から項目を集め直し、各項目が実行できる状態かを評価して、検索語を消した状態の一覧を組む。開いている間は現在地もリポジトリの状態も変わらないため、実行の可否の評価はここでの一度きりにする。
	/// </summary>
	public void Open()
	{
		commands.Clear();
		foreach (var provider in providers)
		{
			commands.AddRange(provider());
		}

		foreach (var command in commands)
		{
			command.RefreshEnabled();
		}

		query = string.Empty;
		Rebuild();
	}










	/// <summary>
	/// 一覧を、名前が検索語に一致する項目だけへ絞り込む。空の検索語ですべてへ戻す。
	/// </summary>
	/// <param name="value">絞り込みの検索語。前後の空白は落として扱う。</param>
	public void Filter(string value)
	{
		query = value.Trim();
		Rebuild();
	}










	/// <summary>
	/// 一覧の表示順で最初の、実行できる項目を返す。開いた直後と絞り込みの直後に選んでおく項目として、また Enter の行き先として用いる。
	/// </summary>
	/// <returns>最初の実行できる項目。1 件も無ければ null。</returns>
	public PaletteCommand? FirstEnabled()
	{
		return visible.FirstOrDefault(command => command.IsEnabled);
	}










	/// <summary>
	/// 一覧の表示順で、指定の項目から指定の向きへ数えて次にある、実行できる項目を返す。実行できない項目は飛ばす。端では止まり、反対の端へは回り込まない。
	/// </summary>
	/// <param name="current">数え始める位置にある項目。選択が無いときや、絞り込みで一覧から外れた項目を渡されたときは、進む向きの端から数え始める。</param>
	/// <param name="delta">進む向き。正の値で後ろへ、負の値で前へ。大きさは用いず符号だけを見る。</param>
	/// <returns>次にある実行できる項目。その向きに残っていなければ null。</returns>
	public PaletteCommand? Step(PaletteCommand? current, int delta)
	{
		var step = Math.Sign(delta);
		if (step == 0 || visible.Count == 0)
		{
			return null;
		}

		var index = current is null ? -1 : visible.IndexOf(current);
		if (index < 0)
		{
			index = step > 0 ? -1 : visible.Count;
		}

		for (var next = index + step; next >= 0 && next < visible.Count; next += step)
		{
			if (visible[next].IsEnabled)
			{
				return visible[next];
			}
		}

		return null;
	}










	/// <summary>
	/// グループを、集めた項目の控えと現在の検索語から組み直す。種別ごとに「コマンド」「お気に入り」のグループへ分け、該当の無いグループは作らない。
	/// </summary>
	private void Rebuild()
	{
		Groups.Clear();
		visible.Clear();

		AddGroup(CoreLoc.Get("PaletteGroupCommands"), PaletteCommandKind.Command);
		AddGroup(CoreLoc.Get("PaletteGroupFavorites"), PaletteCommandKind.Favorite);

		IsEmpty = Groups.Count == 0;
	}










	/// <summary>
	/// 指定の種別の項目を検索語で絞り込み、1 件でも残れば見出し付きのグループとして一覧へ加える。残った項目には、ヒット箇所を強調できるよう検索語を配る。
	/// </summary>
	/// <param name="title">グループ見出しに表示する文言。</param>
	/// <param name="kind">このグループに収める項目の種別。</param>
	private void AddGroup(string title, PaletteCommandKind kind)
	{
		// 検索語を素直に含む項目を先に、飛び飛びでしか一致しない項目を後に置く。照合は素直な一致で外れると飛び飛びの一致まで拾う緩いもののため、段を分けないと、素直に一致する項目より先に飛び飛びの一致が並んで Enter の行き先が狂う。OrderBy は安定なため、同じ段の中では登録順が保たれる。
		var items = commands
			.Where(command => command.Kind == kind)
			.Select(command => (command, rank: Rank(command, query)))
			.Where(entry => entry.rank >= 0)
			.OrderBy(entry => entry.rank)
			.Select(entry => entry.command)
			.ToList();

		if (items.Count == 0)
		{
			return;
		}

		foreach (var command in items)
		{
			command.MatchQuery = query;
		}

		Groups.Add(new PaletteGroup(title, items));
		visible.AddRange(items);
	}










	/// <summary>
	/// 項目が検索語にどれだけ素直に一致するかを返す。表示言語の名前と併記の英語名の双方で照合し、素直に一致する側を採る。英語名を持たない項目は表示言語の名前だけで判じる。
	/// </summary>
	/// <param name="command">照合する項目。</param>
	/// <param name="query">検索語。</param>
	/// <returns>どちらかの名前が検索語を連続して含むなら 0、飛び飛びでのみ一致するなら 1、どちらも一致しないなら -1。</returns>
	private static int Rank(PaletteCommand command, string query)
	{
		var byTitle = Rank(command.Title, query);
		if (command.TitleEn.Length == 0)
		{
			return byTitle;
		}

		var byTitleEn = Rank(command.TitleEn, query);
		if (byTitle < 0)
		{
			return byTitleEn;
		}

		return byTitleEn < 0 ? byTitle : Math.Min(byTitle, byTitleEn);
	}










	/// <summary>
	/// 名前が検索語にどれだけ素直に一致するかを返す。一致するかどうかの判定そのものは <see cref="FileNameFilter"/> に委ね、ここでは段の切り分けだけを見る。
	/// </summary>
	/// <param name="title">照合する名前。</param>
	/// <param name="query">検索語。</param>
	/// <returns>検索語を連続して含むなら 0、飛び飛びでのみ一致するなら 1、一致しないなら -1。検索語が空のときはすべて 0。</returns>
	private static int Rank(string title, string query)
	{
		if (query.Length == 0)
		{
			return 0;
		}

		if (title.Contains(query, StringComparison.InvariantCultureIgnoreCase))
		{
			return 0;
		}

		return FileNameFilter.Matches(title, query) ? 1 : -1;
	}
}
