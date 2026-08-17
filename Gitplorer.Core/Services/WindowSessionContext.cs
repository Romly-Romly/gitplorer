// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Romly

namespace Gitplorer.Core.Services;

/// <summary>
/// ウィンドウ 1 枚ぶんのサービススコープへ、そのウィンドウのセッション上の番号と開いたときに引き継ぐ状態を届ける入れ物。ウィンドウがスコープを作った直後に <see cref="Initialize"/> で確定させ、以降はスコープ内の ViewModel が自分のスロットを読み書きする鍵として参照する。
/// </summary>
public sealed class WindowSessionContext
{
	/// <summary>
	/// このスコープのウィンドウを識別する番号。セッションストアのスロットとウィンドウ配置の保存先を指す。<see cref="Initialize"/> までは未採番の 0。
	/// </summary>
	public int WindowId { get; private set; }

	/// <summary>
	/// このウィンドウが開いたときに引き継いだセッション状態。セッション復元では記録済みの状態、新しいウィンドウを開く操作では開き元の状態の写し。引き継ぐものが無ければ null で、既定の設えで開く。
	/// </summary>
	public WindowSessionState? InitialState { get; private set; }




	/// <summary>
	/// このスコープのウィンドウの番号と引き継ぐ状態を確定させる。スコープ内の ViewModel を解決するより前に、ウィンドウが一度だけ呼ぶ。
	/// </summary>
	/// <param name="windowId">セッションストアが採番したこのウィンドウの番号。</param>
	/// <param name="initialState">引き継ぐセッション状態。無ければ null。</param>
	public void Initialize(int windowId, WindowSessionState? initialState)
	{
		WindowId = windowId;
		InitialState = initialState;
	}
}
