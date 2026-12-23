using MBG.Core.Geometry;
using MBG.Core.Mathematics.FixedPoint;
using MBG.Core.Mathematics.Vectors;

namespace MBG.Game.Physics
{
    /// <summary>Contacts in world coordinates. Normal points from the second shape toward
    /// the first; moving the first by normal * depth separates them. Touching is a contact.</summary>
    public static class CollisionDetection
    {
        public static bool TryGetContact(in AABB2 a, in AABB2 b, out Vec2Fix32 normal, out Fixed32 depth)
        {
            normal = default;
            depth = default;
            if (!a.Intersects(b)) return false;

            normal = -Vec2Fix32.UnitX;
            depth = a.Max.X - b.Min.X;
            Select(b.Max.X - a.Min.X, Vec2Fix32.UnitX, ref normal, ref depth);
            Select(a.Max.Y - b.Min.Y, -Vec2Fix32.UnitY, ref normal, ref depth);
            Select(b.Max.Y - a.Min.Y, Vec2Fix32.UnitY, ref normal, ref depth);
            return true;
        }

        public static bool TryGetContact(in Circle a, in Circle b, out Vec2Fix32 normal, out Fixed32 depth)
        {
            normal = default;
            depth = default;
            if (a.Radius <= Fixed32.Zero || b.Radius <= Fixed32.Zero || !a.Intersects(b)) return false;
            Radial(a.Center - b.Center, a.Radius + b.Radius, out normal, out depth);
            return true;
        }

        public static bool TryGetContact(in Circle a, in AABB2 b, out Vec2Fix32 normal, out Fixed32 depth)
        {
            normal = default;
            depth = default;
            if (a.Radius <= Fixed32.Zero || !b.Intersects(a)) return false;

            if (b.Contains(a.Center))
            {
                normal = -Vec2Fix32.UnitX;
                depth = a.Center.X - b.Min.X + a.Radius;
                Select(b.Max.X - a.Center.X + a.Radius, Vec2Fix32.UnitX, ref normal, ref depth);
                Select(a.Center.Y - b.Min.Y + a.Radius, -Vec2Fix32.UnitY, ref normal, ref depth);
                Select(b.Max.Y - a.Center.Y + a.Radius, Vec2Fix32.UnitY, ref normal, ref depth);
            }
            else
            {
                var closest = new Vec2Fix32(
                    FixedMath.Clamp(a.Center.X, b.Min.X, b.Max.X),
                    FixedMath.Clamp(a.Center.Y, b.Min.Y, b.Max.Y));
                Radial(a.Center - closest, a.Radius, out normal, out depth);
            }
            return true;
        }

        public static bool TryGetContact(in AABB2 a, in Circle b, out Vec2Fix32 normal, out Fixed32 depth)
        {
            bool hit = TryGetContact(b, a, out normal, out depth);
            normal = -normal;
            return hit;
        }

        private static void Radial(Vec2Fix32 delta, Fixed32 radius, out Vec2Fix32 normal, out Fixed32 depth)
        {
            var distance = delta.Length;
            normal = distance > Fixed32.Zero ? delta / distance : Vec2Fix32.UnitX;
            depth = FixedMath.Max(Fixed32.Zero, radius - distance);
        }

        private static void Select(Fixed32 candidate, Vec2Fix32 axis, ref Vec2Fix32 normal, ref Fixed32 depth)
        {
            if (candidate >= depth) return;
            depth = candidate;
            normal = axis;
        }
    }
}
