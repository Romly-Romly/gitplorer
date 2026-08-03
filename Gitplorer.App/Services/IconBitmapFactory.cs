// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Romly

using System.Runtime.InteropServices.WindowsRuntime;
using Gitplorer.Core.Models;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;

namespace Gitplorer_App.Services;

/// <summary>
/// アイコンの画素から UI 框架のビットマップを組み上げる。ビットマップは UI スレッドのオブジェクトのため、UI スレッドから呼ぶ。
/// </summary>
internal static class IconBitmapFactory
{
	/// <summary>
	/// 画素列からビットマップを組み上げる。
	/// </summary>
	/// <param name="pixels">アイコンの画素。</param>
	/// <returns>組み上げたビットマップ。</returns>
	public static ImageSource Create(FileIconPixels pixels)
	{
		var bitmap = new WriteableBitmap(pixels.Width, pixels.Height);
		using (var stream = bitmap.PixelBuffer.AsStream())
		{
			stream.Write(pixels.Bgra, 0, pixels.Bgra.Length);
		}

		bitmap.Invalidate();
		return bitmap;
	}
}
