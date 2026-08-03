// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Romly

using Gitplorer.Core.Services;
using Gitplorer_App.Interop;
using static Gitplorer_App.Interop.ShellFileOperationNativeMethods;

namespace Gitplorer_App.Services;

/// <summary>
/// 削除を Windows のシェルへ委ねる <see cref="IRecycleBin"/> の実装。SHFileOperation に FOF_ALLOWUNDO を添えることで、消した項目をごみ箱から元へ戻せるようにする。
/// </summary>
public sealed class ShellRecycleBin : IRecycleBin
{
	/// <inheritdoc />
	public bool Send(IReadOnlyList<string> paths)
	{
		var operation = new SHFILEOPSTRUCT
		{
			// 使用中のファイルなど、シェルが操作を断る事情は種類が多く、こちらで一つずつ説明を組むより OS の言葉で示させる方が確かなため、エラーの表示はシェルに任せる。その窓を自分のウィンドウへ結び付ける。
			hwnd = App.WindowHandle,
			wFunc = FO_DELETE,

			// 対象は各パスをヌル文字で区切り、全体をヌル文字2つで閉じる約束。文字列の marshaling が終端のヌル文字を1つ足すため、こちらで添えるのは1つでよい。
			pFrom = string.Join('\0', paths) + '\0',
			fFlags = (ushort)(FOF_ALLOWUNDO | FOF_NOCONFIRMATION | FOF_WANTNUKEWARNING),
		};

		// 完全削除の確認を利用者が取り消したときも戻り値は成功になるため、中断の有無と併せて成否を判じる。
		return SHFileOperation(ref operation) == 0 && !operation.fAnyOperationsAborted;
	}
}
