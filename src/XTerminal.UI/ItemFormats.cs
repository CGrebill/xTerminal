using System.Globalization;
using Avalonia.Data.Converters;
using XTerminal.Extensibility;

namespace XTerminal.UI;

/// <summary>How the Console's item templates show values (architecture §6.3). Converters, so the templates keep
/// compiled bindings.</summary>
public static class ItemFormats
{
    private static readonly string[] Units = ["B", "KB", "MB", "GB", "TB"];

    /// <summary>A file's size in words (<c>1.4 KB</c>); empty for folders.</summary>
    public static FuncValueConverter<long?, string> Size { get; } = new(length => length is { } bytes ? FormatSize(bytes) : string.Empty);

    /// <summary>When an entry last changed, in local time (<c>2026-12-01 09:00</c>).</summary>
    public static FuncValueConverter<DateTimeOffset, string> Modified { get; } =
        new(time => time.ToLocalTime().ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture));

    /// <summary>The glyph before an entry's name: a folder or a file.</summary>
    public static FuncValueConverter<bool, string> Glyph { get; } = new(isFolder => isFolder ? "▸" : "·");

    /// <summary>The glyph before a planned change: <c>+</c> create, <c>~</c> modify, <c>−</c> delete, <c>→</c> move.</summary>
    public static FuncValueConverter<PlannedChangeKind, string> ChangeGlyph { get; } = new(kind => kind switch
    {
        PlannedChangeKind.Create => "+",
        PlannedChangeKind.Modify => "~",
        PlannedChangeKind.Delete => "−",
        _ => "→",
    });

    /// <summary>The glyph before a message: the warning sign for warnings and errors, nothing for information.</summary>
    public static FuncValueConverter<Severity, string> SeverityGlyph { get; } = new(severity => severity == Severity.Info ? string.Empty : "⚠");

    /// <summary>True for a warning or an error message.</summary>
    public static FuncValueConverter<Severity, bool> IsWarning { get; } = new(severity => severity != Severity.Info);

    /// <summary>Any item as one line of text: <see cref="IResultItem.ToText"/>, or <c>ToString()</c>.</summary>
    public static FuncValueConverter<object?, string> Text { get; } =
        new(item => item is IResultItem result ? result.ToText() : item?.ToString() ?? string.Empty);

    /// <summary>A size in bytes, in words.</summary>
    /// <param name="bytes">The size.</param>
    public static string FormatSize(long bytes)
    {
        double value = bytes;
        int unit = 0;
        while (value >= 1024 && unit < Units.Length - 1)
        {
            value /= 1024;
            unit++;
        }

        return unit == 0
            ? string.Create(CultureInfo.InvariantCulture, $"{bytes} B")
            : string.Create(CultureInfo.InvariantCulture, $"{value:F1} {Units[unit]}");
    }
}
