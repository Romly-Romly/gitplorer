// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Romly

using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;

namespace Gitplorer_App.Interop;

/// <summary>
/// シェルが項目に割り当てているアイコンと表示名を取り出すための Win32 宣言。SHGetFileInfo や IShellItemImageFactory でアイコンを得て、GDI でその画素を読み出すまでに使う。
/// </summary>
internal static partial class ShellIconNativeMethods
{
	/// <summary>アイコンのハンドルを取得する。</summary>
	public const uint SHGFI_ICON = 0x00000100;

	/// <summary>シェルが項目に見せている表示名を取得する。OS の表示言語に沿った名前が返るため、既知フォルダーではフォルダー名そのもの(英語)ではなくローカライズされた名前になる。</summary>
	public const uint SHGFI_DISPLAYNAME = 0x00000200;

	/// <summary>シェルが項目の種類に付けている表示名(「テキスト ドキュメント」等)を取得する。OS の表示言語に沿った名前が返る。</summary>
	public const uint SHGFI_TYPENAME = 0x00000400;

	/// <summary>小アイコン(システムの小アイコン寸法。画面の拡大率に応じて 16px より大きくなる)を取得する。</summary>
	public const uint SHGFI_SMALLICON = 0x00000001;

	/// <summary>大アイコン(システムの大アイコン寸法。画面の拡大率に応じて 32px より大きくなる)を取得する。値 0 が大アイコンを表すため、指定しても他のフラグに影響しない。</summary>
	public const uint SHGFI_LARGEICON = 0x00000000;

	/// <summary>実体を見ず、渡したパス文字列とファイル属性だけでアイコンを決める。ディスクやネットワーク越しの実体へ一切触れないため、存在しないパスや応答しないドライブでも即座に返る。</summary>
	public const uint SHGFI_USEFILEATTRIBUTES = 0x00000010;

	public const uint FILE_ATTRIBUTE_NORMAL = 0x00000080;

	public const uint FILE_ATTRIBUTE_DIRECTORY = 0x00000010;

	/// <summary>DIB の色表が RGB 値そのものであることを示す。32 ビット DIB は色表を持たないためこれを指定する。</summary>
	public const uint DIB_RGB_COLORS = 0;

	/// <summary>DIB が圧縮されていないことを示す。</summary>
	public const uint BI_RGB = 0;

	/// <summary>GetSystemMetrics に渡す、システムの小アイコンの幅を表す指標。画面の拡大率に応じて 16px より大きくなる。</summary>
	public const int SM_CXSMICON = 49;

	/// <summary>IShellItemImageFactory.GetImage で、要求寸法に収まるよう画像を縮める既定の引き方。縮小画像を作れる項目では縮小画像が、作れない項目では関連付けアイコンが返る。値 0 が既定を表すため、指定しても他のフラグに影響しない。</summary>
	public const int SIIGBF_RESIZETOFIT = 0x00000000;

	/// <summary>IShellItemImageFactory.GetImage で、縮小画像ではなくアイコンを要求する。</summary>
	public const int SIIGBF_ICONONLY = 0x00000004;

	/// <summary>IShellItemImageFactory のインターフェース識別子。SHCreateItemFromParsingName へ渡す。</summary>
	public static readonly Guid IID_IShellItemImageFactory = new("bcc18b79-ba16-442f-80c4-8a59c30c463b");

	/// <summary>
	/// IShellItemImageFactory.GetImage へ渡す画像の寸法。
	/// </summary>
	[StructLayout(LayoutKind.Sequential)]
	public struct SIZE
	{
		public int cx;
		public int cy;
	}

	/// <summary>
	/// シェル項目から指定寸法の画像を引くインターフェース。SHGetFileInfo と違い任意の画素寸法を要求できるため、一覧の行より大きく描くアイコンの取得に用いる。マーシャリングは source-gen COM (GeneratedComInterface) がコンパイル時に生成するため、トリム配布でもインターフェースやメンバが削られない。
	/// </summary>
	[GeneratedComInterface]
	[Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b")]
	public partial interface IShellItemImageFactory
	{
		/// <summary>
		/// 指定寸法の画像を引く。返るビットマップは 32 ビットで素の(乗算前の)アルファを持ち、持ち主は呼び出し側になるため DeleteObject で解放する。
		/// </summary>
		/// <param name="size">要求する画像の寸法。</param>
		/// <param name="flags">画像の引き方の指定。</param>
		/// <param name="phbm">ビットマップの受け皿。</param>
		/// <returns>引けたら S_OK(0)。</returns>
		[PreserveSig]
		int GetImage(SIZE size, int flags, out IntPtr phbm);
	}

	/// <summary>
	/// SHGetFileInfo が返すファイルの情報。要求したのがアイコンだけでも構造体はこの全体を渡す必要がある。
	/// </summary>
	[StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
	public struct SHFILEINFO
	{
		public IntPtr hIcon;
		public int iIcon;
		public uint dwAttributes;

		[MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
		public string szDisplayName;

		[MarshalAs(UnmanagedType.ByValTStr, SizeConst = 80)]
		public string szTypeName;
	}

	/// <summary>
	/// アイコンを構成する 2 枚のビットマップ。hbmColor が色、hbmMask が透過部分を表す。GetIconInfo で受け取った 2 枚は、使い終えたら DeleteObject で解放する必要がある。
	/// </summary>
	[StructLayout(LayoutKind.Sequential)]
	public struct ICONINFO
	{
		[MarshalAs(UnmanagedType.Bool)]
		public bool fIcon;

		public int xHotspot;
		public int yHotspot;
		public IntPtr hbmMask;
		public IntPtr hbmColor;
	}

	/// <summary>
	/// GetObject でビットマップから受け取る寸法と書式。
	/// </summary>
	[StructLayout(LayoutKind.Sequential)]
	public struct BITMAP
	{
		public int bmType;
		public int bmWidth;
		public int bmHeight;
		public int bmWidthBytes;
		public ushort bmPlanes;
		public ushort bmBitsPixel;
		public IntPtr bmBits;
	}

	/// <summary>
	/// GetDIBits へ渡す、受け取りたい画素の書式。biHeight を負にすると、画素が上の行から順に並ぶ形で受け取れる。32 ビット・無圧縮では色表を伴わないため、BITMAPINFO ではなくこの見出しだけを渡せば足りる。
	/// </summary>
	[StructLayout(LayoutKind.Sequential)]
	public struct BITMAPINFOHEADER
	{
		public int biSize;
		public int biWidth;
		public int biHeight;
		public ushort biPlanes;
		public ushort biBitCount;
		public uint biCompression;
		public uint biSizeImage;
		public int biXPelsPerMeter;
		public int biYPelsPerMeter;
		public uint biClrUsed;
		public uint biClrImportant;
	}

	[DllImport("shell32.dll", CharSet = CharSet.Unicode)]
	public static extern IntPtr SHGetFileInfo(string pszPath, uint dwFileAttributes, ref SHFILEINFO psfi, uint cbFileInfo, uint uFlags);

	/// <summary>
	/// パスからシェル項目を作り、指定のインターフェースで受け取る。パスは実在する項目を指す必要がある。
	/// </summary>
	/// <param name="pszPath">項目のフルパス。</param>
	/// <param name="pbc">解釈の調整に使うバインドコンテキスト。要らなければ IntPtr.Zero を渡す。</param>
	/// <param name="riid">受け取るインターフェースの識別子。</param>
	/// <param name="ppv">インターフェースの受け皿。</param>
	/// <returns>作れたら S_OK(0)。</returns>
	[LibraryImport("shell32.dll", StringMarshalling = StringMarshalling.Utf16)]
	public static partial int SHCreateItemFromParsingName(string pszPath, IntPtr pbc, ref Guid riid, out IShellItemImageFactory ppv);

	/// <summary>
	/// 実行ファイルやアイコンファイルの中から、番号で指した 1 つのアイコンを取り出す。取り出す寸法を指定できるため、画面の拡大率に合わせた小アイコンを直接得られる。番号が負のときは、その絶対値をリソース識別子として扱う。
	/// </summary>
	/// <param name="pszIconFile">アイコンを抱えるファイルのパス。</param>
	/// <param name="iIndex">取り出すアイコンの番号。</param>
	/// <param name="uFlags">取り出し方の指定。既定でよいため 0 を渡す。</param>
	/// <param name="phiconLarge">大アイコンの受け皿。要らなければ IntPtr.Zero を渡す。</param>
	/// <param name="phiconSmall">小アイコンの受け皿。</param>
	/// <param name="nIconSize">取り出すアイコンの一辺の長さ。下位 16 ビットが大アイコン、上位 16 ビットが小アイコンの寸法を表す。</param>
	/// <returns>取り出せたら S_OK(0)。</returns>
	[DllImport("shell32.dll", CharSet = CharSet.Unicode)]
	public static extern int SHDefExtractIcon(string pszIconFile, int iIndex, uint uFlags, IntPtr phiconLarge, out IntPtr phiconSmall, uint nIconSize);

	[DllImport("user32.dll")]
	public static extern int GetSystemMetrics(int nIndex);

	[DllImport("user32.dll")]
	[return: MarshalAs(UnmanagedType.Bool)]
	public static extern bool DestroyIcon(IntPtr hIcon);

	[DllImport("user32.dll")]
	[return: MarshalAs(UnmanagedType.Bool)]
	public static extern bool GetIconInfo(IntPtr hIcon, out ICONINFO piconinfo);

	[DllImport("gdi32.dll")]
	public static extern int GetObject(IntPtr hgdiobj, int cbBuffer, ref BITMAP lpvObject);

	[DllImport("gdi32.dll")]
	public static extern IntPtr CreateCompatibleDC(IntPtr hdc);

	[DllImport("gdi32.dll")]
	[return: MarshalAs(UnmanagedType.Bool)]
	public static extern bool DeleteDC(IntPtr hdc);

	[DllImport("gdi32.dll")]
	[return: MarshalAs(UnmanagedType.Bool)]
	public static extern bool DeleteObject(IntPtr hObject);

	[DllImport("gdi32.dll")]
	public static extern int GetDIBits(IntPtr hdc, IntPtr hbm, uint start, uint cLines, [Out] byte[] lpvBits, ref BITMAPINFOHEADER lpbmi, uint usage);
}
