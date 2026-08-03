using Windows.Graphics;

namespace Romly.WinUI.Common.Windowing;

/// <summary>
/// Resolve が返す、現在のモニタ構成へ当てはめ済みの配置。
/// 座標・幅・高さは物理ピクセル。Height は RestoreHeight が true のときだけ値を持ち、false のときは null(高さは呼び手が内容から決める)。
/// </summary>
public readonly struct ResolvedPlacement
{
	/// <summary>
	/// ウィンドウ左上の X(物理ピクセル)。
	/// </summary>
	public int X { get; init; }

	/// <summary>
	/// ウィンドウ左上の Y(物理ピクセル)。
	/// </summary>
	public int Y { get; init; }

	/// <summary>
	/// ウィンドウの幅(物理ピクセル)。
	/// </summary>
	public int Width { get; init; }

	/// <summary>
	/// ウィンドウの高さ(物理ピクセル)。RestoreHeight が false のときは null。
	/// </summary>
	public int? Height { get; init; }

	/// <summary>
	/// 復元先として選ばれたモニタのワークエリア。
	/// </summary>
	public RectInt32 TargetWorkArea { get; init; }

	/// <summary>
	/// 復元先モニタの実効DPI倍率(96基準)。
	/// </summary>
	public double Scale { get; init; }
}
