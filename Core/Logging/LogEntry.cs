using System;
using BepInEx.Logging;

namespace CinderiaPlugin.Core.Logging;

internal readonly struct LogEntry
{
    public LogEntry(DateTime time, LogLevel level, string message)
    {
        Time = time;
        Level = level;
        Message = message;
    }

    public DateTime Time { get; }

    public LogLevel Level { get; }

    public string Message { get; }
}
