// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Romly

using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;

namespace Gitplorer_App.Interop;

/// <summary>
/// シェルの名前空間を直接たどるための Win32 / COM 宣言。ごみ箱のように実体のあるフォルダーを持たない場所は、ファイルシステムの API では中身を読めず、名前空間の側から項目を列挙して各項目の情報を問い合わせる必要がある。元に戻す・完全に削除するといった、その場所でしか意味を持たない操作も、項目のショートカットメニューが備える動詞を通して呼ぶ。
/// </summary>
internal static partial class ShellNamespaceNativeMethods
{
	/// <summary>ごみ箱を指すシェルの解析名。SHCreateItemFromParsingName へ渡してごみ箱そのものの項目を得る。</summary>
	public const string RecycleBinParsingName = "shell:RecycleBinFolder";

	/// <summary>項目を元に戻すショートカットメニューの動詞。ごみ箱の項目にだけ備わる。</summary>
	public const string VerbUndelete = "undelete";

	/// <summary>項目を削除するショートカットメニューの動詞。ごみ箱の項目では完全削除になる。</summary>
	public const string VerbDelete = "delete";

	/// <summary>IShellItem のインターフェース識別子。</summary>
	public static readonly Guid IID_IShellItem = new("43826d1e-e718-42ee-bc55-a1e261c37bfe");

	/// <summary>IShellItem2 のインターフェース識別子。</summary>
	public static readonly Guid IID_IShellItem2 = new("7e9fb0d3-919f-4307-ab2e-9b1860310c93");

	/// <summary>IEnumShellItems のインターフェース識別子。</summary>
	public static readonly Guid IID_IEnumShellItems = new("70629033-e363-4a28-a567-0db78006e6d7");

	/// <summary>IShellItemArray のインターフェース識別子。</summary>
	public static readonly Guid IID_IShellItemArray = new("b63ea76d-1f85-456f-a19c-48159efa858b");

	/// <summary>IContextMenu のインターフェース識別子。</summary>
	public static readonly Guid IID_IContextMenu = new("000214e4-0000-0000-c000-000000000046");

	/// <summary>BindToHandler で、その項目の配下を列挙する IEnumShellItems を求めることを表す識別子。</summary>
	public static readonly Guid BHID_EnumItems = new("94f60519-2850-4924-aa5a-d15e84868039");

	/// <summary>BindToHandler で、その項目に働きかける UI オブジェクト(ショートカットメニュー等)を求めることを表す識別子。</summary>
	public static readonly Guid BHID_SFUIObject = new("3981e224-f559-11d3-8e3a-00c04f6837d5");

	/// <summary>項目の表示名を、一覧に見せる通常の名前で取り出す。</summary>
	public const uint SIGDN_NORMALDISPLAY = 0x00000000;

	/// <summary>項目の表示名を、デスクトップを根とする絶対の解析名で取り出す。この文字列は SHCreateItemFromParsingName で同じ項目へ戻せる。</summary>
	public const uint SIGDN_DESKTOPABSOLUTEPARSING = 0x80028000;

	/// <summary>項目の表示名を、ファイルシステム上のパスで取り出す。実体を持たない項目では失敗する。</summary>
	public const uint SIGDN_FILESYSPATH = 0x80058000;

	/// <summary>項目がフォルダーであることを表す属性。</summary>
	public const uint SFGAO_FOLDER = 0x20000000;

	/// <summary>ショートカットメニューを、通常の(既定の)場面のものとして組み立てる。</summary>
	public const uint CMF_NORMAL = 0x00000000;

	/// <summary>ショートカットメニューの項目に割り当てる命令番号の下限。動詞で呼ぶため番号自体は使わないが、組み立てには範囲の指定が要る。</summary>
	public const uint ContextMenuFirstCommandId = 1;

	/// <summary>ショートカットメニューの項目に割り当てる命令番号の上限。</summary>
	public const uint ContextMenuLastCommandId = 0x7FFF;

	/// <summary>ごみ箱を空にするとき、可否の確認をシェルに出させない。</summary>
	public const uint SHERB_NOCONFIRMATION = 0x00000001;

	/// <summary>
	/// 表示名や属性など、項目そのものを指すシェルのインターフェース。
	/// </summary>
	[GeneratedComInterface]
	[Guid("43826d1e-e718-42ee-bc55-a1e261c37bfe")]
	public partial interface IShellItem
	{
		/// <summary>
		/// この項目に紐づく別のインターフェース(配下の列挙、ショートカットメニュー等)を求める。
		/// </summary>
		/// <param name="pbc">解釈の調整に使うバインドコンテキスト。要らなければ IntPtr.Zero を渡す。</param>
		/// <param name="bhid">求める働きの識別子。</param>
		/// <param name="riid">受け取るインターフェースの識別子。</param>
		/// <param name="ppv">インターフェースの受け皿。</param>
		/// <returns>求められたら S_OK(0)。</returns>
		[PreserveSig]
		int BindToHandler(IntPtr pbc, in Guid bhid, in Guid riid, out IntPtr ppv);

		[PreserveSig]
		int GetParent(out IntPtr ppsi);

		/// <summary>
		/// 項目の表示名を、指定の形式で取り出す。返る文字列は COM のタスクメモリに確保されるため、使い終えたら CoTaskMemFree で解放する。
		/// </summary>
		/// <param name="sigdnName">取り出す名前の形式(SIGDN_*)。</param>
		/// <param name="ppszName">名前の受け皿。</param>
		/// <returns>取り出せたら S_OK(0)。</returns>
		[PreserveSig]
		int GetDisplayName(uint sigdnName, out IntPtr ppszName);

		/// <summary>
		/// 項目の属性のうち、指定した種類のものを取り出す。
		/// </summary>
		/// <param name="sfgaoMask">調べる属性の種類(SFGAO_*)。</param>
		/// <param name="psfgaoAttribs">属性の受け皿。</param>
		/// <returns>要求した属性がすべて立っていれば S_OK(0)、一部だけなら S_FALSE(1)。</returns>
		[PreserveSig]
		int GetAttributes(uint sfgaoMask, out uint psfgaoAttribs);

		[PreserveSig]
		int Compare(IntPtr psi, uint hint, out int piOrder);
	}

	/// <summary>
	/// 項目の各種の値を型ごとに取り出せるインターフェース。<see cref="IShellItem"/> を継承するため、先頭の 5 つはそちらと同じ並びで宣言する。ごみ箱の項目が持つ「元の場所」「削除日時」のように、ファイルシステムには現れない値をここから引く。
	/// </summary>
	[GeneratedComInterface]
	[Guid("7e9fb0d3-919f-4307-ab2e-9b1860310c93")]
	public partial interface IShellItem2
	{
		[PreserveSig]
		int BindToHandler(IntPtr pbc, in Guid bhid, in Guid riid, out IntPtr ppv);

		[PreserveSig]
		int GetParent(out IntPtr ppsi);

		[PreserveSig]
		int GetDisplayName(uint sigdnName, out IntPtr ppszName);

		[PreserveSig]
		int GetAttributes(uint sfgaoMask, out uint psfgaoAttribs);

		[PreserveSig]
		int Compare(IntPtr psi, uint hint, out int piOrder);

		[PreserveSig]
		int GetPropertyStore(uint flags, in Guid riid, out IntPtr ppv);

		[PreserveSig]
		int GetPropertyStoreWithCreateObject(uint flags, IntPtr punkCreateObject, in Guid riid, out IntPtr ppv);

		[PreserveSig]
		int GetPropertyStoreForKeys(IntPtr rgKeys, uint cKeys, uint flags, in Guid riid, out IntPtr ppv);

		[PreserveSig]
		int GetPropertyDescriptionList(IntPtr keyType, in Guid riid, out IntPtr ppv);

		[PreserveSig]
		int Update(IntPtr pbc);

		[PreserveSig]
		int GetProperty(in PROPERTYKEY key, IntPtr ppropvar);

		[PreserveSig]
		int GetCLSID(in PROPERTYKEY key, out Guid pclsid);

		/// <summary>
		/// 日時を表す値を取り出す。
		/// </summary>
		/// <param name="key">取り出す値の識別子。</param>
		/// <param name="pft">日時の受け皿。協定世界時。</param>
		/// <returns>取り出せたら S_OK(0)。</returns>
		[PreserveSig]
		int GetFileTime(in PROPERTYKEY key, out FILETIME pft);

		[PreserveSig]
		int GetInt32(in PROPERTYKEY key, out int pi);

		/// <summary>
		/// 文字列の値を取り出す。返る文字列は COM のタスクメモリに確保されるため、使い終えたら CoTaskMemFree で解放する。
		/// </summary>
		/// <param name="key">取り出す値の識別子。</param>
		/// <param name="ppsz">文字列の受け皿。</param>
		/// <returns>取り出せたら S_OK(0)。</returns>
		[PreserveSig]
		int GetString(in PROPERTYKEY key, out IntPtr ppsz);

		[PreserveSig]
		int GetUInt32(in PROPERTYKEY key, out uint pui);

		/// <summary>
		/// 64 ビット整数の値を取り出す。項目のサイズを引くのに用いる。
		/// </summary>
		/// <param name="key">取り出す値の識別子。</param>
		/// <param name="pull">値の受け皿。</param>
		/// <returns>取り出せたら S_OK(0)。</returns>
		[PreserveSig]
		int GetUInt64(in PROPERTYKEY key, out ulong pull);

		[PreserveSig]
		int GetBool(in PROPERTYKEY key, out int pf);
	}

	/// <summary>
	/// 項目の配下を順に取り出す列挙子。
	/// </summary>
	[GeneratedComInterface]
	[Guid("70629033-e363-4a28-a567-0db78006e6d7")]
	public partial interface IEnumShellItems
	{
		/// <summary>
		/// 次の項目を取り出す。
		/// </summary>
		/// <param name="celt">取り出す個数。</param>
		/// <param name="rgelt">項目の受け皿。</param>
		/// <param name="pceltFetched">実際に取り出せた個数の受け皿。</param>
		/// <returns>要求した個数を取り出せたら S_OK(0)、末尾に達して満たせなければ S_FALSE(1)。</returns>
		[PreserveSig]
		int Next(uint celt, out IntPtr rgelt, out uint pceltFetched);

		[PreserveSig]
		int Skip(uint celt);

		[PreserveSig]
		int Reset();

		[PreserveSig]
		int Clone(out IntPtr ppenum);
	}

	/// <summary>
	/// 複数の項目をひとまとまりとして扱うシェル項目の配列。まとまりに対してショートカットメニューを求めると、複数の項目へ一度に働きかける操作が得られる。
	/// </summary>
	[GeneratedComInterface]
	[Guid("b63ea76d-1f85-456f-a19c-48159efa858b")]
	public partial interface IShellItemArray
	{
		/// <summary>
		/// このまとまりに紐づく別のインターフェース(ショートカットメニュー等)を求める。
		/// </summary>
		/// <param name="pbc">解釈の調整に使うバインドコンテキスト。要らなければ IntPtr.Zero を渡す。</param>
		/// <param name="bhid">求める働きの識別子。</param>
		/// <param name="riid">受け取るインターフェースの識別子。</param>
		/// <param name="ppvOut">インターフェースの受け皿。</param>
		/// <returns>求められたら S_OK(0)。</returns>
		[PreserveSig]
		int BindToHandler(IntPtr pbc, in Guid bhid, in Guid riid, out IntPtr ppvOut);

		[PreserveSig]
		int GetPropertyStore(uint flags, in Guid riid, out IntPtr ppv);

		[PreserveSig]
		int GetPropertyDescriptionList(IntPtr keyType, in Guid riid, out IntPtr ppv);

		[PreserveSig]
		int GetAttributes(uint attribFlags, uint sfgaoMask, out uint psfgaoAttribs);

		[PreserveSig]
		int GetCount(out uint pdwNumItems);

		[PreserveSig]
		int GetItemAt(uint dwIndex, out IntPtr ppsi);

		[PreserveSig]
		int EnumItems(out IntPtr ppenumShellItems);
	}

	/// <summary>
	/// 項目のショートカットメニュー。動詞を指定して、その項目に備わる操作を呼ぶために用いる。動詞は表示言語に依らない不変の文字列のため、メニューの文言に頼らず目的の操作を選べる。
	/// </summary>
	[GeneratedComInterface]
	[Guid("000214e4-0000-0000-c000-000000000046")]
	public partial interface IContextMenu
	{
		/// <summary>
		/// メニューの中身を組み立てる。動詞で呼ぶ場合も、この呼び出しを済ませないと命令が確定しないため先に呼ぶ必要がある。
		/// </summary>
		/// <param name="hmenu">組み立て先のメニュー。</param>
		/// <param name="indexMenu">項目を挿し込む位置。</param>
		/// <param name="idCmdFirst">項目へ割り当てる命令番号の下限。</param>
		/// <param name="idCmdLast">項目へ割り当てる命令番号の上限。</param>
		/// <param name="uFlags">組み立て方の指定(CMF_*)。</param>
		/// <returns>成功時は、割り当てた命令番号の個数を下位に含む値。</returns>
		[PreserveSig]
		int QueryContextMenu(IntPtr hmenu, uint indexMenu, uint idCmdFirst, uint idCmdLast, uint uFlags);

		/// <summary>
		/// メニューの命令を実行する。
		/// </summary>
		/// <param name="pici">実行する命令の指定。</param>
		/// <returns>実行できたら S_OK(0)。</returns>
		[PreserveSig]
		int InvokeCommand(in CMINVOKECOMMANDINFO pici);

		[PreserveSig]
		int GetCommandString(UIntPtr idCmd, uint uType, IntPtr pReserved, IntPtr pszName, uint cchMax);
	}

	/// <summary>
	/// 1601 年 1 月 1 日からの 100 ナノ秒単位で表した日時。64 ビットの値を 32 ビットずつ二つに分けて持つ。source-gen COM の受け皿は実行時のマーシャリングに頼らず値をそのまま写せる形でなければならないため、符号なし整数の組として自前で宣言する。
	/// </summary>
	[StructLayout(LayoutKind.Sequential)]
	public struct FILETIME
	{
		/// <summary>値の下位 32 ビット。</summary>
		public uint dwLowDateTime;

		/// <summary>値の上位 32 ビット。</summary>
		public uint dwHighDateTime;
	}

	/// <summary>
	/// 値の種類を指す識別子。書式の識別子と、その書式の中での通し番号の組で 1 つの値を表す。
	/// </summary>
	[StructLayout(LayoutKind.Sequential)]
	public struct PROPERTYKEY
	{
		public Guid fmtid;
		public uint pid;

		public PROPERTYKEY(Guid formatId, uint propertyId)
		{
			fmtid = formatId;
			pid = propertyId;
		}
	}

	/// <summary>項目の表示名。</summary>
	public static readonly PROPERTYKEY PKEY_ItemNameDisplay = new(new Guid("B725F130-47EF-101A-A5F1-02608C9EEBAC"), 10);

	/// <summary>項目のサイズ(バイト)。</summary>
	public static readonly PROPERTYKEY PKEY_Size = new(new Guid("B725F130-47EF-101A-A5F1-02608C9EEBAC"), 12);

	/// <summary>ごみ箱の項目が、捨てられる前に入っていたフォルダーのパス。</summary>
	public static readonly PROPERTYKEY PKEY_DisplacedFrom = new(new Guid("9B174B33-40FF-11D2-A27E-00C04FC30871"), 2);

	/// <summary>ごみ箱の項目が捨てられた日時。</summary>
	public static readonly PROPERTYKEY PKEY_DisplacedDate = new(new Guid("9B174B33-40FF-11D2-A27E-00C04FC30871"), 3);

	/// <summary>
	/// <see cref="IContextMenu.InvokeCommand"/> へ渡す、実行する命令の指定。動詞は ANSI 文字列へのポインタで渡す。
	/// </summary>
	[StructLayout(LayoutKind.Sequential)]
	public struct CMINVOKECOMMANDINFO
	{
		/// <summary>この構造体の大きさ(バイト)。</summary>
		public uint cbSize;

		/// <summary>実行の細かな指定。</summary>
		public uint fMask;

		/// <summary>シェルが出す確認・進捗・エラーのダイアログの親にするウィンドウ。</summary>
		public IntPtr hwnd;

		/// <summary>実行する命令。番号ではなく動詞で指すため、ANSI 文字列へのポインタを渡す。</summary>
		public IntPtr lpVerb;

		public IntPtr lpParameters;
		public IntPtr lpDirectory;

		/// <summary>命令がアプリを起動する場合の、そのウィンドウの見せ方。</summary>
		public int nShow;

		public uint dwHotKey;
		public IntPtr hIcon;
	}

	/// <summary>
	/// <see cref="SHQueryRecycleBin"/> が返すごみ箱の中身の集計。
	/// </summary>
	[StructLayout(LayoutKind.Sequential)]
	public struct SHQUERYRBINFO
	{
		/// <summary>この構造体の大きさ(バイト)。</summary>
		public int cbSize;

		/// <summary>ごみ箱に入っている項目の合計サイズ(バイト)。</summary>
		public long i64Size;

		/// <summary>ごみ箱に入っている項目の個数。</summary>
		public long i64NumItems;
	}

	/// <summary>
	/// パスまたは解析名からシェル項目を作り、指定のインターフェースで受け取る。
	/// </summary>
	/// <param name="pszPath">項目のパス、または名前空間での解析名。</param>
	/// <param name="pbc">解釈の調整に使うバインドコンテキスト。要らなければ IntPtr.Zero を渡す。</param>
	/// <param name="riid">受け取るインターフェースの識別子。</param>
	/// <param name="ppv">インターフェースの受け皿。</param>
	/// <returns>作れたら S_OK(0)。</returns>
	[LibraryImport("shell32.dll", StringMarshalling = StringMarshalling.Utf16)]
	public static partial int SHCreateItemFromParsingName(string pszPath, IntPtr pbc, in Guid riid, out IntPtr ppv);

	/// <summary>
	/// 項目の識別子リスト(PIDL)からシェル項目を作り、指定のインターフェースで受け取る。求めるインターフェースを直接指定できるため、受け取ったあとの問い合わせ直しが要らない。
	/// </summary>
	/// <param name="pidl">項目の識別子リスト。</param>
	/// <param name="riid">受け取るインターフェースの識別子。</param>
	/// <param name="ppv">インターフェースの受け皿。</param>
	/// <returns>作れたら S_OK(0)。</returns>
	[LibraryImport("shell32.dll")]
	public static partial int SHCreateItemFromIDList(IntPtr pidl, in Guid riid, out IntPtr ppv);

	/// <summary>
	/// シェル項目から、その項目を指す識別子リスト(PIDL)を取り出す。返る識別子リストは COM のタスクメモリに確保されるため、使い終えたら CoTaskMemFree で解放する。
	/// </summary>
	/// <param name="punk">対象のシェル項目。</param>
	/// <param name="ppidl">識別子リストの受け皿。</param>
	/// <returns>取り出せたら S_OK(0)。</returns>
	[LibraryImport("shell32.dll")]
	public static partial int SHGetIDListFromObject(IntPtr punk, out IntPtr ppidl);

	/// <summary>
	/// 複数の識別子リストから、それらをひとまとまりとして扱うシェル項目の配列を作る。まとまりに対してショートカットメニューを求めると、複数の項目へ一度に働きかける操作が得られる。
	/// </summary>
	/// <param name="cidl">識別子リストの個数。</param>
	/// <param name="rgpidl">識別子リストの配列。</param>
	/// <param name="ppsiItemArray">配列の受け皿。IShellItemArray として返る。</param>
	/// <returns>作れたら S_OK(0)。</returns>
	[LibraryImport("shell32.dll")]
	public static partial int SHCreateShellItemArrayFromIDLists(uint cidl, IntPtr[] rgpidl, out IntPtr ppsiItemArray);

	/// <summary>
	/// ごみ箱の中身を集計する。
	/// </summary>
	/// <param name="pszRootPath">集計するドライブの根。すべてのドライブを対象にするなら null を渡す。</param>
	/// <param name="pSHQueryRBInfo">集計の受け皿。呼ぶ前に cbSize を埋めておく。</param>
	/// <returns>集計できたら S_OK(0)。</returns>
	/// <remarks>
	/// この関数は文字幅ごとに名前が分かれており、shell32 が公開しているのは末尾に W の付いた名前だけ。生成される呼び出しは指定した名前をそのまま探すため、末尾の W まで含めて指す。
	/// </remarks>
	[LibraryImport("shell32.dll", EntryPoint = "SHQueryRecycleBinW", StringMarshalling = StringMarshalling.Utf16)]
	public static partial int SHQueryRecycleBin(string? pszRootPath, ref SHQUERYRBINFO pSHQueryRBInfo);

	/// <summary>
	/// ごみ箱の中身をすべて完全に削除する。
	/// </summary>
	/// <param name="hwnd">シェルが出す確認・進捗のダイアログの親にするウィンドウ。</param>
	/// <param name="pszRootPath">空にするドライブの根。すべてのドライブを対象にするなら null を渡す。</param>
	/// <param name="dwFlags">空にし方の指定(SHERB_*)。</param>
	/// <returns>空にできたら S_OK(0)。利用者が取り消した場合は失敗を表す値。</returns>
	/// <remarks>
	/// <see cref="SHQueryRecycleBin"/> と同じく、shell32 が公開しているのは末尾に W の付いた名前だけ。
	/// </remarks>
	[LibraryImport("shell32.dll", EntryPoint = "SHEmptyRecycleBinW", StringMarshalling = StringMarshalling.Utf16)]
	public static partial int SHEmptyRecycleBin(IntPtr hwnd, string? pszRootPath, uint dwFlags);

	/// <summary>
	/// ショートカットメニューの組み立て先として、項目を持たないポップアップメニューを作る。
	/// </summary>
	/// <returns>作れたメニューのハンドル。作れなければ IntPtr.Zero。</returns>
	[LibraryImport("user32.dll", SetLastError = true)]
	public static partial IntPtr CreatePopupMenu();

	/// <summary>
	/// メニューを破棄する。
	/// </summary>
	/// <param name="hMenu">破棄するメニューのハンドル。</param>
	/// <returns>破棄できたら true。</returns>
	[LibraryImport("user32.dll", SetLastError = true)]
	[return: MarshalAs(UnmanagedType.Bool)]
	public static partial bool DestroyMenu(IntPtr hMenu);
}
