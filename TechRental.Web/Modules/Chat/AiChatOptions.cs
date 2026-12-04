namespace TechRental.Web.Modules.Chat;

public sealed class AiChatOptions
{
    public string GeminiApiKey { get; set; } = string.Empty;
    public string GeminiModel { get; set; } = "gemini-2.5-flash";
}

public sealed record AiChatTurn(string Role, string Content);

public sealed record AiChatReply(string Reply, IReadOnlyList<string> Suggestions, string Source);
