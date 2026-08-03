// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Romly

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;

namespace Gitplorer_App.Helpers;

/// <summary>
/// スクロールバーが出しっぱなしになる WinUI 3 の不具合を自己修復する見張り。ScrollViewer のインジケーターは操作が止まると約 2 秒で自動的に畳まれるはずだが、マウス操作の組み合わせによって内部の表示状態が MouseIndicator のまま座礁することがあり、そうなるとポインターが離れてもスクロールバーが表示されたまま戻らなくなる。この見張りはポインターの出入り・移動・ホイールとスクロールのたびに時計を張り直し、時間切れの時点でまだ畳まれていなければ視覚状態を NoIndicator へ送って畳む。正常時は WinUI 自身が先に畳むため、実際に働くのは座礁時だけ。
/// </summary>
internal static class ScrollIndicatorRecovery
{
	/// <summary>
	/// 見張りが発火するまでの無操作時間。WinUI 自身の自動非表示(約 2 秒)より長くとり、正常な非表示を追い越さないようにする。
	/// </summary>
	private static readonly TimeSpan IdleTimeout = TimeSpan.FromMilliseconds(2600);




	/// <summary>
	/// 指定コントロールの内側にある ScrollViewer へ見張りを取り付ける。テンプレートが未実体化で ScrollViewer がまだ見つからない場合は、レイアウト更新を契機に見つかるまで待ってから取り付ける。
	/// </summary>
	/// <param name="host">内側に ScrollViewer を持つコントロール。</param>
	public static void Attach(FrameworkElement host)
	{
		if (TryArm(host))
		{
			return;
		}

		EventHandler<object>? waiter = null;
		waiter = (_, _) =>
		{
			if (TryArm(host))
			{
				host.LayoutUpdated -= waiter;
			}
		};
		host.LayoutUpdated += waiter;
	}










	/// <summary>
	/// 内側の ScrollViewer を探して見張りを取り付ける。まだ実体化していなければ何もせず false を返す。
	/// </summary>
	/// <param name="host">内側に ScrollViewer を持つコントロール。</param>
	/// <returns>取り付けられたら true。</returns>
	private static bool TryArm(FrameworkElement host)
	{
		if (FindDescendant<ScrollViewer>(host) is not ScrollViewer viewer)
		{
			return false;
		}

		// ポインターがスクロールバーの真上にある間は WinUI も意図的に畳まない仕様のため、見張りも発火を見送って張り直す。
		bool pointerOverScrollBar = false;
		if (FindVerticalScrollBar(viewer) is ScrollBar bar)
		{
			bar.PointerEntered += (_, _) => pointerOverScrollBar = true;
			bar.PointerExited += (_, _) => pointerOverScrollBar = false;
		}

		var timer = new DispatcherTimer { Interval = IdleTimeout };
		timer.Tick += (_, _) =>
		{
			timer.Stop();
			if (pointerOverScrollBar)
			{
				timer.Start();
				return;
			}

			// 正常時はこの時点で既に畳まれており、この遷移は何も変えない。座礁時のみ実際に NoIndicator へ移り、インジケーターの保持が解けてスクロールバーが畳まれる。
			VisualStateManager.GoToState(viewer, "NoIndicator", false);
		};

		void Restart()
		{
			timer.Stop();
			timer.Start();
		}

		viewer.PointerEntered += (_, _) => Restart();
		viewer.PointerMoved += (_, _) => Restart();
		viewer.PointerExited += (_, _) => Restart();
		viewer.ViewChanged += (_, _) => Restart();

		// ホイールは ScrollViewer が処理済みにするため、通常の購読では届かない。処理済みイベントも拾う結線で受ける。末端で空回りするホイールはスクロールもポインター移動も生まないため、これを拾わないと直後に見張りが誤発火して、出たばかりのインジケーターを畳んでしまう。
		viewer.AddHandler(UIElement.PointerWheelChangedEvent, new PointerEventHandler((_, _) => Restart()), true);

		return true;
	}










	/// <summary>
	/// ビジュアルツリーを辿り、指定した型の最初の子孫要素を返す。見つからなければ null。
	/// </summary>
	/// <typeparam name="T">探す子孫の型。</typeparam>
	/// <param name="root">探索の起点となる要素。</param>
	/// <returns>最初に見つかった子孫。存在しなければ null。</returns>
	private static T? FindDescendant<T>(DependencyObject root) where T : class
	{
		int count = VisualTreeHelper.GetChildrenCount(root);
		for (int i = 0; i < count; i++)
		{
			var child = VisualTreeHelper.GetChild(root, i);
			if (child is T match)
			{
				return match;
			}

			if (FindDescendant<T>(child) is T found)
			{
				return found;
			}
		}

		return null;
	}










	/// <summary>
	/// ビジュアルツリーを辿り、縦向きの ScrollBar を返す。見つからなければ null。
	/// </summary>
	/// <param name="root">探索の起点となる要素。</param>
	/// <returns>最初に見つかった縦の ScrollBar。存在しなければ null。</returns>
	private static ScrollBar? FindVerticalScrollBar(DependencyObject root)
	{
		int count = VisualTreeHelper.GetChildrenCount(root);
		for (int i = 0; i < count; i++)
		{
			var child = VisualTreeHelper.GetChild(root, i);
			if (child is ScrollBar bar && bar.Orientation == Orientation.Vertical)
			{
				return bar;
			}

			if (FindVerticalScrollBar(child) is ScrollBar found)
			{
				return found;
			}
		}

		return null;
	}
}
