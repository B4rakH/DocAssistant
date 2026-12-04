using DocAssistant.Gateway.Data.Models;
using DocAssistant.Gateway.Dtos.Chat;
using DocAssistant.Gateway.Dtos.ChatMessage;

namespace DocAssistant.Gateway.Services
{
    public interface IChatService
    {
        Task<List<ChatDto>> GetAllAsync();

        Task<Chat> CreateChatAsync(string chatName);

        Task<ChatDetailDto?> GetByIdAsync(Guid chatId);

        Task<ChatMessageResponse> PostMessageAsync(Guid chatId, ChatMessageRequest request);

        Task UploadFilesAsync(Guid chatId, List<IFormFile> files);
        
        Task DeleteChatAsync(Guid chatId);
    }
}
