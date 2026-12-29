using System;

namespace AutoWorkScheduler
{
    /// <summary>The three timing values that one "update speed" choice sets together.</summary>
    public sealed class UpdateSpeed
    {
        public static readonly UpdateSpeed[] All =
        {
            new UpdateSpeed("AWS_SpeedFast", 450, 60, 1.05f),
            new UpdateSpeed("AWS_SpeedBalanced", 750, 90, 1.10f),
            new UpdateSpeed("AWS_SpeedLargeColony", 1500, 150, 1.15f)
        };

        public readonly string LabelKey;
        public readonly int RecalcTicks;
        public readonly int EmergencyTicks;
        public readonly float Margin;

        private UpdateSpeed(string labelKey, int recalcTicks, int emergencyTicks, float margin)
        {
            LabelKey = labelKey;
            RecalcTicks = recalcTicks;
            EmergencyTicks = emergencyTicks;
            Margin = margin;
        }

        /// <summary>The choice these values belong to, or null when the player set their own.</summary>
        public static UpdateSpeed Find(int recalcTicks, int emergencyTicks, float margin) =>
            Array.Find(All, s => s.RecalcTicks == recalcTicks && s.EmergencyTicks == emergencyTicks && Math.Abs(s.Margin - margin) < 0.001f);
    }
}
