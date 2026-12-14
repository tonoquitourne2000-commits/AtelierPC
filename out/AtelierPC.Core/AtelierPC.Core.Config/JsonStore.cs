using System;
using System.IO;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace AtelierPC.Core.Config;

public static class JsonStore
{
	public sealed record LoadResult<T>(T Value, string? Error, bool Created);

	public static readonly JsonSerializerOptions Options = new JsonSerializerOptions
	{
		WriteIndented = true,
		PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
		PropertyNameCaseInsensitive = true,
		ReadCommentHandling = JsonCommentHandling.Skip,
		AllowTrailingCommas = true,
		Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
		Converters = { (JsonConverter)new JsonStringEnumConverter() }
	};

	public static LoadResult<T> Load<T>(string path, Func<T> createDefault) where T : class
	{
		if (!File.Exists(path))
		{
			return new LoadResult<T>(createDefault(), null, Created: true);
		}
		try
		{
			T val = JsonSerializer.Deserialize<T>(File.ReadAllText(path, Encoding.UTF8), Options);
			return (val == null) ? new LoadResult<T>(createDefault(), Path.GetFileName(path) + " est vide : valeurs par défaut utilisées.", Created: false) : new LoadResult<T>(val, null, Created: false);
		}
		catch (Exception ex) when ((ex is JsonException || ex is IOException || ex is UnauthorizedAccessException || ex is NotSupportedException) ? true : false)
		{
			return new LoadResult<T>(createDefault(), Path.GetFileName(path) + " illisible (" + ex.Message + ") : valeurs par défaut utilisées.", Created: false);
		}
	}

	public static void Save<T>(string path, T value)
	{
		Directory.CreateDirectory(Path.GetDirectoryName(path));
		string text = path + ".tmp";
		File.WriteAllText(text, JsonSerializer.Serialize(value, Options), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
		File.Move(text, path, overwrite: true);
	}
}
