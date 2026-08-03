// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Romly

using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using Gitplorer.Core.Helpers;

namespace Gitplorer.Core.Models;

/// <summary>
/// コミットログを日付の新しさで束ねた 1 つのグループ。グループ見出しに用いる期間ラベルと、その期間に入る項目を保持する。ListView のグループ表示に渡す単位となる。期間のグループのほか、作業ツリーの WIP 行を収める先頭グループと、読み込み済みの範囲の終わりを示す行を収める末尾グループも、同じ一覧に並べるためこの型で表す。
/// </summary>
public sealed class CommitGroup : ObservableCollection<ICommitLogItem>
{
	/// <summary>
	/// 指定した見出しと区分で空のグループを作る。要素は生成後に順に加える。
	/// </summary>
	/// <param name="title">グループの見出しに表示する期間ラベル。見出しを描かない区分では用いない。</param>
	/// <param name="kind">このグループの区分。</param>
	/// <param name="periodIndex">期間のグループの並び順。新しい期間ほど小さい。期間以外の区分では用いない。</param>
	private CommitGroup(string title, CommitGroupKind kind, int periodIndex)
	{
		Title = title;
		Kind = kind;
		PeriodIndex = periodIndex;
	}

	/// <summary>
	/// 期間のグループを作る。
	/// </summary>
	/// <param name="title">見出しに表示する期間ラベル。</param>
	/// <param name="periodIndex">期間の並び順。新しい期間ほど小さい。追加読み込みで増えたコミットを、同じ期間のグループへ合流させたり、新しいグループを期間の並びの正しい位置へ挿したりするのに用いる。</param>
	/// <returns>期間のグループ。</returns>
	public static CommitGroup ForPeriod(string title, int periodIndex)
	{
		return new CommitGroup(title, CommitGroupKind.Period, periodIndex);
	}




	/// <summary>
	/// 作業ツリーの WIP 行を収める、コミットログ先頭のグループを作る。
	/// </summary>
	/// <returns>WIP 行のグループ。</returns>
	public static CommitGroup ForWorkingTree()
	{
		return new CommitGroup(string.Empty, CommitGroupKind.WorkingTree, -1);
	}




	/// <summary>
	/// コミットログ末尾の行(読み込み済みの範囲の終わり、または非リポジトリの案内)を収めるグループを作る。
	/// </summary>
	/// <returns>末尾の行のグループ。</returns>
	public static CommitGroup ForFooter()
	{
		return new CommitGroup(string.Empty, CommitGroupKind.Footer, int.MaxValue);
	}




	/// <summary>
	/// このグループの見出しに表示する期間ラベル。「3時間以内」「それ以前」など。
	/// </summary>
	public string Title { get; }

	/// <summary>
	/// このグループの区分。見出しを描くのは期間のグループだけで、先頭の WIP 行と末尾の行は見出しを持たない。
	/// </summary>
	public CommitGroupKind Kind { get; }

	/// <summary>
	/// 期間のグループの並び順。新しい期間ほど小さい。期間以外の区分では用いない。
	/// </summary>
	public int PeriodIndex { get; }

	/// <summary>
	/// このグループが作業ツリーの WIP 行を収める先頭グループかどうか。
	/// </summary>
	public bool IsWorkingTree => Kind == CommitGroupKind.WorkingTree;

	/// <summary>
	/// このグループが読み込み済みの範囲の終わりを示す行を収める末尾グループかどうか。
	/// </summary>
	public bool IsFooter => Kind == CommitGroupKind.Footer;

	/// <summary>
	/// このグループが見出しを持たないかどうか。期間のグループだけが期間ラベルと件数の見出しを持ち、先頭の WIP 行と末尾の行は単独の行として並べるため見出しを畳む。
	/// </summary>
	public bool IsHeaderless => Kind != CommitGroupKind.Period;

	/// <summary>
	/// グループ見出しに件数として表示する文字列。追加読み込みでコミットが増えると変わるため、項目の増減とともに変化を通知する。
	/// </summary>
	public string CountText => CoreLoc.Format("CountItems", Count);

	private IReadOnlyList<GraphLane> graphLanes = [];

	/// <summary>
	/// このグループの見出しを貫く通過レーン。直前のグループとの境目に挟まる見出し行に、先頭コミットの上端から下りてくる軌道をそのまま縦に描くために用いる。先頭コミットが軌道の先端(上に何も無い)なら空。見出しを描かないグループでは用いない。WIP レーンの起き伏しや HEAD の移動でグラフを組み直したとき、グループを作り直さずに配り直すため、変化を通知して描画へ反映する。
	/// </summary>
	public IReadOnlyList<GraphLane> GraphLanes
	{
		get => graphLanes;
		set
		{
			if (!ReferenceEquals(graphLanes, value))
			{
				graphLanes = value;
				OnPropertyChanged(new PropertyChangedEventArgs(nameof(GraphLanes)));
			}
		}
	}




	/// <summary>
	/// 項目の増減を、見出しに出す件数の変化としても通知する。追加読み込みで既にあるグループへコミットを継ぎ足したとき、見出しの件数を追随させるために用いる。
	/// </summary>
	/// <param name="e">項目の増減の内容。</param>
	protected override void OnCollectionChanged(NotifyCollectionChangedEventArgs e)
	{
		base.OnCollectionChanged(e);
		OnPropertyChanged(new PropertyChangedEventArgs(nameof(CountText)));
	}
}
