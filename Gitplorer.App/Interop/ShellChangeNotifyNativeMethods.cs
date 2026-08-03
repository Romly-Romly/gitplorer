// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Romly

using System.Runtime.InteropServices;

namespace Gitplorer_App.Interop;

/// <summary>
/// シェルの名前空間の変化を受け取るための Win32 宣言。ごみ箱のように実体のあるフォルダーを持たない場所は <see cref="System.IO.FileSystemWatcher"/> で見張れないため、シェル自身が撒く通知を購読する。通知はウィンドウメッセージとして届くため、受け口となるウィンドウを要する。
/// </summary>
internal static class ShellChangeNotifyNativeMethods
{
	/// <summary>ウィンドウの親としてこの値を渡すと、画面に現れずメッセージの受け取りだけを担うウィンドウになる。</summary>
	public static readonly IntPtr HWND_MESSAGE = new(-3);

	/// <summary>ウィンドウの持つ値のうち、ウィンドウプロシージャを指す添字。</summary>
	public const int GWLP_WNDPROC = -4;

	/// <summary>変化の通知を受け取る発生源: シェルの内側で起きた変化。</summary>
	public const int SHCNRF_InterruptLevel = 0x0001;

	/// <summary>変化の通知を受け取る発生源: シェルの外側(他のアプリ)で起きた変化。</summary>
	public const int SHCNRF_ShellLevel = 0x0002;

	/// <summary>指定した場所の配下で起きた変化も受け取る。<see cref="SHCNRF_InterruptLevel"/> と併せて指定する。</summary>
	public const int SHCNRF_RecursiveInterrupt = 0x1000;

	/// <summary>受け取る変化の種類: すべて。</summary>
	public const int SHCNE_ALLEVENTS = 0x7FFFFFFF;

	/// <summary>変化の通知に用いるウィンドウメッセージ。アプリが自由に使える範囲(WM_APP 以降)から選ぶ。</summary>
	public const uint WM_SHELLNOTIFY = 0x8000 + 1;

	/// <summary>
	/// 通知を受け取る対象の場所。
	/// </summary>
	[StructLayout(LayoutKind.Sequential)]
	public struct SHChangeNotifyEntry
	{
		/// <summary>監視する場所を指す識別子リスト(PIDL)。</summary>
		public IntPtr pidl;

		/// <summary>その場所の配下も監視するかどうか。</summary>
		[MarshalAs(UnmanagedType.Bool)]
		public bool fRecursive;
	}

	/// <summary>
	/// シェルの変化の通知を購読する。
	/// </summary>
	/// <param name="hwnd">通知をメッセージとして受け取るウィンドウ。</param>
	/// <param name="fSources">通知を受け取る発生源(SHCNRF_*)。</param>
	/// <param name="fEvents">受け取る変化の種類(SHCNE_*)。</param>
	/// <param name="wMsg">通知に用いるウィンドウメッセージ。</param>
	/// <param name="cEntries">監視する場所の個数。</param>
	/// <param name="pshcne">監視する場所。</param>
	/// <returns>購読の識別番号。購読できなければ 0。</returns>
	[DllImport("shell32.dll")]
	public static extern uint SHChangeNotifyRegister(IntPtr hwnd, int fSources, int fEvents, uint wMsg, int cEntries, ref SHChangeNotifyEntry pshcne);

	/// <summary>
	/// シェルの変化の通知の購読をやめる。
	/// </summary>
	/// <param name="ulID">購読の識別番号。</param>
	/// <returns>やめられたら true。</returns>
	[DllImport("shell32.dll")]
	[return: MarshalAs(UnmanagedType.Bool)]
	public static extern bool SHChangeNotifyDeregister(uint ulID);

	/// <summary>
	/// 届いた通知の中身を読める状態にする。通知は共有メモリで届くため、読む間はこの呼び出しで押さえておき、読み終えたら <see cref="SHChangeNotification_Unlock"/> で手放す。
	/// </summary>
	/// <param name="hChange">通知のメッセージの wParam。</param>
	/// <param name="dwProcId">通知のメッセージの lParam。</param>
	/// <param name="pppidl">変化のあった項目の識別子リストの受け皿。</param>
	/// <param name="plEvent">変化の種類の受け皿。</param>
	/// <returns>押さえられたら、手放すときに渡すハンドル。押さえられなければ IntPtr.Zero。</returns>
	[DllImport("shell32.dll")]
	public static extern IntPtr SHChangeNotification_Lock(IntPtr hChange, uint dwProcId, out IntPtr pppidl, out int plEvent);

	/// <summary>
	/// 通知の中身を手放す。
	/// </summary>
	/// <param name="hLock"><see cref="SHChangeNotification_Lock"/> が返したハンドル。</param>
	/// <returns>手放せたら true。</returns>
	[DllImport("shell32.dll")]
	[return: MarshalAs(UnmanagedType.Bool)]
	public static extern bool SHChangeNotification_Unlock(IntPtr hLock);

	/// <summary>
	/// ウィンドウを作る。親に <see cref="HWND_MESSAGE"/> を渡すと、画面に現れないメッセージ専用のウィンドウになる。
	/// </summary>
	/// <returns>作れたウィンドウのハンドル。作れなければ IntPtr.Zero。</returns>
	[DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
	public static extern IntPtr CreateWindowExW(uint dwExStyle, string lpClassName, string? lpWindowName, uint dwStyle, int x, int y, int nWidth, int nHeight, IntPtr hWndParent, IntPtr hMenu, IntPtr hInstance, IntPtr lpParam);

	/// <summary>
	/// ウィンドウを破棄する。
	/// </summary>
	/// <param name="hWnd">破棄するウィンドウのハンドル。</param>
	/// <returns>破棄できたら true。</returns>
	[DllImport("user32.dll", SetLastError = true)]
	[return: MarshalAs(UnmanagedType.Bool)]
	public static extern bool DestroyWindow(IntPtr hWnd);

	/// <summary>
	/// ウィンドウの持つ値を書き換える。ウィンドウプロシージャを差し替えて、届くメッセージを自前で受け取るために用いる。
	/// </summary>
	/// <param name="hWnd">対象のウィンドウ。</param>
	/// <param name="nIndex">書き換える値の添字。</param>
	/// <param name="dwNewLong">新しい値。</param>
	/// <returns>書き換える前の値。</returns>
	[DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW", SetLastError = true)]
	public static extern IntPtr SetWindowLongPtr(IntPtr hWnd, int nIndex, IntPtr dwNewLong);

	/// <summary>
	/// 差し替える前のウィンドウプロシージャへメッセージを渡す。自前で扱わないメッセージは、これを通して既定の処理へ委ねる。
	/// </summary>
	/// <param name="lpPrevWndFunc">差し替える前のウィンドウプロシージャ。</param>
	/// <param name="hWnd">メッセージの届いたウィンドウ。</param>
	/// <param name="msg">メッセージの種類。</param>
	/// <param name="wParam">メッセージの引数。</param>
	/// <param name="lParam">メッセージの引数。</param>
	/// <returns>処理の結果。</returns>
	[DllImport("user32.dll", EntryPoint = "CallWindowProcW")]
	public static extern IntPtr CallWindowProc(IntPtr lpPrevWndFunc, IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

	/// <summary>
	/// ウィンドウプロシージャ。差し替え用に .NET 側で用意する受け口の形。
	/// </summary>
	/// <param name="hWnd">メッセージの届いたウィンドウ。</param>
	/// <param name="msg">メッセージの種類。</param>
	/// <param name="wParam">メッセージの引数。</param>
	/// <param name="lParam">メッセージの引数。</param>
	/// <returns>処理の結果。</returns>
	public delegate IntPtr WindowProc(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);
}
