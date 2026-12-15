using System.ComponentModel;
using System.Globalization;

namespace Documentos;

public sealed class ReaderLanguage : INotifyPropertyChanged
{
    private static readonly string SettingsFile = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Dinter", "language");

    private static readonly string[] Codes = ["", "en", "es"];
    public static ReaderLanguage Current { get; } = new();

    public IReadOnlyList<Option> Options { get; } = Array.ConvertAll(Codes, code => new Option(code));

    private readonly bool _sessionOnly = !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("DINTER_LANGUAGE"));
    private string _code = Load();

    public event PropertyChangedEventHandler? PropertyChanged;

    public string Code
    {
        get
        {
            if (!_sessionOnly) return _code;
            string? configured = Environment.GetEnvironmentVariable("DINTER_LANGUAGE");
            return Codes.Contains(configured) ? configured! : "";
        }
        set
        {
            if (!Codes.Contains(value) || value == Code) return;
            if (_sessionOnly) Environment.SetEnvironmentVariable("DINTER_LANGUAGE", value.Length == 0 ? null : value);
            else
            {
                _code = value;
                try
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(SettingsFile)!);
                    File.WriteAllText(SettingsFile, value);
                }
                catch (Exception error) when (error is IOException or UnauthorizedAccessException) { }
            }
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Code)));
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs("Item[]"));
            Options[0].Refresh();
        }
    }

    public string this[string label] => UiText.Get(label);

    public sealed class Option(string code) : INotifyPropertyChanged
    {
        public string Code { get; } = code;
        public string Label
        {
            get
            {
                if (Code.Length == 0) return UiText.Get("SystemLanguage");
                CultureInfo culture = CultureInfo.GetCultureInfo(Code);
                return culture.TextInfo.ToTitleCase(culture.NativeName);
            }
        }

        public event PropertyChangedEventHandler? PropertyChanged;
        internal void Refresh() => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Label)));
    }

    private static string Load()
    {
        try
        {
            string value = File.ReadAllText(SettingsFile);
            if (Codes.Contains(value)) return value;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException) { }
        return "";
    }
}

public static partial class UiText
{
    static partial void UseReaderLanguage(ref string? language) => language = ReaderLanguage.Current.Code;
}
