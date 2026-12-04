using DocAssistant.Gateway.Data.Models;

namespace DocAssistant.Gateway.Repositories
{
    public interface IChatMessageRepository
    {
        Task<List<ChatMessage>> GetAllAsync(Guid chatId);

        Task CreateAsync(ChatMessage chatMessage);
        
        Task DeleteAsync(Guid messageId);

        /// <summary>
        /// Saves an assistant reply. Returns Duplicate if a reply to the same user message
        /// already exists, or ChatNotFound if the chat no longer exists.
        /// </summary>
        Task<ReplySaveResult> TryCreateReplyAsync(ChatMessage reply, CancellationToken cancellationToken = default);
    }
}
