using System.Collections.Immutable;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Completion;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Host.Mef;
using Microsoft.CodeAnalysis.QuickInfo;
using Microsoft.CodeAnalysis.Text;

namespace Kinema.Scripting;

public sealed record CompletionEntry(string DisplayText, string FilterText, string SortText, string Kind, int SpanStart, int SpanLength, object Handle, bool Preselect);
public sealed record SignatureEntry(string Prefix, IReadOnlyList<string> Parameters, string Suffix, string? Documentation, string? ParameterDoc, int ActiveParameter);
public sealed record SignatureHelp(IReadOnlyList<SignatureEntry> Signatures, int ActiveSignature, int ArgumentListStart);

/// <summary>Roslyn-powered code intelligence for the editor: completion, quick info and signature help.</summary>
public sealed class ScriptWorkspace
{
    readonly AdhocWorkspace workspace;
    readonly DocumentId docId;
    readonly object gate = new();

    public ScriptWorkspace()
    {
        var host = MefHostServices.Create(MefHostServices.DefaultAssemblies);
        workspace = new AdhocWorkspace(host);
        var pid = ProjectId.CreateNewId();
        var info = ProjectInfo.Create(pid, VersionStamp.Create(), "Script", "KinemaScript", LanguageNames.CSharp,
            compilationOptions: ScriptCompiler.CompilationOptions, parseOptions: ScriptCompiler.ParseOptions, metadataReferences: ScriptCompiler.References);
        var sol = workspace.CurrentSolution.AddProject(info);
        sol = sol.AddDocument(DocumentId.CreateNewId(pid), "usings.cs", SourceText.From(ScriptCompiler.GlobalUsings));
        docId = DocumentId.CreateNewId(pid);
        sol = sol.AddDocument(docId, Api.ScriptFileName, SourceText.From(""));
        workspace.TryApplyChanges(sol);
    }

    /// <summary>Warms up Roslyn so the first completion is fast.</summary>
    public async Task WarmUpAsync()
    {
        var doc = WithText("Play(Create(new Circle()));\nnew Square().");
        await GetCompletionsAsync(doc, doc.GetTextAsync().Result.Length, '.');
    }

    Document WithText(string text)
    {
        lock (gate)
        {
            var sol = workspace.CurrentSolution.WithDocumentText(docId, SourceText.From(text));
            workspace.TryApplyChanges(sol);
            return workspace.CurrentSolution.GetDocument(docId)!;
        }
    }

    public Document Update(string text) => WithText(text);

    public static bool ShouldTrigger(Document doc, int caret, char typed)
    {
        var svc = CompletionService.GetService(doc);
        if (svc == null) return false;
        var text = doc.GetTextAsync().Result;
        return svc.ShouldTriggerCompletion(text, caret, CompletionTrigger.CreateInsertionTrigger(typed));
    }

    public async Task<IReadOnlyList<CompletionEntry>> GetCompletionsAsync(Document doc, int caret, char? typed, CancellationToken ct = default)
    {
        var svc = CompletionService.GetService(doc);
        if (svc == null) return Array.Empty<CompletionEntry>();
        var trigger = typed is { } c ? CompletionTrigger.CreateInsertionTrigger(c) : CompletionTrigger.Invoke;
        var list = await svc.GetCompletionsAsync(doc, caret, trigger, cancellationToken: ct).ConfigureAwait(false);
        if (list == null) return Array.Empty<CompletionEntry>();
        return list.ItemsList
            // an inline description names the namespace that would have to be added first: more noise than help in a short script
            .Where(i => i.InlineDescription.Length == 0)
            .Where(i => !i.DisplayText.StartsWith("<") && !i.DisplayText.StartsWith("__"))
            .Select(i => new CompletionEntry(i.DisplayTextPrefix + i.DisplayText + i.DisplayTextSuffix, i.FilterText, i.SortText, KindOf(i.Tags), i.Span.Start, i.Span.Length, (doc, i), i.Rules.MatchPriority > 0))
            .ToList();
    }

    static string KindOf(ImmutableArray<string> tags)
    {
        foreach (var t in tags)
            switch (t)
            {
                case "Class": case "Structure": case "Interface": case "Enum": case "Delegate": case "Record": case "RecordStruct": return t;
                case "Method": case "ExtensionMethod": return "Method";
                case "Property": case "Field": case "Constant": case "EnumMember": case "Event": return t;
                case "Local": case "Parameter": case "RangeVariable": return "Local";
                case "Keyword": return "Keyword";
                case "Namespace": return "Namespace";
                case "Snippet": return "Snippet";
            }
        return "Other";
    }

    public async Task<string> GetDescriptionAsync(CompletionEntry entry, CancellationToken ct = default)
    {
        var (doc, item) = ((Document, CompletionItem))entry.Handle;
        var svc = CompletionService.GetService(doc);
        if (svc == null) return "";
        var d = await svc.GetDescriptionAsync(doc, item, ct).ConfigureAwait(false);
        return d?.Text ?? "";
    }

    /// <summary>The text change to apply when an item is chosen (span relative to the document the list was computed for).</summary>
    public async Task<(int start, int length, string newText)> GetChangeAsync(CompletionEntry entry, CancellationToken ct = default)
    {
        var (doc, item) = ((Document, CompletionItem))entry.Handle;
        var svc = CompletionService.GetService(doc)!;
        var change = await svc.GetChangeAsync(doc, item, cancellationToken: ct).ConfigureAwait(false);
        return (change.TextChange.Span.Start, change.TextChange.Span.Length, change.TextChange.NewText ?? "");
    }

    /// <summary>Hover information for the symbol at a position.</summary>
    public async Task<string?> GetQuickInfoAsync(Document doc, int position, CancellationToken ct = default)
    {
        var svc = QuickInfoService.GetService(doc);
        if (svc == null) return null;
        var info = await svc.GetQuickInfoAsync(doc, position, ct).ConfigureAwait(false);
        if (info == null) return null;
        var sb = new StringBuilder();
        foreach (var s in info.Sections)
        {
            if (s.Text.Length == 0) continue;
            if (sb.Length > 0) sb.Append('\n');
            sb.Append(s.Text);
        }
        return sb.Length == 0 ? null : sb.ToString();
    }

    /// <summary>The symbol at a position (used for F1 help).</summary>
    public async Task<ISymbol?> GetSymbolAsync(Document doc, int position, CancellationToken ct = default)
    {
        var model = await doc.GetSemanticModelAsync(ct).ConfigureAwait(false);
        var root = await doc.GetSyntaxRootAsync(ct).ConfigureAwait(false);
        if (model == null || root == null) return null;
        var token = root.FindToken(Math.Max(0, Math.Min(position, root.FullSpan.End - 1)));
        var node = token.Parent;
        while (node != null)
        {
            var info = model.GetSymbolInfo(node, ct);
            var sym = info.Symbol ?? info.CandidateSymbols.FirstOrDefault();
            if (sym != null) return sym;
            var decl = model.GetDeclaredSymbol(node, ct);
            if (decl != null) return decl;
            if (node is StatementSyntax) break;
            node = node.Parent;
        }
        return null;
    }

    /// <summary>Parameter hints for the call the caret is inside.</summary>
    public async Task<SignatureHelp?> GetSignatureHelpAsync(Document doc, int position, CancellationToken ct = default)
    {
        var root = await doc.GetSyntaxRootAsync(ct).ConfigureAwait(false);
        var model = await doc.GetSemanticModelAsync(ct).ConfigureAwait(false);
        if (root == null || model == null || position <= 0) return null;
        var token = root.FindToken(position - 1);
        var argList = token.Parent?.AncestorsAndSelf().OfType<BaseArgumentListSyntax>()
            .FirstOrDefault(a => a.OpenToken().Span.End <= position && (a.CloseToken().IsMissing || position <= a.CloseToken().SpanStart));
        if (argList == null) return null;

        IEnumerable<IMethodSymbol> methods;
        IMethodSymbol? chosen = null;
        switch (argList.Parent)
        {
            case InvocationExpressionSyntax inv:
                methods = model.GetMemberGroup(inv.Expression, ct).OfType<IMethodSymbol>();
                chosen = model.GetSymbolInfo(inv, ct).Symbol as IMethodSymbol;
                break;
            case BaseObjectCreationExpressionSyntax oc:
                var type = model.GetTypeInfo(oc, ct).Type as INamedTypeSymbol;
                methods = type?.InstanceConstructors.Where(c => c.DeclaredAccessibility == Accessibility.Public) ?? Enumerable.Empty<IMethodSymbol>();
                chosen = model.GetSymbolInfo(oc, ct).Symbol as IMethodSymbol;
                break;
            default: return null;
        }
        var list = methods.Distinct<IMethodSymbol>(SymbolEqualityComparer.Default).ToList();
        if (list.Count == 0) return null;

        int argIndex = 0;
        foreach (var sep in argList.Arguments.GetSeparators()) if (sep.SpanStart < position) argIndex++;
        // a named argument selects the parameter by name
        string? namedArg = null;
        if (argIndex < argList.Arguments.Count && argList.Arguments[argIndex].NameColon is { } nc) namedArg = nc.Name.Identifier.ValueText;

        int active = chosen != null ? list.FindIndex(m => SymbolEqualityComparer.Default.Equals(m, chosen)) : -1;
        if (active < 0) active = list.FindIndex(m => m.Parameters.Length > argIndex || (m.Parameters.Length > 0 && m.Parameters[^1].IsParams));
        if (active < 0) active = 0;

        var fmt = new SymbolDisplayFormat(
            typeQualificationStyle: SymbolDisplayTypeQualificationStyle.NameOnly,
            genericsOptions: SymbolDisplayGenericsOptions.IncludeTypeParameters,
            parameterOptions: SymbolDisplayParameterOptions.IncludeType | SymbolDisplayParameterOptions.IncludeName | SymbolDisplayParameterOptions.IncludeDefaultValue | SymbolDisplayParameterOptions.IncludeParamsRefOut,
            miscellaneousOptions: SymbolDisplayMiscellaneousOptions.UseSpecialTypes | SymbolDisplayMiscellaneousOptions.IncludeNullableReferenceTypeModifier);

        var sigs = list.Select(m =>
        {
            var ps = m.Parameters.Select(p => p.ToDisplayString(fmt)).ToList();
            int ap = namedArg != null ? m.Parameters.ToList().FindIndex(p => p.Name == namedArg) : Math.Min(argIndex, m.Parameters.Length - 1);
            if (ap >= 0 && m.Parameters.Length > 0 && argIndex >= m.Parameters.Length && !m.Parameters[^1].IsParams && namedArg == null) ap = -1;
            var name = m.MethodKind == MethodKind.Constructor ? m.ContainingType.Name : m.Name;
            var ret = m.MethodKind == MethodKind.Constructor ? "new " : m.ReturnType.ToDisplayString(fmt) + " ";
            var (summary, paramDocs) = Docs.Parse(m.GetDocumentationCommentXml(cancellationToken: ct));
            string? pdoc = ap >= 0 && ap < m.Parameters.Length && paramDocs.TryGetValue(m.Parameters[ap].Name, out var pd) ? $"{m.Parameters[ap].Name}: {pd}" : null;
            return new SignatureEntry(ret + name + "(", ps, ")", summary, pdoc, ap);
        }).ToList();
        return new SignatureHelp(sigs, active, argList.SpanStart);
    }
}

static class SyntaxExt
{
    public static SyntaxToken OpenToken(this BaseArgumentListSyntax a) => a switch { ArgumentListSyntax x => x.OpenParenToken, BracketedArgumentListSyntax b => b.OpenBracketToken, _ => default };
    public static SyntaxToken CloseToken(this BaseArgumentListSyntax a) => a switch { ArgumentListSyntax x => x.CloseParenToken, BracketedArgumentListSyntax b => b.CloseBracketToken, _ => default };
}

/// <summary>Small XML-doc helper.</summary>
public static class Docs
{
    public static (string? summary, Dictionary<string, string> parameters) Parse(string? xml)
    {
        var ps = new Dictionary<string, string>();
        if (string.IsNullOrWhiteSpace(xml)) return (null, ps);
        try
        {
            var x = System.Xml.Linq.XElement.Parse(xml.Trim().StartsWith("<member") ? xml : "<member>" + xml + "</member>");
            var summary = x.Element("summary") is { } s ? Flatten(s) : null;
            foreach (var p in x.Elements("param")) if (p.Attribute("name")?.Value is { } n) ps[n] = Flatten(p);
            var remarks = x.Element("remarks") is { } r ? Flatten(r) : null;
            if (remarks != null) summary = summary == null ? remarks : summary + "\n" + remarks;
            return (summary, ps);
        }
        catch { return (null, ps); }
    }

    public static string Flatten(System.Xml.Linq.XElement e)
    {
        var sb = new StringBuilder();
        foreach (var n in e.Nodes())
        {
            if (n is System.Xml.Linq.XText t) sb.Append(t.Value);
            else if (n is System.Xml.Linq.XElement el)
            {
                if (el.Name == "see" || el.Name == "seealso") sb.Append(Short(el.Attribute("cref")?.Value ?? el.Attribute("langword")?.Value ?? el.Value));
                else if (el.Name == "paramref" || el.Name == "typeparamref") sb.Append(el.Attribute("name")?.Value);
                else if (el.Name == "c" || el.Name == "code") sb.Append('`').Append(el.Value).Append('`');
                else sb.Append(Flatten(el));
            }
        }
        return System.Text.RegularExpressions.Regex.Replace(sb.ToString(), @"\s+", " ").Trim();
    }
    static string Short(string cref) { var s = cref.Contains(':') ? cref[(cref.IndexOf(':') + 1)..] : cref; s = s.Split('(')[0]; var parts = s.Split('.'); return parts.Length >= 2 ? parts[^1] : s; }
}
