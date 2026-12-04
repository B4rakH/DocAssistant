using DocAssistant.Gateway.Data.Models;
using DocAssistant.Gateway.Dtos.Chat;

namespace DocAssistant.Gateway.Mappers
{
    public static class ChatMapper
    {
        public static ChatDto ToDto(this Chat chat)
        {
            return new ChatDto(chat.Id, chat.Name, chat.CreatedAt);
        }

        public static ChatDetailDto ToDetailDto(this Chat chat)
        {
            var messages = chat.Messages
                .OrderBy(m => m.Timestamp)
                .Select(m => m.ToDto())
                .ToList();

            return new ChatDetailDto(chat.Id, chat.Name, chat.CreatedAt, messages);
        }
    }
}
