// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Romly

namespace Gitplorer.Core.Services;

/// <summary>
/// 任意のスレッドから UI スレッドへ処理を送る仕組みを提供する。ファイル監視のコールバックはスレッドプール上で走るため、監視可能なコレクションや ViewModel のプロパティへ触れる更新はこのインターフェース経由で UI スレッドへ戻す。UI 框架に依存するため、Core はこのインターフェースのみを定義し、実装はガワ側に置く。
/// </summary>
public interface IUiDispatcher
{
	/// <summary>
	/// 指定の処理を UI スレッドで実行する。既に UI スレッド上なら即座に、そうでなければ UI スレッドのキューへ載せて実行する。
	/// </summary>
	/// <param name="action">UI スレッドで実行する処理。</param>
	void Post(Action action);
}
