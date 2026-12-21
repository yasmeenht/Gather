namespace MasterpieceMVC.Services.Ai;

/// <summary>The "Ai" section of appsettings.json. The key lives in user-secrets as Ai:Groq:ApiKey.</summary>
public sealed class AiOptions
{
    public bool Enabled { get; set; }
    public bool UseFake { get; set; }
    public int AttemptSeconds { get; set; } = 8;    // one model
    public int TotalSeconds { get; set; } = 15;     // the whole chain
    public GroqOptions Groq { get; set; } = new();
}

public sealed class GroqOptions
{
    public string Endpoint { get; set; } = "https://api.groq.com/openai/v1/";
    public string? ApiKey { get; set; }
    public bool JsonMode { get; set; } = true;
    /// <summary>Main model first, then the backup.</summary>
    public string[] Models { get; set; } = [];

    internal string[] AttemptModels() => Models
        .Where(name => !string.IsNullOrWhiteSpace(name))
        .Select(name => name.Trim())
        .Distinct(StringComparer.OrdinalIgnoreCase)
        .Take(2).ToArray();
}
