using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Net.Http;
using System.Runtime.CompilerServices;
using ShiritoriApp;

namespace ShiritoriFullApp.ViewModels;

public sealed class GameViewModel : INotifyPropertyChanged
{
    private readonly GameSessionStore store;
    private readonly GameSessionData session;
    private readonly IGeminiService geminiService;
    private readonly string[] difficulties = Enum.GetNames<GameDifficulty>();
    private Shiritori game;
    private GameDifficulty selectedDifficulty;
    private string statusMessage = string.Empty;
    private string latestReply = "Gemini's response will appear here.";
    private string word = string.Empty;
    private bool isBusy;
    private bool hasStarted;

    internal GameViewModel(GameSessionStore store, IGeminiService geminiService)
    {
        this.store = store;
        this.geminiService = geminiService;
        session = store.Load();

        if (!Enum.IsDefined(typeof(GameDifficulty), session.SelectedDifficulty))
        {
            throw new InvalidDataException("Saved difficulty setting is invalid.");
        }

        selectedDifficulty = session.SelectedDifficulty;
        GameDifficulty gameDifficulty = session.ActiveGame?.Difficulty ?? selectedDifficulty;
        game = new Shiritori(geminiService, gameDifficulty);
        Turns = new ObservableCollection<object>();
        PlayCommand = new Command(StartNewGame);
        SubmitCommand = new Command(async () => await SubmitWordAsync(), () => !IsBusy && !IsGameOver);
        NewGameCommand = new Command(StartNewGame);

        if (session.ActiveGame != null)
        {
            game.Restore(session.ActiveGame);
            AddCurrentTurns();
            hasStarted = true;
            statusMessage = "Resumed your saved game.";
            if (game.History.LastTurn?.Player == Player.Gemini)
            {
                latestReply = game.History.LastTurn.Word;
            }
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public ObservableCollection<object> Turns { get; }
    public string[] Difficulties => difficulties;
    public Command PlayCommand { get; }
    public Command SubmitCommand { get; }
    public Command NewGameCommand { get; }
    public bool IsWelcomeVisible => !hasStarted;
    public bool IsGameVisible => hasStarted;
    public bool IsNotBusy => !IsBusy;
    public bool IsBusy
    {
        get => isBusy;
        private set
        {
            if (SetProperty(ref isBusy, value))
            {
                OnPropertyChanged(nameof(IsNotBusy));
                SubmitCommand.ChangeCanExecute();
            }
        }
    }

    public string Word
    {
        get => word;
        set => SetProperty(ref word, value);
    }

    public string SelectedDifficulty
    {
        get => selectedDifficulty.ToString();
        set
        {
            if (!string.IsNullOrWhiteSpace(value) && Enum.TryParse(value, out GameDifficulty difficulty))
            {
                SelectDifficulty(difficulty);
            }
        }
    }

    public string StatusMessage
    {
        get => statusMessage;
        private set => SetProperty(ref statusMessage, value);
    }

    public string LatestReply
    {
        get => latestReply;
        private set => SetProperty(ref latestReply, value);
    }

    public string RequiredLetter => game.RequiredLetter?.ToString().ToUpperInvariant() ?? "Any letter";
    public string CurrentDifficulty => game.Difficulty.ToString();
    public bool IsGameOver => game.State != GameState.InProgress;
    public string GameResult => game.State switch
    {
        GameState.PlayerWon => "You win!",
        GameState.GeminiWon => "Gemini wins.",
        _ => "Game in progress"
    };

    internal void StartNewGame()
    {
        game = new Shiritori(geminiService, selectedDifficulty);
        Turns.Clear();
        Word = string.Empty;
        LatestReply = "Gemini's response will appear here.";
        StatusMessage = "New game started on " + selectedDifficulty + ".";
        hasStarted = true;
        OnPropertyChanged(nameof(IsWelcomeVisible));
        OnPropertyChanged(nameof(IsGameVisible));
        NotifyGamePropertiesChanged();
        SaveActiveGame();
    }

    private async Task SubmitWordAsync()
    {
        try
        {
            MoveResult result = await SubmitAsync(Word);
            if (result.Outcome != MoveOutcome.NotWellFormed)
            {
                Word = string.Empty;
            }
        }
        catch (HttpRequestException)
        {
            SetError("Could not reach Gemini. Check your internet connection and try again.");
        }
        catch (TaskCanceledException)
        {
            SetError("Gemini took too long to respond. Try again.");
        }
        catch (FormatException)
        {
            SetError("Gemini returned a reply that could not be read. Try again.");
        }
        catch (InvalidOperationException exception)
        {
            SetError(exception.Message);
        }
    }

    internal async Task<MoveResult> SubmitAsync(string word)
    {
        IsBusy = true;
        StatusMessage = "Waiting for Gemini...";
        try
        {
            MoveResult result = await game.PlayAsync(word);
            AddCurrentTurns();
            if (result.GeminiTurn != null)
            {
                LatestReply = string.IsNullOrWhiteSpace(result.GeminiTurn.Explanation)
                    ? result.GeminiTurn.Word
                    : result.GeminiTurn.Word + " — " + result.GeminiTurn.Explanation;
            }
            else if (result.Outcome == MoveOutcome.PlayerWins)
            {
                LatestReply = "Gemini has no valid word left.";
            }

            StatusMessage = GetOutcomeMessage(result.Outcome);

            if (game.State == GameState.InProgress)
            {
                SaveActiveGame();
            }
            else
            {
                session.ActiveGame = null;
                SaveSession();
            }

            NotifyGamePropertiesChanged();
            return result;
        }
        finally
        {
            IsBusy = false;
        }
    }

    internal bool SelectDifficulty(GameDifficulty difficulty)
    {
        if (!Enum.IsDefined(typeof(GameDifficulty), difficulty))
        {
            StatusMessage = "Choose Easy, Normal, or Hard.";
            OnPropertyChanged(nameof(SelectedDifficulty));
            return false;
        }

        if (hasStarted && game.State == GameState.InProgress && difficulty != game.Difficulty)
        {
            try
            {
                game.UpgradeDifficulty(difficulty);
            }
            catch (InvalidOperationException exception)
            {
                StatusMessage = exception.Message;
                OnPropertyChanged(nameof(SelectedDifficulty));
                return false;
            }
        }

        selectedDifficulty = difficulty;
        session.SelectedDifficulty = difficulty;
        if (hasStarted && game.State == GameState.InProgress)
        {
            session.ActiveGame = game.CreateSnapshot();
        }

        StatusMessage = "Difficulty set to " + difficulty + ".";
        OnPropertyChanged(nameof(SelectedDifficulty));
        OnPropertyChanged(nameof(CurrentDifficulty));
        SaveSession();
        return true;
    }

    private void AddCurrentTurns()
    {
        while (Turns.Count < game.History.Count)
        {
            Turns.Add(game.History.Turns[Turns.Count]);
        }
    }

    private void SetError(string message)
    {
        StatusMessage = message;
    }

    private void SaveActiveGame()
    {
        session.SelectedDifficulty = selectedDifficulty;
        session.ActiveGame = game.State == GameState.InProgress ? game.CreateSnapshot() : null;
        SaveSession();
    }

    private void SaveSession()
    {
        try
        {
            store.Save(session);
        }
        catch (IOException exception)
        {
            StatusMessage = "Could not save the game: " + exception.Message;
        }
        catch (UnauthorizedAccessException exception)
        {
            StatusMessage = "Could not save the game: " + exception.Message;
        }
    }

    private void NotifyGamePropertiesChanged()
    {
        OnPropertyChanged(nameof(RequiredLetter));
        OnPropertyChanged(nameof(CurrentDifficulty));
        OnPropertyChanged(nameof(IsGameOver));
        OnPropertyChanged(nameof(GameResult));
        SubmitCommand.ChangeCanExecute();
    }

    private bool SetProperty<T>(ref T storage, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(storage, value))
        {
            return false;
        }

        storage = value;
        OnPropertyChanged(propertyName);
        return true;
    }

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }

    private static string GetOutcomeMessage(MoveOutcome outcome)
    {
        return outcome switch
        {
            MoveOutcome.Accepted => "Your word and Gemini's reply were added to the history.",
            MoveOutcome.NotWellFormed => "Enter one word using letters only.",
            MoveOutcome.NotAWord => "That is not a recognized English word. Gemini wins.",
            MoveOutcome.WrongLetter => "The corrected word did not start with the required letter. Gemini wins.",
            MoveOutcome.AlreadyUsed => "That word was already used. Gemini wins.",
            MoveOutcome.PlayerWins => "Gemini has no valid word left. You win!",
            _ => throw new ArgumentOutOfRangeException(nameof(outcome), "Unknown move outcome.")
        };
    }
}
