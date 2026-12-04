using DocAssistant.Gateway.Common.Enums;

namespace DocAssistant.Gateway.Dtos.ChatMessage
{
    public record ChatMessageDto(Guid Id, MessageRole Role, string Content, DateTime Timestamp, Guid? ReplyToMessageId);
}
