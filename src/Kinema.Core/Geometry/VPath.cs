namespace Kinema;

/// <summary>One continuous piece of a path: a start point followed by cubic Bézier segments (control 1, control 2, end), so Points.Length == 1 + 3 × CurveCount.</summary>
public sealed class SubPath
{
    public Vec2[] Points { get; }
    public bool Closed { get; }
    public SubPath(Vec2[] points, bool closed)
    {
        if (points.Length == 0 || (points.Length - 1) % 3 != 0) throw new ArgumentException("A sub-path needs 1 + 3n points.");
        Points = points; Closed = closed;
    }
    public int CurveCount => (Points.Length - 1) / 3;
    public Vec2 Start => Points[0];
    public Vec2 End => Points[^1];
}

/// <summary>Immutable vector geometry built from cubic Bézier curves. Every shape is a VPath.</summary>
public sealed class VPath
{
    public static readonly VPath Empty = new(Array.Empty<SubPath>());
    public IReadOnlyList<SubPath> SubPaths => subs;
    readonly SubPath[] subs;

    public VPath(IEnumerable<SubPath> subPaths) { subs = subPaths.ToArray(); }
    public bool IsEmpty => subs.Length == 0;
    public int CurveCount { get { int n = 0; foreach (var s in subs) n += s.CurveCount; return n; } }

    /// <summary>Returns the path with every point passed through <paramref name="f"/>.</summary>
    public VPath Map(Func<Vec2, Vec2> f)
    {
        if (IsEmpty) return this;
        var r = new SubPath[subs.Length];
        for (int i = 0; i < subs.Length; i++)
        {
            var src = subs[i].Points; var dst = new Vec2[src.Length];
            for (int j = 0; j < src.Length; j++) dst[j] = f(src[j]);
            r[i] = new SubPath(dst, subs[i].Closed);
        }
        return new VPath(r);
    }

    /// <summary>Bounding box of the control points, or null for an empty path.</summary>
    public (Vec2 Min, Vec2 Max)? Bounds()
    {
        if (IsEmpty) return null;
        double x0 = double.MaxValue, y0 = double.MaxValue, x1 = double.MinValue, y1 = double.MinValue;
        foreach (var s in subs) foreach (var p in s.Points)
        { if (p.X < x0) x0 = p.X; if (p.Y < y0) y0 = p.Y; if (p.X > x1) x1 = p.X; if (p.Y > y1) y1 = p.Y; }
        return (new Vec2(x0, y0), new Vec2(x1, y1));
    }

    // ---------- Bézier helpers ----------
    internal static Vec2 Bezier(Vec2 a, Vec2 b, Vec2 c, Vec2 d, double t)
    {
        var u = 1 - t;
        return a * (u * u * u) + b * (3 * u * u * t) + c * (3 * u * t * t) + d * (t * t * t);
    }

    /// <summary>Sub-curve of a cubic between parameters t0 and t1.</summary>
    internal static (Vec2, Vec2, Vec2, Vec2) SubCurve(Vec2 a, Vec2 b, Vec2 c, Vec2 d, double t0, double t1)
    {
        if (t0 <= 0 && t1 >= 1) return (a, b, c, d);
        // split at t1, keep the left part, then split that at t0/t1 and keep the right part
        var (l0, l1, l2, l3) = SplitLeft(a, b, c, d, t1);
        if (t1 <= 1e-12) return (l0, l0, l0, l0);
        var s = t0 / t1;
        return SplitRight(l0, l1, l2, l3, s);
    }
    static (Vec2, Vec2, Vec2, Vec2) SplitLeft(Vec2 a, Vec2 b, Vec2 c, Vec2 d, double t)
    {
        var ab = Vec2.Lerp(a, b, t); var bc = Vec2.Lerp(b, c, t); var cd = Vec2.Lerp(c, d, t);
        var abc = Vec2.Lerp(ab, bc, t); var bcd = Vec2.Lerp(bc, cd, t); var p = Vec2.Lerp(abc, bcd, t);
        return (a, ab, abc, p);
    }
    static (Vec2, Vec2, Vec2, Vec2) SplitRight(Vec2 a, Vec2 b, Vec2 c, Vec2 d, double t)
    {
        var ab = Vec2.Lerp(a, b, t); var bc = Vec2.Lerp(b, c, t); var cd = Vec2.Lerp(c, d, t);
        var abc = Vec2.Lerp(ab, bc, t); var bcd = Vec2.Lerp(bc, cd, t); var p = Vec2.Lerp(abc, bcd, t);
        return (p, bcd, cd, d);
    }

    /// <summary>The portion of the path between proportions <paramref name="from"/> and <paramref name="to"/> (0–1), measured in curves. Used by Create/Write.</summary>
    public VPath Partial(double from, double to)
    {
        from = Math.Clamp(from, 0, 1); to = Math.Clamp(to, 0, 1);
        if (from <= 0 && to >= 1) return this;
        int total = CurveCount;
        if (total == 0 || to <= from) return Empty;
        double a = from * total, b = to * total;
        var result = new List<SubPath>();
        int offset = 0;
        foreach (var s in subs)
        {
            int n = s.CurveCount; double lo = Math.Max(a - offset, 0), hi = Math.Min(b - offset, n);
            if (hi > lo && n > 0)
            {
                var pts = new List<Vec2>();
                int first = (int)Math.Floor(lo), last = Math.Min((int)Math.Ceiling(hi) - 1, n - 1);
                for (int k = first; k <= last; k++)
                {
                    double t0 = Math.Max(lo - k, 0), t1 = Math.Min(hi - k, 1);
                    var p = s.Points;
                    var (q0, q1, q2, q3) = SubCurve(p[3 * k], p[3 * k + 1], p[3 * k + 2], p[3 * k + 3], t0, t1);
                    if (pts.Count == 0) pts.Add(q0);
                    pts.Add(q1); pts.Add(q2); pts.Add(q3);
                }
                if (pts.Count > 1) result.Add(new SubPath(pts.ToArray(), s.Closed && lo <= 0 && hi >= n));
            }
            offset += n;
        }
        return new VPath(result);
    }

    // ---------- arc length ----------
    double[]? lengthTable; // cumulative lengths per curve, flattened over sub-paths

    /// <summary>Approximate total length of the path.</summary>
    public double Length() { var t = LengthTable(); return t.Length == 0 ? 0 : t[^1]; }

    double[] LengthTable()
    {
        if (lengthTable != null) return lengthTable;
        var list = new List<double>(); double acc = 0;
        foreach (var s in subs)
            for (int k = 0; k < s.CurveCount; k++)
            {
                var p = s.Points; var prev = p[3 * k];
                for (int i = 1; i <= 16; i++) { var q = Bezier(p[3 * k], p[3 * k + 1], p[3 * k + 2], p[3 * k + 3], i / 16.0); acc += (q - prev).Length; prev = q; }
                list.Add(acc);
            }
        return lengthTable = list.ToArray();
    }

    /// <summary>The point a fraction <paramref name="t"/> (0–1) of the way along the path, by arc length.</summary>
    public Vec2 PointAt(double t)
    {
        if (IsEmpty) return Vec2.Zero;
        var table = LengthTable();
        if (table.Length == 0) return subs[0].Start;
        var target = Math.Clamp(t, 0, 1) * table[^1];
        int idx = Array.BinarySearch(table, target); if (idx < 0) idx = ~idx; idx = Math.Min(idx, table.Length - 1);
        double start = idx == 0 ? 0 : table[idx - 1], len = table[idx] - start;
        double local = len < 1e-12 ? 0 : (target - start) / len;
        int k = idx;
        foreach (var s in subs)
        {
            if (k < s.CurveCount) { var p = s.Points; return Bezier(p[3 * k], p[3 * k + 1], p[3 * k + 2], p[3 * k + 3], local); }
            k -= s.CurveCount;
        }
        return subs[^1].End;
    }

    /// <summary>Unit tangent direction at fraction <paramref name="t"/> along the path.</summary>
    public Vec2 TangentAt(double t)
    {
        const double h = 1e-3;
        var a = PointAt(Math.Max(0, t - h)); var b = PointAt(Math.Min(1, t + h));
        return (b - a).Normalized();
    }

    // ---------- interpolation / morphing ----------

    /// <summary>Makes two paths structurally identical (same sub-path and curve counts) so they can be interpolated point by point.</summary>
    public static (VPath, VPath) Align(VPath a, VPath b)
    {
        if (a.IsEmpty && b.IsEmpty) return (a, b);
        if (a.IsEmpty) a = Degenerate(b);
        if (b.IsEmpty) b = Degenerate(a);
        int n = Math.Max(a.subs.Length, b.subs.Length);
        var sa = PadSubPaths(a.subs, n); var sb = PadSubPaths(b.subs, n);
        var ra = new SubPath[n]; var rb = new SubPath[n];
        for (int i = 0; i < n; i++)
        {
            var a1 = sa[i]; var b1 = sb[i];
            bool loops = IsLoop(a1) && IsLoop(b1);
            if (loops)
            {
                double aa = SignedArea(a1), ab = SignedArea(b1);
                if (Math.Abs(aa) > 1e-9 && Math.Abs(ab) > 1e-9 && Math.Sign(aa) != Math.Sign(ab)) b1 = Reverse(b1);
            }
            int m = Math.Max(a1.CurveCount, b1.CurveCount);
            ra[i] = Subdivide(a1, m); rb[i] = Subdivide(b1, m);
            if (loops) rb[i] = BestRotation(ra[i], rb[i]);
        }
        return (new VPath(ra), new VPath(rb));
    }

    static bool IsLoop(SubPath s) => s.CurveCount > 0 && (s.Start - s.End).Length < 1e-6 * Math.Max(1, s.Points.Max(p => Math.Abs(p.X) + Math.Abs(p.Y)));

    static double SignedArea(SubPath s)
    {
        double a = 0; var p = s.Points;
        for (int k = 0; k + 3 < p.Length; k += 3) a += Vec2.Cross(p[k], p[k + 3]);
        return a / 2;
    }

    static SubPath Reverse(SubPath s) { var p = (Vec2[])s.Points.Clone(); Array.Reverse(p); return new SubPath(p, s.Closed); }

    /// <summary>Cycles a closed loop's starting curve so its anchors line up best with <paramref name="a"/> (avoids twisting during morphs).</summary>
    static SubPath BestRotation(SubPath a, SubPath b)
    {
        int n = b.CurveCount;
        if (n < 2 || a.CurveCount != n) return b;
        var pa = a.Points; var pb = b.Points;
        // compare relative to each loop's centre so the shift between shapes doesn't dominate
        var ca = Centroid(a); var cb = Centroid(b);
        int best = 0; double bestCost = double.MaxValue;
        for (int k = 0; k < n; k++)
        {
            double cost = 0;
            for (int j = 0; j < n; j++) { var d = (pa[3 * j] - ca) - (pb[3 * ((j + k) % n)] - cb); cost += d.X * d.X + d.Y * d.Y; }
            if (cost < bestCost) { bestCost = cost; best = k; }
        }
        if (best == 0) return b;
        var pts = new Vec2[pb.Length];
        pts[0] = pb[3 * best];
        for (int j = 0; j < n; j++)
        {
            int src = (j + best) % n;
            pts[3 * j + 1] = pb[3 * src + 1]; pts[3 * j + 2] = pb[3 * src + 2]; pts[3 * j + 3] = pb[3 * src + 3];
        }
        return new SubPath(pts, b.Closed);
    }

    static VPath Degenerate(VPath shape)
    {
        var bb = shape.Bounds()!.Value; var c = (bb.Min + bb.Max) / 2;
        return new VPath(new[] { new SubPath(new[] { c, c, c, c }, false) });
    }

    static SubPath[] PadSubPaths(SubPath[] s, int n)
    {
        if (s.Length == n) return s;
        // extra sub-paths grow out of a point at the end of an existing piece, spread evenly
        var r = new SubPath[n];
        for (int i = 0; i < n; i++)
        {
            int src = (int)((long)i * s.Length / n);
            bool isNew = i > 0 && (int)((long)(i - 1) * s.Length / n) == src;
            if (!isNew) r[i] = s[src];
            else { var c = Centroid(s[src]); r[i] = new SubPath(new[] { c, c, c, c }, false); }
        }
        return r;
    }

    static Vec2 Centroid(SubPath s) { var sum = Vec2.Zero; foreach (var p in s.Points) sum += p; return sum / s.Points.Length; }

    static SubPath Subdivide(SubPath s, int target)
    {
        int c = s.CurveCount;
        if (c == target) return s;
        var p = s.Points;
        if (c == 0)
        {
            var pts0 = new Vec2[1 + 3 * target]; Array.Fill(pts0, p[0]); return new SubPath(pts0, s.Closed);
        }
        var pts = new List<Vec2>(1 + 3 * target) { p[0] };
        for (int k = 0; k < c; k++)
        {
            int pieces = (int)((long)(k + 1) * target / c) - (int)((long)k * target / c);
            for (int j = 0; j < pieces; j++)
            {
                var (_, q1, q2, q3) = SubCurve(p[3 * k], p[3 * k + 1], p[3 * k + 2], p[3 * k + 3], (double)j / pieces, (double)(j + 1) / pieces);
                pts.Add(q1); pts.Add(q2); pts.Add(q3);
            }
        }
        return new SubPath(pts.ToArray(), s.Closed);
    }

    /// <summary>Point-by-point interpolation between two aligned paths (see <see cref="Align"/>).</summary>
    public static VPath Lerp(VPath a, VPath b, double t)
    {
        if (t <= 0) return a;
        if (t >= 1) return b;
        var r = new SubPath[a.subs.Length];
        for (int i = 0; i < r.Length; i++)
        {
            var pa = a.subs[i].Points; var pb = b.subs[i].Points; var dst = new Vec2[pa.Length];
            for (int j = 0; j < dst.Length; j++) dst[j] = Vec2.Lerp(pa[j], pb[j], t);
            r[i] = new SubPath(dst, t < 0.5 ? a.subs[i].Closed : b.subs[i].Closed);
        }
        return new VPath(r);
    }

    /// <summary>Same shape, traversed in the opposite direction.</summary>
    public VPath Reversed()
    {
        var r = new SubPath[subs.Length];
        for (int i = 0; i < subs.Length; i++) { var p = (Vec2[])subs[subs.Length - 1 - i].Points.Clone(); Array.Reverse(p); r[i] = new SubPath(p, subs[subs.Length - 1 - i].Closed); }
        return new VPath(r);
    }

    public static VPath Concat(IEnumerable<VPath> paths) => new(paths.SelectMany(p => p.subs));
}

/// <summary>Builds a <see cref="VPath"/> step by step, like a pen.</summary>
public sealed class PathBuilder
{
    readonly List<SubPath> done = new();
    List<Vec2>? cur;
    Vec2 last;

    public PathBuilder MoveTo(Vec2 p) { Flush(false); cur = new List<Vec2> { p }; last = p; return this; }
    public PathBuilder LineTo(Vec2 p)
    {
        Ensure(); cur!.Add(Vec2.Lerp(last, p, 1 / 3.0)); cur.Add(Vec2.Lerp(last, p, 2 / 3.0)); cur.Add(p); last = p; return this;
    }
    public PathBuilder QuadTo(Vec2 c, Vec2 p)
    {
        Ensure(); cur!.Add(last + (c - last) * (2 / 3.0)); cur.Add(p + (c - p) * (2 / 3.0)); cur.Add(p); last = p; return this;
    }
    public PathBuilder CubicTo(Vec2 c1, Vec2 c2, Vec2 p) { Ensure(); cur!.Add(c1); cur.Add(c2); cur.Add(p); last = p; return this; }

    /// <summary>Adds a circular arc around <paramref name="center"/> from <paramref name="startAngle"/> sweeping <paramref name="sweep"/> radians. Starts a new sub-path if none is open.</summary>
    public PathBuilder ArcTo(Vec2 center, double radius, double startAngle, double sweep)
    {
        int segs = Math.Max(1, (int)Math.Ceiling(Math.Abs(sweep) / (Math.PI / 2) - 1e-9));
        double step = sweep / segs, k = 4.0 / 3.0 * Math.Tan(step / 4);
        var p0 = center + Vec2.Polar(radius, startAngle);
        if (cur == null) MoveTo(p0); else if ((p0 - last).Length > 1e-9) LineTo(p0);
        for (int i = 0; i < segs; i++)
        {
            double a0 = startAngle + i * step, a1 = a0 + step;
            var s = center + Vec2.Polar(radius, a0); var e = center + Vec2.Polar(radius, a1);
            var c1 = s + Vec2.Polar(radius * k, a0 + Math.PI / 2); var c2 = e - Vec2.Polar(radius * k, a1 + Math.PI / 2);
            CubicTo(c1, c2, e);
        }
        return this;
    }

    public PathBuilder Close()
    {
        if (cur != null && cur.Count > 0)
        {
            if ((cur[0] - last).Length > 1e-9) LineTo(cur[0]);
            Flush(true);
        }
        return this;
    }

    void Ensure() { if (cur == null) { cur = new List<Vec2> { last }; } }
    void Flush(bool closed)
    {
        if (cur != null && cur.Count > 1) done.Add(new SubPath(cur.ToArray(), closed));
        cur = null;
    }
    public VPath Build() { Flush(false); return new VPath(done); }

    /// <summary>A polyline (optionally closed) through the given points.</summary>
    public static VPath Polyline(IReadOnlyList<Vec2> pts, bool closed)
    {
        var b = new PathBuilder();
        if (pts.Count == 0) return VPath.Empty;
        b.MoveTo(pts[0]);
        for (int i = 1; i < pts.Count; i++) b.LineTo(pts[i]);
        if (closed) b.Close();
        return b.Build();
    }

    /// <summary>A smooth curve passing through every point (Catmull-Rom spline).</summary>
    public static VPath Smooth(IReadOnlyList<Vec2> pts, bool closed = false)
    {
        int n = pts.Count;
        if (n < 2) return VPath.Empty;
        if (n == 2) return Polyline(pts, false);
        var b = new PathBuilder().MoveTo(pts[0]);
        Vec2 P(int i) => closed ? pts[((i % n) + n) % n] : pts[Math.Clamp(i, 0, n - 1)];
        int segs = closed ? n : n - 1;
        for (int i = 0; i < segs; i++)
        {
            Vec2 p0 = P(i - 1), p1 = P(i), p2 = P(i + 1), p3 = P(i + 2);
            b.CubicTo(p1 + (p2 - p0) / 6, p2 - (p3 - p1) / 6, p2);
        }
        if (closed) b.Close();
        return b.Build();
    }
}
