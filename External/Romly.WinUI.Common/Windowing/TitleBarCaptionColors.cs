using System;

using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using Windows.UI;

namespace Romly.WinUI.Common.Windowing;

/// <summary>
/// ExtendsContentIntoTitleBar 下では、最小化・最大化・閉じるのキャプションボタンはシステムが描くままで、ウィンドウ内容(ルート要素)の RequestedTheme/ActualTheme には追従しない。
/// そのため、明るい背景に白いグリフ・暗い背景に黒いグリフといった視認できない組み合わせが起きうる。これを避けるべく、AppWindow のタイトルバー越しに前景色を実効テーマへ合わせて当てる。背景は閉じるボタンの赤いホバー等のシステム既定に委ねる。
/// </summary>
public static class TitleBarCaptionColors
{
	/// <summary>
	/// ウィンドウ内容(ルート要素)の実効テーマに、キャプションボタンの前景色を追従させる。初期状態を一度当て、以後はテーマの変化(設定での切り替えや、Default 時の OS テーマ変更)を購読して貼り直す。
	/// </summary>
	/// <param name="window">前景色を追従させる対象のウィンドウ。内容(Content)が定まった後、すなわち InitializeComponent の後で渡すこと。</param>
	/// <returns>
	/// 追従を止めるための購読。
	/// Dispose するとテーマ変化の購読を解除し、以後はキャプションボタンの前景色を貼り替えない。呼び手が背景スタイル等に応じて前景色を自前で塗るスタイルへ切り替えるとき、この購読を解除してから塗ると追従による上書きの競合を避けられる。
	/// 内容が FrameworkElement でない場合は、何もしない購読を返す。
	/// </returns>
	public static IDisposable FollowContentTheme(Window window)
	{
		if (window.Content is not FrameworkElement root)
		{
			return NoopDisposable.Instance;
		}

		return new ThemeFollowSubscription(window, root);
	}




	/// <summary>
	/// キャプションボタンの前景色を、指定したテーマに合わせて当てる。
	/// フォーカスのある状態には WindowCaptionForeground、ウィンドウが非アクティブのときには WindowCaptionForegroundDisabled に相当する色を用いる。
	/// AppWindowTitleBar の Inactive 系プロパティはウィンドウ非アクティブ時のボタンに効くため、リソースの Disabled とちょうど対応する。
	/// </summary>
	private static void Apply(Window window, ElementTheme theme)
	{
		(Color foreground, Color inactiveForeground) = CaptionColors(theme);

		var titleBar = window.AppWindow.TitleBar;
		titleBar.ButtonForegroundColor = foreground;
		titleBar.ButtonHoverForegroundColor = foreground;
		titleBar.ButtonPressedForegroundColor = foreground;
		titleBar.ButtonInactiveForegroundColor = inactiveForeground;
	}




	/// <summary>
	/// 指定したテーマでのキャプションボタンの前景色(アクティブ時・非アクティブ時)を返す。
	/// </summary>
	/// <remarks>
	/// アプリのリソース辞書はアプリのテーマ(<see cref="Application.RequestedTheme"/>、既定では OS の配色)へ解決されるため、ウィンドウが独自のテーマを持ちアプリのテーマと食い違うときは、目的のテーマの色をリソースから引けない。
	/// そこで、テーマが一致するときだけシステム標準のテーマリソースから引き(直値を持たないため High Contrast やシステム配色のカスタムにも追従する)、食い違うときはそのテーマで確実に読める色へ退避する。
	/// </remarks>
	private static (Color Foreground, Color InactiveForeground) CaptionColors(ElementTheme theme)
	{
		if (MatchesApplicationTheme(theme)
			&& TryCaptionResource("WindowCaptionForeground", out Color foreground)
			&& TryCaptionResource("WindowCaptionForegroundDisabled", out Color inactiveForeground))
		{
			return (foreground, inactiveForeground);
		}

		// 退避先。アクティブ時は地に対して最も明快な白黒を当て、非アクティブ時はどちらのテーマでも読める中間の灰色にする。
		Color fallback = theme == ElementTheme.Dark ? Colors.White : Colors.Black;
		return (fallback, Colors.Gray);
	}




	/// <summary>
	/// 指定したテーマが、リソースの解決に使われるアプリのテーマと同じ配色を指すかを返す。
	/// </summary>
	/// <param name="theme">照合するテーマ。<see cref="ElementTheme.Default"/> はアプリのテーマそのものを指すため常に一致とみなす。</param>
	private static bool MatchesApplicationTheme(ElementTheme theme)
	{
		return theme switch
		{
			ElementTheme.Light => Application.Current.RequestedTheme == ApplicationTheme.Light,
			ElementTheme.Dark => Application.Current.RequestedTheme == ApplicationTheme.Dark,
			_ => true,
		};
	}




	/// <summary>
	/// 指定したキャプション用テーマリソース(SolidColorBrush)の色を取り出す。リソースが無い・型が違うなど引けないときは false を返す。
	/// </summary>
	private static bool TryCaptionResource(string key, out Color color)
	{
		try
		{
			if (Application.Current.Resources[key] is SolidColorBrush brush)
			{
				color = brush.Color;
				return true;
			}
		}
		catch
		{
		}

		color = default;
		return false;
	}




	/// <summary>
	/// FollowContentTheme が張った ActualThemeChanged 購読の実体。
	/// 生成時に初期状態を一度当ててから購読し、Dispose で購読を解除する。二重 Dispose は無害。
	/// </summary>
	private sealed class ThemeFollowSubscription : IDisposable
	{
		private readonly Window _window;
		private FrameworkElement? _root;




		public ThemeFollowSubscription(Window window, FrameworkElement root)
		{
			_window = window;
			_root = root;
			root.ActualThemeChanged += OnActualThemeChanged;
			Apply(window, root.ActualTheme);
		}




		private void OnActualThemeChanged(FrameworkElement sender, object args)
		{
			Apply(_window, sender.ActualTheme);
		}




		public void Dispose()
		{
			if (_root == null)
			{
				return;
			}

			_root.ActualThemeChanged -= OnActualThemeChanged;
			_root = null;
		}
	}




	/// <summary>
	/// 内容が FrameworkElement でなく追従できないときに返す、何もしない購読。Dispose しても副作用は無い。
	/// </summary>
	private sealed class NoopDisposable : IDisposable
	{
		public static readonly NoopDisposable Instance = new();




		public void Dispose()
		{
		}
	}
}
