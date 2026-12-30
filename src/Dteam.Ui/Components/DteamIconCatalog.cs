using System.Collections.Frozen;

namespace Dteam.Ui.Components;

/// <summary>
/// Registry and helper utilities for Dteam SVG sprite icons and fallback initials.
/// </summary>
public static class DteamIconCatalog
{
    private const string IconPrefix = "icon-";
    private const string SpritePath = "_content/Dteam.Ui/assets/icons.svg#icon-";
    private const string FallbackInitials = "NA";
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

    /// <summary>Gets the set of known built-in icon names.</summary>
    public static FrozenSet<string> KnownIcons { get; } =
        _knownIconNames.ToFrozenSet(StringComparer.OrdinalIgnoreCase);

    /// <summary>Normalizes an icon name by trimming, stripping the <c>icon-</c> prefix, and lowercasing.</summary>
    /// <param name="name">The raw icon name.</param>
    /// <returns>The normalized icon name, or an empty string if null or whitespace.</returns>
    public static string NormalizeName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return string.Empty;
        }

        string trimmed = name.Trim();
        if (trimmed.StartsWith(IconPrefix, StringComparison.OrdinalIgnoreCase))
        {
            trimmed = trimmed[IconPrefix.Length..];
        }

        return trimmed.ToLowerInvariant();
    }

    /// <summary>Determines whether an icon name is registered in <see cref="KnownIcons"/> or an additional set.</summary>
    /// <param name="name">The icon name to check.</param>
    /// <param name="additionalRegisteredIcons">Optional extra registered icon names.</param>
    /// <returns><see langword="true"/> if registered; otherwise, <see langword="false"/>.</returns>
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

    /// <summary>Builds the SVG sprite <c>href</c> path for the specified icon name.</summary>
    /// <param name="name">The icon name.</param>
    /// <returns>The sprite fragment URI.</returns>
    public static string GetSpriteHref(string name)
    {
        return SpritePath + NormalizeName(name);
    }

    /// <summary>Builds 2- or 3-character fallback initials for an unregistered icon name.</summary>
    /// <param name="name">The icon name.</param>
    /// <returns>Uppercase fallback initials, or <c>NA</c> when empty.</returns>
    public static string BuildInitials(string? name)
    {
        string normalized = NormalizeName(name);
        if (normalized.Length == 0)
        {
            return FallbackInitials;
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
            return FallbackInitials;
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
