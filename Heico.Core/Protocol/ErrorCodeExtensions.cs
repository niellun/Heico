using System.ComponentModel;
using System.Reflection;

namespace Heico.Core.Protocol;

public static class ErrorCodeExtensions
{
    // Text of the code, taken from the Description attribute next to it in
    // ErrorCode, so that the code alone can travel over the network and both
    // sides still log a readable reason.
    public static string GetDescription(this ErrorCode code)
    {
        return Descriptions.TryGetValue(code, out var description)
            ? description
            : Descriptions[ErrorCode.Unknown];
    }

    // Read once, on first use: reading attributes goes through reflection,
    // which is too slow to repeat for every error. A code without the
    // attribute gets its name, so a forgotten description is still readable.
    private static readonly Dictionary<ErrorCode, string> Descriptions = typeof(ErrorCode)
        .GetFields(BindingFlags.Public | BindingFlags.Static)
        .ToDictionary(
            field => (ErrorCode)field.GetValue(null)!,
            field => field.GetCustomAttribute<DescriptionAttribute>()?.Description ?? field.Name);
}
