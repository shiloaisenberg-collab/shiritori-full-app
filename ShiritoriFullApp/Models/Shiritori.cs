#nullable enable
using System;
using System.IO;
using System.Threading.Tasks;

namespace ShiritoriApp
{
    public enum GameState
    {
        InProgress,
        PlayerWon,
        GeminiWon,
    }

    internal sealed class Shiritori
    {
        public const int MaxRetries = 2;

        private readonly IGeminiService service;
        private readonly GeminiProtocol protocol = new GeminiProtocol();

        public Shiritori(IGeminiService service)
            : this(service, GameDifficulty.Easy)
        {
        }

        public Shiritori(IGeminiService service, GameDifficulty difficulty)
        {
            this.service = service ?? throw new ArgumentNullException(nameof(service));
            if (!Enum.IsDefined(typeof(GameDifficulty), difficulty))
            {
                throw new ArgumentOutOfRangeException(nameof(difficulty));
            }

            History = new TurnHistory();
            Difficulty = difficulty;
            State = GameState.InProgress;
        }

        public TurnHistory History { get; }
        public GameState State { get; private set; }
        public GameDifficulty Difficulty { get; private set; }
        public char? RequiredLetter => History.LastTurn?.LastLetter;

        internal async Task<MoveResult> PlayAsync(string? word)
        {
            if (State != GameState.InProgress)
            {
                throw new InvalidOperationException("The game is over. Start a new game before playing again.");
            }

            string originalWord = word ?? string.Empty;
            if (!IsWellFormed(originalWord))
            {
                return new MoveResult(MoveOutcome.NotWellFormed);
            }

            for (int attempt = 0; attempt <= MaxRetries; attempt++)
            {
                string prompt = protocol.BuildPrompt(History.UsedWords(), originalWord, Difficulty);
                string response = await service.AskAsync(prompt).ConfigureAwait(false);

                GeminiReply reply;
                try
                {
                    reply = protocol.ParseReply(response);
                }
                catch (FormatException)
                {
                    if (attempt == MaxRetries)
                    {
                        throw;
                    }

                    continue;
                }

                if (reply.Status == ReplyStatus.NotAWord)
                {
                    Finish(GameState.GeminiWon);
                    return new MoveResult(MoveOutcome.NotAWord);
                }

                string correctedWord;
                try
                {
                    correctedWord = NormalizeRequiredWord(reply.CorrectedWord, "correctedWord");
                }
                catch (FormatException)
                {
                    if (attempt == MaxRetries)
                    {
                        throw;
                    }

                    continue;
                }

                char? requiredLetter = RequiredLetter;
                if (requiredLetter.HasValue && char.ToLowerInvariant(correctedWord[0]) != char.ToLowerInvariant(requiredLetter.Value))
                {
                    Finish(GameState.GeminiWon);
                    return new MoveResult(MoveOutcome.WrongLetter);
                }

                if (History.Contains(correctedWord))
                {
                    Finish(GameState.GeminiWon);
                    return new MoveResult(MoveOutcome.AlreadyUsed);
                }

                var playerTurn = new Turn(History.Count + 1, Player.Human, correctedWord, originalWord, null);
                if (reply.Status == ReplyStatus.NoWordLeft)
                {
                    History.Add(playerTurn);
                    Finish(GameState.PlayerWon);
                    return new MoveResult(MoveOutcome.PlayerWins, playerTurn);
                }

                string? geminiWord = NormalizeReplyWord(reply.ReplyWord);
                if (geminiWord == null || !IsValidReplyWord(geminiWord, correctedWord))
                {
                    if (attempt == MaxRetries)
                    {
                        History.Add(playerTurn);
                        Finish(GameState.PlayerWon);
                        return new MoveResult(MoveOutcome.PlayerWins, playerTurn);
                    }

                    continue;
                }

                var geminiTurn = new Turn(History.Count + 2, Player.Gemini, geminiWord, geminiWord, reply.Explanation);
                History.Add(playerTurn);
                History.Add(geminiTurn);
                return new MoveResult(MoveOutcome.Accepted, playerTurn, geminiTurn);
            }

            throw new InvalidOperationException("The Gemini retry loop ended unexpectedly.");
        }

        public void UpgradeDifficulty(GameDifficulty requestedDifficulty)
        {
            if (State != GameState.InProgress)
            {
                throw new InvalidOperationException("Difficulty can only be changed during an active game.");
            }

            if (!DifficultyRules.IsUpgrade(Difficulty, requestedDifficulty))
            {
                throw new InvalidOperationException("Difficulty can only be increased during a game.");
            }

            Difficulty = requestedDifficulty;
        }

        public void TimeOut()
        {
            Finish(GameState.GeminiWon);
        }

        public ActiveGameSnapshot CreateSnapshot()
        {
            var snapshot = new ActiveGameSnapshot { Difficulty = Difficulty };
            foreach (Turn turn in History.Turns)
            {
                snapshot.Turns.Add(new TurnSnapshot
                {
                    Number = turn.Number,
                    Player = turn.Player,
                    Word = turn.Word,
                    OriginalWord = turn.OriginalWord,
                    Explanation = turn.Explanation
                });
            }

            return snapshot;
        }

        public void Restore(ActiveGameSnapshot snapshot)
        {
            if (snapshot == null)
            {
                throw new ArgumentNullException(nameof(snapshot));
            }

            if (State != GameState.InProgress || History.Count != 0)
            {
                throw new InvalidOperationException("A saved game can only be restored into a new game.");
            }

            if (!Enum.IsDefined(typeof(GameDifficulty), snapshot.Difficulty) || snapshot.Turns == null)
            {
                throw new InvalidDataException("Saved game data is invalid.");
            }

            Difficulty = snapshot.Difficulty;
            int expectedNumber = 1;
            char? requiredLetter = null;
            foreach (TurnSnapshot savedTurn in snapshot.Turns)
            {
                if (savedTurn == null || savedTurn.Number != expectedNumber || !IsWellFormed(savedTurn.Word) ||
                    (savedTurn.Player != Player.Human && savedTurn.Player != Player.Gemini) ||
                    (expectedNumber % 2 == 1 && savedTurn.Player != Player.Human) ||
                    (expectedNumber % 2 == 0 && savedTurn.Player != Player.Gemini) ||
                    (requiredLetter.HasValue && char.ToLowerInvariant(savedTurn.Word[0]) != char.ToLowerInvariant(requiredLetter.Value)) ||
                    History.Contains(savedTurn.Word))
                {
                    throw new InvalidDataException("Saved game turn history is invalid.");
                }

                History.Add(new Turn(savedTurn.Number, savedTurn.Player, savedTurn.Word, savedTurn.OriginalWord, savedTurn.Explanation));
                requiredLetter = savedTurn.Word[savedTurn.Word.Length - 1];
                expectedNumber++;
            }

            if (expectedNumber > 1 && expectedNumber % 2 == 0)
            {
                throw new InvalidDataException("Saved game must end after a complete player/Gemini round.");
            }
        }

        public void NewGame()
        {
            History.Clear();
            State = GameState.InProgress;
        }

        private void Finish(GameState state)
        {
            if (State != GameState.InProgress)
            {
                throw new InvalidOperationException("The game is already over.");
            }

            State = state;
        }

        private static bool IsWellFormed(string word)
        {
            if (string.IsNullOrEmpty(word))
            {
                return false;
            }

            foreach (char character in word)
            {
                if (!IsAsciiLetter(character))
                {
                    return false;
                }
            }

            return true;
        }

        private static bool IsAsciiLetter(char character)
        {
            return (character >= 'a' && character <= 'z') || (character >= 'A' && character <= 'Z');
        }

        private static string NormalizeRequiredWord(string? word, string propertyName)
        {
            if (word == null || string.IsNullOrWhiteSpace(word))
            {
                throw new FormatException("Gemini reply is missing " + propertyName + ".");
            }

            string normalizedWord = word.Trim().ToLowerInvariant();
            if (!IsWellFormed(normalizedWord))
            {
                throw new FormatException("Gemini " + propertyName + " must contain letters only.");
            }

            return normalizedWord;
        }

        private static string? NormalizeReplyWord(string? word)
        {
            if (word == null)
            {
                return null;
            }

            string normalizedWord = word.Trim();
            return normalizedWord.Length == 0 ? null : normalizedWord.ToLowerInvariant();
        }

        private bool IsValidReplyWord(string replyWord, string correctedWord)
        {
            return IsWellFormed(replyWord) &&
                char.ToLowerInvariant(replyWord[0]) == char.ToLowerInvariant(correctedWord[correctedWord.Length - 1]) &&
                !History.Contains(replyWord) &&
                !string.Equals(replyWord, correctedWord, StringComparison.OrdinalIgnoreCase);
        }
    }
}
