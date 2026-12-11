using System.Text.RegularExpressions;

namespace Documentos;

public static partial class AuthoringGeneration
{
    public static bool WantsDocument(string message) => CreationRequest().IsMatch(message) && DraftTarget().IsMatch(message);

    public static async Task<AuthoringReply> GenerateAsync(IAuthoringProvider provider, AuthoringTurn turn,
        CancellationToken token, Action<string>? activity = null)
    {
        if (!provider.SupportsImageInput && turn.Images.Count > 0) turn = turn with { Images = [] };
        activity?.Invoke(UiText.Get("AuthoringWaiting"));
        var reply = await provider.GenerateAsync(turn, token);
        token.ThrowIfCancellationRequested();
        if (!turn.RequireDocument || reply.Document is not null) return reply;

        activity?.Invoke(UiText.Get("AuthoringRetryingDocument"));
        reply = await provider.GenerateAsync(turn with { RetryDocument = true }, token);
        token.ThrowIfCancellationRequested();
        return reply.Document is not null ? reply : throw new InvalidDataException(UiText.Get("AuthoringDocumentMissing"));
    }

    [GeneratedRegex(@"^\s*[¿¡]?\s*(?:por favor[,:]?\s+|please\s+)?(?:(?:me\s+)?(?:puedes|podrías)\s+|(?:can|could|would)\s+you\s+)?(?:crea(?:r)?(?:me|nos|lo|la)?|haz(?:me|nos|lo|la)?|genera(?:r)?(?:me|nos|lo|la)?|conviert[ea](?:me|lo|la)?|convertir(?:me|lo|la)?|prepara(?:r)?(?:me|nos|lo|la)?|create|convert|make|generate|draft|build)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex CreationRequest();

    [GeneratedRegex(@"\b(?:dint|manifiesto|manifest|borrador|documento|document|informe|report|comparativa|comparison|pdf|word|excel)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex DraftTarget();
}
