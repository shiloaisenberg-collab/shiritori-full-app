#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace ShiritoriApp
{
    internal sealed class GameSessionData
    {
        public GameDifficulty SelectedDifficulty { get; set; } = GameDifficulty.Easy;
        public ActiveGameSnapshot? ActiveGame { get; set; }
    }

    internal sealed class ActiveGameSnapshot
    {
        public GameDifficulty Difficulty { get; set; } = GameDifficulty.Easy;
        public List<TurnSnapshot> Turns { get; set; } = new List<TurnSnapshot>();
    }

    internal sealed class TurnSnapshot
    {
        public int Number { get; set; }
        public Player Player { get; set; }
        public string Word { get; set; } = string.Empty;
        public string OriginalWord { get; set; } = string.Empty;
        public string? Explanation { get; set; }
    }

    internal sealed class GameSessionStore
    {
        private readonly string filePath;
        private readonly JsonSerializerOptions serializerOptions = new JsonSerializerOptions { WriteIndented = true };

        public GameSessionStore(string filePath)
        {
            if (string.IsNullOrWhiteSpace(filePath))
            {
                throw new ArgumentException("A session file path is required.", nameof(filePath));
            }

            this.filePath = filePath;
        }

        public GameSessionData Load()
        {
            if (!File.Exists(filePath))
            {
                return new GameSessionData();
            }

            string json = File.ReadAllText(filePath);
            GameSessionData? data;
            try
            {
                data = JsonSerializer.Deserialize<GameSessionData>(json, serializerOptions);
            }
            catch (JsonException exception)
            {
                throw new InvalidDataException("Saved game data is invalid and could not be loaded.", exception);
            }

            if (data == null)
            {
                throw new InvalidDataException("Saved game data is incomplete.");
            }

            return data;
        }

        public void Save(GameSessionData data)
        {
            if (data == null)
            {
                throw new ArgumentNullException(nameof(data));
            }

            string? directory = Path.GetDirectoryName(filePath);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            string temporaryPath = filePath + ".tmp";
            string json = JsonSerializer.Serialize(data, serializerOptions);
            File.WriteAllText(temporaryPath, json);
            if (File.Exists(filePath))
            {
                File.Replace(temporaryPath, filePath, null);
            }
            else
            {
                File.Move(temporaryPath, filePath);
            }
        }
    }
}
