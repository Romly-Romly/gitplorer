// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Romly

using System.Runtime.InteropServices;
using static Gitplorer_App.Interop.ShellChangeNotifyNativeMethods;
using static Gitplorer_App.Interop.ShellNamespaceNativeMethods;

namespace Gitplorer_App.Services;

/// <summary>
/// ごみ箱の中身の変化を、シェルが撒く通知から拾って知らせる。ごみ箱は実体のあるフォルダーを持たないため <see cref="System.IO.FileSystemWatcher"/> では見張れず、シェルの通知に頼る。通知はウィンドウメッセージとして届くため、画面に現れない受け口のウィンドウを立てて受ける。一度の操作で複数の項目が動くと通知も複数届くため、連続する通知は一定時間まとめて 1 回の <see cref="Changed"/> に束ねる。
/// </summary>
internal sealed class RecycleBinWatcher
{
	/// <summary>
	/// 変化を検知してから通知を出すまでの待ち時間(ミリ秒)。この間に届いた変化は 1 回の通知にまとめる。
	/// </summary>
	private const int DebounceMilliseconds = 400;

	/// <summary>
	/// メッセージの受け口とするウィンドウを作るときに用いる、あらかじめ用意されているウィンドウクラス。受け取るのは自前のメッセージだけで見た目も振る舞いも要らないため、クラスを新たに登録せずこれを借りる。
	/// </summary>
	private const string HostWindowClassName = "STATIC";

	private readonly System.Threading.Timer debounce;

	/// <summary>
	/// 差し替えたウィンドウプロシージャの受け口。ネイティブ側から呼ばれる間に回収されないよう、購読している間はここで保つ。
	/// </summary>
	private WindowProc? windowProc;

	/// <summary>
	/// メッセージの受け口のウィンドウ。購読していない間は IntPtr.Zero。
	/// </summary>
	private IntPtr window;

	/// <summary>
	/// 差し替える前のウィンドウプロシージャ。自前で扱わないメッセージをこちらへ流す。
	/// </summary>
	private IntPtr previousWindowProc;

	/// <summary>
	/// シェルの通知の購読の識別番号。購読していない間は 0。
	/// </summary>
	private uint registration;

	/// <summary>
	/// ごみ箱の中身が変わったときに発生する。デバウンスを経て、UI スレッドとは限らないスレッドプール上で呼ばれる。
	/// </summary>
	public event Action? Changed;

	/// <summary>
	/// デバウンス用のタイマーを、発火しない状態で用意する。
	/// </summary>
	public RecycleBinWatcher()
	{
		debounce = new System.Threading.Timer(_ => Changed?.Invoke(), null, System.Threading.Timeout.Infinite, System.Threading.Timeout.Infinite);
	}




	/// <summary>
	/// 監視を始める、または止める。既に同じ状態のときは何もしない。受け口のウィンドウへ届くメッセージは、それを作ったスレッドのメッセージ処理で捌かれるため、UI スレッドから呼ぶ。
	/// </summary>
	/// <param name="enabled">監視するなら true、止めるなら false。</param>
	public void Watch(bool enabled)
	{
		if (enabled == (registration != 0))
		{
			return;
		}

		if (enabled)
		{
			Start();
		}
		else
		{
			Stop();
		}
	}




	/// <summary>
	/// メッセージの受け口のウィンドウを立て、ごみ箱を対象にシェルの通知を購読する。いずれかの段で失敗したときは、そこまでに作ったものを片付けて監視なしのまま戻る。監視できなくても一覧は手動の読み直しで最新にできるため、失敗は表に出さない。
	/// </summary>
	private void Start()
	{
		window = CreateWindowExW(0, HostWindowClassName, null, 0, 0, 0, 0, 0, HWND_MESSAGE, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero);
		if (window == IntPtr.Zero)
		{
			return;
		}

		windowProc = OnMessage;
		previousWindowProc = SetWindowLongPtr(window, GWLP_WNDPROC, Marshal.GetFunctionPointerForDelegate(windowProc));

		var idList = ShellRecycleBinFolder.TryGetIdList(RecycleBinParsingName);
		if (idList is not IntPtr pidl || pidl == IntPtr.Zero)
		{
			Stop();
			return;
		}

		try
		{
			var entry = new SHChangeNotifyEntry { pidl = pidl, fRecursive = true };

			// ごみ箱への出し入れは、このアプリの内側からも他のアプリからも起こる。どちらの発生源も拾い、配下で起きた変化も受け取る。
			registration = SHChangeNotifyRegister(window, SHCNRF_InterruptLevel | SHCNRF_ShellLevel | SHCNRF_RecursiveInterrupt, SHCNE_ALLEVENTS, WM_SHELLNOTIFY, 1, ref entry);
		}
		finally
		{
			Marshal.FreeCoTaskMem(pidl);
		}

		if (registration == 0)
		{
			Stop();
		}
	}




	/// <summary>
	/// 購読をやめ、受け口のウィンドウを片付ける。
	/// </summary>
	private void Stop()
	{
		if (registration != 0)
		{
			SHChangeNotifyDeregister(registration);
			registration = 0;
		}

		if (window != IntPtr.Zero)
		{
			// ウィンドウを壊す前にプロシージャを元へ戻し、破棄の過程で届くメッセージが自前の受け口へ来ないようにする。
			if (previousWindowProc != IntPtr.Zero)
			{
				SetWindowLongPtr(window, GWLP_WNDPROC, previousWindowProc);
				previousWindowProc = IntPtr.Zero;
			}

			DestroyWindow(window);
			window = IntPtr.Zero;
		}

		windowProc = null;
		debounce.Change(System.Threading.Timeout.Infinite, System.Threading.Timeout.Infinite);
	}




	/// <summary>
	/// 受け口のウィンドウへ届いたメッセージを捌く。シェルの通知であれば中身を押さえて即座に手放し、デバウンス後の通知を予約する。どの項目が変わったかは使わない。ごみ箱は一覧ごと読み直しても軽く、変化の種類ごとに反映を作り分ける利点が無いため。
	/// </summary>
	/// <param name="hWnd">メッセージの届いたウィンドウ。</param>
	/// <param name="message">メッセージの種類。</param>
	/// <param name="wParam">メッセージの引数。</param>
	/// <param name="lParam">メッセージの引数。</param>
	/// <returns>処理の結果。</returns>
	private IntPtr OnMessage(IntPtr hWnd, uint message, IntPtr wParam, IntPtr lParam)
	{
		if (message != WM_SHELLNOTIFY)
		{
			return CallWindowProc(previousWindowProc, hWnd, message, wParam, lParam);
		}

		// 通知の中身は共有メモリで届く。読まない場合でも、押さえて手放す作法を踏んでシェル側の後始末を促す。
		var handle = SHChangeNotification_Lock(wParam, (uint)lParam, out _, out _);
		if (handle != IntPtr.Zero)
		{
			SHChangeNotification_Unlock(handle);
		}

		debounce.Change(DebounceMilliseconds, System.Threading.Timeout.Infinite);
		return IntPtr.Zero;
	}
}
