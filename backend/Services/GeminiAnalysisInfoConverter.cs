using System;
using System.Text.Json;
using System.Text.Json.Serialization;
using CodeUpdateAIBackEnd.Models;

namespace CodeUpdateAIBackEnd.Services
{
    public class GeminiAnalysisInfoConverter : JsonConverter<GeminiAnalysisInfo>
    {
        public override GeminiAnalysisInfo Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            if (reader.TokenType == JsonTokenType.String)
            {
                string? stringValue = reader.GetString();
                if (stringValue != null)
                {
                    try
                    {
                        return JsonSerializer.Deserialize<GeminiAnalysisInfo>(stringValue, options) ?? new GeminiAnalysisInfo();
                    }
                    catch (JsonException)
                    {
                        // Handle cases where the string is not a valid JSON object
                        return new GeminiAnalysisInfo { Stability = "Invalid JSON format" };
                    }
                }
            }
            else if (reader.TokenType == JsonTokenType.StartObject)
            {
                return JsonSerializer.Deserialize<GeminiAnalysisInfo>(ref reader, options) ?? new GeminiAnalysisInfo();
            }

            return new GeminiAnalysisInfo();
        }

        public override void Write(Utf8JsonWriter writer, GeminiAnalysisInfo value, JsonSerializerOptions options)
        {
            JsonSerializer.Serialize(writer, value, options);
        }
    }
}
