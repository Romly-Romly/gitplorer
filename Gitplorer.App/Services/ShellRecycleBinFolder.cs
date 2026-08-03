// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Romly

using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;
using Gitplorer.Core.Models;
using Gitplorer.Core.Services;
using static Gitplorer_App.Interop.ShellNamespaceNativeMethods;

namespace Gitplorer_App.Services;

/// <summary>
/// Windows のごみ箱をシェルの名前空間からたどる <see cref="IRecycleBinFolder"/> の実装。ごみ箱は実体のあるフォルダーを持たず、捨てられた項目は各ドライブに散らばった控えとして保たれるため、中身の列挙も項目の情報もシェルへ問い合わせる。元に戻す・完全に削除するは、項目のショートカットメニューが備える動詞を通して呼び、進捗や確認の表示は OS に委ねる。
/// </summary>
public sealed class ShellRecycleBinFolder : IRecycleBinFolder
{
	/// <summary>
	/// 生の COM ポインタを .NET のオブジェクトへ包むための仕組み。source-gen COM (GeneratedComInterface) のインターフェースへ結び付けるため、既定の戦略をそのまま使う。
	/// </summary>
	private static readonly StrategyBasedComWrappers comWrappers = new();

	/// <summary>
	/// ごみ箱そのものを指す、デスクトップを根とする解析名。<see cref="IsRecycleBinPath"/> で、解析名の形で指された現在地も受け付けるために用いる。
	/// </summary>
	private const string RecycleBinDesktopParsingName = "::{645FF040-5081-101B-9F08-00AA002F954E}";

	/// <summary>
	/// シェルへ問い合わせた表示名の控え。表示言語の切り替えはアプリの再起動を伴うため、一度引ければ以降は同じ名前でよい。
	/// </summary>
	private string? displayName;

	private readonly RecycleBinWatcher watcher = new();

	/// <inheritdoc />
	public string Path => RecycleBinParsingName;

	/// <inheritdoc />
	public event Action? Changed
	{
		add => watcher.Changed += value;
		remove => watcher.Changed -= value;
	}

	/// <inheritdoc />
	public string DisplayName
	{
		get
		{
			displayName ??= QueryDisplayName();
			return displayName;
		}
	}

	/// <inheritdoc />
	public bool IsRecycleBinPath(string path)
	{
		return string.Equals(path, RecycleBinParsingName, StringComparison.OrdinalIgnoreCase)
			|| string.Equals(path, RecycleBinDesktopParsingName, StringComparison.OrdinalIgnoreCase);
	}




	/// <inheritdoc />
	public void Watch(bool enabled)
	{
		watcher.Watch(enabled);
	}




	/// <inheritdoc />
	public bool IsEmpty()
	{
		SHQUERYRBINFO info = default;
		info.cbSize = Marshal.SizeOf<SHQUERYRBINFO>();

		// 集計できないときは、空でないものとして扱う。空にする操作を押せるままにしておく方が、実際には中身があるのに押せなくなるより害が小さい。
		return SHQueryRecycleBin(null, ref info) == 0 && info.i64NumItems == 0;
	}




	/// <inheritdoc />
	public IReadOnlyList<RecycleBinEntry> GetEntries()
	{
		var entries = new List<RecycleBinEntry>();

		var bin = CreateItem(RecycleBinParsingName);
		if (bin is null)
		{
			return entries;
		}

		try
		{
			if (bin.BindToHandler(IntPtr.Zero, in BHID_EnumItems, in IID_IEnumShellItems, out var enumPointer) != 0)
			{
				return entries;
			}

			var enumerator = Wrap<IEnumShellItems>(enumPointer);
			if (enumerator is null)
			{
				return entries;
			}

			try
			{
				// 列挙子は 1 件ずつ取り出す。取り出せた件数が要求に満たなくなった時点が末尾。
				while (enumerator.Next(1, out var itemPointer, out var fetched) == 0 && fetched == 1 && itemPointer != IntPtr.Zero)
				{
					if (ReadEntry(itemPointer) is RecycleBinEntry entry)
					{
						entries.Add(entry);
					}
				}
			}
			finally
			{
				Release(enumerator);
			}
		}
		finally
		{
			Release(bin);
		}

		return entries;
	}




	/// <inheritdoc />
	public bool Restore(IReadOnlyList<RecycleBinEntry> entries)
	{
		return InvokeVerb(entries, VerbUndelete);
	}




	/// <inheritdoc />
	public bool DeletePermanently(IReadOnlyList<RecycleBinEntry> entries)
	{
		return InvokeVerb(entries, VerbDelete);
	}




	/// <inheritdoc />
	public bool Empty()
	{
		// 空にすると元へ戻せないため、可否の確認はシェルに出させる。その窓を自分のウィンドウへ結び付ける。
		return SHEmptyRecycleBin(App.WindowHandle, null, 0) == 0;
	}




	/// <summary>
	/// 列挙で受け取った項目のポインタから、一覧に並べる 1 件分を読み取る。読み取りに使うポインタはこのメソッドが引き取り、必ず解放する。
	/// </summary>
	/// <param name="itemPointer">列挙が返した項目のポインタ。</param>
	/// <returns>読み取った項目。必要な値を引けなかったときは null。</returns>
	private static RecycleBinEntry? ReadEntry(IntPtr itemPointer)
	{
		// 列挙が返すのは表示名と属性だけを備えたインターフェースのため、「元の場所」「削除日時」を引ける方へ問い合わせ直す。
		if (Marshal.QueryInterface(itemPointer, in IID_IShellItem2, out var item2Pointer) != 0)
		{
			Marshal.Release(itemPointer);
			return null;
		}

		Marshal.Release(itemPointer);

		var item = Wrap<IShellItem2>(item2Pointer);
		if (item is null)
		{
			return null;
		}

		try
		{
			// 名前は捨てられる前のもので、ごみ箱の中の控えのファイル名とは異なる。控えの名前ではなく、こちらを一覧へ掲げる。
			var name = GetString(item, in PKEY_ItemNameDisplay) ?? GetDisplayName(item, SIGDN_NORMALDISPLAY);
			if (name is null)
			{
				return null;
			}

			// 元へ戻す・完全に削除するはシェルの名前空間の中でしか指定できない。指し直すための鍵として解析名を控える。
			var parsingName = GetDisplayName(item, SIGDN_DESKTOPABSOLUTEPARSING);
			if (parsingName is null)
			{
				return null;
			}

			// アイコンと縮小画像はごみ箱の中の控えの実体から引く。控えの在り処を引けない項目ではアイコンを引く手掛かりが無いため、名前をそのまま渡して拡張子だけを頼りにする。
			var fullPath = GetDisplayName(item, SIGDN_FILESYSPATH) ?? name;

			var isDirectory = item.GetAttributes(SFGAO_FOLDER, out var attributes) == 0 && (attributes & SFGAO_FOLDER) != 0;
			var size = item.GetUInt64(in PKEY_Size, out var bytes) == 0 ? (long)bytes : 0L;
			var originalLocation = GetString(item, in PKEY_DisplacedFrom) ?? string.Empty;
			var deletedAt = GetFileTime(item, in PKEY_DisplacedDate);

			return new RecycleBinEntry(name, fullPath, isDirectory, isDirectory ? 0L : size, originalLocation, deletedAt, parsingName);
		}
		finally
		{
			Release(item);
		}
	}




	/// <summary>
	/// 指定の項目をひとまとまりとして、ショートカットメニューの動詞を実行する。まとめて呼ぶことで、進捗の表示も確認の問いも一度で済み、複数の項目への操作が OS の側でも一つのまとまりとして扱われる。
	/// </summary>
	/// <param name="entries">操作の対象とする項目。</param>
	/// <param name="verb">実行する動詞。</param>
	/// <returns>実行できたら true。対象を指し直せなかった場合と、OS の確認を利用者が取り消した場合は false。</returns>
	private static bool InvokeVerb(IReadOnlyList<RecycleBinEntry> entries, string verb)
	{
		if (entries.Count == 0)
		{
			return false;
		}

		var idLists = new List<IntPtr>(entries.Count);
		try
		{
			foreach (var entry in entries)
			{
				if (TryGetIdList(entry.ParsingName) is IntPtr idList && idList != IntPtr.Zero)
				{
					idLists.Add(idList);
				}
			}

			// 一つも指し直せなければ働きかける相手がいない。既に別の経路で消えた項目を掴んでいた場合がこれに当たる。
			if (idLists.Count == 0)
			{
				return false;
			}

			if (SHCreateShellItemArrayFromIDLists((uint)idLists.Count, idLists.ToArray(), out var arrayPointer) != 0)
			{
				return false;
			}

			var array = Wrap<IShellItemArray>(arrayPointer);
			if (array is null)
			{
				return false;
			}

			try
			{
				if (array.BindToHandler(IntPtr.Zero, in BHID_SFUIObject, in IID_IContextMenu, out var menuPointer) != 0)
				{
					return false;
				}

				var menu = Wrap<IContextMenu>(menuPointer);
				if (menu is null)
				{
					return false;
				}

				try
				{
					return Invoke(menu, verb);
				}
				finally
				{
					Release(menu);
				}
			}
			finally
			{
				Release(array);
			}
		}
		finally
		{
			foreach (var idList in idLists)
			{
				Marshal.FreeCoTaskMem(idList);
			}
		}
	}




	/// <summary>
	/// ショートカットメニューの動詞を実行する。動詞で呼ぶ場合も、メニューを一度組み立てないと命令が確定しないため、表に出さないメニューを作って組み立てさせてから呼ぶ。
	/// </summary>
	/// <param name="menu">対象のショートカットメニュー。</param>
	/// <param name="verb">実行する動詞。</param>
	/// <returns>実行できたら true。</returns>
	private static bool Invoke(IContextMenu menu, string verb)
	{
		var hmenu = CreatePopupMenu();
		if (hmenu == IntPtr.Zero)
		{
			return false;
		}

		var verbPointer = IntPtr.Zero;
		try
		{
			if (menu.QueryContextMenu(hmenu, 0, ContextMenuFirstCommandId, ContextMenuLastCommandId, CMF_NORMAL) < 0)
			{
				return false;
			}

			// 動詞は番号ではなく名前で指すため ANSI 文字列へのポインタで渡す。この形式は Unicode 版が用意されていない。
			verbPointer = Marshal.StringToHGlobalAnsi(verb);

			var command = new CMINVOKECOMMANDINFO
			{
				cbSize = (uint)Marshal.SizeOf<CMINVOKECOMMANDINFO>(),

				// 使用中のファイルや権限など、シェルが操作を断る事情は種類が多く、こちらで一つずつ説明を組むより OS の言葉で示させる方が確かなため、確認とエラーの表示はシェルに任せる。その窓を自分のウィンドウへ結び付ける。
				hwnd = App.WindowHandle,
				lpVerb = verbPointer,
				nShow = 1,
			};

			return menu.InvokeCommand(in command) == 0;
		}
		finally
		{
			if (verbPointer != IntPtr.Zero)
			{
				Marshal.FreeHGlobal(verbPointer);
			}

			DestroyMenu(hmenu);
		}
	}




	/// <summary>
	/// 解析名から、その項目を指す識別子リスト(PIDL)を取り出す。取り出した識別子リストは呼び出し側が持ち主となるため、使い終えたら CoTaskMemFree で解放する。
	/// </summary>
	/// <param name="parsingName">項目の解析名。</param>
	/// <returns>識別子リスト。指し直せなければ null。</returns>
	internal static IntPtr? TryGetIdList(string parsingName)
	{
		if (SHCreateItemFromParsingName(parsingName, IntPtr.Zero, in IID_IShellItem, out var pointer) != 0 || pointer == IntPtr.Zero)
		{
			return null;
		}

		try
		{
			return SHGetIDListFromObject(pointer, out var idList) == 0 ? idList : null;
		}
		finally
		{
			Marshal.Release(pointer);
		}
	}




	/// <summary>
	/// ごみ箱の表示名をシェルへ問い合わせる。問い合わせられなければ空文字を返し、呼び出し側の文言の組み立てに任せる。
	/// </summary>
	/// <returns>ごみ箱の表示名。</returns>
	private static string QueryDisplayName()
	{
		var bin = CreateItem(RecycleBinParsingName);
		if (bin is null)
		{
			return string.Empty;
		}

		try
		{
			return GetDisplayName(bin, SIGDN_NORMALDISPLAY) ?? string.Empty;
		}
		finally
		{
			Release(bin);
		}
	}




	/// <summary>
	/// 解析名からシェル項目を作って包んで返す。
	/// </summary>
	/// <param name="parsingName">項目のパス、または名前空間での解析名。</param>
	/// <returns>包んだ項目。作れなければ null。</returns>
	private static IShellItem? CreateItem(string parsingName)
	{
		if (SHCreateItemFromParsingName(parsingName, IntPtr.Zero, in IID_IShellItem, out var pointer) != 0)
		{
			return null;
		}

		return Wrap<IShellItem>(pointer);
	}




	/// <summary>
	/// 項目の表示名を、指定の形式で取り出す。返る文字列はシェルが確保したものであるため、写し取ったうえで解放する。
	/// </summary>
	/// <param name="item">対象の項目。</param>
	/// <param name="kind">取り出す名前の形式(SIGDN_*)。</param>
	/// <returns>表示名。引けなければ null。</returns>
	private static string? GetDisplayName(IShellItem item, uint kind)
	{
		return item.GetDisplayName(kind, out var pointer) == 0 ? TakeString(pointer) : null;
	}




	/// <summary>
	/// 項目の表示名を、指定の形式で取り出す。
	/// </summary>
	/// <param name="item">対象の項目。</param>
	/// <param name="kind">取り出す名前の形式(SIGDN_*)。</param>
	/// <returns>表示名。引けなければ null。</returns>
	private static string? GetDisplayName(IShellItem2 item, uint kind)
	{
		return item.GetDisplayName(kind, out var pointer) == 0 ? TakeString(pointer) : null;
	}




	/// <summary>
	/// 項目の文字列の値を取り出す。
	/// </summary>
	/// <param name="item">対象の項目。</param>
	/// <param name="key">取り出す値の識別子。</param>
	/// <returns>値。引けなければ null。</returns>
	private static string? GetString(IShellItem2 item, in PROPERTYKEY key)
	{
		return item.GetString(in key, out var pointer) == 0 ? TakeString(pointer) : null;
	}




	/// <summary>
	/// 項目の日時の値を、ローカル時刻として取り出す。
	/// </summary>
	/// <param name="item">対象の項目。</param>
	/// <param name="key">取り出す値の識別子。</param>
	/// <returns>日時。引けなければ <see cref="DateTime.MinValue"/>。</returns>
	private static DateTime GetFileTime(IShellItem2 item, in PROPERTYKEY key)
	{
		if (item.GetFileTime(in key, out var fileTime) != 0)
		{
			return DateTime.MinValue;
		}

		var ticks = ((long)fileTime.dwHighDateTime << 32) | fileTime.dwLowDateTime;
		try
		{
			return DateTime.FromFileTimeUtc(ticks).ToLocalTime();
		}
		catch (ArgumentOutOfRangeException)
		{
			return DateTime.MinValue;
		}
	}




	/// <summary>
	/// シェルが確保した文字列を写し取り、元の領域を解放する。
	/// </summary>
	/// <param name="pointer">文字列へのポインタ。</param>
	/// <returns>写し取った文字列。空のときは null。</returns>
	private static string? TakeString(IntPtr pointer)
	{
		if (pointer == IntPtr.Zero)
		{
			return null;
		}

		try
		{
			var text = Marshal.PtrToStringUni(pointer);
			return string.IsNullOrEmpty(text) ? null : text;
		}
		finally
		{
			Marshal.FreeCoTaskMem(pointer);
		}
	}




	/// <summary>
	/// 生の COM ポインタを、指定のインターフェースとして扱えるオブジェクトへ包む。包んだ側が自らの参照を持つため、渡されたポインタの参照はここで手放す。
	/// </summary>
	/// <typeparam name="T">包んだ結果として扱うインターフェース。</typeparam>
	/// <param name="pointer">包む対象のポインタ。</param>
	/// <returns>包んだオブジェクト。包めなければ null。</returns>
	private static T? Wrap<T>(IntPtr pointer) where T : class
	{
		if (pointer == IntPtr.Zero)
		{
			return null;
		}

		object wrapped;
		try
		{
			wrapped = comWrappers.GetOrCreateObjectForComInstance(pointer, CreateObjectFlags.None);
		}
		finally
		{
			Marshal.Release(pointer);
		}

		if (wrapped is T typed)
		{
			return typed;
		}

		Release(wrapped);
		return null;
	}




	/// <summary>
	/// 包んだ COM オブジェクトの参照を即座に手放す。source-gen COM の包みは ComWrappers 由来のため Marshal.ReleaseComObject が使えず、基底の <see cref="ComObject"/> を通して解放する。
	/// </summary>
	/// <param name="wrapped">解放するオブジェクト。</param>
	private static void Release(object? wrapped)
	{
		// ComObject は sealed でインターフェースからの直接キャストをコンパイラが許さないため、object を挟んで実行時キャストにする。
		if ((object?)wrapped is ComObject com)
		{
			com.FinalRelease();
		}
	}
}
