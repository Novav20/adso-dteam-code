using System.Collections.Frozen;

namespace Dteam.Ui.Components;

public static class DteamIconCatalog
{
    private const string _iconPrefix = "icon-";
    private const string _spritePath = "_content/Dteam.Ui/assets/icons.svg#icon-";
    private const string _fallbackInitials = "NA";
    private static readonly char[] _separators = ['-', '_', '/', ' ', '.'];

    private static readonly string[] _knownIconNames =
    [
        "ban",
        "camera",
        "check",
        "check-circle",
        "checklist",
        "chemical",
        "chevron-down",
        "chevron-left",
        "chevron-right",
        "chevron-up",
        "close",
        "cold-work",
        "confined-space",
        "electrical",
        "gear",
        "heights",
        "home",
        "hot-work",
        "info",
        "layers",
        "location",
        "lock-tag",
        "loto-energized",
        "loto-locked",
        "manual",
        "package",
        "pause",
        "play",
        "scan-barcode",
        "search",
        "signal-lost",
        "stopwatch",
        "swap",
        "sync-pending",
        "trash",
        "warning",
        "wifi-off",
        "work-order",
        "zoom-in",
        "zoom-out",
    ];

    public static FrozenSet<string> KnownIcons { get; } =
        _knownIconNames.ToFrozenSet(StringComparer.OrdinalIgnoreCase);

    public static string NormalizeName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return string.Empty;
        }

        string trimmed = name.Trim();
        if (trimmed.StartsWith(_iconPrefix, StringComparison.OrdinalIgnoreCase))
        {
            trimmed = trimmed[_iconPrefix.Length..];
        }

        return trimmed.ToLowerInvariant();
    }

    public static bool IsRegistered(string? name, IReadOnlySet<string>? additionalRegisteredIcons = null)
    {
        string normalized = NormalizeName(name);
        if (normalized.Length == 0)
        {
            return false;
        }

        if (KnownIcons.Contains(normalized))
        {
            return true;
        }

        return additionalRegisteredIcons is not null && additionalRegisteredIcons.Contains(normalized);
    }

    public static string GetSpriteHref(string name)
    {
        return _spritePath + NormalizeName(name);
    }

    public static string BuildInitials(string? name)
    {
        string normalized = NormalizeName(name);
        if (normalized.Length == 0)
        {
            return _fallbackInitials;
        }

        string[] rawSegments = normalized.Split(_separators, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var segments = new List<string>(rawSegments.Length);
        foreach (string rawSegment in rawSegments)
        {
            string cleaned = ExtractAlphanumeric(rawSegment);
            if (cleaned.Length > 0)
            {
                segments.Add(cleaned);
            }
        }

        if (segments.Count == 0)
        {
            return _fallbackInitials;
        }

        if (segments.Count == 1)
        {
            string single = segments[0];
            return (single.Length <= 3 ? single : single[..3]).ToUpperInvariant();
        }

        if (segments.Count == 2)
        {
            return string.Concat(segments[0][0], segments[1][0]).ToUpperInvariant();
        }

        return string.Concat(segments[0][0], segments[1][0], segments[2][0]).ToUpperInvariant();
    }

    private static string ExtractAlphanumeric(string value)
    {
        char[] buffer = new char[value.Length];
        int length = 0;
        foreach (char ch in value)
        {
            if (char.IsLetterOrDigit(ch))
            {
                buffer[length++] = ch;
            }
        }

        return length == 0 ? string.Empty : new string(buffer, 0, length);
    }
}
