namespace Dordam.Application.Ai.Contracts;

/// <summary>
/// The shape the model must return when phrasing a negotiation reply. Deliberately just text and
/// a language tag — the price and the decision were already made by NegotiationService before
/// this call happened; there is nothing else for the model to decide.
/// </summary>
public class NegotiationPhraseResult
{
    public string Reply { get; set; } = null!;

    public string Language { get; set; } = "banglish";
}
