// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Romly

namespace Gitplorer.Core.Models;

/// <summary>
/// コミットログ全体のグラフ描画データ。行ごとの描画データと、全行を通して使う最大レーン数、そして最後の行の下端に生きているレーンを持つ。行は入力のコミットと同じ順・同じ添字で対応する。最大レーン数はグラフ桁の幅を決めるのに用いる。
/// </summary>
public sealed class CommitGraph
{
	/// <summary>
	/// グラフ全体の描画データを組み立てる。
	/// </summary>
	/// <param name="rows">行ごとの描画データ。入力のコミットと同じ順・同じ添字で並ぶ。</param>
	/// <param name="laneCount">全行を通して使う最大レーン数。</param>
	/// <param name="trailingLanes">最後の行の下端に生きているレーン。</param>
	/// <param name="hasWorkingTreeLane">WIP 行から HEAD へ下ろすレーンを起こしたかどうか。</param>
	public CommitGraph(IReadOnlyList<CommitGraphRow> rows, int laneCount, IReadOnlyList<GraphLane> trailingLanes, bool hasWorkingTreeLane)
	{
		Rows = rows;
		LaneCount = laneCount;
		TrailingLanes = trailingLanes;
		HasWorkingTreeLane = hasWorkingTreeLane;
	}

	/// <summary>
	/// 行ごとの描画データ。入力のコミットと同じ順・同じ添字で対応する。
	/// </summary>
	public IReadOnlyList<CommitGraphRow> Rows { get; }

	/// <summary>
	/// 全行を通して使う最大レーン数。グラフ桁の幅を決めるのに用いる。
	/// </summary>
	public int LaneCount { get; }

	/// <summary>
	/// 最後の行の下端に生きているレーン。渡したコミット列に親が含まれていない軌道であり、コミットログの末尾に置く行へこのまま縦線として通し、続きがあることをグラフの上でも示す。すべての軌道が閉じていれば空。
	/// </summary>
	public IReadOnlyList<GraphLane> TrailingLanes { get; }

	/// <summary>
	/// WIP 行から HEAD へ下ろすレーンを起こしたかどうか。真なら WIP 行の節点から下ろした点線が HEAD の節点まで届いており、偽なら繋ぐ先の HEAD がコミット列の範囲に無い。WIP 行の下へ点線を続けるか、短い切れ端で途切れさせるかを決めるのに用いる。
	/// </summary>
	public bool HasWorkingTreeLane { get; }
}
