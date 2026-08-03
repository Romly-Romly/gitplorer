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
	/// Gitplorer.Core が提供するサービスと ViewModel を <paramref name="services"/> に登録する。
	/// </summary>
	/// <param name="services">登録先のサービスコレクション。</param>
	/// <returns>メソッドチェーンのために <paramref name="services"/> をそのまま返す。</returns>
	public static IServiceCollection AddGitplorerCore(this IServiceCollection services)
	{
		services.AddSingleton<FileSystemService>();
		services.AddSingleton<DiffTempStore>();
		services.AddSingleton<GitService>();
		services.AddSingleton<FolderWatcher>();
		services.AddSingleton<ShellViewModel>();
		return services;
	}
}
