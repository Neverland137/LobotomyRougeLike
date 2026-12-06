using System;

namespace NewGameMode
{
    // Run.difficulty is zero-based; the visible level is one-based.
    public static class DifficultyRules
    {
        public static int Current { get { return S1Flow.SessionActive && S1Flow.Run != null ? S1Flow.Run.difficulty : 0; } }
        public static int StaffPenalty(int d) { return d >= 13 ? 4 : d >= 11 ? 2 : 0; }
        public static float DamageFactor(int d) { return d >= 14 ? 1.3f : d >= 4 ? 1.2f : 1f; }
        public static decimal HealthFactor(int d) { return d >= 14 ? 1.3m : d >= 10 ? 1.2m : 1m; }
        public static decimal EquipmentFactor(int d) { return d >= 7 ? 1m : d >= 2 ? .85m : .75m; }
        public static decimal PriceFactor(int d) { return d >= 8 ? 1.2m : d >= 1 ? 1.1m : 1m; }
        public static int GradeOnePercent(int d) { return d >= 3 ? 60 : 50; }
        public static int OfferCount(int d) { return d >= 13 ? 8 : d >= 6 ? 9 : 10; }
        public static double FurnaceBoomBonus(int d) { return d >= 9 ? .15 : d >= 5 ? .05 : 0; }
        public static double FurnaceMinimum(int d) { return d >= 9 ? .10 : 0; }
    }
}
