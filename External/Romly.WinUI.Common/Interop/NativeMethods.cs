using System;
using System.Runtime.InteropServices;

namespace Romly.WinUI.Common.Interop;

/// <summary>
/// ウィンドウ配置の保存・復元で使う Win32 宣言。
/// 座標が乗るモニタの実効DPI取得と、最大化中のウィンドウが持つ通常時矩形(rcNormalPosition)の取得に使う。
/// </summary>
internal static class NativeMethods
{
	public const uint MONITOR_DEFAULTTONEAREST = 2;
	public const int MDT_EFFECTIVE_DPI = 0;

	[StructLayout(LayoutKind.Sequential)]
	public struct POINT
	{
		public int X;
		public int Y;
	}

	[StructLayout(LayoutKind.Sequential)]
	public struct RECT
	{
		public int Left;
		public int Top;
		public int Right;
		public int Bottom;
	}

	/// <summary>
	/// GetWindowPlacement で受け取るウィンドウ配置。
	/// NormalPosition が通常時(非最大化)の矩形で、座標系はスクリーン座標ではなくワークスペース座標。
	/// </summary>
	[StructLayout(LayoutKind.Sequential)]
	public struct WINDOWPLACEMENT
	{
		public uint Length;
		public uint Flags;
		public uint ShowCmd;
		public POINT MinPosition;
		public POINT MaxPosition;
		public RECT NormalPosition;
	}

	[StructLayout(LayoutKind.Sequential)]
	public struct MONITORINFO
	{
		public uint Size;
		public RECT Monitor;
		public RECT Work;
		public uint Flags;
	}

	[DllImport("user32.dll")]
	public static extern IntPtr MonitorFromPoint(POINT pt, uint dwFlags);

	[DllImport("user32.dll")]
	public static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint dwFlags);

	[DllImport("user32.dll")]
	public static extern bool GetWindowPlacement(IntPtr hWnd, ref WINDOWPLACEMENT lpwndpl);

	[DllImport("user32.dll", EntryPoint = "GetMonitorInfoW")]
	public static extern bool GetMonitorInfo(IntPtr hMonitor, ref MONITORINFO lpmi);

	[DllImport("shcore.dll")]
	public static extern int GetDpiForMonitor(IntPtr hmonitor, int dpiType, out uint dpiX, out uint dpiY);
}
