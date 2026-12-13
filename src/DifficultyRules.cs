using System;

namespace NewGameMode
{
    // Levels are the visible values: -5..-1 and 1..15. Level 0 is not selectable.
    public static class DifficultyRules
    {
        public static int Current
        {
            get { return S1Flow.SessionActive && S1Flow.Run != null ? S1Flow.Run.VisibleDifficulty : 1; }
        }

        public static int StaffDelta(int level)
        {
            if (level <= -1) return Math.Min(10, -level * 2);
            if (level >= 13) return -(level - 12) * 2;
            return 0;
        }

        public static float DamageFactor(int level)
        {
            if (level <= -5) return .4f;
            if (level == -4) return .5f;
            if (level == -3) return .6f;
            if (level == -2) return .7f;
            if (level == -1) return .8f;
            if (level <= 4) return 1f;
            if (level <= 10) return 1.3f;
            if (level == 11) return 1.4f;
            if (level == 12) return 1.5f;
            if (level == 13) return 1.6f;
            if (level == 14) return 1.8f;
            return 2f;
        }

        public static decimal HealthFactor(int level)
        {
            if (level <= -5) return .4m;
            if (level == -4) return .5m;
            if (level == -3) return .6m;
            if (level == -2) return .7m;
            if (level == -1) return .8m;
            if (level <= 8) return 1m;
            if (level <= 10) return 1.3m;
            if (level == 11) return 1.4m;
            if (level == 12) return 1.5m;
            if (level == 13) return 1.6m;
            if (level == 14) return 1.8m;
            return 2m;
        }

        public static float EnemySpeedFactor(int level)
        {
            if (level <= -5) return .4f;
            if (level == -4) return .5f;
            if (level == -3) return .6f;
            if (level == -2) return .7f;
            if (level == -1) return .8f;
            if (level == 13) return 1.5f;
            if (level == 14) return 2f;
            if (level == 15) return 2.5f;
            return 1f;
        }

        public static decimal EquipmentFactor(int level)
        {
            if (level <= -5) return .3m;
            if (level == -4) return .3m;
            if (level == -3) return .4m;
            if (level == -2) return .5m;
            if (level == -1) return .6m;
            if (level == 1) return .75m;
            if (level <= 7) return 1m;
            if (level <= 10) return 1.2m;
            if (level == 11) return 1.25m;
            return 1.3m;
        }

        public static decimal PriceFactor(int level)
        {
            if (level <= -5) return .5m;
            if (level == -4) return .6m;
            if (level == -3) return .7m;
            if (level == -2) return .8m;
            if (level == -1) return .9m;
            if (level == 1) return 1m;
            if (level <= 10) return 1.2m;
            if (level == 11) return 1.25m;
            if (level == 12) return 1.3m;
            return 1.4m;
        }

        public static int GradeOnePercent(int level)
        {
            if (level <= -2) return 30;
            if (level == -1) return 40;
            if (level <= 3) return 50;
            if (level <= 10) return 70;
            if (level == 11) return 75;
            return 80;
        }

        public static int OfferCount(int level)
        {
            if (level <= -5) return 16;
            if (level == -4) return 14;
            if (level == -3) return 13;
            if (level == -2) return 12;
            if (level == -1) return 11;
            if (level <= 6) return 10;
            if (level <= 10) return 8;
            if (level == 11) return 7;
            return 6;
        }

        public static int ShopSlotPenalty(int level)
        {
            if (level >= 15) return 2;
            if (level >= 14) return 1;
            return 0;
        }

        public static double FurnaceBoomBonus(int level)
        {
            if (level <= 5) return 0;
            if (level <= 9) return .15;
            if (level == 10) return .30;
            if (level == 11) return .35;
            return .40;
        }

        public static double FurnaceMinimum(int level)
        {
            return level >= 10 ? .20 : 0;
        }
    }
}
