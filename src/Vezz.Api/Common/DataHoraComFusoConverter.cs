using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace Vezz.Api.Common;

/// <summary>Sem fuso, o horário seria lido no fuso do servidor.</summary>
public partial class DataHoraComFusoConverter : JsonConverter<DateTimeOffset>
{
    public override DateTimeOffset Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
        reader.TokenType == JsonTokenType.String && Fuso().IsMatch(reader.GetString()!)
            ? reader.GetDateTimeOffset()
            : throw new JsonException("Informe a data e a hora com fuso (Z ou -03:00).");

    public override void Write(Utf8JsonWriter writer, DateTimeOffset value, JsonSerializerOptions options) =>
        writer.WriteStringValue(value);

    [GeneratedRegex(@"T.*(Z|[+-]\d{2}:\d{2})$")]
    private static partial Regex Fuso();
}
