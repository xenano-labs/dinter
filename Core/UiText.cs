using System.Globalization;
using System.Resources;

namespace Documentos;

public static partial class UiText
{
    private static readonly ResourceManager Resources = new("Core.Localization.Strings", typeof(UiText).Assembly);

    static partial void UseReaderLanguage(ref string? language);

    public static CultureInfo Culture
    {
        get
        {
            string? language = Environment.GetEnvironmentVariable("DINTER_LANGUAGE");
            if (string.IsNullOrWhiteSpace(language)) UseReaderLanguage(ref language);
            if (string.IsNullOrWhiteSpace(language)) return CultureInfo.CurrentUICulture;
            try { return CultureInfo.GetCultureInfo(language); }
            catch (CultureNotFoundException) { return CultureInfo.CurrentUICulture; }
        }
    }

    public static string Get(string key) => Resources.GetString(key, Culture)
        ?? throw new InvalidOperationException($"Missing UI resource: {key}");

    public static string Format(string key, params object?[] values) =>
        string.Format(Culture, Get(key), values);

    public static string ConversionNotes => Get(nameof(ConversionNotes));
    public static string FitPage => Get(nameof(FitPage));
    public static string FitWidth => Get(nameof(FitWidth));
    public static string FixedWindowTitle => Get(nameof(FixedWindowTitle));
    public static string FixedLayout => Get(nameof(FixedLayout));
    public static string FixedWelcome => Get(nameof(FixedWelcome));
    public static string Index => Get(nameof(Index));
    public static string Licences => Get(nameof(Licences));
    public static string NextPage => Get(nameof(NextPage));
    public static string OpenDocument => Get(nameof(OpenDocument));
    public static string OpenHtml => Get(nameof(OpenHtml));
    public static string PageNumber => Get(nameof(PageNumber));
    public static string PreviousPage => Get(nameof(PreviousPage));
    public static string ReadOnly => Get(nameof(ReadOnly));
    public static string Results => Get(nameof(Results));
    public static string SaveAs => Get(nameof(SaveAs));
    public static string Search => Get(nameof(Search));
    public static string SearchAllTip => Get(nameof(SearchAllTip));
    public static string ZoomIn => Get(nameof(ZoomIn));
    public static string ZoomOut => Get(nameof(ZoomOut));
}
