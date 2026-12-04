using DocAssistant.Gateway.Common.Enums;
using DocAssistant.Gateway.Data.Models;
using DocAssistant.Gateway.Dtos.ChatMessage;

namespace DocAssistant.Gateway.Mappers
{
    public static class ChatMessageMapper
    {
        public static ChatMessage ToModelFromRequest(this ChatMessageRequest messageRequest, Guid chatId, MessageRole role)
        {
            return new ChatMessage
            {
                ChatId = chatId,
                Role = role,  // Role is passed as parameter (set server-side)
                Content = messageRequest.Content,
            };
        }

        public static ChatMessageDto ToDto(this ChatMessage message)
        {
            return new ChatMessageDto(message.Id, message.Role, message.Content, message.Timestamp, message.ReplyToMessageId);
        }
    }
}
