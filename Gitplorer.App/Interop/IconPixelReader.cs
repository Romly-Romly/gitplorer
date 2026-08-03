// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Romly

using System.Runtime.InteropServices;
using Gitplorer.Core.Models;
using static Gitplorer_App.Interop.ShellIconNativeMethods;

namespace Gitplorer_App.Interop;

/// <summary>
/// アイコンやビットマップのハンドルから画素を読み出す。シェルから受け取った絵を UI 框架のビットマップへ渡せる形に均すために用いる。
/// </summary>
internal static class IconPixelReader
{
	/// <summary>
	/// アイコンのハンドルから画素を読み出す。色ビットマップを 32 ビットの並びで取り出し、乗算済みアルファへ整えて返す。
	/// </summary>
	/// <param name="icon">アイコンのハンドル。</param>
	/// <returns>アイコンの画素。読み出せなければ null。</returns>
	public static FileIconPixels? Read(IntPtr icon)
	{
		if (!GetIconInfo(icon, out var info))
		{
			return null;
		}

		var dc = IntPtr.Zero;
		try
		{
			BITMAP bitmap = default;
			if (info.hbmColor == IntPtr.Zero || GetObject(info.hbmColor, Marshal.SizeOf<BITMAP>(), ref bitmap) == 0)
			{
				return null;
			}

			var width = bitmap.bmWidth;
			var height = bitmap.bmHeight;
			if (width <= 0 || height <= 0)
			{
				return null;
			}

			dc = CreateCompatibleDC(IntPtr.Zero);
			if (dc == IntPtr.Zero)
			{
				return null;
			}

			var pixels = new byte[width * height * 4];
			var header = CreateHeader(width, height);
			if (GetDIBits(dc, info.hbmColor, 0, (uint)height, pixels, ref header, DIB_RGB_COLORS) == 0)
			{
				return null;
			}

			// 32 ビットのアイコンは色ビットマップにアルファを持つが、色数の少ない古い形式のアイコンはアルファが全て 0 で届く。その場合は透過部分をマスクビットマップから起こす。
			if (!HasAlpha(pixels))
			{
				ApplyMask(dc, info.hbmMask, pixels);
			}

			Premultiply(pixels);
			return new FileIconPixels(width, height, pixels);
		}
		finally
		{
			if (dc != IntPtr.Zero)
			{
				DeleteDC(dc);
			}

			if (info.hbmColor != IntPtr.Zero)
			{
				DeleteObject(info.hbmColor);
			}

			if (info.hbmMask != IntPtr.Zero)
			{
				DeleteObject(info.hbmMask);
			}
		}
	}




	/// <summary>
	/// ビットマップのハンドルから画素を読み出す。素の(乗算前の)アルファを持つ 32 ビットビットマップを想定し、乗算済みアルファへ整えて返す。ハンドルの解放は呼び出し側が行う。
	/// </summary>
	/// <param name="bitmapHandle">ビットマップのハンドル。</param>
	/// <returns>ビットマップの画素。読み出せなければ null。</returns>
	public static FileIconPixels? ReadBitmap(IntPtr bitmapHandle)
	{
		BITMAP bitmap = default;
		if (bitmapHandle == IntPtr.Zero || GetObject(bitmapHandle, Marshal.SizeOf<BITMAP>(), ref bitmap) == 0)
		{
			return null;
		}

		var width = bitmap.bmWidth;
		var height = bitmap.bmHeight;
		if (width <= 0 || height <= 0)
		{
			return null;
		}

		var dc = CreateCompatibleDC(IntPtr.Zero);
		if (dc == IntPtr.Zero)
		{
			return null;
		}

		try
		{
			var pixels = new byte[width * height * 4];
			var header = CreateHeader(width, height);
			if (GetDIBits(dc, bitmapHandle, 0, (uint)height, pixels, ref header, DIB_RGB_COLORS) == 0)
			{
				return null;
			}

			// アルファを全く持たないビットマップは、透明の判別ができないため全面を不透明として扱う。
			if (!HasAlpha(pixels))
			{
				for (var i = 3; i < pixels.Length; i += 4)
				{
					pixels[i] = 255;
				}
			}

			Premultiply(pixels);
			return new FileIconPixels(width, height, pixels);
		}
		finally
		{
			DeleteDC(dc);
		}
	}





	/// <summary>
	/// GetDIBits へ渡す、32 ビット・無圧縮・上の行から順の並びを指定する見出しを組む。
	/// </summary>
	/// <param name="width">読み出すビットマップの幅。</param>
	/// <param name="height">読み出すビットマップの高さ。</param>
	/// <returns>組み上げた見出し。</returns>
	private static BITMAPINFOHEADER CreateHeader(int width, int height)
	{
		return new BITMAPINFOHEADER
		{
			biSize = Marshal.SizeOf<BITMAPINFOHEADER>(),
			biWidth = width,
			biHeight = -height,
			biPlanes = 1,
			biBitCount = 32,
			biCompression = BI_RGB,
		};
	}




	/// <summary>
	/// 画素列がアルファを持っているかどうかを調べる。1 画素でも透明でないものがあれば持っているとみなす。
	/// </summary>
	/// <param name="pixels">調べる画素列。</param>
	/// <returns>アルファを持っているなら true。</returns>
	private static bool HasAlpha(byte[] pixels)
	{
		for (var i = 3; i < pixels.Length; i += 4)
		{
			if (pixels[i] != 0)
			{
				return true;
			}
		}

		return false;
	}




	/// <summary>
	/// マスクビットマップから透過部分を起こし、画素列のアルファを埋める。マスクは白が透過、黒が不透明を表す。透過部分は色も落として、拡大縮小の際に地の色が滲み出さないようにする。マスクを読めなかったときは、透過の判別ができないため全面を不透明として扱う。
	/// </summary>
	/// <param name="dc">読み出しに使うデバイスコンテキスト。</param>
	/// <param name="mask">マスクビットマップのハンドル。</param>
	/// <param name="pixels">アルファを埋める画素列。</param>
	private static void ApplyMask(IntPtr dc, IntPtr mask, byte[] pixels)
	{
		var maskPixels = new byte[pixels.Length];
		var read = false;
		if (mask != IntPtr.Zero)
		{
			// マスクの寸法が色ビットマップと食い違うと、受け皿を溢れさせる書き込みになるため読み出さない。
			BITMAP bitmap = default;
			if (GetObject(mask, Marshal.SizeOf<BITMAP>(), ref bitmap) != 0 && bitmap.bmWidth * bitmap.bmHeight * 4 == pixels.Length)
			{
				var header = CreateHeader(bitmap.bmWidth, bitmap.bmHeight);
				read = GetDIBits(dc, mask, 0, (uint)bitmap.bmHeight, maskPixels, ref header, DIB_RGB_COLORS) != 0;
			}
		}

		for (var i = 0; i < pixels.Length; i += 4)
		{
			if (read && maskPixels[i] != 0)
			{
				pixels[i] = 0;
				pixels[i + 1] = 0;
				pixels[i + 2] = 0;
				pixels[i + 3] = 0;
			}
			else
			{
				pixels[i + 3] = 255;
			}
		}
	}




	/// <summary>
	/// 画素の色にアルファを乗算する。WinUI のビットマップは乗算済みアルファの画素を前提とするため、シェルから受け取った素のアルファのままでは半透明の縁が明るく浮く。
	/// </summary>
	/// <param name="pixels">整える画素列。</param>
	private static void Premultiply(byte[] pixels)
	{
		for (var i = 0; i < pixels.Length; i += 4)
		{
			var alpha = pixels[i + 3];
			if (alpha == 255)
			{
				continue;
			}

			pixels[i] = (byte)(pixels[i] * alpha / 255);
			pixels[i + 1] = (byte)(pixels[i + 1] * alpha / 255);
			pixels[i + 2] = (byte)(pixels[i + 2] * alpha / 255);
		}
	}
}
