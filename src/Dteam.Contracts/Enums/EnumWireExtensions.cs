using System.Collections.Frozen;
using System.Reflection;
using System.Text.Json.Serialization;

namespace Dteam.Contracts.Enums;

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
                TEnum value = (TEnum)field.GetValue(null)!;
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
                TEnum value = (TEnum)field.GetValue(null)!;
                JsonStringEnumMemberNameAttribute? attr = field.GetCustomAttribute<JsonStringEnumMemberNameAttribute>();
                dict[attr?.Name ?? field.Name] = value;
            }

            return dict.ToFrozenDictionary(StringComparer.Ordinal);
        }
    }

    public static string ToWireString<TEnum>(this TEnum value)
        where TEnum : struct, Enum
    {
        return Cache<TEnum>.ToWire.TryGetValue(value, out string? wire) ? wire : value.ToString();
    }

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
