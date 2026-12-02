using System;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Whisper.net;
using Whisper.net.LibraryLoader;

namespace LocalLlmDesktop.Services;

public sealed class WhisperService : IWhisperService, IDisposable
{
    private readonly WhisperFactory _factory;
    private readonly WhisperProcessor _processor;
    private bool _disposed;

    public WhisperService(
        string modelPath,
        string language = "ja")
    {
        if (string.IsNullOrWhiteSpace(modelPath))
        {
            throw new ArgumentException(
                "Model path cannot be empty.",
                nameof(modelPath));
        }

        if (!File.Exists(modelPath))
        {
            throw new FileNotFoundException(
                "Whisper model file was not found.",
                modelPath);
        }

        if (string.IsNullOrWhiteSpace(language))
        {
            throw new ArgumentException(
                "Language cannot be empty.",
                nameof(language));
        }

        RuntimeOptions.RuntimeLibraryOrder =
        [
            RuntimeLibrary.Cuda
        ];

        var factory = WhisperFactory.FromPath(modelPath);

        try
        {
            var processor = factory.CreateBuilder()
                .WithLanguage(language)
                .Build();

            _factory = factory;
            _processor = processor;
        }
        catch
        {
            factory.Dispose();
            throw;
        }
    }

    public async Task<string> TranscribeAsync(
        string audioFilePath,
        CancellationToken cancellationToken)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        if (string.IsNullOrWhiteSpace(audioFilePath))
        {
            throw new ArgumentException(
                "Audio file path cannot be empty.",
                nameof(audioFilePath));
        }

        if (!File.Exists(audioFilePath))
        {
            throw new FileNotFoundException(
                "Audio file was not found.",
                audioFilePath);
        }

        cancellationToken.ThrowIfCancellationRequested();

        var resultText = new StringBuilder();

        await using var audioStream = File.OpenRead(audioFilePath);

        await foreach (var result in _processor
            .ProcessAsync(audioStream)
            .WithCancellation(cancellationToken))
        {
            resultText.Append(result.Text);
        }

        return resultText.ToString().Trim();
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _processor.Dispose();
        _factory.Dispose();

        _disposed = true;
    }
}