// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Romly

namespace Gitplorer.Core.Models;

/// <summary>
/// コミットログの先頭に並べる、作業ツリーの未コミットの変更を示す WIP 行の項目。コミットではないため専用の項目として扱い、SHA の位置には "WIP"、メッセージの位置には変更件数の要約を出す。
/// </summary>
/// <param name="Status">この行が示す作業ツリーの変更の集計。</param>
public sealed record WorkingTreeEntry(WorkingTreeStatus Status) : ICommitLogItem
{
	/// <summary>
	/// WIP 行のメッセージ位置に出す、作業ツリーの変更の要約文。<see cref="Status"/> から導く。
	/// </summary>
	public string Summary => Status.Summary;

	/// <summary>
	/// この WIP 行から下の HEAD コミットへ点線を下ろすかどうか。グラフに WIP のレーンが起きている(HEAD が読み込み済みの範囲に居る)ときに true にし、行の下端まで点線を引いて下のレーンへ連ねる。コミットの無いリポジトリでは繋ぐ先が無いため false。
	/// </summary>
	public bool ConnectsToHead { get; init; }

	/// <summary>
	/// この WIP 行の点線の行き先(HEAD)が読み込み済みの範囲の外に在るかどうか。true のときは下の行へ連ねる点線を引かず、節点の下へ短い切れ端だけを落として、行き先が未読込にあることを示す。
	/// </summary>
	public bool HasSeveredHead { get; init; }
}
