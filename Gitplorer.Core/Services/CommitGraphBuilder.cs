// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Romly

using Gitplorer.Core.Models;

namespace Gitplorer.Core.Services;

/// <summary>
/// コミットの並び(新しい順)から、コミットログのグラフ描画データを組み立てる。各コミットの親ハッシュを辿ってレーン(縦の軌道)を割り当て、行ごとに節点の桁・色と線分を求める。入力の並びはそのまま用いて内部で並べ替えは行わず、親が子より後(下)の行に来ていること(位相順)を前提とする。親が下方の遠い行にいるときは、その行までレーンを引き延ばす。
/// ただしスタッシュだけは、土台が渡された範囲に含まれていないときレーンを起こさない。土台へ辿り着けないレーンは末尾まで生き続けて桁を占め続けるため、スタッシュの数だけグラフの幅が広がってしまうのを避ける。この場合は節から下へ短い破線の切れ端を描く印を立て、行き先が読み込みの外にあることだけを示す。
/// </summary>
public static class CommitGraphBuilder
{
	/// <summary>
	/// 作業ツリーの WIP 行から HEAD へ下ろすレーンの色番号。未コミットの変更は仮のものであることを示すため、配色表の色ではなく専用の控えめな色で描く印として、配色表に無い負の番号を用いる。
	/// </summary>
	public const int WorkingTreeColorIndex = -1;

	/// <summary>
	/// コミット列からグラフを組み立てる。返す行は入力のコミットと同じ順・同じ添字で対応する。
	/// </summary>
	/// <param name="commits">グラフにするコミット。新しい順で、かつ親が子より後に来る位相順に並んでいることを前提とする。</param>
	/// <param name="workingTreeParentSha">作業ツリーの WIP 行から点線を下ろす先(HEAD)のコミットハッシュ。null なら WIP のレーンを起こさない。指す先が commits の範囲に無いときも、届かないレーンが幅を占め続けないようスタッシュと同じ扱いでレーンを起こさない。</param>
	/// <returns>行ごとの描画データと、全体で使う最大レーン数、そして最後の行の下端になお生きているレーン。</returns>
	public static CommitGraph Build(IReadOnlyList<CommitInfo> commits, string? workingTreeParentSha = null)
	{
		var rows = new CommitGraphRow[commits.Count];

		// この範囲に含まれるコミットのハッシュ。スタッシュの土台が範囲の中にあるかを判じるのに使う。
		var known = new HashSet<string>(commits.Select(c => c.Sha));

		// lanes[c] はその桁のレーンが次に待つ親コミットのハッシュ。空きは null。laneColor[c] はそのレーンの色番号で lanes と桁で対応する。laneDashed[c] はそのレーンを点線で描くか(スタッシュの節から生えたレーンか)で、同じく桁で対応する。
		var lanes = new List<string?>();
		var laneColor = new List<int>();
		var laneDashed = new List<bool>();
		int nextColor = 0;
		int maxLanes = 0;

		// WIP 行から HEAD へ下ろす軌道。先頭行の上から桁 0 の点線レーンとして下ろし、HEAD のコミットの節点へ集約させる。HEAD と WIP の間に他のコミット(先行するリモート追跡枝など)が挟まっても、そのレーンと並走して HEAD まで届く。
		bool hasWorkingTreeLane = workingTreeParentSha is not null && known.Contains(workingTreeParentSha);
		if (hasWorkingTreeLane)
		{
			SetLane(lanes, laneColor, laneDashed, 0, workingTreeParentSha!, WorkingTreeColorIndex, dashed: true);
		}

		for (int i = 0; i < commits.Count; i++)
		{
			var commit = commits[i];
			var sha = commit.Sha;
			var parents = commit.ParentShas;

			// この行の上端に生きているレーン。レーンを書き換える前の状態から控える。見出しの通過レーンにも使う。
			var incomingLanes = SnapshotLanes(lanes, laneColor, laneDashed);

			// このコミットを待っていたレーン。既に上に描かれた子から下りてきた軌道で、ここで節点へ集約される。
			var waiting = new List<int>();
			for (int c = 0; c < lanes.Count; c++)
			{
				if (lanes[c] == sha)
				{
					waiting.Add(c);
				}
			}

			int nodeColumn;
			int nodeColor;
			if (waiting.Count == 0)
			{
				// どのレーンも待っていない。HEAD など初めて現れる軌道の先端。左端の空き桁に据え、新しい色を割り当てる。
				nodeColumn = FirstFreeColumn(lanes, 0);
				nodeColor = nextColor;
				nextColor += 1;
			}
			else
			{
				// 待っていたレーンの最も左を節点の桁とし、他の待ちレーンはこの節点へ寄せる。色は配色表の色番号を持つ最も左の待ちレーンから引き継ぐ。WIP のレーンは専用色のため引き継ぎ元にせず、それしか待っていない(HEAD が軌道の先端にある)ときは新しい色を割り当てる。
				nodeColumn = waiting[0];
				nodeColor = WorkingTreeColorIndex;
				foreach (int c in waiting)
				{
					if (laneColor[c] >= 0)
					{
						nodeColor = laneColor[c];
						break;
					}
				}

				if (nodeColor < 0)
				{
					nodeColor = nextColor;
					nextColor += 1;
				}
			}

			var segments = new List<GraphSegment>();

			// 上半分。上端に生きていた各レーンを中央へ向けて引く。このコミットを待っていたレーンは節点の桁へ寄せ、それ以外はそのまま縦に下ろす。
			foreach (var lane in incomingLanes)
			{
				double toColumn = lanes[lane.Column] == sha ? nodeColumn : lane.Column;
				segments.Add(new GraphSegment(lane.Column, toColumn, lane.ColorIndex, IsTopHalf: true, lane.IsDashed));
			}

			// 待っていたレーンは節点へ集約したので、いったんすべて空ける。節点の桁は続けて第 1 親で埋め直す。
			foreach (int c in waiting)
			{
				lanes[c] = null;
			}

			// 節点から下りる軌道の桁を控える。下半分の線分の始点が節点かそのままの桁かを判じるのに使う。
			var emanating = new HashSet<int> { nodeColumn };

			// 土台がこの範囲の外にあるスタッシュ。レーンを起こさず、行き先が読み込みの外にあることを切れ端で示すに留める。
			bool severedStash = commit.IsStash && (parents.Count == 0 || !known.Contains(parents[0]));

			if (parents.Count > 0 && !severedStash)
			{
				// 第 1 親は節点のレーンをそのまま継ぎ、色も引き継ぐ。スタッシュの節から生えるレーンは、土台へ結ぶまで点線を保つよう印を立てる。
				SetLane(lanes, laneColor, laneDashed, nodeColumn, parents[0], nodeColor, commit.IsStash);

				// 2 つ目以降の親(マージ)は新しいレーンを起こす。節点の右側の空き桁を優先し、無ければ右端に足す。それぞれ新しい色を割り当てる。
				for (int k = 1; k < parents.Count; k++)
				{
					int mergeColumn = FirstFreeColumn(lanes, nodeColumn + 1);
					SetLane(lanes, laneColor, laneDashed, mergeColumn, parents[k], nextColor, dashed: false);
					nextColor += 1;
					emanating.Add(mergeColumn);
				}
			}
			else if (nodeColumn < lanes.Count)
			{
				// 親が無いルートコミット、または土台が範囲の外にあるスタッシュ。節点のレーンはここで終える。
				lanes[nodeColumn] = null;
			}

			// 下半分。下端に生きている各レーンを中央から引く。節点から出るレーンは節点の桁を始点に、それ以外の通過レーンはそのまま縦に。
			for (int c = 0; c < lanes.Count; c++)
			{
				if (lanes[c] is null)
				{
					continue;
				}

				double fromColumn = emanating.Contains(c) ? nodeColumn : c;
				segments.Add(new GraphSegment(fromColumn, c, laneColor[c], IsTopHalf: false, laneDashed[c]));
			}

			rows[i] = new CommitGraphRow(nodeColumn, nodeColor, segments, incomingLanes, commit.IsStash, commit.IsHead, severedStash);

			// 幅は生きているレーンの右端に加え、レーンを持たないルート行でも節点の分を含める。
			maxLanes = Math.Max(maxLanes, Math.Max(LaneExtent(lanes), nodeColumn + 1));
		}

		// 最後の行を過ぎてもなお生きているレーンは、渡した範囲に親が含まれていない軌道。コミットログ末尾の行へ通す縦線として控える。
		return new CommitGraph(rows, maxLanes, SnapshotLanes(lanes, laneColor, laneDashed), hasWorkingTreeLane);
	}




	/// <summary>
	/// 現在生きているレーンを、桁の昇順で写し取る。行の上端に生きているレーンの控えに用いる。
	/// </summary>
	/// <param name="lanes">各桁が待つ親ハッシュ。空きは null。</param>
	/// <param name="laneColor">各桁のレーンの色番号。</param>
	/// <param name="laneDashed">各桁のレーンを点線で描くか。</param>
	/// <returns>空きを除いた、生きているレーンの一覧。</returns>
	private static IReadOnlyList<GraphLane> SnapshotLanes(List<string?> lanes, List<int> laneColor, List<bool> laneDashed)
	{
		var result = new List<GraphLane>();
		for (int c = 0; c < lanes.Count; c++)
		{
			if (lanes[c] is not null)
			{
				result.Add(new GraphLane(c, laneColor[c], laneDashed[c]));
			}
		}

		return result;
	}




	/// <summary>
	/// 指定した桁以降で最初の空きレーンの桁を返す。空きが無ければ右端(現在のレーン数)を返し、そこへ新しいレーンを足せるようにする。
	/// </summary>
	/// <param name="lanes">各桁が待つ親ハッシュ。空きは null。</param>
	/// <param name="start">探し始める桁。これより左は見ない。</param>
	/// <returns>最初の空き桁。無ければ現在のレーン数。</returns>
	private static int FirstFreeColumn(List<string?> lanes, int start)
	{
		for (int c = Math.Max(start, 0); c < lanes.Count; c++)
		{
			if (lanes[c] is null)
			{
				return c;
			}
		}

		return lanes.Count;
	}




	/// <summary>
	/// 指定した桁のレーンに、待つ親ハッシュと色番号を書き込む。桁が現在のレーン数を超えるときは、そこまで空きレーンで広げてから書き込む。
	/// </summary>
	/// <param name="lanes">各桁が待つ親ハッシュ。空きは null。</param>
	/// <param name="laneColor">各桁のレーンの色番号。</param>
	/// <param name="laneDashed">各桁のレーンを点線で描くか。</param>
	/// <param name="column">書き込む桁。</param>
	/// <param name="sha">そのレーンが次に待つ親ハッシュ。</param>
	/// <param name="color">そのレーンの色番号。</param>
	/// <param name="dashed">そのレーンを点線で描くなら true。</param>
	private static void SetLane(List<string?> lanes, List<int> laneColor, List<bool> laneDashed, int column, string sha, int color, bool dashed)
	{
		while (lanes.Count <= column)
		{
			lanes.Add(null);
			laneColor.Add(0);
			laneDashed.Add(false);
		}

		lanes[column] = sha;
		laneColor[column] = color;
		laneDashed[column] = dashed;
	}




	/// <summary>
	/// 生きているレーンが占める桁の広がりを返す。右端の生きたレーンの桁に 1 を足した値で、末尾の空きは含めない。グラフ桁の幅を測るのに用いる。
	/// </summary>
	/// <param name="lanes">各桁が待つ親ハッシュ。空きは null。</param>
	/// <returns>右端の生きたレーンの桁 + 1。生きたレーンが無ければ 0。</returns>
	private static int LaneExtent(List<string?> lanes)
	{
		for (int c = lanes.Count - 1; c >= 0; c--)
		{
			if (lanes[c] is not null)
			{
				return c + 1;
			}
		}

		return 0;
	}
}
