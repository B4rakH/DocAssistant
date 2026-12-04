using DocAssistant.Gateway.Common.Enums;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace DocAssistant.Gateway.Data.Models
{
    public class ChatMessage
    {
        [Key]
        public Guid Id { get; set; } = Guid.NewGuid();

        [Required]
        [ForeignKey(nameof(Chat))]
        public Guid ChatId { get; set; }

        [Required]
        public MessageRole Role { get; set; }

        [Required]
        public string Content { get; set; } = string.Empty;

        public DateTime Timestamp { get; set; } = DateTime.UtcNow;

        // For assistant replies: the user message this reply answers (unique)
        public Guid? ReplyToMessageId { get; set; }

        // Navigation property
        public Chat Chat { get; set; } = null!;
    }
}
