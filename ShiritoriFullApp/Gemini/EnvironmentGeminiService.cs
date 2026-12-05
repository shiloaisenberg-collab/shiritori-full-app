using System;
using System.Threading.Tasks;
using ShiritoriApp;

namespace ShiritoriFullApp.Gemini;

internal sealed class EnvironmentGeminiService : IGeminiService
{
    private const string ModelName = "gemini-3.6-flash";

    public Task<string> AskAsync(string prompt)
    {
        string? apiKey = Environment.GetEnvironmentVariable("GEMINI_API_KEY");
        if (string.IsNullOrWhiteSpace(apiKey))
        {
            throw new InvalidOperationException("Set the GEMINI_API_KEY environment variable, then restart the app.");
        }

        return new GeminiService(apiKey, ModelName).AskAsync(prompt);
    }
}
