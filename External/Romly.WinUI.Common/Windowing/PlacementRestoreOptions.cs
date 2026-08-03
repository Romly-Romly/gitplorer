namespace Romly.WinUI.Common.Windowing;

/// <summary>
/// 保存配置を復元するときの調整項目。
/// 既定値は Apply の既定動作(幅・高さともに復元し、最小 400x300 DIP を保証)に一致する。
/// </summary>
public sealed class PlacementRestoreOptions
{
	/// <summary>
	/// 復元時に保証する最小の幅(DIP)。これ以下に潰れた値が保存されていても操作できる大きさへ戻す。
	/// </summary>
	public int MinWidthDip { get; set; } = 400;

	/// <summary>
	/// 復元時に保証する最小の高さ(DIP)。RestoreHeight が true のときに使う。
	/// </summary>
	public int MinHeightDip { get; set; } = 300;

	/// <summary>
	/// 高さを復元するか。false のときは高さを算出せず(呼び手が内容から決める)、Y のクランプには MinVisibleHeightDip を使う。
	/// </summary>
	public bool RestoreHeight { get; set; } = true;

	/// <summary>
	/// RestoreHeight が false のときに、上端(タイトルバー)を必ず画面内に残すため確保する最低可視高さ(DIP)。この分だけ下端に余地を残して Y をクランプする。
	/// </summary>
	public int MinVisibleHeightDip { get; set; }
}
