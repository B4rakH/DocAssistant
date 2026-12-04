using System.Text.Json;
using DocAssistant.Gateway.Common.Enums;
using DocAssistant.Gateway.Data.Models;
using DocAssistant.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace DocAssistant.Tests.Data
{
    public class ChatMessagePersistenceTests
    {
        [Fact]
        public async Task UserMessage_RoundTripsRole_AndIsStoredAsInteger()
        {
            using var db = new SqliteTestDb();
            await using (var context = db.CreateContext())
            {
                var chat = new Chat { Name = "t" };
                context.Chats.Add(chat);
                context.ChatMessages.Add(new ChatMessage { ChatId = chat.Id, Role = MessageRole.User, Content = "hi" });
                await context.SaveChangesAsync();
            }

            await using var read = db.CreateContext();
            Assert.Equal(MessageRole.User, (await read.ChatMessages.SingleAsync()).Role);
            Assert.Equal(0, await read.Database
                .SqlQueryRaw<int>("SELECT \"Role\" AS \"Value\" FROM \"ChatMessages\"")
                .SingleAsync());
        }

        [Fact]
        public void MessageRole_SerializesAsName()
        {
            Assert.Equal("\"Assistant\"", JsonSerializer.Serialize(MessageRole.Assistant));
        }
    }
}
