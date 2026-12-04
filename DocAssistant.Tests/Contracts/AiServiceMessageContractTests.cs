using System.Text.Json;
using DocAssistant.Gateway.Dtos.Events;
using MassTransit.Serialization;

namespace DocAssistant.Tests.Contracts
{
    // The AI Service publishes plain JSON (no MassTransit envelope), which the
    // Gateway reads with UseRawJsonDeserializer. These tests pin that format.
    public class AiServiceMessageContractTests
    {
        [Fact]
        public void PythonChatResponse_DeserializesWithMassTransitOptions()
        {
            const string json = """
                {"chat_id":"6f1c2d3e-0000-4000-8000-000000000001","message_id":"9a2b3c4d-0000-4000-8000-000000000002",
                 "response":"r","is_success":true,"confidence_score":0.0,"error_message":null,
                 "timestamp":"2026-12-04T10:00:00.123Z","correlation_id":null}
                """;

            var evt = JsonSerializer.Deserialize<ChatMessageResponseEvent>(json, SystemTextJsonMessageSerializer.Options)!;

            Assert.Equal(Guid.Parse("6f1c2d3e-0000-4000-8000-000000000001"), evt.ChatId);
            Assert.Equal(Guid.Parse("9a2b3c4d-0000-4000-8000-000000000002"), evt.MessageId);
            Assert.True(evt.IsSuccess);
            Assert.Equal(DateTimeKind.Utc, evt.Timestamp.Kind);
        }

        [Fact]
        public void PythonDocumentProcessed_DeserializesWithMassTransitOptions()
        {
            const string json = """
                {"document_id":"6f1c2d3e-0000-4000-8000-000000000003","success":true,"error_message":null,"correlation_id":null}
                """;

            var evt = JsonSerializer.Deserialize<DocumentProcessedEvent>(json, SystemTextJsonMessageSerializer.Options)!;

            Assert.Equal(Guid.Parse("6f1c2d3e-0000-4000-8000-000000000003"), evt.DocumentId);
            Assert.True(evt.Success);
        }
    }
}
