#nullable enable
using System;

namespace ShiritoriApp
{
    internal enum GameDifficulty
    {
        Easy = 0,
        Normal = 1,
        Hard = 2,
    }

    internal static class DifficultyRules
    {
        public static TimeSpan TurnTime(GameDifficulty difficulty)
        {
            switch (difficulty)
            {
                case GameDifficulty.Easy:
                    return TimeSpan.FromSeconds(60);
                case GameDifficulty.Normal:
                    return TimeSpan.FromSeconds(30);
                case GameDifficulty.Hard:
                    return TimeSpan.FromSeconds(20);
                default:
                    throw new ArgumentOutOfRangeException(nameof(difficulty));
            }
        }

        public static string PromptInstruction(GameDifficulty difficulty)
        {
            switch (difficulty)
            {
                case GameDifficulty.Easy:
                    return "Choose a common, familiar word and, when possible, end with a vowel to give the player many options.";
                case GameDifficulty.Normal:
                    return "Choose an ordinary, common word without deliberately helping or trapping the player.";
                case GameDifficulty.Hard:
                    return "Prefer a valid common word ending in a challenging letter such as x, z, q, or j when an appropriate word exists. Never use an invalid word or proper name to force a difficult ending.";
                default:
                    throw new ArgumentOutOfRangeException(nameof(difficulty));
            }
        }

        public static bool IsUpgrade(GameDifficulty current, GameDifficulty requested)
        {
            if (!Enum.IsDefined(typeof(GameDifficulty), current) || !Enum.IsDefined(typeof(GameDifficulty), requested))
            {
                return false;
            }

            return requested > current;
        }
    }
}
