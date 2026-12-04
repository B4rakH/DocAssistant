using DocAssistant.Gateway.Common.Enums;
using DocAssistant.Gateway.Consumers;
using DocAssistant.Gateway.Data.Models;
using DocAssistant.Gateway.Dtos.Events;
using DocAssistant.Gateway.Hubs;
using DocAssistant.Gateway.Repositories;
using MassTransit;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace DocAssistant.Tests.Consumers
{
    public class ChatMessageResponseConsumerTests
    {
        private readonly Mock<IChatMessageRepository> _repository = new();
        private readonly Mock<IClientProxy> _clientProxy = new();
        private readonly ChatMessageResponseConsumer _consumer;

        private readonly ChatMessageResponseEvent _event = new()
        {
            ChatId = Guid.NewGuid(),
            MessageId = Guid.NewGuid(),
            Response = "answer",
            IsSuccess = true,
            Timestamp = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Unspecified)
        };

        public ChatMessageResponseConsumerTests()
        {
            var clients = new Mock<IHubClients>();
            clients.Setup(c => c.Group(It.IsAny<string>())).Returns(_clientProxy.Object);
            var hub = new Mock<IHubContext<ChatHub>>();
            hub.Setup(h => h.Clients).Returns(clients.Object);

            _consumer = new ChatMessageResponseConsumer(
                _repository.Object, hub.Object, NullLogger<ChatMessageResponseConsumer>.Instance);
        }

        private Task Consume()
        {
            var context = new Mock<ConsumeContext<ChatMessageResponseEvent>>();
            context.Setup(c => c.Message).Returns(_event);
            return _consumer.Consume(context.Object);
        }

        private void RepositoryReturns(ReplySaveResult result, Action<ChatMessage>? capture = null) =>
            _repository
                .Setup(r => r.TryCreateReplyAsync(It.IsAny<ChatMessage>(), It.IsAny<CancellationToken>()))
                .Callback<ChatMessage, CancellationToken>((m, _) => capture?.Invoke(m))
                .ReturnsAsync(result);

        private void VerifyClientsNotified(Times times) =>
            _clientProxy.Verify(
                p => p.SendCoreAsync("ReceiveMessage", It.IsAny<object?[]>(), It.IsAny<CancellationToken>()),
                times);

        [Fact]
        public async Task Consume_Success_SavesAssistantReplyLinkedToUserMessage()
        {
            ChatMessage? saved = null;
            RepositoryReturns(ReplySaveResult.Created, m => saved = m);

            await Consume();

            Assert.NotNull(saved);
            Assert.Equal(MessageRole.Assistant, saved!.Role);
            Assert.Equal(_event.MessageId, saved.ReplyToMessageId);
            Assert.Equal(DateTimeKind.Utc, saved.Timestamp.Kind);
            VerifyClientsNotified(Times.Once());
        }

        [Fact]
        public async Task Consume_Duplicate_DoesNotNotifyClients()
        {
            RepositoryReturns(ReplySaveResult.Duplicate);

            await Consume();

            VerifyClientsNotified(Times.Never());
        }

        [Fact]
        public async Task Consume_ChatNotFound_CompletesWithoutThrowing()
        {
            RepositoryReturns(ReplySaveResult.ChatNotFound);

            await Consume();

            VerifyClientsNotified(Times.Never());
        }
    }
}
