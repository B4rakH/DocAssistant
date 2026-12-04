using DocAssistant.Gateway.Data;
using DocAssistant.Gateway.Data.Models;
using Microsoft.EntityFrameworkCore;

namespace DocAssistant.Gateway.Repositories
{
    public class ChatMessageRepository(AppDbContext context) : IChatMessageRepository
    {
        public async Task CreateAsync(ChatMessage chatMessage)
        {
            await context.ChatMessages.AddAsync(chatMessage);
            await context.SaveChangesAsync();
        }

        public async Task<List<ChatMessage>> GetAllAsync(Guid chatId)
        {
            return await context.ChatMessages
                .Where(message => message.ChatId == chatId)
                .AsNoTracking()
                .ToListAsync();
        }

        public async Task DeleteAsync(Guid messageId)
        {
            var message = await context.ChatMessages.FindAsync(messageId);
            
            if (message != null)
            {
                context.ChatMessages.Remove(message);
                await context.SaveChangesAsync();
            }
        }

        public async Task<ReplySaveResult> TryCreateReplyAsync(ChatMessage reply, CancellationToken cancellationToken = default)
        {
            if (reply.ReplyToMessageId == null)
                throw new ArgumentException("A reply must have ReplyToMessageId set.", nameof(reply));

            context.ChatMessages.Add(reply);

            try
            {
                await context.SaveChangesAsync(cancellationToken);
                return ReplySaveResult.Created;
            }
            catch (DbUpdateException)
            {
                // The insert failed: find out whether it was the unique reply index or the chat foreign key
                context.Entry(reply).State = EntityState.Detached;

                if (await context.ChatMessages.AnyAsync(m => m.ReplyToMessageId == reply.ReplyToMessageId, cancellationToken))
                    return ReplySaveResult.Duplicate;

                if (!await context.Chats.AnyAsync(c => c.Id == reply.ChatId, cancellationToken))
                    return ReplySaveResult.ChatNotFound;

                throw;
            }
        }
    }
}
