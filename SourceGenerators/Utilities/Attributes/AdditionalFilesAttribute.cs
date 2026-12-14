using System.Diagnostics.CodeAnalysis;
using System.Text.RegularExpressions;

namespace GodotSharp.SourceGenerators;

[AttributeUsage(AttributeTargets.Class, AllowMultiple = true)]
public sealed class AdditionalFilesAttribute([StringSyntax(StringSyntaxAttribute.Regex)] string pattern) : Attribute
{
    public Regex Regex { get; } = new(pattern, RegexOptions.IgnoreCase | RegexOptions.Compiled);
}
