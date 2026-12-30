using System.Collections.Frozen;
using System.Reflection;
using System.Text.Json.Serialization;

namespace Dteam.Contracts.Enums;

/// <summary>
/// Extension methods for converting between <see cref="Enum"/> values and their JSON wire strings.
/// </summary>
public static class EnumWireExtensions
{
    private static class Cache<TEnum>
        where TEnum : struct, Enum
    {
        public static readonly FrozenDictionary<TEnum, string> ToWire = BuildToWire();
        public static readonly FrozenDictionary<string, TEnum> FromWire = BuildFromWire();

        private static FrozenDictionary<TEnum, string> BuildToWire()
        {
            Dictionary<TEnum, string> dict = [];
            foreach (FieldInfo field in typeof(TEnum).GetFields(BindingFlags.Public | BindingFlags.Static))
            {
                var value = (TEnum)field.GetValue(null)!;
                JsonStringEnumMemberNameAttribute? attr = field.GetCustomAttribute<JsonStringEnumMemberNameAttribute>();
                dict[value] = attr?.Name ?? field.Name;
            }

            return dict.ToFrozenDictionary();
        }

        private static FrozenDictionary<string, TEnum> BuildFromWire()
        {
            Dictionary<string, TEnum> dict = new(StringComparer.Ordinal);
            foreach (FieldInfo field in typeof(TEnum).GetFields(BindingFlags.Public | BindingFlags.Static))
            {
                var value = (TEnum)field.GetValue(null)!;
                JsonStringEnumMemberNameAttribute? attr = field.GetCustomAttribute<JsonStringEnumMemberNameAttribute>();
                dict[attr?.Name ?? field.Name] = value;
            }

            return dict.ToFrozenDictionary(StringComparer.Ordinal);
        }
    }

    /// <summary>
    /// Converts an enum value to its canonical wire string defined by <see cref="JsonStringEnumMemberNameAttribute"/>.
    /// </summary>
    /// <typeparam name="TEnum">The enum type.</typeparam>
    /// <param name="value">The enum value to convert.</param>
    /// <returns>The wire string literal, or the enum member name if no attribute is present.</returns>
    public static string ToWireString<TEnum>(this TEnum value)
        where TEnum : struct, Enum
    {
        return Cache<TEnum>.ToWire.TryGetValue(value, out string? wire) ? wire : value.ToString();
    }

    /// <summary>
    /// Parses a canonical wire string into the corresponding <typeparamref name="TEnum"/> value.
    /// </summary>
    /// <typeparam name="TEnum">The enum type.</typeparam>
    /// <param name="wire">The wire string literal to parse.</param>
    /// <returns>The matching enum value.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="wire"/> is not a known wire literal for <typeparamref name="TEnum"/>.</exception>
    public static TEnum ParseWireString<TEnum>(string wire)
        where TEnum : struct, Enum
    {
        if (Cache<TEnum>.FromWire.TryGetValue(wire, out TEnum value))
        {
            return value;
        }

        throw new ArgumentOutOfRangeException(nameof(wire), wire, $"Unknown wire literal for {typeof(TEnum).Name}.");
    }
}
