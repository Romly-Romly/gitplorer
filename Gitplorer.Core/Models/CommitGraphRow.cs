// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Romly

namespace Gitplorer.Core.Models;

/// <summary>
/// コミットログの 1 行分のグラフ描画データ。行に置くコミットの節点(玉)の桁と色、その行に引く線分、そしてこの行の上端に生きているレーンを持つ。上端のレーンは、直前のグループとの境目に挟まる見出し行を貫く通過レーンとしても用いる。
/// </summary>
public sealed class CommitGraphRow
{
	/// <summary>
	/// 行の描画データを組み立てる。
	/// </summary>
	/// <param name="nodeColumn">コミットの節点を置く桁位置。</param>
	/// <param name="nodeColorIndex">コミットの節点の色を選ぶ色番号。</param>
	/// <param name="segments">この行に引く線分の一覧。</param>
	/// <param name="incomingLanes">この行の上端に生きているレーン。</param>
	/// <param name="isStashNode">この行の節が git のスタッシュを指すかどうか。真のとき箱形の節で描く。</param>
	/// <param name="isHeadNode">この行の節が HEAD の指すコミットかどうか。真のとき二重丸の節で描く。</param>
	/// <param name="hasSeveredParent">この行の節から出る軌道が、行き先を持たないまま断たれているかどうか。真のとき節の下へ短い破線の切れ端を描く。</param>
	public CommitGraphRow(int nodeColumn, int nodeColorIndex, IReadOnlyList<GraphSegment> segments, IReadOnlyList<GraphLane> incomingLanes, bool isStashNode, bool isHeadNode, bool hasSeveredParent)
	{
		NodeColumn = nodeColumn;
		NodeColorIndex = nodeColorIndex;
		Segments = segments;
		IncomingLanes = incomingLanes;
		IsStashNode = isStashNode;
		IsHeadNode = isHeadNode;
		HasSeveredParent = hasSeveredParent;
	}

	/// <summary>
	/// コミットの節点を置く桁位置。
	/// </summary>
	public int NodeColumn { get; }

	/// <summary>
	/// コミットの節点の色を選ぶ色番号。
	/// </summary>
	public int NodeColorIndex { get; }

	/// <summary>
	/// この行に引く線分の一覧。
	/// </summary>
	public IReadOnlyList<GraphSegment> Segments { get; }

	/// <summary>
	/// この行の上端に生きているレーン。直前の行から下りてくる軌道であり、この行を先頭とするグループの見出しを貫く通過レーンにもなる。
	/// </summary>
	public IReadOnlyList<GraphLane> IncomingLanes { get; }

	/// <summary>
	/// この行の節が git のスタッシュを指すかどうか。真のとき、並のコミットの丸ではなく箱形の節で描く。
	/// </summary>
	public bool IsStashNode { get; }

	/// <summary>
	/// この行の節が HEAD の指すコミットかどうか。真のとき、外側にもう一回り輪を重ねた二重丸の節で描き、ログを目で追うだけで現在地が分かるようにする。ブランチの札に頼らないため、どのブランチも指していない detached HEAD でも印が出る。
	/// </summary>
	public bool IsHeadNode { get; }

	/// <summary>
	/// この行の節から出る軌道が、行き先を持たないまま断たれているかどうか。土台が読み込み範囲の外にあるスタッシュで真になる。真のとき、節の下へ短い破線の切れ端を描き、続きが下方の未読込にあることを示す。この行はレーンを起こさないため、桁を占めずグラフの幅にも響かない。
	/// </summary>
	public bool HasSeveredParent { get; }
}
