using System;
using System.Collections.Generic;
using BepInEx.Logging;

namespace CinderiaPlugin.Core.Logging;

internal static class LogBus
{
    private const int MaxEntries = 50;
    private const int MaxTrackedAlerts = 100;

    private static readonly TimeSpan AlertInterval = TimeSpan.FromSeconds(5);

    private static readonly List<LogEntry> EntriesInternal = new List<LogEntry>();
    private static readonly Dictionary<string, DateTime> RecentAlerts = new Dictionary<string, DateTime>();

    private static ManualLogSource logger;
    private static LogEntry[] snapshot;

    // 界面只读这个快照。收到新日志后才重新复制，旧快照仍可安全地绘制到本帧结束。
    public static LogEntry[] GetSnapshot()
    {
        lock (EntriesInternal)
        {
            return snapshot ??= EntriesInternal.ToArray();
        }
    }

    public static void Initialize(ManualLogSource log)
    {
        logger = log;
        Info("日志系统已初始化");
    }

    public static void Info(string message)
    {
        Write(message, LogLevel.Info);
    }

    public static void Warn(string message)
    {
        WriteAlert(message, LogLevel.Warning);
    }

    public static void Error(string message)
    {
        WriteAlert(message, LogLevel.Error);
    }

    // 警告和错误可能来自每帧执行的代码，相同内容在间隔内只记录一次。
    private static void WriteAlert(string message, LogLevel level)
    {
        var now = DateTime.Now;
        lock (EntriesInternal)
        {
            if (RecentAlerts.TryGetValue(message, out var last) && now - last < AlertInterval)
            {
                return;
            }

            if (RecentAlerts.Count >= MaxTrackedAlerts)
            {
                RecentAlerts.Clear();
            }

            RecentAlerts[message] = now;
        }

        Write(message, level);
    }

    private static void Write(string message, LogLevel level)
    {
        lock (EntriesInternal)
        {
            EntriesInternal.Add(new LogEntry(DateTime.Now, level, message));
            snapshot = null;
            if (EntriesInternal.Count > MaxEntries)
            {
                EntriesInternal.RemoveAt(0);
            }
        }

        logger?.Log(level, message);
    }
}
