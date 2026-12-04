using System.Text.Json;
using DocAssistant.Gateway.Common.Enums;
using DocAssistant.Gateway.Data.Models;
using DocAssistant.Gateway.Mappers;

namespace DocAssistant.Tests.Mappers
{
    public class ChatMapperTests
    {
        private static readonly DateTime T0 = new(2026, 12, 4, 10, 0, 0, DateTimeKind.Utc);

        private static ChatMessage Message(Chat chat, DateTime timestamp, MessageRole role = MessageRole.User) => new()
        {
            ChatId = chat.Id,
            Chat = chat, // back-reference, as EF fills it in when messages are included
            Role = role,
            Content = "text",
            Timestamp = timestamp
        };

        [Fact]
        public void ToDetailDto_OrdersMessagesByTimestamp()
        {
            var chat = new Chat { Name = "t" };
            chat.Messages.Add(Message(chat, T0.AddSeconds(2)));
            chat.Messages.Add(Message(chat, T0));
            chat.Messages.Add(Message(chat, T0.AddSeconds(1)));

            var dto = chat.ToDetailDto();

            Assert.Equal(new[] { T0, T0.AddSeconds(1), T0.AddSeconds(2) }, dto.Messages.Select(m => m.Timestamp));
        }

        [Fact]
        public void ToDetailDto_ChatWithoutMessages_ReturnsEmptyList()
        {
            var dto = new Chat { Name = "t" }.ToDetailDto();

            Assert.NotNull(dto.Messages);
            Assert.Empty(dto.Messages);
        }

        [Fact]
        public void ToDetailDto_SerializesWithoutCycle_RoleAsName()
        {
            var chat = new Chat { Name = "t" };
            chat.Messages.Add(Message(chat, T0, MessageRole.Assistant));

            var json = JsonSerializer.Serialize(chat.ToDetailDto(), JsonSerializerOptions.Web);

            Assert.Contains("\"role\":\"Assistant\"", json);
        }
    }
}
