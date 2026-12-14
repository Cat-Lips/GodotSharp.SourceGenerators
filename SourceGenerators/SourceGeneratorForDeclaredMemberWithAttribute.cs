using System.Reflection;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace GodotSharp.SourceGenerators;

using GeneratorContext = IncrementalGeneratorInitializationContext;

public abstract class SourceGeneratorForDeclaredMemberWithAttribute<TAttribute, TDeclarationSyntax> : SourceGeneratorForDeclaredMemberWithAttribute<TDeclarationSyntax>
    where TAttribute : Attribute
    where TDeclarationSyntax : MemberDeclarationSyntax
{
    protected override string AttributeType => typeof(TAttribute).FullName;
}

public abstract class SourceGeneratorForDeclaredMemberWithAttribute<TDeclarationSyntax> : IIncrementalGenerator
    where TDeclarationSyntax : MemberDeclarationSyntax
{
    private readonly string attributeType;
    private readonly string attributeName;

    protected abstract string AttributeType { get; }
    protected virtual IEnumerable<(string Name, string Source)> StaticSources => [];

    protected SourceGeneratorForDeclaredMemberWithAttribute()
    {
        attributeType = AttributeType.AddSuffix("Attribute");
        attributeName = attributeType.Split('.').Last().TrimSuffix("Attribute");
        if (!attributeType.Contains('.')) attributeType = $"Godot.{attributeType}";
    }

    public void Initialize(GeneratorContext context)
    {
        foreach (var (name, source) in StaticSources)
            context.RegisterPostInitializationOutput(x => x.AddSource($"{name}.g.cs", source));

        var syntaxProvider = context.SyntaxProvider.ForAttributeWithMetadataName(attributeType, IsSyntaxTarget, GetSyntaxTarget);
        var optionsProvider = context.AnalyzerConfigOptionsProvider;

        var additionalFilesRegex = GetType().GetCustomAttributes<AdditionalFilesAttribute>().Select(a => a.Regex).ToArray();
        if (additionalFilesRegex.Length is 0)
        {
            var myProviders = syntaxProvider.Combine(optionsProvider);
            context.RegisterImplementationSourceOutput(myProviders, (ctx, src) =>
                OnExecute(ctx, src.Left.Compilation, src.Left.Node, src.Left.Symbol, src.Left.Attribute, src.Right.GlobalOptions, null));
        }
        else
        {
            var additionalFilesProvider = context.AdditionalTextsProvider
                .Where(f => additionalFilesRegex.Any(r => r.IsMatch(f.Path))).Collect();
            var myProviders = syntaxProvider.Combine(optionsProvider).Combine(additionalFilesProvider);

            context.RegisterImplementationSourceOutput(myProviders, (ctx, src) =>
                OnExecute(ctx, src.Left.Left.Compilation, src.Left.Left.Node, src.Left.Left.Symbol, src.Left.Left.Attribute, src.Left.Right.GlobalOptions, src.Right));
        }

        bool IsSyntaxTarget(SyntaxNode node, CancellationToken _)
            => node is TDeclarationSyntax;

        static (Compilation Compilation, TDeclarationSyntax Node, ISymbol Symbol, AttributeData Attribute) GetSyntaxTarget(GeneratorAttributeSyntaxContext ctx, CancellationToken _)
            => (ctx.SemanticModel.Compilation, (TDeclarationSyntax)ctx.TargetNode, ctx.TargetSymbol, ctx.Attributes.Single());

        void OnExecute(SourceProductionContext context, Compilation compilation, TDeclarationSyntax node, ISymbol symbol, AttributeData attribute, AnalyzerConfigOptions options, IEnumerable<AdditionalText> xtras)
        {
            try
            {
                if (context.CancellationToken.IsCancellationRequested)
                    return;

                var (generatedCode, error) = _GenerateCode(compilation, node, symbol, attribute, options, xtras);

                if (generatedCode is null)
                {
                    var descriptor = new DiagnosticDescriptor(error.Id ?? attributeName, error.Title, error.Message, error.Category ?? "Usage", DiagnosticSeverity.Error, true);
                    var diagnostic = Diagnostic.Create(descriptor, attribute.ApplicationSyntaxReference.GetSyntax().GetLocation());
                    context.ReportDiagnostic(diagnostic);
                    return;
                }

                context.AddSource(GenerateFilename(symbol), generatedCode);
            }
            catch (Exception e)
            {
                Log.Error(e);
                throw;
            }
        }
    }

    protected abstract (string GeneratedCode, DiagnosticDetail Error) GenerateCode(Compilation compilation, SyntaxNode node, ISymbol symbol, AttributeData attribute, AnalyzerConfigOptions options, IEnumerable<AdditionalText> xtras);
    private (string GeneratedCode, DiagnosticDetail Error) _GenerateCode(Compilation compilation, SyntaxNode node, ISymbol symbol, AttributeData attribute, AnalyzerConfigOptions options, IEnumerable<AdditionalText> xtras)
    {
        try
        {
            return GenerateCode(compilation, node, symbol, attribute, options, xtras);
        }
        catch (Exception e)
        {
            Log.Error(e);
            return (null, InternalError(e));
        }

        static DiagnosticDetail InternalError(Exception e)
            => new() { Title = "Internal Error", Message = e.Message };
    }

    private const string Ext = ".g.cs";
    private const int MaxFileLength = 255;
    protected virtual string GenerateFilename(ISymbol symbol)
    {
        var gn = $"{Format(symbol)}{Ext}";
        Log.Debug($"Generated Filename ({gn.Length}): {gn}\n");
        return gn;

        static string Format(ISymbol symbol)
            => string.Join("_", $"{symbol}".Split(InvalidFileNameChars)).Truncate(MaxFileLength - Ext.Length);
    }

    private static readonly char[] InvalidFileNameChars =
    [
        '\"', '<', '>', '|', '\0',
        (char)1, (char)2, (char)3, (char)4, (char)5, (char)6, (char)7, (char)8, (char)9, (char)10,
        (char)11, (char)12, (char)13, (char)14, (char)15, (char)16, (char)17, (char)18, (char)19, (char)20,
        (char)21, (char)22, (char)23, (char)24, (char)25, (char)26, (char)27, (char)28, (char)29, (char)30,
        (char)31, ':', '*', '?', '\\', '/'
    ];
}
