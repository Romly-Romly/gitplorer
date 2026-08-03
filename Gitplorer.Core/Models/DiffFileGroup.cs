// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Romly

using System.Collections.ObjectModel;
using System.ComponentModel;
using Gitplorer.Core.Helpers;

namespace Gitplorer.Core.Models;

/// <summary>
/// 変更ファイル一覧を種別で束ねた 1 つのグループ。作業ツリーの変更では「未ステージ」「ステージ済み」の 2 グループに、コミットの変更では見出し無しの 1 グループになる。ListView のグループ表示に渡す単位となる。
/// </summary>
public sealed class DiffFileGroup : ObservableCollection<DiffFileEntry>
{
	private int selectedCount;

	/// <summary>
	/// 指定した見出しで、渡した差分ファイルを収めたグループを作る。
	/// </summary>
	/// <param name="title">グループ見出しに表示する文言。見出し無しのグループでは用いない。</param>
	/// <param name="isHeaderless">見出しを描かないグループなら true。コミットの変更を 1 グループで見せるときに用いる。</param>
	/// <param name="entries">このグループに収める差分ファイル。</param>
	/// <param name="side">このグループが作業ツリーの未ステージ・ステージ済みのどちらかを表す。見出しの一括操作ボタンの対象と文言を定める。コミットの変更(見出し無し)では null。</param>
	public DiffFileGroup(string title, bool isHeaderless, IEnumerable<DiffFileEntry> entries, WorkingTreeSide? side = null) : base(entries)
	{
		Title = title;
		IsHeaderless = isHeaderless;
		Side = side;
	}

	/// <summary>
	/// このグループの見出しに表示する文言。「未ステージ」「ステージ済み」など。
	/// </summary>
	public string Title { get; }

	/// <summary>
	/// このグループが見出しを描かないグループかどうか。コミットの変更を 1 グループで見せるときに true にし、日付グループのような見出しを描かない。
	/// </summary>
	public bool IsHeaderless { get; }

	/// <summary>
	/// このグループが作業ツリーの未ステージ・ステージ済みのどちらを表すか。見出しに置く一括操作ボタンの対象と文言を決める。コミットの変更(見出し無し)では null。
	/// </summary>
	public WorkingTreeSide? Side { get; }

	/// <summary>
	/// グループ見出しに件数として表示する文字列。要素をすべて加え終えてから表示するため、その時点の件数で確定する。
	/// </summary>
	public string CountText => CoreLoc.Format("CountItems", Count);

	/// <summary>
	/// このグループに属する項目のうち、一覧で選択されている件数。見出しの一括操作ボタンの対象と文言をこの件数で決めるため、選択が変わるたびに外から与える。
	/// </summary>
	public int SelectedCount
	{
		get => selectedCount;
		set
		{
			if (selectedCount == value)
			{
				return;
			}

			selectedCount = value;
			OnPropertyChanged(new PropertyChangedEventArgs(nameof(SelectedCount)));
			OnPropertyChanged(new PropertyChangedEventArgs(nameof(BulkActionLabel)));
		}
	}

	/// <summary>
	/// グループ見出しに置く一括操作ボタンの文言。操作の向きはグループの側で決まり(ステージ済みなら「ステージ解除」、それ以外は「ステージ」)、対象はこのグループの選択件数で決まる。選択が無いときはグループ全体が対象のため「すべて」、選択があるときはその件数を示す。見出し無しのグループでは見出しごと畳まれるため表示されない。
	/// </summary>
	public string BulkActionLabel
	{
		get
		{
			if (Side == WorkingTreeSide.Staged)
			{
				return SelectedCount > 0 ? CoreLoc.Format("UnstageSelected", SelectedCount) : CoreLoc.Get("UnstageAll");
			}

			return SelectedCount > 0 ? CoreLoc.Format("StageSelected", SelectedCount) : CoreLoc.Get("StageAll");
		}
	}
}
