// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Romly

using System.Runtime.InteropServices.WindowsRuntime;
using System.Text;
using Gitplorer.Core.Models;
using Gitplorer_App.Interop;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.Storage.Streams;
using static Gitplorer_App.Interop.ShellAssocNativeMethods;
using static Gitplorer_App.Interop.ShellIconNativeMethods;

namespace Gitplorer_App.Services;

/// <summary>
/// ファイルを開く既定のアプリを解決し、その表示名とアイコンを貯める。シェルへの問い合わせは 1 件ごとに時間がかかるため、拡張子を鍵に関連付けを、アイコンの在り処を鍵にビットマップを貯め、同じアプリへ行き着く項目で使い回す。解決そのものは背景スレッドへ逃がすが、ビットマップの組み立てと貯蔵は UI スレッドで行うため、このクラスは UI スレッドからのみ触れる。
/// </summary>
public sealed class DefaultAppCache
{
	/// <summary>
	/// アイコンの在り処がファイル自身を指すことを表す値。実行ファイルのように、開く相手がファイルそのものである種類で返る。
	/// </summary>
	private const string SelfIconReference = "%1";

	/// <summary>
	/// 関連付けの無い拡張子に対し、シェルが既定のハンドラーとして返す「アプリの選択」の実行ファイル名。これを指す関連付けは、開く相手が決まっていないものとして扱う。
	/// </summary>
	private const string OpenWithExecutable = "OpenWith.exe";

	/// <summary>
	/// シェルへ渡す文字列の受け皿の長さ。パスと資源の指定を収めるに足る長さを取る。
	/// </summary>
	private const int BufferLength = 1024;

	private readonly FileIconCache icons;

	/// <summary>
	/// 拡張子ごとの関連付け。解決中のものも完了済みのものも同じタスクとして貯め、同じ拡張子の項目が続けて現れても問い合わせを重ねない。
	/// </summary>
	private readonly Dictionary<string, Task<Association>> associations = new(StringComparer.OrdinalIgnoreCase);

	/// <summary>
	/// アイコンの在り処ごとのビットマップ。複数の拡張子が同じアプリへ行き着くため、拡張子ではなく在り処を鍵にする。
	/// </summary>
	private readonly Dictionary<string, Task<ImageSource?>> appIcons = new(StringComparer.OrdinalIgnoreCase);

	public DefaultAppCache(FileIconCache icons)
	{
		this.icons = icons;
	}




	/// <summary>
	/// 項目を開く既定のアプリを取り出す。UI スレッドから呼ぶ。
	/// </summary>
	/// <param name="entry">開く対象の項目。</param>
	/// <returns>既定のアプリ。フォルダーや、開く相手の決まっていない項目では null。</returns>
	public Task<DefaultApp?> GetAsync(FileSystemEntry entry)
	{
		// フォルダーを開くのは自アプリの中での移動であり、開く相手のアプリを持たない。
		return entry.IsDirectory ? Task.FromResult<DefaultApp?>(null) : GetAsync(entry.FullPath);
	}




	/// <summary>
	/// 指定パスのファイルを開く既定のアプリを取り出す。ファイル一覧の項目を持たない呼び出し側のための口。UI スレッドから呼ぶ。
	/// </summary>
	/// <param name="fullPath">開く対象のファイルのフルパス。実在するファイルを指すこと。</param>
	/// <returns>既定のアプリ。開く相手の決まっていないファイルでは null。</returns>
	public async Task<DefaultApp?> GetAsync(string fullPath)
	{
		// 拡張子を持たないファイルには関連付けが無い。
		var extension = Path.GetExtension(fullPath);
		if (extension.Length == 0)
		{
			return null;
		}

		var association = await ResolveAssociationAsync(extension);
		if (association.DisplayName is null && association.IconReference is null)
		{
			return null;
		}

		// 開く相手がファイル自身である種類では、一覧に掲げているのと同じ、そのファイルのアイコンを使う。
		var icon = association.IconReference switch
		{
			null => null,
			SelfIconReference => await icons.GetForFileAsync(fullPath),
			var reference => await ResolveIconAsync(reference),
		};

		return new DefaultApp(association.DisplayName, icon);
	}




	/// <summary>
	/// アイコンの在り処からアプリのアイコンを取り出す。「アプリで開く」に掲げる外部アプリのように、開く相手が拡張子の関連付けではなく初めから定まっているアプリのために用いる。同じ在り処のものは貯めて使い回す。UI スレッドから呼ぶ。
	/// </summary>
	/// <param name="iconReference">アイコンの在り処。実行ファイルのパス、または「パス,番号」の形。</param>
	/// <returns>アプリのアイコン。引けなければ null。</returns>
	public Task<ImageSource?> GetAppIconAsync(string iconReference)
	{
		return ResolveIconAsync(iconReference);
	}




	/// <summary>
	/// 拡張子の関連付けを解決する。シェルへの問い合わせはレジストリを辿るため、背景スレッドで行う。
	/// </summary>
	/// <param name="extension">解決する拡張子。</param>
	/// <returns>関連付け。</returns>
	private Task<Association> ResolveAssociationAsync(string extension)
	{
		if (associations.TryGetValue(extension, out var running))
		{
			return running;
		}

		var task = Task.Run(() => QueryAssociation(extension));
		associations[extension] = task;
		return task;
	}




	/// <summary>
	/// 拡張子を開く既定のアプリの表示名とアイコンの在り処を、シェルへ問い合わせる。背景スレッドから呼ぶ。
	/// </summary>
	/// <param name="extension">問い合わせる拡張子。</param>
	/// <returns>関連付け。引けなかった項目は null になる。</returns>
	private static Association QueryAssociation(string extension)
	{
		var name = QueryString(extension, ASSOCSTR_FRIENDLYAPPNAME);
		var reference = QueryString(extension, ASSOCSTR_APPICONREFERENCE);

		// 関連付けの無い拡張子では、シェルは開く相手として「アプリの選択」を返す。開く相手が決まっていないものとして扱い、名前もアイコンも掲げない。
		if (reference is not null && !IsPackagedResource(reference) && Path.GetFileName(ParseIconReference(reference).Path).Equals(OpenWithExecutable, StringComparison.OrdinalIgnoreCase))
		{
			return new Association(null, null);
		}

		return new Association(name, reference);
	}




	/// <summary>
	/// 関連付けの情報を文字列としてシェルへ問い合わせる。背景スレッドから呼ぶ。
	/// </summary>
	/// <param name="extension">問い合わせる拡張子。</param>
	/// <param name="id">引きたい情報の種類。</param>
	/// <returns>引いた文字列。引けなければ null。</returns>
	private static string? QueryString(string extension, uint id)
	{
		var length = (uint)BufferLength;
		var buffer = new StringBuilder(BufferLength);
		return AssocQueryString(0, id, extension, null, buffer, ref length) == 0 ? buffer.ToString() : null;
	}




	/// <summary>
	/// アイコンの在り処からビットマップを組み上げる。UI スレッドから呼ぶ。
	/// </summary>
	/// <param name="reference">アイコンの在り処。</param>
	/// <returns>アプリのアイコン。引けなければ null。</returns>
	private Task<ImageSource?> ResolveIconAsync(string reference)
	{
		if (appIcons.TryGetValue(reference, out var running))
		{
			return running;
		}

		var task = LoadIconAsync(reference);
		appIcons[reference] = task;
		return task;
	}




	/// <summary>
	/// アイコンの在り処を辿ってビットマップを組み上げる。MSIX で配られるアプリのアイコンは画像ファイルとして、それ以外は実行ファイルの抱えるアイコンとして取り出す。読み出しは背景スレッドへ逃がし、組み立てだけを UI スレッドで行うため、UI スレッドから呼ぶ。
	/// </summary>
	/// <param name="reference">アイコンの在り処。</param>
	/// <returns>アプリのアイコン。引けなければ null。</returns>
	private static async Task<ImageSource?> LoadIconAsync(string reference)
	{
		try
		{
			if (IsPackagedResource(reference))
			{
				var bytes = await Task.Run(() => ReadPackagedIcon(reference));
				if (bytes is null)
				{
					return null;
				}

				using var stream = new InMemoryRandomAccessStream();
				await stream.WriteAsync(bytes.AsBuffer());
				stream.Seek(0);

				var image = new BitmapImage();
				await image.SetSourceAsync(stream);
				return image;
			}

			var pixels = await Task.Run(() => ExtractIcon(reference));
			return pixels is null ? null : IconBitmapFactory.Create(pixels);
		}
		catch (Exception)
		{
			// アイコンが引けないのは表示の欠落にすぎず、メニューそのものは成り立つ。呼び出し元は null を受けてアイコンを掲げないまま表示を続ける。
			return null;
		}
	}




	/// <summary>
	/// アイコンの在り処が、MSIX で配られるアプリの資源を指しているかどうかを調べる。
	/// </summary>
	/// <param name="reference">調べる在り処。</param>
	/// <returns>資源を指しているなら true。</returns>
	private static bool IsPackagedResource(string reference)
	{
		return reference.StartsWith('@');
	}




	/// <summary>
	/// MSIX で配られるアプリのアイコンを、資源の指定から実体の画像ファイルへ解決して読み出す。背景スレッドから呼ぶ。
	/// </summary>
	/// <param name="reference">資源を指す在り処。</param>
	/// <returns>画像ファイルの中身。解決できなければ null。</returns>
	private static byte[]? ReadPackagedIcon(string reference)
	{
		var buffer = new StringBuilder(BufferLength);
		if (SHLoadIndirectString(reference, buffer, BufferLength, IntPtr.Zero) != 0)
		{
			return null;
		}

		var path = buffer.ToString();
		return path.Length == 0 ? null : File.ReadAllBytes(path);
	}




	/// <summary>
	/// 実行ファイル等が抱えるアイコンを、画面の拡大率に見合う小アイコンの寸法で取り出す。MSIX アプリのアプリ実行エイリアスのように、ファイル自身がアイコン資源を抱えていない相手からは資源を引けないため、その場合はエイリアスの指し先の実行ファイルから取り出す。背景スレッドから呼ぶ。
	/// </summary>
	/// <param name="reference">「パス,番号」の形の在り処。</param>
	/// <returns>アイコンの画素。取り出せなければ null。</returns>
	private static FileIconPixels? ExtractIcon(string reference)
	{
		var (path, index) = ParseIconReference(reference);
		if (path.Length == 0)
		{
			return null;
		}

		// nIconSize は下位 16 ビットが大アイコン、上位 16 ビットが小アイコンの寸法を表す。小アイコンだけを求めるため、大アイコンの寸法は 0 のままにする。
		var size = (uint)GetSystemMetrics(SM_CXSMICON) << 16;
		if (SHDefExtractIcon(path, index, 0, IntPtr.Zero, out var icon, size) != 0 || icon == IntPtr.Zero)
		{
			return ExtractAppExecutionAliasIcon(path, size);
		}

		try
		{
			return IconPixelReader.Read(icon);
		}
		finally
		{
			DestroyIcon(icon);
		}
	}




	/// <summary>
	/// アプリ実行エイリアスの指し先の実行ファイルから、アイコンを取り出す。エイリアス自身は実体 0 バイトでアイコン資源を抱えないため、リパースポイントに記された指し先を読み解いて、そちらの実行ファイルから引く。背景スレッドから呼ぶ。
	/// </summary>
	/// <param name="path">エイリアスと思われるファイルのフルパス。</param>
	/// <param name="size">取り出すアイコンの寸法。SHDefExtractIcon の nIconSize と同じ形。</param>
	/// <returns>アイコンの画素。アプリ実行エイリアスでない、または取り出せなければ null。</returns>
	private static FileIconPixels? ExtractAppExecutionAliasIcon(string path, uint size)
	{
		if (AppExecutionAlias.ResolveTarget(path) is not string target)
		{
			return null;
		}

		if (SHDefExtractIcon(target, 0, 0, IntPtr.Zero, out var icon, size) != 0 || icon == IntPtr.Zero)
		{
			return null;
		}

		try
		{
			return IconPixelReader.Read(icon);
		}
		finally
		{
			DestroyIcon(icon);
		}
	}




	/// <summary>
	/// 「パス,番号」の形のアイコンの在り処を、パスと番号に分ける。番号は省かれることがあり、その場合は先頭のアイコンを指す 0 とする。パスは引用符で囲まれていることがあり、環境変数を含むこともあるため、いずれも解いて返す。
	/// </summary>
	/// <param name="reference">分ける在り処。</param>
	/// <returns>パスとアイコンの番号。</returns>
	private static (string Path, int Index) ParseIconReference(string reference)
	{
		var text = reference.Trim();
		var path = text;
		var index = 0;

		if (text.StartsWith('"'))
		{
			var closing = text.IndexOf('"', 1);
			if (closing > 0)
			{
				path = text[1..closing];
				var rest = text[(closing + 1)..].TrimStart();
				if (rest.StartsWith(',') && int.TryParse(rest[1..], out var quoted))
				{
					index = quoted;
				}
			}
		}
		else
		{
			// パスそのものがカンマを含むことがあるため、末尾のカンマの後ろが数値であるときに限って番号として切り離す。
			var comma = text.LastIndexOf(',');
			if (comma >= 0 && int.TryParse(text[(comma + 1)..], out var trailing))
			{
				path = text[..comma];
				index = trailing;
			}
		}

		return (Environment.ExpandEnvironmentVariables(path.Trim()), index);
	}




	/// <summary>
	/// 拡張子に紐付いた、それを開く既定のアプリの情報。
	/// </summary>
	/// <param name="DisplayName">アプリの表示名。引けなければ null。</param>
	/// <param name="IconReference">アプリのアイコンの在り処。引けなければ null。</param>
	private sealed record Association(string? DisplayName, string? IconReference);
}
