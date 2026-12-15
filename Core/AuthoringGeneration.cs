using System.Text.RegularExpressions;

namespace Documentos;

public static partial class AuthoringGeneration
{
    private const string DraftFormat = @"[.`«“""']*(?:\.[ \t]*)?(?:dinter|dint)(?![\w-])";
    private const string DraftObject = "(?:" + DraftFormat + @"|(?:manifiesto|manifest|borrador|draft|documento|document|informe|report|comparativa|comparison)(?![\w-]))";
    private const string ObjectModifiers = @"(?:(?:me|us|un|una|el|la|a|an|the|nuevo|nueva|new|interactivo|interactiva|interactive)\s+)*";

    public static bool WantsDocument(string message)
    {
        if (AuthoringOriginals.Requested(message) || AgentComposition.Command(message)!=null) return true;
        if (ExplicitFormatRequest().IsMatch(message)) return true;
        var creation = CreationRequest().Match(message);
        if (!creation.Success) return false;
        string requestedOutput = creation.Groups["output"].Value;
        return DraftTarget().IsMatch(requestedOutput) ||
            creation.Groups["conversion"].Success && ConversionTarget().IsMatch(requestedOutput);
    }

    public static async Task<AuthoringReply> GenerateAsync(IAuthoringProvider provider, AuthoringTurn turn,
        CancellationToken token, Action<string>? activity = null)
    {
        if (!provider.SupportsImageInput && turn.Images.Count > 0) turn = turn with { Images = [] };
        activity?.Invoke(UiText.Get("AuthoringWaiting"));
        var reply = await provider.GenerateAsync(turn, token);
        token.ThrowIfCancellationRequested();
        if (!turn.RequireDocument || reply.Document is not null || reply.Patch is not null) return reply;

        activity?.Invoke(UiText.Get("AuthoringRetryingDocument"));
        reply = await provider.GenerateAsync(turn with { RetryDocument = true }, token);
        token.ThrowIfCancellationRequested();
        return reply.Document is not null || reply.Patch is not null ? reply : throw new InvalidDataException(UiText.Get("AuthoringDocumentMissing"));
    }

    [GeneratedRegex(@"^\s*[¿¡]?\s*(?:por favor[,:]?\s+|please\s+)?(?:(?:me\s+)?(?:puedes|podrías)\s+|(?:can|could|would)\s+you\s+)?(?:(?<conversion>conviert[ea](?:me|lo|la)?|convertir(?:me|lo|la)?|convert)|cr[eé]a(?:r)?(?:me|nos|lo|la)?|haz(?:me|nos|lo|la)?|gen[eé]ra(?:r)?(?:me|nos|lo|la)?|prep[aá]ra(?:r)?(?:me|nos|lo|la)?|create|make|generate|draft|build)\s+(?<output>[^\r\n]+)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex CreationRequest();

    [GeneratedRegex(@"^\s*(?:quiero|necesito|i (?:want|need|would like))\s+" + ObjectModifiers + DraftFormat,
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ExplicitFormatRequest();

    [GeneratedRegex("^" + ObjectModifiers + DraftObject, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex DraftTarget();

    [GeneratedRegex(@"^(?:(?:this|the|este|esta|el|la|mi|my)\s+)?(?:pdf|word|excel|html|archivo|file|documento|document|manual|informe|report|comparativa|comparison)\s+(?:en|a|to|into|as)\s+" + ObjectModifiers + DraftObject,
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ConversionTarget();
}
