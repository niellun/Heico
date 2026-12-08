using System.Text.Json;

namespace Heico.Core.Common;

public static class JsonElementExtensions
{
    public static JsonElement Property(this JsonElement element, string name)
    {
        return element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out var value)
            ? value
            : default;
    }

    public static string ReadString(this JsonElement element, string name)
    {
        var value = element.Property(name);
        return value.ValueKind == JsonValueKind.String ? value.GetString()! : string.Empty;
    }

    public static int ReadInt(this JsonElement element, string name)
    {
        var value = element.Property(name);
        return value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out var number) ? number : 0;
    }

    public static long ReadLong(this JsonElement element, string name)
    {
        var value = element.Property(name);
        return value.ValueKind == JsonValueKind.Number && value.TryGetInt64(out var number) ? number : 0;
    }

    public static string[] ReadStrings(this JsonElement element, string name)
    {
        var value = element.Property(name);
        if (value.ValueKind != JsonValueKind.Array)
            return [];

        return value.EnumerateArray()
            .Where(item => item.ValueKind == JsonValueKind.String)
            .Select(item => item.GetString()!)
            .ToArray();
    }
}
