using Microsoft.Extensions.Logging;

namespace KeySense.Infrastructure;

// Deliberately ignore messages, scopes and exception details. They may contain user data.
internal sealed class DiagnosticLog(string root,TimeProvider clock) : ILogger
{
    public bool IsEnabled(LogLevel level)=>level>=LogLevel.Warning && level<LogLevel.None;
    public IDisposable? BeginScope<TState>(TState state) where TState:notnull => null;

    public void Log<TState>(LogLevel level,EventId id,TState state,Exception? exception,
        Func<TState,Exception?,string> formatter)
    {
        if(!IsEnabled(level)) return;
        try
        {
            string folder=Path.Combine(root,"Logs","application");
            Directory.CreateDirectory(folder);
            File.AppendAllText(Path.Combine(folder,"events.log"),
                $"{clock.GetUtcNow():O} {level} {id.Id} {id.Name}\n");
        }
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException)
        {
            // A failing diagnostic destination must never prevent training or saving.
        }
    }
}
