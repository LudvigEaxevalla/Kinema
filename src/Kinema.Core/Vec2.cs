namespace Kinema;

/// <summary>A 2D point or direction in scene units. The visible frame is about 14.2 units wide and 8 units tall, with (0, 0) in the centre and +Y pointing up.</summary>
/// <remarks>You can write a tuple wherever a Vec2 is expected: <c>dot.MoveTo((2, 1))</c>.</remarks>
public readonly record struct Vec2(double X, double Y)
{
    public static readonly Vec2 Zero = new(0, 0);

    public static Vec2 operator +(Vec2 a, Vec2 b) => new(a.X + b.X, a.Y + b.Y);
    public static Vec2 operator -(Vec2 a, Vec2 b) => new(a.X - b.X, a.Y - b.Y);
    public static Vec2 operator -(Vec2 a) => new(-a.X, -a.Y);
    public static Vec2 operator *(Vec2 a, double s) => new(a.X * s, a.Y * s);
    public static Vec2 operator *(double s, Vec2 a) => new(a.X * s, a.Y * s);
    public static Vec2 operator /(Vec2 a, double s) => new(a.X / s, a.Y / s);

    public static implicit operator Vec2((double x, double y) t) => new(t.x, t.y);

    /// <summary>Distance from the origin.</summary>
    public double Length => Math.Sqrt(X * X + Y * Y);
    /// <summary>Angle in radians, measured counter-clockwise from +X.</summary>
    public double Angle => Math.Atan2(Y, X);

    /// <summary>Same direction, length 1 (or zero if this is zero).</summary>
    public Vec2 Normalized() { var l = Length; return l < 1e-12 ? Zero : this / l; }
    /// <summary>Rotates counter-clockwise by <paramref name="angle"/> radians around the origin.</summary>
    public Vec2 Rotate(double angle) { var c = Math.Cos(angle); var s = Math.Sin(angle); return new(X * c - Y * s, X * s + Y * c); }
    /// <summary>Rotates counter-clockwise by <paramref name="angle"/> radians around <paramref name="center"/>.</summary>
    public Vec2 RotateAbout(double angle, Vec2 center) => (this - center).Rotate(angle) + center;
    /// <summary>The vector rotated 90° counter-clockwise.</summary>
    public Vec2 Perpendicular() => new(-Y, X);

    public static double Dot(Vec2 a, Vec2 b) => a.X * b.X + a.Y * b.Y;
    public static double Cross(Vec2 a, Vec2 b) => a.X * b.Y - a.Y * b.X;
    public static double Distance(Vec2 a, Vec2 b) => (a - b).Length;
    /// <summary>Linear interpolation: t = 0 gives a, t = 1 gives b.</summary>
    public static Vec2 Lerp(Vec2 a, Vec2 b, double t) => new(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t);
    /// <summary>A point at distance <paramref name="radius"/> and angle <paramref name="angle"/> (radians) from the origin.</summary>
    public static Vec2 Polar(double radius, double angle) => new(radius * Math.Cos(angle), radius * Math.Sin(angle));

    public override string ToString() => $"({X:0.###}, {Y:0.###})";
}
