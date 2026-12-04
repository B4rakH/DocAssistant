namespace DocAssistant.Gateway.Repositories
{
    public enum ReplySaveResult
    {
        Created,
        Duplicate,     // A reply to the same user message is already saved
        ChatNotFound   // The chat was deleted before the reply arrived
    }
}
