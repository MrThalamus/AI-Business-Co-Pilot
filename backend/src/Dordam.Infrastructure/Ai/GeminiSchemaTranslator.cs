namespace Dordam.Infrastructure.Ai;

/// <summary>
/// Gemini's <c>responseSchema</c> is a restricted OpenAPI-style schema: types are uppercase enum
/// names (OBJECT, STRING, ARRAY, ...) rather than JSON Schema's lowercase strings, and it has no
/// <c>additionalProperties</c> keyword. Prompt files stay plain JSON Schema so they are not tied
/// to one provider's dialect; this is the one place that dialect difference lives — shared across
/// every Gemini-backed generator rather than copied into each one.
/// </summary>
public static class GeminiSchemaTranslator
{
    public static Dictionary<string, object> ToGeminiSchema(
        IReadOnlyDictionary<string, object> schema)
    {
        var result = new Dictionary<string, object>();

        foreach (var (key, value) in schema)
        {
            switch (key)
            {
                case "type":
                    result["type"] = ((string)value).ToUpperInvariant();
                    break;

                case "properties":
                    result["properties"] = ((Dictionary<string, object>)value).ToDictionary(
                        pair => pair.Key,
                        pair => (object)ToGeminiSchema((Dictionary<string, object>)pair.Value));
                    break;

                case "items":
                    result["items"] = ToGeminiSchema((Dictionary<string, object>)value);
                    break;

                // additionalProperties has no equivalent in Gemini's schema dialect — dropped
                // rather than mistranslated.
                case "additionalProperties":
                    break;

                default:
                    result[key] = value;
                    break;
            }
        }

        return result;
    }
}
