#nullable enable
using System;

namespace LGame.Game.Entities.Motion
{
    /// <summary>
    /// 三维位置或偏移的最小值类型。X/Z 是平面坐标，Y 是高度；
    /// Y 的来源由各层约定：逻辑位置与视觉位置的 Y 都只能来自地形 provider。
    /// </summary>
    public readonly struct Vec3 : IEquatable<Vec3>
    {
        public Vec3(float x, float y, float z)
        {
            X = x;
            Y = y;
            Z = z;
        }

        public float X { get; }

        public float Y { get; }

        public float Z { get; }

        public static Vec3 Zero => new Vec3(0f, 0f, 0f);

        /// <summary>平面（XZ）长度，用于误差阈值与路径进度判断。</summary>
        public float LengthXZ => MathF.Sqrt(X * X + Z * Z);

        public static Vec3 operator +(Vec3 left, Vec3 right) =>
            new Vec3(left.X + right.X, left.Y + right.Y, left.Z + right.Z);

        public static Vec3 operator -(Vec3 left, Vec3 right) =>
            new Vec3(left.X - right.X, left.Y - right.Y, left.Z - right.Z);

        public static Vec3 operator *(Vec3 value, float scale) =>
            new Vec3(value.X * scale, value.Y * scale, value.Z * scale);

        public static float DistanceXZ(Vec3 left, Vec3 right)
        {
            float dx = left.X - right.X;
            float dz = left.Z - right.Z;
            return MathF.Sqrt(dx * dx + dz * dz);
        }

        public static Vec3 Lerp(Vec3 from, Vec3 to, float t) =>
            new Vec3(
                from.X + (to.X - from.X) * t,
                from.Y + (to.Y - from.Y) * t,
                from.Z + (to.Z - from.Z) * t);

        /// <summary>替换平面坐标，保留原高度。</summary>
        public Vec3 WithXZ(float x, float z) => new Vec3(x, Y, z);

        public bool Equals(Vec3 other) => X.Equals(other.X) && Y.Equals(other.Y) && Z.Equals(other.Z);

        public override bool Equals(object? obj) => obj is Vec3 other && Equals(other);

        public override int GetHashCode() => HashCode.Combine(X, Y, Z);

        public override string ToString() => $"({X:F3}, {Y:F3}, {Z:F3})";
    }
}
