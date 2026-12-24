using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace LetMeHatch.Models;

/// <summary>
/// SMAPI's data and content-pack helpers use Newtonsoft.Json; embedded JSON uses
/// System.Text.Json. Both must preserve the same scalar/ordered-array contract.
/// </summary>
internal sealed class EggIdCandidatesNewtonsoftConverter : JsonConverter<EggIdCandidates>
{
    public override EggIdCandidates ReadJson(JsonReader reader, Type objectType,
        EggIdCandidates? existingValue, bool hasExistingValue, JsonSerializer serializer)
    {
        var token = JToken.Load(reader);
        if (token.Type == JTokenType.Null)
            return EggIdCandidates.Empty;
        if (token.Type == JTokenType.String)
            return (string?)token;
        if (token is JArray array)
        {
            if (array.Any(entry => entry.Type != JTokenType.String && entry.Type != JTokenType.Null))
                throw new JsonSerializationException("Egg ID candidates must be strings.");
            return array.Select(entry => (string?)entry)
                .Where(entry => !string.IsNullOrWhiteSpace(entry))
                .Select(entry => entry!.Trim()).ToArray();
        }

        throw new JsonSerializationException($"Unsupported egg id token: {token.Type}");
    }

    public override void WriteJson(JsonWriter writer, EggIdCandidates? value, JsonSerializer serializer)
    {
        var values = value?.Clone().Values ?? new List<string>();
        if (values.Count <= 1)
        {
            writer.WriteValue(values.Count == 0 ? string.Empty : values[0]);
            return;
        }

        writer.WriteStartArray();
        foreach (var entry in values)
            writer.WriteValue(entry);
        writer.WriteEndArray();
    }
}
