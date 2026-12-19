// Copyright (c) 2023-2026 ktsu-dev contributors

namespace ktsu.UndoRedo;

using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

/// <summary>
/// Reads <see cref="ChangeMetadata.CustomData"/> back as plain values rather than <see cref="JsonElement"/>
/// </summary>
/// <remarks>
/// A string comes back as a <see cref="string"/>, a number written without a fraction or exponent as a
/// <see cref="long"/> (so an <see cref="int"/> is read back as a <see cref="long"/>), and any other number as
/// a <see cref="double"/>. A <see cref="double"/>, <see cref="float"/> or <see cref="decimal"/> is always
/// written with a fraction, so it comes back as a <see cref="double"/> whatever its value; state saved before
/// that holds a whole-valued one as an integer, which still comes back as a <see cref="long"/>. True and false
/// come back as a <see cref="bool"/>, an array as a <see cref="List{T}"/> of object, and an object as a
/// <see cref="Dictionary{TKey, TValue}"/> of string to object. Anything else is written as JSON and comes
/// back as one of those: a <see cref="DateTime"/>, for example, is read back as its string.
/// </remarks>
internal sealed class CustomDataJsonConverter : JsonConverter<IReadOnlyDictionary<string, object>?>
{
	public override bool HandleNull => true;

	public override IReadOnlyDictionary<string, object>? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
	{
		if (reader.TokenType == JsonTokenType.Null)
		{
			return null;
		}

		using JsonDocument document = JsonDocument.ParseValue(ref reader);
		return document.RootElement.ValueKind == JsonValueKind.Object
			? ReadObject(document.RootElement)
			: throw new JsonException("Custom data must be a JSON object.");
	}

	public override void Write(Utf8JsonWriter writer, IReadOnlyDictionary<string, object>? value, JsonSerializerOptions options)
	{
		Ensure.NotNull(writer);
		if (value is null)
		{
			writer.WriteNullValue();
			return;
		}

		writer.WriteStartObject();
		foreach (KeyValuePair<string, object> entry in value)
		{
			writer.WritePropertyName(options?.DictionaryKeyPolicy?.ConvertName(entry.Key) ?? entry.Key);
			if (!TryWriteFloatingPoint(writer, entry.Value, options))
			{
				JsonSerializer.Serialize(writer, entry.Value, entry.Value?.GetType() ?? typeof(object), options);
			}
		}

		writer.WriteEndObject();
	}

	/// <summary>
	/// Writes a finite double, float or decimal with a fraction or exponent, so it can't be read back as a
	/// whole number: the serializer writes 2.0 as 2, which <see cref="ReadValue"/> would return as a long
	/// </summary>
	private static bool TryWriteFloatingPoint(Utf8JsonWriter writer, object? value, JsonSerializerOptions? options)
	{
		if (options is not null && (options.NumberHandling & JsonNumberHandling.WriteAsString) != 0)
		{
			return false;
		}

		string? number = value switch
		{
			double d when !double.IsNaN(d) && !double.IsInfinity(d) => d.ToString("R", CultureInfo.InvariantCulture),
			float f when !float.IsNaN(f) && !float.IsInfinity(f) => f.ToString("R", CultureInfo.InvariantCulture),
			decimal m => m.ToString(CultureInfo.InvariantCulture),
			_ => null,
		};

		if (number is null)
		{
			return false;
		}

		bool hasFraction = number.IndexOfAny(['.', 'e', 'E']) >= 0;
		writer.WriteRawValue(hasFraction ? number : number + ".0", skipInputValidation: true);
		return true;
	}

	private static Dictionary<string, object> ReadObject(JsonElement element)
	{
		Dictionary<string, object> values = [];
		foreach (JsonProperty property in element.EnumerateObject())
		{
			values[property.Name] = ReadValue(property.Value)!;
		}

		return values;
	}

	private static object? ReadValue(JsonElement element) => element.ValueKind switch
	{
		JsonValueKind.String => element.GetString(),
		JsonValueKind.Number => element.TryGetInt64(out long whole) ? whole : (object)element.GetDouble(),
		JsonValueKind.True => true,
		JsonValueKind.False => false,
		JsonValueKind.Array => element.EnumerateArray().Select(ReadValue).ToList(),
		JsonValueKind.Object => ReadObject(element),
		_ => null,
	};
}
