
using System;
using System.IO;
using Microsoft.Extensions.Logging;
using Serilog;

namespace LocalLlmDesktop.Services;

public static class AppLogging
{
    public static ILoggerFactory CreateLoggerFactory()
    {
        var logDirectory = Path.Combine(
            Environment.GetFolderPath(
                Environment.SpecialFolder.LocalApplicationData),
            "LocalLlmDesktop",
            "Logs");

        Directory.CreateDirectory(logDirectory);

        var logFilePath = Path.Combine(
            logDirectory,
            "application-.log");

        var serilogLogger = new LoggerConfiguration()
            .MinimumLevel.Information()
            .WriteTo.File(
                logFilePath,
                rollingInterval: RollingInterval.Day,
                fileSizeLimitBytes: 10 * 1024 * 1024,
                rollOnFileSizeLimit: true,
                retainedFileCountLimit: 14,
                outputTemplate:
                    "{Timestamp:yyyy-MM-dd HH:mm:ss.fff zzz} " +
                    "[{Level:u3}] {SourceContext} " +
                    "{Message:lj}{NewLine}{Exception}")
            .CreateLogger();

        return LoggerFactory.Create(builder =>
        {
            builder.ClearProviders();
            builder.AddSerilog(
                serilogLogger,
                dispose: true);
        });
    }
}
