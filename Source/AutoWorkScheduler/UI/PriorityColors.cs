using System;

namespace AutoWorkScheduler
{
    /// <summary>Priority number colors that do not rely on telling red from green: bright yellow, then blue, then gray.</summary>
    public static class PriorityColors
    {
        public static (float r, float g, float b) ColorSafe(int priority, int lowestPriority)
        {
            float t = (priority - 1f) / Math.Max(1f, lowestPriority - 1f);
            t = Math.Min(1f, Math.Max(0f, t));
            return t <= 0.5f
                ? Mix((1.00f, 0.93f, 0.35f), (0.45f, 0.80f, 1.00f), t * 2f)
                : Mix((0.45f, 0.80f, 1.00f), (0.62f, 0.66f, 0.74f), (t - 0.5f) * 2f);
        }

        private static (float, float, float) Mix((float r, float g, float b) a, (float r, float g, float b) b, float t) =>
            (a.r + ((b.r - a.r) * t), a.g + ((b.g - a.g) * t), a.b + ((b.b - a.b) * t));
    }
}