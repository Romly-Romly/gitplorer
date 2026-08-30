// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Romly

using Gitplorer.Core.Services;
using Gitplorer.Core.ViewModels;
using Microsoft.Extensions.DependencyInjection;

namespace Gitplorer.Core.DependencyInjection;

/// <summary>
/// Core 層のサービスと ViewModel を DI コンテナへ登録する拡張メソッドを提供する。
/// </summary>
public static class CoreServiceCollectionExtensions
{
	/// <summary>
	/// Gitplorer.Core が提供するサービスと ViewModel を <paramref name="services"/> に登録する。ウィンドウごとに独立した状態を持つものはスコープ付きで登録し、呼び出し側はウィンドウ 1 枚につき 1 つのスコープを作ってそこから解決する。
	/// </summary>
	/// <param name="services">登録先のサービスコレクション。</param>
	/// <returns>メソッドチェーンのために <paramref name="services"/> をそのまま返す。</returns>
	public static IServiceCollection AddGitplorerCore(this IServiceCollection services)
	{
		services.AddSingleton<FileSystemService>();
		services.AddSingleton<DiffTempStore>();
		services.AddSingleton<GitService>();

		// 監視対象はウィンドウの現在地に従って張り替えるため、ウィンドウごとに別の実体を持つ。スコープを破棄するとここで開いたウォッチャーも閉じられる。
		services.AddScoped<FolderWatcher>();

		// ウィンドウのセッション上の番号と引き継ぐ状態は、そのウィンドウのスコープだけのもの。ウィンドウがスコープを作った直後に Initialize で確定させる。
		services.AddScoped<WindowSessionContext>();

		// 現在地・履歴・選択状態はウィンドウごとに独立するため、ウィンドウごとに別の実体を持つ。
		services.AddScoped<ShellViewModel>();

		// コマンドパレットに載る顔ぶれはウィンドウの現在地とお気に入りから組むため、ウィンドウごとに別の実体を持つ。
		services.AddScoped<CommandPaletteViewModel>();
		return services;
	}
}
