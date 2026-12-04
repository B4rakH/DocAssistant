using DocAssistant.Gateway.Dtos.ChatMessage;

namespace DocAssistant.Gateway.Dtos.Chat
{
    public record ChatDetailDto(Guid Id, string Name, DateTime CreatedAt, IReadOnlyList<ChatMessageDto> Messages);
}
