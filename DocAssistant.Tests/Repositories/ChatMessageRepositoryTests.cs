using DocAssistant.Gateway.Common.Enums;
using DocAssistant.Gateway.Data.Models;
using DocAssistant.Gateway.Repositories;
using DocAssistant.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace DocAssistant.Tests.Repositories
{
    public class ChatMessageRepositoryTests : IDisposable
    {
        private readonly SqliteTestDb _db = new();
        private readonly Guid _chatId;
        private readonly Guid _userMessageId;

        public ChatMessageRepositoryTests()
        {
            using var context = _db.CreateContext();
            var chat = new Chat { Name = "t" };
            var userMessage = new ChatMessage { ChatId = chat.Id, Role = MessageRole.User, Content = "question" };
            context.Chats.Add(chat);
            context.ChatMessages.Add(userMessage);
            context.SaveChanges();

            _chatId = chat.Id;
            _userMessageId = userMessage.Id;
        }

        public void Dispose() => _db.Dispose();

        private ChatMessage Reply(Guid chatId) => new()
        {
            ChatId = chatId,
            Role = MessageRole.Assistant,
            Content = "answer",
            ReplyToMessageId = _userMessageId
        };

        private async Task<int> AssistantRowCount()
        {
            await using var context = _db.CreateContext();
            return await context.ChatMessages.CountAsync(m => m.Role == MessageRole.Assistant);
        }

        [Fact]
        public async Task TryCreateReply_FirstTime_ReturnsCreated()
        {
            await using var context = _db.CreateContext();

            var result = await new ChatMessageRepository(context).TryCreateReplyAsync(Reply(_chatId));

            Assert.Equal(ReplySaveResult.Created, result);
            Assert.Equal(1, await AssistantRowCount());
        }

        [Fact]
        public async Task TryCreateReply_SameReplyToTwice_ReturnsDuplicate()
        {
            await using (var first = _db.CreateContext())
                await new ChatMessageRepository(first).TryCreateReplyAsync(Reply(_chatId));

            await using var second = _db.CreateContext();
            var result = await new ChatMessageRepository(second).TryCreateReplyAsync(Reply(_chatId));

            Assert.Equal(ReplySaveResult.Duplicate, result);
            Assert.Equal(1, await AssistantRowCount());
        }

        [Fact]
        public async Task TryCreateReply_ChatMissing_ReturnsChatNotFound()
        {
            await using var context = _db.CreateContext();

            var result = await new ChatMessageRepository(context).TryCreateReplyAsync(Reply(Guid.NewGuid()));

            Assert.Equal(ReplySaveResult.ChatNotFound, result);
            Assert.Equal(0, await AssistantRowCount());
        }

        [Fact]
        public async Task TryCreateReply_WithoutReplyTo_Throws()
        {
            await using var context = _db.CreateContext();
            var reply = Reply(_chatId);
            reply.ReplyToMessageId = null;

            await Assert.ThrowsAsync<ArgumentException>(
                () => new ChatMessageRepository(context).TryCreateReplyAsync(reply));
        }
    }
}
