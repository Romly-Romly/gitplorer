// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Romly

using Gitplorer.Core.ViewModels;

namespace Gitplorer.Core.Services;

/// <summary>
/// ウィンドウ 1 枚ぶんのセッション状態。現在地フォルダーとサイドバーまわりの設え、それを識別する番号を持つ。セッションストアがウィンドウごとに 1 つずつ記録し、起動時の復元ではこの状態 1 つにつきウィンドウを 1 枚開く。
/// </summary>
public sealed class WindowSessionState
{
	/// <summary>
	/// このウィンドウを識別する番号。セッションストアが記録へ加える際に採番し、ウィンドウ配置の保存先と記録を突き合わせる鍵になる。0 は未採番を表す。
	/// </summary>
	public int Id { get; set; }

	/// <summary>
	/// 現在地フォルダーのフルパス。まだ無ければ null。
	/// </summary>
	public string? LastPath { get; set; }

	/// <summary>
	/// サイドバーの表示ペイン。保存がまだ無ければ null。
	/// </summary>
	public SidebarPane? ActivePane { get; set; }

	/// <summary>
	/// サイドバーを表示するかどうか。保存がまだ無ければ null。
	/// </summary>
	public bool? SidebarVisible { get; set; }

	/// <summary>
	/// サイドバーの幅(DIP)。保存がまだ無ければ null。
	/// </summary>
	public double? SidebarWidth { get; set; }

	/// <summary>
	/// コミットログの変更ファイル一覧ペインの幅(DIP)。保存がまだ無ければ null。
	/// </summary>
	public double? ChangesPanelWidth { get; set; }

	/// <summary>
	/// 分割表示で、上下の合計に対してコミットログのペインが占める割合(0〜1)。保存がまだ無ければ null。
	/// </summary>
	public double? SplitLogRatio { get; set; }
}
