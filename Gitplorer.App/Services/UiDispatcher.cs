// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Romly

using Gitplorer.Core.Services;

namespace Gitplorer_App.Services;

/// <summary>
/// UI スレッドの <see cref="Microsoft.UI.Dispatching.DispatcherQueue"/> を包む <see cref="IUiDispatcher"/> の実装。既に UI スレッド上なら処理を直接実行し、そうでなければキューへ載せて UI スレッドで実行する。
/// </summary>
public sealed class UiDispatcher : IUiDispatcher
{
	/// <inheritdoc />
	public void Post(Action action)
	{
		var queue = App.DispatcherQueue;
		if (queue.HasThreadAccess)
		{
			action();
		}
		else
		{
			queue.TryEnqueue(() => action());
		}
	}
}
