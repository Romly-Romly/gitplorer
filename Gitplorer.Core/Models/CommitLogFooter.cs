// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Romly

using System.ComponentModel;
using Gitplorer.Core.Helpers;

namespace Gitplorer.Core.Models;

/// <summary>
/// コミットログの末尾に置く行。まだ古いコミットが残っているときは追加読み込みの誘いを、すべて読み終えているときはこれより前にコミットが無い旨を示す。読み込み済みの範囲がどこで終わるのかを、末尾を見れば必ず判じられるようにするために置く。非リポジトリのフォルダーでは、コミットログが無い理由の案内をこの行で示す。
/// </summary>
public sealed class CommitLogFooter : ICommitLogItem, INotifyPropertyChanged
{
	private bool isLoading;

	/// <summary>
	/// 読み込み済みの範囲より前に、まだ古いコミットが残っているかどうか。true のときは追加読み込みのボタンを、false のときはこれより前にコミットが無い旨の案内を出す。
	/// </summary>
	public bool HasMore { get; init; }

	/// <summary>
	/// 最後のコミットの下端に生きているレーン。まだ読み込んでいない古いコミットへ続く軌道であり、この行を貫く縦線として描いてグラフが途切れて見えないようにする。すべて読み終えていれば空。
	/// </summary>
	public IReadOnlyList<GraphLane> GraphLanes { get; init; } = [];

	/// <summary>
	/// 追加読み込みの誘いを出さないときに示す案内文。既定はこれより前にコミットが無い旨で、非リポジトリのフォルダーではコミットログが無い理由に差し替える。
	/// </summary>
	public string Caption { get; init; } = CoreLoc.Get("FooterNoEarlierCommits");

	/// <summary>
	/// 追加読み込みの最中かどうか。読み込みの開始と完了で変わるため、変化を通知する。
	/// </summary>
	public bool IsLoading
	{
		get => isLoading;
		set
		{
			if (isLoading != value)
			{
				isLoading = value;
				PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsLoading)));
				PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(CanLoadMore)));
			}
		}
	}

	/// <summary>
	/// 今この行から追加読み込みを行えるかどうか。古いコミットが残っていて、かつ読み込みの最中でないときに true。追加読み込みのボタンの可否に用いる。
	/// </summary>
	public bool CanLoadMore => HasMore && !isLoading;

	/// <summary>
	/// プロパティの変化通知。<see cref="IsLoading"/> と、それに連なる <see cref="CanLoadMore"/> の変化を束縛先へ伝えるために発火する。
	/// </summary>
	public event PropertyChangedEventHandler? PropertyChanged;
}
