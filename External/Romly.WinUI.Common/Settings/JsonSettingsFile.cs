using System;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;

namespace Romly.WinUI.Common.Settings;

/// <summary>
/// 設定オブジェクトを JSON ファイルとして堅牢に読み書きする汎用配管。保存場所(パス)は呼び出し側が決め、ここは中身の型 T に依存しない。
/// </summary>
/// <remarks>
/// 書き込みは一時ファイルへ出してからディスクへ確定し、原子的に差し替える(旧版は .bak として残す)。読み込みでパースに失敗したファイルは上書き消去せず .bad へ退避してから既定値に落ちる。読み書きの失敗はいずれも例外を外へ出さず、起動・終了を妨げない。
/// キー名はこの配管では命名ポリシーを当てず、各設定型の [JsonPropertyName] 属性に従う。既存の設定ファイルとの互換を保つため。
/// <see cref="JsonTypeInfo{T}"/> を受け取るオーバーロードはリフレクションを使わず source-gen の生成メタデータ経由で読み書きし、トリム配布(PublishTrimmed)でも設定型のメンバが削られない。このとき整形・null 省略・命名などのシリアライズ挙動は、渡された typeInfo を生成した JsonSerializerContext のオプションに従う。typeInfo を受け取らないオーバーロードはリフレクションで読み書きし、インデント整形・null プロパティ省略のこのクラス固有のオプションに従う。
/// </remarks>
public static class JsonSettingsFile
{
	private static readonly JsonSerializerOptions Options = new()
	{
		WriteIndented = true,
		DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
	};




	/// <summary>
	/// 指定パスから設定を読み込む。
	/// </summary>
	/// <typeparam name="T">読み込む設定オブジェクトの型。引数なしで生成できること。</typeparam>
	/// <param name="path">設定ファイルのパス。</param>
	/// <returns>読み込んだ設定。ファイルが無ければ既定値、パース不能なら .bad へ退避して既定値、その他の失敗でも既定値を返す。</returns>
	public static T Load<T>(string path) where T : new()
	{
		return LoadCore<T>(path, json => JsonSerializer.Deserialize<T>(json, Options));
	}




	/// <summary>
	/// 指定パスから設定を読み込む。シリアライズは渡された typeInfo の source-gen メタデータ経由で行い、トリム配布でも設定型のメンバが削られない。
	/// </summary>
	/// <typeparam name="T">読み込む設定オブジェクトの型。引数なしで生成できること。</typeparam>
	/// <param name="path">設定ファイルのパス。</param>
	/// <param name="typeInfo">T の source-gen メタデータ。JsonSerializerContext の生成プロパティを渡す。</param>
	/// <returns>読み込んだ設定。ファイルが無ければ既定値、パース不能なら .bad へ退避して既定値、その他の失敗でも既定値を返す。</returns>
	public static T Load<T>(string path, JsonTypeInfo<T> typeInfo) where T : new()
	{
		return LoadCore<T>(path, json => JsonSerializer.Deserialize(json, typeInfo));
	}




	/// <summary>
	/// 読み込みの共通処理。ファイルの存在確認・読み取り・失敗時の既定値フォールバックを担い、JSON 文字列から設定への変換だけを deserialize に委ねる。
	/// </summary>
	/// <typeparam name="T">読み込む設定オブジェクトの型。引数なしで生成できること。</typeparam>
	/// <param name="path">設定ファイルのパス。</param>
	/// <param name="deserialize">JSON 文字列を設定オブジェクトへ変換する処理。</param>
	/// <returns>読み込んだ設定。ファイルが無ければ既定値、パース不能なら .bad へ退避して既定値、その他の失敗でも既定値を返す。</returns>
	private static T LoadCore<T>(string path, Func<string, T?> deserialize) where T : new()
	{
		try
		{
			if (!File.Exists(path))
			{
				return new T();
			}

			string json = File.ReadAllText(path);
			T? value = deserialize(json);
			return value ?? new T();
		}
		catch (JsonException)
		{
			TrySidelineCorrupt(path);
			return new T();
		}
		catch
		{
			return new T();
		}
	}




	/// <summary>
	/// 指定パスへ設定を保存する。保存先フォルダが無ければ作り、一時ファイルへ書いてディスクへ確定してから原子的に差し替える。
	/// </summary>
	/// <typeparam name="T">保存する設定オブジェクトの型。</typeparam>
	/// <param name="value">保存する設定オブジェクト。</param>
	/// <param name="path">保存先のパス。</param>
	public static void Save<T>(T value, string path)
	{
		SaveCore(path, () => JsonSerializer.SerializeToUtf8Bytes(value, Options));
	}




	/// <summary>
	/// 指定パスへ設定を保存する。保存先フォルダが無ければ作り、一時ファイルへ書いてディスクへ確定してから原子的に差し替える。シリアライズは渡された typeInfo の source-gen メタデータ経由で行い、トリム配布でも設定型のメンバが削られない。
	/// </summary>
	/// <typeparam name="T">保存する設定オブジェクトの型。</typeparam>
	/// <param name="value">保存する設定オブジェクト。</param>
	/// <param name="path">保存先のパス。</param>
	/// <param name="typeInfo">T の source-gen メタデータ。JsonSerializerContext の生成プロパティを渡す。</param>
	public static void Save<T>(T value, string path, JsonTypeInfo<T> typeInfo)
	{
		SaveCore(path, () => JsonSerializer.SerializeToUtf8Bytes(value, typeInfo));
	}




	/// <summary>
	/// 保存の共通処理。保存先フォルダの作成・一時ファイル経由の原子的な差し替え・失敗の握り潰しを担い、設定からバイト列への変換だけを serialize に委ねる。
	/// </summary>
	/// <param name="path">保存先のパス。</param>
	/// <param name="serialize">設定オブジェクトを UTF-8 のバイト列へ変換する処理。</param>
	private static void SaveCore(string path, Func<byte[]> serialize)
	{
		try
		{
			string? dir = Path.GetDirectoryName(path);
			if (!string.IsNullOrEmpty(dir))
			{
				Directory.CreateDirectory(dir);
			}

			string temp = path + ".tmp";

			// いずれのオーバーロードも SerializeToUtf8Bytes で直列化するため BOM 無しの UTF-8 になる。一時ファイルへ書き、Flush(true) でディスクへ確定させてから差し替える。
			byte[] bytes = serialize();
			using (var fs = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None))
			{
				fs.Write(bytes, 0, bytes.Length);
				fs.Flush(true);
			}

			if (File.Exists(path))
			{
				File.Replace(temp, path, path + ".bak");
			}
			else
			{
				File.Move(temp, path);
			}
		}
		catch
		{
		}
	}




	/// <summary>
	/// パースに失敗したファイルを .bad へ改名して退避する。既存の .bad があれば消してから上書きする。退避自体の失敗は無視する。
	/// </summary>
	private static void TrySidelineCorrupt(string path)
	{
		try
		{
			string bad = path + ".bad";
			if (File.Exists(bad))
			{
				File.Delete(bad);
			}

			File.Move(path, bad);
		}
		catch
		{
		}
	}
}
