namespace Documentos;

public static class DinterProduct
{
    public static string Version { get; } = typeof(DinterProduct).Assembly.GetName().Version!.ToString(3);
    public static string DisplayName { get; } = $"Dinter {Version}";
}
