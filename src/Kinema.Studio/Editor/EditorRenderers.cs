using Avalonia;
using Avalonia.Media;
using AvaloniaEdit;
using AvaloniaEdit.Document;
using AvaloniaEdit.Rendering;
using Kinema.Scripting;

namespace Kinema.Studio.Editor;

/// <summary>Draws wavy underlines under errors and warnings.</summary>
public sealed class DiagnosticRenderer : IBackgroundRenderer
{
    readonly TextEditor editor;
    readonly TextSegmentCollection<Marker> markers;
    public sealed class Marker : TextSegment { public ScriptDiagnostic Diagnostic = null!; }
    static readonly IPen ErrorPen = new Pen(Look.Error, 1.2).ToImmutable(), WarnPen = new Pen(Look.Brush("#d6b04c"), 1.2).ToImmutable();

    public DiagnosticRenderer(TextEditor editor)
    {
        this.editor = editor;
        markers = new TextSegmentCollection<Marker>(editor.Document);
    }
    public KnownLayer Layer => KnownLayer.Selection;

    public void Set(IEnumerable<ScriptDiagnostic> diags)
    {
        markers.Clear();
        var len = editor.Document.TextLength;
        foreach (var d in diags)
        {
            int start = Math.Clamp(d.Start, 0, len), length = Math.Clamp(Math.Max(d.Length, 1), 0, len - start);
            if (length == 0 && start > 0) { start--; length = 1; }
            markers.Add(new Marker { StartOffset = start, Length = length, Diagnostic = d });
        }
        editor.TextArea.TextView.InvalidateLayer(Layer);
    }

    public IEnumerable<ScriptDiagnostic> At(int offset) => markers.FindSegmentsContaining(offset).Select(m => m.Diagnostic);

    public void Draw(TextView textView, DrawingContext dc)
    {
        if (!textView.VisualLinesValid) return;
        var lines = textView.VisualLines;
        if (lines.Count == 0) return;
        int viewStart = lines[0].FirstDocumentLine.Offset, viewEnd = lines[^1].LastDocumentLine.EndOffset;
        foreach (var m in markers.FindOverlappingSegments(viewStart, viewEnd - viewStart))
        {
            var pen = m.Diagnostic.IsError ? ErrorPen : WarnPen;
            foreach (var r in BackgroundGeometryBuilder.GetRectsForSegment(textView, m))
            {
                var geo = new StreamGeometry();
                using (var ctx = geo.Open())
                {
                    double y = r.Bottom - 1, x = r.Left; bool up = true;
                    ctx.BeginFigure(new Point(x, y), false);
                    while (x < r.Right) { x += 2.5; ctx.LineTo(new Point(x, up ? y - 2.2 : y)); up = !up; }
                    ctx.EndFigure(false);
                }
                dc.DrawGeometry(null, pen, geo);
            }
        }
    }
}

/// <summary>Highlights the line whose animation is currently playing.</summary>
public sealed class PlayingLineRenderer : IBackgroundRenderer
{
    readonly TextEditor editor;
    public int Line { get; private set; }
    static readonly IBrush Fill = Look.Brush("#26f7d96f"), Bar = Look.Playing, ErrFill = Look.Brush("#30f2645a");
    public int ErrorLine { get; set; }
    public PlayingLineRenderer(TextEditor editor) { this.editor = editor; }
    public KnownLayer Layer => KnownLayer.Background;
    public void SetLine(int line)
    {
        if (line == Line) return;
        Line = line; editor.TextArea.TextView.InvalidateLayer(Layer);
    }
    public void Draw(TextView textView, DrawingContext dc)
    {
        Paint(textView, dc, ErrorLine, ErrFill, null);
        Paint(textView, dc, Line, Fill, Bar);
    }
    void Paint(TextView tv, DrawingContext dc, int line, IBrush fill, IBrush? bar)
    {
        if (line <= 0 || line > editor.Document.LineCount) return;
        var vl = tv.GetVisualLine(line);
        if (vl == null) return;
        var y = vl.VisualTop - tv.ScrollOffset.Y;
        dc.DrawRectangle(fill, null, new Rect(0, y, tv.Bounds.Width, vl.Height));
        if (bar != null) dc.DrawRectangle(bar, null, new Rect(-6, y, 3, vl.Height));
    }
}

/// <summary>Colours identifiers using Roslyn's semantic classification (types, methods, locals…).</summary>
public sealed class SemanticColorizer : DocumentColorizingTransformer
{
    readonly List<(int start, int end, IBrush brush)> spans = new();
    static readonly IBrush TypeBrush = Look.Brush("#4ec9b0"), MethodBrush = Look.Brush("#dcdcaa"), LocalBrush = Look.Brush("#9cdcfe");

    public void SetSpans(IEnumerable<(int start, int end, string kind)> items)
    {
        spans.Clear();
        foreach (var (s, e, k) in items)
        {
            IBrush? b = k switch
            {
                "class name" or "record class name" or "struct name" or "record struct name" or "enum name" or "interface name" or "delegate name" or "type parameter name" => TypeBrush,
                "method name" or "extension method name" => MethodBrush,
                "local name" or "parameter name" => LocalBrush,
                _ => null,
            };
            if (b != null) spans.Add((s, e, b));
        }
    }

    /// <summary>Keeps spans aligned while the user types, until fresh ones arrive.</summary>
    public void Shift(DocumentChangeEventArgs e)
    {
        for (int i = spans.Count - 1; i >= 0; i--)
        {
            var (s, en, b) = spans[i];
            if (en <= e.Offset) continue;
            if (s >= e.Offset + e.RemovalLength) { spans[i] = (s + e.InsertionLength - e.RemovalLength, en + e.InsertionLength - e.RemovalLength, b); continue; }
            spans.RemoveAt(i);
        }
    }

    protected override void ColorizeLine(DocumentLine line)
    {
        int ls = line.Offset, le = line.EndOffset;
        foreach (var (s, e, b) in spans)
        {
            if (e <= ls || s >= le) continue;
            ChangeLinePart(Math.Max(s, ls), Math.Min(e, le), el => el.TextRunProperties.SetForegroundBrush(b));
        }
    }
}
