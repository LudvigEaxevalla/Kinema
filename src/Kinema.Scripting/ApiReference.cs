using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Kinema.Scripting;

public sealed record ApiMember(string Name, string Signature, string? Summary, string Kind);
public sealed record ApiType(string Name, string Kind, string Category, string? Summary, string? BaseType, IReadOnlyList<ApiMember> Members);

/// <summary>Builds a browsable API reference for Kinema.Core from its metadata and XML docs.</summary>
public static class ApiReference
{
    public static readonly string[] Categories = { "Script functions", "Objects", "Object methods", "Animations", "Values & colours", "Advanced" };

    static readonly HashSet<string> Advanced = new() { "Scene", "Renderer", "Exporter", "ExportOptions", "ExportFormat", "TimelineSegment", "Presentation", "PresentationStep", "SubPath", "VPath", "PathBuilder", "MobjectAnimation", "Updater", "Shape", "TransformMode", "TextAlign", "Fonts" };
    static readonly HashSet<string> Values = new() { "Vec2", "Color", "Ease", "Palette" };

    static readonly SymbolDisplayFormat Fmt = new(
        typeQualificationStyle: SymbolDisplayTypeQualificationStyle.NameOnly,
        genericsOptions: SymbolDisplayGenericsOptions.IncludeTypeParameters,
        memberOptions: SymbolDisplayMemberOptions.IncludeParameters | SymbolDisplayMemberOptions.IncludeType,
        parameterOptions: SymbolDisplayParameterOptions.IncludeType | SymbolDisplayParameterOptions.IncludeName | SymbolDisplayParameterOptions.IncludeDefaultValue | SymbolDisplayParameterOptions.IncludeParamsRefOut | SymbolDisplayParameterOptions.IncludeExtensionThis,
        propertyStyle: SymbolDisplayPropertyStyle.NameOnly,
        miscellaneousOptions: SymbolDisplayMiscellaneousOptions.UseSpecialTypes | SymbolDisplayMiscellaneousOptions.IncludeNullableReferenceTypeModifier);

    public static IReadOnlyList<ApiType> Build()
    {
        var core = ScriptCompiler.References.Last();
        var comp = CSharpCompilation.Create("ApiRef", references: ScriptCompiler.References);
        if (comp.GetAssemblyOrModuleSymbol(core) is not IAssemblySymbol asm) return Array.Empty<ApiType>();
        var ns = asm.GlobalNamespace.GetNamespaceMembers().FirstOrDefault(n => n.Name == "Kinema");
        if (ns == null) return Array.Empty<ApiType>();
        var mobject = ns.GetTypeMembers("Mobject").FirstOrDefault();
        var animation = ns.GetTypeMembers("Animation").FirstOrDefault();
        var list = new List<ApiType>();
        foreach (var t in ns.GetTypeMembers().Where(t => t.DeclaredAccessibility == Accessibility.Public && !t.Name.Contains('<')))
        {
            string cat;
            if (t.Name == "Api") cat = "Script functions";
            else if (t.Name == "MobjectExtensions") cat = "Object methods";
            else if (Advanced.Contains(t.Name)) cat = "Advanced";
            else if (Values.Contains(t.Name)) cat = "Values & colours";
            else if (Inherits(t, mobject)) cat = "Objects";
            else if (Inherits(t, animation)) cat = "Animations";
            else cat = "Advanced";
            var members = new List<ApiMember>();
            foreach (var m in t.GetMembers())
            {
                if (m.DeclaredAccessibility != Accessibility.Public || m.IsImplicitlyDeclared || m.Name.Contains('<')) continue;
                if (m is IMethodSymbol ms && (ms.MethodKind is MethodKind.PropertyGet or MethodKind.PropertySet or MethodKind.EventAdd or MethodKind.EventRemove or MethodKind.UserDefinedOperator or MethodKind.Conversion)) continue;
                if (m is IMethodSymbol { Name: "ToString" or "Equals" or "GetHashCode" or "Deconstruct" or "PrintMembers" or "<Clone>$" }) continue;
                if (m is INamedTypeSymbol) continue;
                var kind = m switch
                {
                    IMethodSymbol { MethodKind: MethodKind.Constructor } => "Constructor",
                    IMethodSymbol { IsExtensionMethod: true } => "Method",
                    IMethodSymbol => "Method",
                    IPropertySymbol => "Property",
                    IFieldSymbol { IsConst: true } => "Constant",
                    IFieldSymbol => "Field",
                    _ => "Other",
                };
                var sig = m.ToDisplayString(Fmt);
                if (m is IMethodSymbol { IsExtensionMethod: true } ext)
                {
                    // show extension methods the way they are used: obj.Name(args)
                    var ps = ext.Parameters.Skip(1).Select(p => p.ToDisplayString(Fmt));
                    var ret = ext.ReturnType is ITypeParameterSymbol ? "" : ext.ReturnType.ToDisplayString(Fmt) + " ";
                    sig = $"{ret}.{ext.Name}({string.Join(", ", ps)})";
                }
                if (m is IMethodSymbol { MethodKind: MethodKind.Constructor }) sig = "new " + t.Name + sig[sig.IndexOf('(')..];
                var (summary, _) = Docs.Parse(m.GetDocumentationCommentXml());
                members.Add(new ApiMember(m is IMethodSymbol { MethodKind: MethodKind.Constructor } ? t.Name : m.Name, sig, summary, kind));
            }
            if (t.Name == "MobjectExtensions")
                members.Add(new ApiMember("Animate", "AnimateBuilder Animate  (property on every object)", "Starts an animation of the changes you chain next: `Play(circle.Animate.Shift(Up).SetColor(Red))`.", "Property"));
            var order = new[] { "Constructor", "Method", "Property", "Field", "Constant", "Other" };
            members = members.OrderBy(x => Array.IndexOf(order, x.Kind)).ThenBy(x => x.Name).ToList();
            var (tsum, _) = Docs.Parse(t.GetDocumentationCommentXml());
            var kindName = t.TypeKind switch { TypeKind.Struct => "struct", TypeKind.Enum => "enum", TypeKind.Delegate => "delegate", _ => t.IsStatic ? "static class" : "class" };
            list.Add(new ApiType(t.Name, kindName, cat, tsum, t.BaseType is { SpecialType: SpecialType.None } b && b.Name != "Object" && b.Name != "ValueType" ? b.Name : null, members));
        }
        return list.OrderBy(t => Array.IndexOf(Categories, t.Category)).ThenBy(t => t.Name).ToList();
    }

    static bool Inherits(INamedTypeSymbol t, INamedTypeSymbol? b)
    {
        if (b == null) return false;
        for (var x = t; x != null; x = x.BaseType) if (SymbolEqualityComparer.Default.Equals(x, b)) return true;
        return false;
    }
}
