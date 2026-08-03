// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Romly

using Gitplorer.Core.Models;

namespace Gitplorer.Core.Services;

/// <summary>
/// フォルダーを外部アプリで開く仕組みを提供する。アプリの探し方も開き方も OS 依存のため、Core はこのインターフェースのみを定義し、実装はガワ側に置く。
/// </summary>
public interface IExternalAppLauncher
{
	/// <summary>
	/// 「アプリで開く」に束ねる外部アプリのカタログ。この環境に見つからなかったアプリも含め、常に同じ顔ぶれ・同じ並びを返す。
	/// </summary>
	IReadOnlyList<ExternalApp> Apps { get; }

	/// <summary>
	/// 指定のフォルダーを外部アプリで開く。
	/// </summary>
	/// <param name="app">開く相手のアプリ。<see cref="Apps"/> の要素を渡す。</param>
	/// <param name="path">開くフォルダーのフルパス。</param>
	/// <returns>開けなかった理由。開けたなら null。</returns>
	string? Open(ExternalApp app, string path);

	/// <summary>
	/// 「差分を表示」に束ねる外部の比較アプリのカタログ。<see cref="Apps"/> と同じ流儀で、この環境に見つからなかったアプリも含め、常に同じ顔ぶれ・同じ並びを返す。
	/// </summary>
	IReadOnlyList<ExternalApp> DiffTools { get; }

	/// <summary>
	/// 左右のファイルの差分を外部の比較アプリで開く。
	/// </summary>
	/// <param name="app">開く相手のアプリ。<see cref="DiffTools"/> の要素を渡す。</param>
	/// <param name="request">比較アプリへ渡す左右のファイルの指定。</param>
	/// <returns>開けなかった理由。開けたなら null。</returns>
	string? OpenDiff(ExternalApp app, DiffToolRequest request);
}
