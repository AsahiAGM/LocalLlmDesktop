
using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Runtime.Versioning;
using NAudio.Wave;
using System.Diagnostics;
using Microsoft.Extensions.Logging;

namespace LocalLlmDesktop.Services;

[SupportedOSPlatform("windows")]
public class AudioPlaybackService : IAudioPlaybackService
{
    private const int ReadBufferSize = 8192;
    private const int PrebufferMilliseconds = 100;

    private readonly Func<IWavePlayer> _outputFactory;
    private readonly ILogger<AudioPlaybackService>? _logger;

    public AudioPlaybackService(
        ILogger<AudioPlaybackService>? logger = null)
        : this(() => new WaveOut(), logger)
    {
    }

    public AudioPlaybackService(
        Func<IWavePlayer> outputFactory,
        ILogger<AudioPlaybackService>? logger = null)
    {
        ArgumentNullException.ThrowIfNull(outputFactory);

        _outputFactory = outputFactory;
        _logger = logger;
    }

    public async Task PlayAsync(
        Stream audioStream,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(audioStream);

        if (!audioStream.CanRead)
        {
            throw new ArgumentException(
                "Audio stream must be readable.",
                nameof(audioStream));
        }

        cancellationToken.ThrowIfCancellationRequested();

        if (audioStream.CanSeek && audioStream.Length == 0)
        {
            throw new ArgumentException(
                "Audio stream is empty.",
                nameof(audioStream));
        }

        var stopwatch = Stopwatch.StartNew();

        _logger?.LogInformation(
            "Audio streaming playback started.");

        try
        {
            var (waveFormat, dataLength) =
                await ReadWaveHeaderAsync(
                    audioStream,
                    cancellationToken);

            var bufferedProvider = new BufferedWaveProvider(waveFormat)
            {
                ReadFully = true
            };

            using var output = _outputFactory();

            var playbackStopped =
                new TaskCompletionSource<Exception?>(
                    TaskCreationOptions.RunContinuationsAsynchronously);

            var producerError =
                new TaskCompletionSource<Exception?>(
                    TaskCreationOptions.RunContinuationsAsynchronously);

            output.PlaybackStopped += (_, e) =>
            {
                playbackStopped.TrySetResult(e.Exception);
            };

            output.Init(bufferedProvider);

            var prebufferBytes = Math.Max(
                waveFormat.BlockAlign,
                waveFormat.AverageBytesPerSecond
                    * PrebufferMilliseconds / 1000);

            prebufferBytes -=
                prebufferBytes % waveFormat.BlockAlign;

            using var producerCancellation =
                CancellationTokenSource.CreateLinkedTokenSource(
                    cancellationToken);

            var producerTask = FillBufferAsync(
                audioStream,
                bufferedProvider,
                dataLength,
                producerError,
                producerCancellation.Token);

            try
            {
                await WaitForPrebufferAsync(
                    bufferedProvider,
                    prebufferBytes,
                    producerTask,
                    cancellationToken);

                cancellationToken.ThrowIfCancellationRequested();

                if (bufferedProvider.BufferedBytes == 0)
                {
                    await producerTask;

                    throw new InvalidDataException(
                        "VOICEVOX returned no PCM audio data.");
                }

                output.Play();

                _logger?.LogInformation(
                    "Audio playback started. PrebufferBytes: {PrebufferBytes}",
                    bufferedProvider.BufferedBytes);

                using var cancellationRegistration =
                    cancellationToken.Register(() =>
                    {
                        try
                        {
                            output.Stop();
                        }
                        catch (Exception exception)
                        {
                            playbackStopped.TrySetException(
                                new InvalidOperationException(
                                    "Failed to stop audio playback.",
                                    exception));
                        }
                    });

                var completedTask = await Task.WhenAny(
                    playbackStopped.Task,
                    producerError.Task);

                if (completedTask == producerError.Task)
                {
                    var exception = await producerError.Task;

                    if (exception is null)
                    {
                        throw new InvalidOperationException(
                            "Audio streaming producer failed without an exception.");
                    }

                    try
                    {
                        output.Stop();
                    }
                    catch (Exception stopException)
                    {
                        throw new AggregateException(
                            exception,
                            stopException);
                    }

                    throw exception;
                }

                var playbackError = await playbackStopped.Task;

                cancellationToken.ThrowIfCancellationRequested();

                if (playbackError is not null)
                {
                    throw new InvalidOperationException(
                        "Audio playback failed.",
                        playbackError);
                }

                await producerTask;

                stopwatch.Stop();

                _logger?.LogInformation(
                    "Audio streaming playback completed. ElapsedMs: {ElapsedMilliseconds}",
                    stopwatch.ElapsedMilliseconds);
            }
            finally
            {
                if (!producerTask.IsCompleted
                    && !cancellationToken.IsCancellationRequested)
                {
                    try
                    {
                        output.Stop();
                    }
                    catch (Exception exception)
                    {
                        _logger?.LogWarning(
                            exception,
                            "Failed to stop playback during cleanup.");
                    }
                }

                producerCancellation.Cancel();

                try
                {
                    await producerTask;
                }
                catch (OperationCanceledException)
                    when (producerCancellation.IsCancellationRequested)
                {
                    // Producer cancellation is expected during cleanup.
                }
                catch (Exception exception)
                {
                    _logger?.LogWarning(
                        exception,
                        "Audio streaming producer failed during cleanup.");
                }
            }
        }
        catch (OperationCanceledException)
            when (cancellationToken.IsCancellationRequested)
        {
            stopwatch.Stop();

            _logger?.LogInformation(
                "Audio streaming playback canceled. ElapsedMs: {ElapsedMilliseconds}",
                stopwatch.ElapsedMilliseconds);

            throw;
        }
        catch (Exception ex)
        {
            stopwatch.Stop();

            _logger?.LogError(
                ex,
                "Audio streaming playback failed. ElapsedMs: {ElapsedMilliseconds}",
                stopwatch.ElapsedMilliseconds);

            throw;
        }
    }

    private static async Task FillBufferAsync(
        Stream audioStream,
        BufferedWaveProvider bufferedProvider,
        long dataLength,
        TaskCompletionSource<Exception?> producerError,
        CancellationToken cancellationToken)
    {
        var buffer = new byte[ReadBufferSize];
        long remainingBytes = dataLength;

        try
        {
            while (remainingBytes > 0)
            {
                cancellationToken.ThrowIfCancellationRequested();

                var bytesToRead = (int)Math.Min(
                    buffer.Length,
                    remainingBytes);

                var bytesRead = await audioStream.ReadAsync(
                    buffer.AsMemory(0, bytesToRead),
                    cancellationToken);

                if (bytesRead == 0)
                {
                    if (dataLength != long.MaxValue)
                    {
                        throw new EndOfStreamException(
                            "Unexpected end of WAV audio data.");
                    }

                    break;
                }

                remainingBytes -= bytesRead;

                var offset = 0;

                while (offset < bytesRead)
                {
                    cancellationToken.ThrowIfCancellationRequested();

                    var availableBytes =
                        bufferedProvider.BufferLength
                        - bufferedProvider.BufferedBytes;

                    if (availableBytes <= 0)
                    {
                        await Task.Delay(
                            10,
                            cancellationToken);

                        continue;
                    }

                    var bytesToAdd = Math.Min(
                        bytesRead - offset,
                        availableBytes);

                    bufferedProvider.AddSamples(
                        buffer,
                        offset,
                        bytesToAdd);

                    offset += bytesToAdd;
                }
            }

            bufferedProvider.ReadFully = false;
        }
        catch (OperationCanceledException)
            when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            producerError.TrySetResult(ex);
            throw;
        }
    }

    private static async Task WaitForPrebufferAsync(
        BufferedWaveProvider bufferedProvider,
        int prebufferBytes,
        Task producerTask,
        CancellationToken cancellationToken)
    {
        while (bufferedProvider.BufferedBytes < prebufferBytes)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (producerTask.IsCompleted)
            {
                await producerTask;
                return;
            }

            await Task.Delay(
                10,
                cancellationToken);
        }
    }

    private static async Task<(WaveFormat Format, long DataLength)>
        ReadWaveHeaderAsync(
            Stream stream,
            CancellationToken cancellationToken)
    {
        var riffHeader = new byte[12];

        await ReadExactlyAsync(
            stream,
            riffHeader,
            cancellationToken);

        if (System.Text.Encoding.ASCII.GetString(
                riffHeader, 0, 4) != "RIFF"
            || System.Text.Encoding.ASCII.GetString(
                riffHeader, 8, 4) != "WAVE")
        {
            throw new InvalidDataException(
                "Invalid RIFF/WAVE header.");
        }

        WaveFormat? waveFormat = null;

        while (true)
        {
            var chunkHeader = new byte[8];

            await ReadExactlyAsync(
                stream,
                chunkHeader,
                cancellationToken);

            var chunkId =
                System.Text.Encoding.ASCII.GetString(
                    chunkHeader, 0, 4);

            var chunkSize = BitConverter.ToUInt32(
                chunkHeader,
                4);

            if (chunkId == "fmt ")
            {
                if (chunkSize < 16 || chunkSize > 1024)
                {
                    throw new InvalidDataException(
                        "Invalid WAV format chunk size.");
                }

                var formatData = new byte[chunkSize];

                await ReadExactlyAsync(
                    stream,
                    formatData,
                    cancellationToken);

                var formatTag = BitConverter.ToUInt16(
                    formatData, 0);

                var channels = BitConverter.ToUInt16(
                    formatData, 2);

                var sampleRate = BitConverter.ToInt32(
                    formatData, 4);

                var bitsPerSample = BitConverter.ToUInt16(
                    formatData, 14);

                if (formatTag == 1)
                {
                    waveFormat = new WaveFormat(
                        sampleRate,
                        bitsPerSample,
                        channels);
                }
                else if (formatTag == 3)
                {
                    waveFormat =
                        WaveFormat.CreateIeeeFloatWaveFormat(
                            sampleRate,
                            channels);
                }
                else
                {
                    throw new NotSupportedException(
                        $"Unsupported WAV format tag: {formatTag}");
                }

                if (chunkSize % 2 != 0)
                {
                    await SkipExactlyAsync(
                        stream,
                        1,
                        cancellationToken);
                }
            }
            else if (chunkId == "data")
            {
                if (waveFormat is null)
                {
                    throw new InvalidDataException(
                        "WAV format chunk was not found before data chunk.");
                }

                var dataLength = chunkSize == uint.MaxValue
                    ? long.MaxValue
                    : chunkSize;

                return (waveFormat, dataLength);
            }
            else
            {
                await SkipExactlyAsync(
                    stream,
                    (long)chunkSize + (chunkSize % 2),
                    cancellationToken);
            }
        }
    }

    private static async Task ReadExactlyAsync(
        Stream stream,
        byte[] buffer,
        CancellationToken cancellationToken)
    {
        var offset = 0;

        while (offset < buffer.Length)
        {
            var bytesRead = await stream.ReadAsync(
                buffer.AsMemory(offset),
                cancellationToken);

            if (bytesRead == 0)
            {
                throw new EndOfStreamException(
                    "Unexpected end of WAV stream.");
            }

            offset += bytesRead;
        }
    }

    private static async Task SkipExactlyAsync(
        Stream stream,
        long bytesToSkip,
        CancellationToken cancellationToken)
    {
        var buffer = new byte[4096];

        while (bytesToSkip > 0)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var bytesToRead = (int)Math.Min(
                buffer.Length,
                bytesToSkip);

            var bytesRead = await stream.ReadAsync(
                buffer.AsMemory(0, bytesToRead),
                cancellationToken);

            if (bytesRead == 0)
            {
                throw new EndOfStreamException(
                    "Unexpected end of WAV chunk.");
            }

            bytesToSkip -= bytesRead;
        }
    }
}
