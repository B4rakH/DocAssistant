using System.Text.Json.Serialization;

namespace DocAssistant.Gateway.Common.Enums
{
    // Stored as an integer in the database, serialized as its name ("User"/"Assistant") in JSON.
    [JsonConverter(typeof(JsonStringEnumConverter))]
    public enum MessageRole
    {
        User = 0,
        Assistant = 1
    }
}
