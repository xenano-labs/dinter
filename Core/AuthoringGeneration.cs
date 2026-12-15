using System.Text.Json;
using System.Text.RegularExpressions;

namespace Documentos;

public static partial class AuthoringGeneration
{
    private const string DraftFormat = @"[.`«“""']*(?:\.[ \t]*)?(?:dinter|dint)(?![\w-])";
    private const string DraftObject = "(?:" + DraftFormat + @"|(?:manifiesto|manifest|borrador|draft|documento|document|informe|report|comparativa|comparison)(?![\w-]))";
    private const string ObjectModifiers = @"(?:(?:me|us|un|una|el|la|a|an|the|nuevo|nueva|new|interactivo|interactiva|interactive)\s+)*";

    // This hint controls recovery after a text-only reply. A proposal is always allowed.
    public static bool WantsDocument(string message)
    {
        if (AuthoringOriginals.Requested(message) || AgentComposition.Command(message)!=null) return true;
        if (ExplicitFormatRequest().IsMatch(message) || DocumentInstruction().IsMatch(message)) return true;
        var creation = CreationRequest().Match(message);
        if (!creation.Success) return false;
        string requestedOutput = creation.Groups["output"].Value;
        return DraftTarget().IsMatch(requestedOutput) ||
            creation.Groups["conversion"].Success && ConversionTarget().IsMatch(requestedOutput);
    }

    public static async Task<AuthoringReply> GenerateAsync(IAuthoringProvider provider, AuthoringTurn turn,
        CancellationToken token, Action<string>? activity = null)
    {
        // A short handoff can complete an earlier request once its source files arrive.
        int fileCount = turn.Context.ValueKind == JsonValueKind.Object &&
            turn.Context.TryGetProperty("files", out var files) && files.ValueKind == JsonValueKind.Array
            ? files.GetArrayLength() : -1;
        if (!turn.RequireDocument && fileCount > 0 && AttachmentHandoff().IsMatch(turn.Message) &&
            turn.History.LastOrDefault(m => m.Role == "user") is { } previous && WantsDocument(previous.Content))
            turn = turn with { RequireDocument = true };
        if (!provider.SupportsImageInput && turn.Images.Count > 0) turn = turn with { Images = [] };
        activity?.Invoke(UiText.Get("AuthoringWaiting"));
        var reply = await provider.GenerateAsync(turn, token);
        token.ThrowIfCancellationRequested();
        if (!turn.RequireDocument || reply.Document is not null || reply.Patch is not null) return reply;

        activity?.Invoke(UiText.Get("AuthoringRetryingDocument"));
        reply = await provider.GenerateAsync(turn with { RetryDocument = true }, token);
        token.ThrowIfCancellationRequested();
        if (reply.Document is not null || reply.Patch is not null) return reply;
        // Keep a request for missing source material in the conversation so the author can attach it next.
        if (!string.IsNullOrWhiteSpace(reply.Message))
            return reply with { Message = UiText.Get("AuthoringDocumentMissing") + "\n" + reply.Message };
        throw new InvalidDataException(UiText.Get("AuthoringDocumentMissing"));
    }

    [GeneratedRegex(@"^\s*[¿¡]?\s*(?:por favor[,:]?\s+|please\s+)?(?:(?:me\s+)?(?:puedes|podrías)\s+|(?:can|could|would)\s+you\s+)?(?:(?<conversion>conviert[ea](?:me|lo|la)?|convertir(?:me|lo|la)?|convert)|cr[eé]a(?:r)?(?:me|nos|lo|la)?|haz(?:me|nos|lo|la)?|gen[eé]ra(?:r)?(?:me|nos|lo|la)?|prep[aá]ra(?:r)?(?:me|nos|lo|la)?|create|make|generate|draft|build)\s+(?<output>[^\r\n]+)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex CreationRequest();

    [GeneratedRegex(@"^\s*(?:quiero|necesito|i (?:want|need|would like))\s+" + ObjectModifiers + DraftFormat,
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ExplicitFormatRequest();

    [GeneratedRegex(@"(?:^|[\r\n.!?])\s*(?:por favor[,:]? |please )?(?:crea(?:r)?|créame|haz(?:me)?|genera(?:r)?|genérame|prepara(?:r)?|prepárame|convierte|convertir|transforma|diseña|entrega|entrégame|create|make|build|generate|draft|convert|turn|design|deliver)\s+(?:[^\r\n!?]+\s+(?:en|a|como|into|to|as)\s+)?" + ObjectModifiers + @"(?:(?:archivo|fichero|formato|file|format)\s+)?\.[ \t]*dint(?:er)?\b",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex DocumentInstruction();

    [GeneratedRegex(@"^\s*(?:aqu[íi] (?:l[oa]s? tienes|est[áa]n?)|te l[oa]s? adjunto|ya (?:est[áa]n?|l[oa]s? adjunt[ée])|here (?:you go|they are|it is)|attached)[.!\s]*$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex AttachmentHandoff();

    [GeneratedRegex("^" + ObjectModifiers + DraftObject, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex DraftTarget();

    [GeneratedRegex(@"^(?:(?:this|the|este|esta|el|la|mi|my)\s+)?(?:pdf|word|excel|html|archivo|file|documento|document|manual|informe|report|comparativa|comparison)\s+(?:en|a|to|into|as)\s+" + ObjectModifiers + DraftObject,
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ConversionTarget();
}
