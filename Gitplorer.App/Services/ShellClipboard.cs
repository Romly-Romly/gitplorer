// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Romly

using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using Gitplorer.Core.Services;
using Gitplorer_App.Interop;
using static Gitplorer_App.Interop.ShellClipboardNativeMethods;
using static Gitplorer_App.Interop.ShellFileOperationNativeMethods;

namespace Gitplorer_App.Services;

/// <summary>
/// ファイルのコピー・切り取り・貼り付けを Windows のシェルへ委ねる <see cref="IClipboardService"/> の実装。クリップボードには CF_HDROP でパスの一覧を、「Preferred DropEffect」でコピーか切り取りかを載せることで、エクスプローラーとの相互のやり取りを成り立たせる。貼り付けや、クリップボードを介さない移動・複製(ドラッグアンドドロップの受け入れ)の実体は SHFileOperation に委ね、進捗の表示と衝突時の確認をシェルへ任せる。
/// </summary>
public sealed class ShellClipboard : IClipboardService
{
	/// <summary>「Preferred DropEffect」のクリップボード形式名。この名前は毎回同じ形式番号へ登録される。</summary>
	private const string PreferredDropEffectFormatName = "Preferred DropEffect";

	/// <inheritdoc />
	public bool ContainsFiles => IsClipboardFormatAvailable(CF_HDROP);

	/// <inheritdoc />
	public event EventHandler? ContentChanged;

	public ShellClipboard()
	{
		// 他アプリを含むクリップボードの書き換えを購読し、切り取り中の項目の淡色表示を合わせ直す契機として伝える。
		Windows.ApplicationModel.DataTransfer.Clipboard.ContentChanged += OnSystemClipboardChanged;
	}




	/// <summary>
	/// OS のクリップボードの中身が入れ替わったとき、<see cref="ContentChanged"/> として伝える。
	/// </summary>
	private void OnSystemClipboardChanged(object? sender, object e)
	{
		ContentChanged?.Invoke(this, EventArgs.Empty);
	}




	/// <inheritdoc />
	public IReadOnlyList<string> GetCutFiles()
	{
		if (!ReadClipboard(out var paths, out var cut) || !cut)
		{
			return [];
		}

		return paths;
	}



	/// <inheritdoc />
	public void SetFiles(IReadOnlyList<string> paths, bool cut)
	{
		if (paths.Count == 0)
		{
			return;
		}

		if (!OpenClipboard(App.WindowHandle))
		{
			return;
		}

		try
		{
			EmptyClipboard();
			PutFileList(paths);
			PutDropEffect(cut ? DROPEFFECT_MOVE : DROPEFFECT_COPY);
		}
		finally
		{
			CloseClipboard();
		}
	}



	/// <inheritdoc />
	public bool Paste(string destinationFolder)
	{
		if (!ReadClipboard(out var sources, out var cut) || sources.Count == 0)
		{
			return false;
		}

		var pasted = TransferInto(sources, destinationFolder, cut);

		// 切り取った項目を移動として貼り付けられたら、同じ内容を重ねて貼れないようクリップボードを空にする。エクスプローラーも切り取りの貼り付け後は同様にクリップボードを手放す。
		if (pasted && cut)
		{
			ClearClipboard();
		}

		return pasted;
	}




	/// <inheritdoc />
	public bool Duplicate(IReadOnlyList<string> paths)
	{
		if (paths.Count == 0)
		{
			return false;
		}

		// 複製は、項目が今あるフォルダーをそのまま宛先にして複製する。宛先とコピー元が同じフォルダーになるため、TransferInto が同名の衝突を捉えて自動で別名を付ける。
		var destination = Path.GetDirectoryName(TrimSeparators(paths[0]));
		if (string.IsNullOrEmpty(destination))
		{
			return false;
		}

		return TransferInto(paths, destination, move: false);
	}




	/// <inheritdoc />
	public bool TransferInto(IReadOnlyList<string> paths, string destinationFolder, bool move)
	{
		if (paths.Count == 0)
		{
			return false;
		}

		ushort flags = FOF_NOCONFIRMMKDIR;

		// 宛先がコピー元と同じフォルダーのときは、宛先に必ず同名の項目が既にあるため、上書きの確認をシェルに問わせず、自動で「 - コピー」などの別名を付けて複製する。別フォルダーへの操作ではこの旗を立てず、名前が衝突したら置換か別名かの確認をシェルに委ねる。移動では同じフォルダーへ移しても意味を成さないため、複製のときだけ対象にする。
		if (!move && SharesFolderWithDestination(paths, destinationFolder))
		{
			flags |= FOF_RENAMEONCOLLISION;
		}

		var operation = new SHFILEOPSTRUCT
		{
			hwnd = App.WindowHandle,
			wFunc = move ? FO_MOVE : FO_COPY,

			// 複数の対象はヌル文字区切りで並べ、末尾をヌル文字2つで閉じる。文字列の marshaling が終端のヌル文字を1つ足すため、こちらでは各パスをヌル文字で繋ぎ、末尾に1つだけ添える。
			pFrom = string.Join('\0', paths) + '\0',
			pTo = destinationFolder + '\0',
			fFlags = flags,
		};

		return SHFileOperation(ref operation) == 0 && !operation.fAnyOperationsAborted;
	}




	/// <summary>
	/// パスの一覧を CF_HDROP 形式でクリップボードへ載せる。クリップボードは開かれている前提で呼ぶ。
	/// </summary>
	/// <param name="paths">載せる項目のフルパスの一覧。</param>
	private static void PutFileList(IReadOnlyList<string> paths)
	{
		// パス列は各パスをヌル文字で区切り、末尾をヌル文字2つで閉じる約束。最後のパスの後にヌル文字を2つ足すことでこれを満たす。
		var list = string.Join('\0', paths) + "\0\0";
		var chars = list.ToCharArray();
		var totalBytes = DropFilesHeaderSize + (chars.Length * sizeof(char));

		var hMem = GlobalAlloc(GMEM_MOVEABLE, (UIntPtr)totalBytes);
		if (hMem == IntPtr.Zero)
		{
			return;
		}

		var block = GlobalLock(hMem);
		if (block == IntPtr.Zero)
		{
			GlobalFree(hMem);
			return;
		}

		try
		{
			// DROPFILES ヘッダ。pFiles にパス列の開始位置(=ヘッダ長)を、fWide にワイド文字である印(1)を書く。残りの座標と非クライアント判定は 0 でよい。
			Marshal.WriteInt32(block, 0, DropFilesHeaderSize);
			Marshal.WriteInt32(block, 4, 0);
			Marshal.WriteInt32(block, 8, 0);
			Marshal.WriteInt32(block, 12, 0);
			Marshal.WriteInt32(block, 16, 1);
			Marshal.Copy(chars, 0, block + DropFilesHeaderSize, chars.Length);
		}
		finally
		{
			GlobalUnlock(hMem);
		}

		// 載せられたらメモリの所有権はシステムへ移るため解放しない。載せられなかったときだけ後始末する。
		if (SetClipboardData(CF_HDROP, hMem) == IntPtr.Zero)
		{
			GlobalFree(hMem);
		}
	}




	/// <summary>
	/// コピーか切り取りかを表す値を「Preferred DropEffect」形式でクリップボードへ載せる。クリップボードは開かれている前提で呼ぶ。
	/// </summary>
	/// <param name="effect">載せる値。<see cref="DROPEFFECT_COPY"/> か <see cref="DROPEFFECT_MOVE"/>。</param>
	private static void PutDropEffect(uint effect)
	{
		var hMem = GlobalAlloc(GMEM_MOVEABLE, (UIntPtr)sizeof(uint));
		if (hMem == IntPtr.Zero)
		{
			return;
		}

		var block = GlobalLock(hMem);
		if (block == IntPtr.Zero)
		{
			GlobalFree(hMem);
			return;
		}

		try
		{
			Marshal.WriteInt32(block, 0, (int)effect);
		}
		finally
		{
			GlobalUnlock(hMem);
		}

		if (SetClipboardData(RegisterClipboardFormat(PreferredDropEffectFormatName), hMem) == IntPtr.Zero)
		{
			GlobalFree(hMem);
		}
	}




	/// <summary>
	/// クリップボードからファイルの一覧と、コピー・切り取りの別を読み取る。
	/// </summary>
	/// <param name="paths">読み取ったフルパスの一覧。</param>
	/// <param name="cut">切り取り(移動)として載っていれば true、コピーなら false。</param>
	/// <returns>ファイルの一覧を読み取れたら true。載っていない・開けない場合は false。</returns>
	private static bool ReadClipboard(out IReadOnlyList<string> paths, out bool cut)
	{
		paths = [];
		cut = false;

		if (!IsClipboardFormatAvailable(CF_HDROP) || !OpenClipboard(App.WindowHandle))
		{
			return false;
		}

		try
		{
			var hDrop = GetClipboardData(CF_HDROP);
			if (hDrop == IntPtr.Zero)
			{
				return false;
			}

			paths = ReadDropPaths(hDrop);
			cut = ReadDropEffectIsMove();
			return true;
		}
		finally
		{
			CloseClipboard();
		}
	}




	/// <summary>
	/// CF_HDROP のメモリから、収められたファイルのパスをすべて取り出す。
	/// </summary>
	/// <param name="hDrop">CF_HDROP のメモリ。</param>
	/// <returns>取り出したフルパスの一覧。</returns>
	private static IReadOnlyList<string> ReadDropPaths(IntPtr hDrop)
	{
		var count = DragQueryFile(hDrop, 0xFFFFFFFF, null, 0);
		var result = new List<string>((int)count);
		for (uint i = 0; i < count; i++)
		{
			// まず長さ(終端のヌル文字を除く)を問い、その分の器を用意してから書き込ませる。器には終端のヌル文字の分を1つ足す。
			var length = DragQueryFile(hDrop, i, null, 0);
			var buffer = new StringBuilder((int)length + 1);
			DragQueryFile(hDrop, i, buffer, length + 1);
			result.Add(buffer.ToString());
		}

		return result;
	}




	/// <summary>
	/// クリップボードの「Preferred DropEffect」を読み、切り取り(移動)を望まれているかを返す。クリップボードは開かれている前提で呼ぶ。この形式が無いときはコピー扱いとする。
	/// </summary>
	/// <returns>移動を望まれていれば true。</returns>
	private static bool ReadDropEffectIsMove()
	{
		var format = RegisterClipboardFormat(PreferredDropEffectFormatName);
		if (!IsClipboardFormatAvailable(format))
		{
			return false;
		}

		var hMem = GetClipboardData(format);
		if (hMem == IntPtr.Zero)
		{
			return false;
		}

		var block = GlobalLock(hMem);
		if (block == IntPtr.Zero)
		{
			return false;
		}

		try
		{
			var effect = (uint)Marshal.ReadInt32(block);
			return (effect & DROPEFFECT_MOVE) != 0;
		}
		finally
		{
			GlobalUnlock(hMem);
		}
	}




	/// <summary>
	/// 宛先のフォルダーが、複製・移動する項目のいずれかが今あるフォルダーと同じかどうかを返す。同じ場合、その項目を複製すると宛先に必ず同名の項目が既にある状態になる。パスの比較は末尾の区切り記号の有無と大文字小文字の違いを無視する。
	/// </summary>
	/// <param name="sources">複製・移動する項目のフルパスの一覧。</param>
	/// <param name="destinationFolder">宛先フォルダーのフルパス。</param>
	/// <returns>いずれかの項目が宛先と同じフォルダーにあれば true。</returns>
	private static bool SharesFolderWithDestination(IReadOnlyList<string> sources, string destinationFolder)
	{
		var destination = TrimSeparators(destinationFolder);
		foreach (var source in sources)
		{
			var parent = Path.GetDirectoryName(TrimSeparators(source));
			if (parent is not null && string.Equals(TrimSeparators(parent), destination, StringComparison.OrdinalIgnoreCase))
			{
				return true;
			}
		}

		return false;
	}




	/// <summary>
	/// パスの末尾のディレクトリ区切り記号を取り除く。区切り記号の有無だけが違うパスどうしを同じものとして比べられるようにするために用いる。
	/// </summary>
	/// <param name="path">対象のパス。</param>
	/// <returns>末尾の区切り記号を取り除いたパス。</returns>
	private static string TrimSeparators(string path)
	{
		return path.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
	}




	/// <summary>
	/// クリップボードを空にする。切り取りの貼り付け後、同じ内容を重ねて貼れないようにするために呼ぶ。
	/// </summary>
	private static void ClearClipboard()
	{
		if (!OpenClipboard(App.WindowHandle))
		{
			return;
		}

		try
		{
			EmptyClipboard();
		}
		finally
		{
			CloseClipboard();
		}
	}
}
