
using System;
using System.IO;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;
using System.Runtime.Versioning;
using NAudio.Wave;
using Microsoft.Extensions.Logging;

namespace LocalLlmDesktop.Services;

[SupportedOSPlatform("windows")]
public class AudioRecorder : IAudioRecorder
{
    private readonly object _sync = new();
    private readonly IVadService _vadService;
    private readonly TimeSpan _requiredSilenceDuration;

    private WaveIn? _waveIn;
    private WaveFileWriter? _writer;
    private TaskCompletionSource<Exception?>? _recordingStopped;
    private TaskCompletionSource<bool>? _silenceDetected;

    private Channel<byte[]>? _audioQueue;
    private Task? _processingTask;
    private SpeechEndDetector? _speechEndDetector;

    private string? _outputPath;
    private bool _stopRequested;
    private Exception? _processingError;

    private readonly ILogger<SpeechEndDetector>? _speechEndDetectorLogger;
    private readonly Action<string, string>? _diagnosticCopy;

    private readonly TimeSpan _initialSilenceTimeout;
    private TaskCompletionSource<bool>? _speechStarted;

    public AudioRecorder(
        IVadService vadService,
        TimeSpan? requiredSilenceDuration = null,
        ILogger<SpeechEndDetector>? speechEndDetectorLogger = null,
        Action<string, string>? diagnosticCopy = null,
        TimeSpan? initialSilenceTimeout = null)
    {
        _speechEndDetectorLogger = speechEndDetectorLogger;
        _diagnosticCopy = diagnosticCopy;

    // 以下は既存の処理を維持

        ArgumentNullException.ThrowIfNull(vadService);

        _vadService = vadService;
        _requiredSilenceDuration =
            requiredSilenceDuration ?? TimeSpan.FromMilliseconds(1500);

        if (_requiredSilenceDuration <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(
                nameof(requiredSilenceDuration));
        }

        _initialSilenceTimeout =
            initialSilenceTimeout ?? TimeSpan.FromSeconds(10);

        if (_initialSilenceTimeout <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(
                nameof(initialSilenceTimeout));
        }
    }

    public bool StartRecording()
    {
        lock (_sync)
        {
            if (_waveIn is not null  || _stopRequested)
            {
                return false;
            }

            _speechStarted = new TaskCompletionSource<bool>(
                TaskCreationOptions.RunContinuationsAsynchronously);

            try
            {
                _outputPath = Path.Combine(
                    Path.GetTempPath(),
                    $"LocalLlmDesktop-{Guid.NewGuid():N}.wav");

                var waveFormat = new WaveFormat(16000, 16, 1);

                var waveIn = new WaveIn
                {
                    DeviceNumber = 0,
                    WaveFormat = waveFormat
                };

                var writer = new WaveFileWriter(
                    _outputPath,
                    waveFormat);

                _recordingStopped = new TaskCompletionSource<Exception?>(
                    TaskCreationOptions.RunContinuationsAsynchronously);

                _silenceDetected = new TaskCompletionSource<bool>(
                    TaskCreationOptions.RunContinuationsAsynchronously);

                _audioQueue = Channel.CreateBounded<byte[]>(
                    new BoundedChannelOptions(32)
                    {
                        FullMode = BoundedChannelFullMode.Wait,
                        SingleReader = true,
                        SingleWriter = false
                    });

                _speechEndDetector = new SpeechEndDetector(
                    _vadService,
                    _requiredSilenceDuration,
                    logger: _speechEndDetectorLogger);
                _speechEndDetector.Reset();

                _processingError = null;
                _stopRequested = false;

                _waveIn = waveIn;
                _writer = writer;

                waveIn.DataAvailable += OnDataAvailable;
                waveIn.RecordingStopped += OnRecordingStopped;

                waveIn.StartRecording();//起動処理が１つであることを常に確認する

                _processingTask = Task.Run(
                    ProcessAudioQueueAsync);

                return true;
            }
            catch (Exception ex)
            {
                var outputPath = _outputPath;

                _audioQueue?.Writer.TryComplete(ex);

                Cleanup();
                TryDeleteFile(outputPath);

                throw new InvalidOperationException(
                    "Failed to start audio recording.",
                    ex);
            }
        }
    }

    public async Task<AudioRecordingResult> RecordUntilSilenceAsync(
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (!StartRecording())
        {
            throw new InvalidOperationException(
                "Failed to start audio recording.");
        }

        Task speechStartedTask;
        Task silenceTask;

        lock (_sync)
        {
            speechStartedTask = _speechStarted!.Task;
            silenceTask = _silenceDetected!.Task;
        }

        try
        {
            return await WaitForSpeechAndStopAsync(
                speechStartedTask,
                silenceTask,
                _initialSilenceTimeout,
                cancellationToken,
                StopRecordingAsync).ConfigureAwait(false);
        }
        catch
        {
            try
            {
                var outputPath = await StopRecordingAsync(
                    CancellationToken.None).ConfigureAwait(false);

                TryDeleteFile(outputPath);
            }
            catch
            {
                // Preserve the original exception.
            }

            throw;
        }
    }

    public async Task<string> StopRecordingAsync(
        CancellationToken cancellationToken)
    {
        WaveIn waveIn;
        Task<Exception?> stoppedTask;
        Task? processingTask;
        SpeechEndDetector speechEndDetector;
        string outputPath;

        lock (_sync)
        {
            waveIn = _waveIn
                ?? throw new InvalidOperationException(
                    "Recording has not started.");

            if (_stopRequested)
            {
                throw new InvalidOperationException(
                    "Recording is already stopping.");
            }
            speechEndDetector = _speechEndDetector
                ?? throw new InvalidOperationException(
                    "Speech end detector is not initialized.");

            _stopRequested = true;

            stoppedTask = _recordingStopped!.Task;
            processingTask = _processingTask;
            outputPath = _outputPath!;
        }

        try
        {
            waveIn.StopRecording();
        }
        catch (Exception ex)
        {
            lock (_sync)
            {
                _audioQueue?.Writer.TryComplete(ex);
                Cleanup();
            }

            if (processingTask is not null)
            {
                try
                {
                    await processingTask.ConfigureAwait(false);
                }
                catch
                {
                    // Preserve the original recording stop error.
                }
            }

            TryDeleteFile(outputPath);

            throw new InvalidOperationException(
                "Failed to stop audio recording.",
                ex);
        }

        try
        {
            var recordingError = await stoppedTask.ConfigureAwait(false);

            return await FinalizeRecordingAfterProcessingAsync(
                outputPath,
                processingTask ?? Task.CompletedTask,
                recordingError,
                speechEndDetector,
                cancellationToken,
                diagnosticCopy: _diagnosticCopy).ConfigureAwait(false);
        }
        finally
        {
            lock (_sync)
            {
                _stopRequested = false;
            }
        }
    }

    /// <summary>
    /// Waits for audio processing to complete and finalizes the recorded WAV file.
    /// </summary>
    internal static async Task<string> FinalizeRecordingAfterProcessingAsync(
        string inputPath,
        Task processingTask,
        Exception? recordingError,
        SpeechEndDetector speechEndDetector,
        CancellationToken cancellationToken,
        Action<string?>? deleteFile = null,
        Action<string, string>? diagnosticCopy = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(inputPath);
        ArgumentNullException.ThrowIfNull(processingTask);
        ArgumentNullException.ThrowIfNull(speechEndDetector);

        Exception? processingError = null;

        try
        {
            await processingTask.ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            processingError = ex;
        }

        var error = recordingError ?? processingError;
        var delete = deleteFile ?? TryDeleteFile;

        if (error is not null)
        {
            delete(inputPath);

            throw new InvalidOperationException(
                "An error occurred while recording or processing audio.",
                error);
        }

        if (cancellationToken.IsCancellationRequested)
        {
            delete(inputPath);
            cancellationToken.ThrowIfCancellationRequested();
        }

        // Preserve the original recording before trimming.
        diagnosticCopy?.Invoke(inputPath, "before");

        var outputPath = Path.Combine(
            Path.GetTempPath(),
            $"LocalLlmDesktop-{Guid.NewGuid():N}-trimmed.wav");

        string finalizedPath;

        try
        {
            finalizedPath = FinalizeRecordingFile(
                inputPath,
                outputPath,
                speechEndDetector.SpeechStart,
                speechEndDetector.SpeechEnd,
                delete);
        }
        catch
        {
            // The finalized file will not be returned to the caller.
            delete(inputPath);
            throw;
        }

        // Preserve the finalized recording before temporary-file cleanup.
        diagnosticCopy?.Invoke(
            finalizedPath,
            "trimmed-after");

        // Trimming itself is not cancellable.
        // If cancellation was requested during trimming, delete the result.
        if (cancellationToken.IsCancellationRequested)
        {
            delete(finalizedPath);
            cancellationToken.ThrowIfCancellationRequested();
        }

        return finalizedPath;
    }

    /// <summary>
    /// Finalizes a recorded WAV file using the detected speech range.
    /// </summary>
    /// <remarks>
    /// When no speech range is available, the original recording is returned.
    /// When trimming succeeds, the original recording is deleted on a best-effort basis.
    /// </remarks>
    internal static string FinalizeRecordingFile(
        string inputPath,
        string outputPath,
        TimeSpan? speechStart,
        TimeSpan? speechEnd,
        Action<string?>? deleteFile = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(inputPath);
        ArgumentException.ThrowIfNullOrWhiteSpace(outputPath);

        // No speech was detected. Keep the original recording.
        if (speechStart is null && speechEnd is null)
        {
            return inputPath;
        }

        // A partial speech range is invalid.
        if (speechStart is null || speechEnd is null)
        {
            throw new InvalidOperationException(
                "Both speech start and end must be available.");
        }

        WaveAudioTrimmer.Trim(
            inputPath,
            outputPath,
            speechStart.Value,
            speechEnd.Value,
            TimeSpan.FromMilliseconds(200),
            TimeSpan.FromMilliseconds(200));

        // Transfer ownership to the caller only after trimming succeeds.
        (deleteFile ?? TryDeleteFile)(inputPath);

        return outputPath;
    }

    internal static async Task<bool> WaitForSpeechStartOrTimeoutAsync(
        Task speechStartedTask,
        TimeSpan timeout,
        CancellationToken cancellationToken)
    {
        var timeoutTask = Task.Delay(
            timeout,
            cancellationToken);

        var completedTask = await Task.WhenAny(
            speechStartedTask,
            timeoutTask).ConfigureAwait(false);

        if (completedTask == speechStartedTask)
        {
            await speechStartedTask.ConfigureAwait(false);
            return true;
        }

        await timeoutTask.ConfigureAwait(false);
        return false;
    }

    internal static async Task<AudioRecordingResult>
        WaitForSpeechAndStopAsync(
            Task speechStartedTask,
            Task silenceTask,
            TimeSpan initialSilenceTimeout,
            CancellationToken cancellationToken,
            Func<CancellationToken, Task<string>> stopRecording)
    {
        ArgumentNullException.ThrowIfNull(speechStartedTask);
        ArgumentNullException.ThrowIfNull(silenceTask);
        ArgumentNullException.ThrowIfNull(stopRecording);

        var hasSpeech = await WaitForSpeechStartOrTimeoutAsync(
            speechStartedTask,
            initialSilenceTimeout,
            cancellationToken).ConfigureAwait(false);

        if (!hasSpeech)
        {
            var outputPath = await stopRecording(cancellationToken)
                .ConfigureAwait(false);

            return new AudioRecordingResult(
                outputPath,
                HasSpeech: false);
        }

        await silenceTask.WaitAsync(cancellationToken)
            .ConfigureAwait(false);

        var finalizedPath = await stopRecording(cancellationToken)
            .ConfigureAwait(false);

        return new AudioRecordingResult(
            finalizedPath,
            HasSpeech: true);
    }

    private async Task ProcessAudioQueueAsync()
    {
        var reader = _audioQueue!.Reader;
        var detector = _speechEndDetector!;

        try
        {
            await foreach (var pcmData in reader.ReadAllAsync())
            {
                var speechWasDetected = detector.SpeechStart is not null;

                var speechEnded = detector.Process(pcmData);

                if (!speechWasDetected && detector.SpeechStart is not null)
                {
                    _speechStarted?.TrySetResult(true);
                }

                if (speechEnded)
                {
                    _silenceDetected?.TrySetResult(true);
                }
            }
        }
        catch (Exception ex)
        {
            lock (_sync)
            {
                _processingError ??= ex;
                _audioQueue?.Writer.TryComplete(ex);
            }

            SignalRecordingError(ex);
            throw;
        }
    }

    private void SignalRecordingError(Exception exception)
    {
        if (_speechStarted?.TrySetException(exception) == true)
        {
            return;
        }

        _silenceDetected?.TrySetException(exception);
    }

    private void OnDataAvailable(
        object? sender,
        WaveInEventArgs e)
    {
        lock (_sync)
        {
            try
            {
                _writer?.Write(e.Buffer, 0, e.BytesRecorded);

                if (_audioQueue is null || _processingError is not null)
                {
                    return;
                }

                var pcmData = e.Buffer
                    .AsSpan(0, e.BytesRecorded)
                    .ToArray();

                if (!_audioQueue.Writer.TryWrite(pcmData))
                {
                    var error = new InvalidOperationException(
                        "The audio processing queue is full.");

                    _processingError = error;
                    _audioQueue.Writer.TryComplete(error);
                    _speechStarted?.TrySetException(error);
                    _silenceDetected?.TrySetException(error);
                }
            }
            catch (Exception ex)
            {
                _processingError = ex;
                _audioQueue?.Writer.TryComplete(ex);
                SignalRecordingError(ex);
            }
        }
    }

    private void OnRecordingStopped(
        object? sender,
        StoppedEventArgs e)
    {
        Exception? error = e.Exception;

        lock (_sync)
        {
            if (!_stopRequested && error is null)
            {
                error = new InvalidOperationException(
                    "Audio recording stopped unexpectedly.");
            }

            if (error is not null)
            {
               SignalRecordingError(error);
            }

            _audioQueue?.Writer.TryComplete(_processingError);

            try
            {
                _writer?.Dispose();
            }
            catch (Exception ex)
            {
                error ??= ex;
            }
            finally
            {
                _writer = null;
            }

            try
            {
                _waveIn?.Dispose();
            }
            catch (Exception ex)
            {
                error ??= ex;
            }
            finally
            {
                _waveIn = null;
            }

            _recordingStopped?.TrySetResult(error);
        }
    }

    private void Cleanup()
    {
        try
        {
            _writer?.Dispose();
        }
        catch
        {
            // Preserve the original recording error.
        }
        finally
        {
            _writer = null;
        }

        try
        {
            _waveIn?.Dispose();
        }
        catch
        {
            // Preserve the original recording error.
        }
        finally
        {
            _waveIn = null;
        }

        _audioQueue?.Writer.TryComplete();

        _recordingStopped = null;
        _silenceDetected = null;
        _speechStarted = null;
        _audioQueue = null;
        _processingTask = null;
        _speechEndDetector = null;
        _processingError = null;
        _outputPath = null;
        _stopRequested = false;
    }

    private static void TryDeleteFile(string? path)
    {
        if (string.IsNullOrEmpty(path))
        {
            return;
        }

        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch
        {
            // Temporary file cleanup is best-effort.
        }
    }
}

// [SupportedOSPlatform("windows")]
// public class AudioRecorder : IAudioRecorder
// {
//     private readonly object _sync = new();

//     private WaveIn? _waveIn;
//     private WaveFileWriter? _writer;
//     private TaskCompletionSource<Exception?>? _recordingStopped;
//     private string? _outputPath;
//     private bool _stopRequested;
//     private SilenceDetector? _silenceDetector;
//     private TaskCompletionSource<bool>? _silenceDetected;
//     public double CurrentRms
//     {
//         get
//         {
//             lock (_sync)
//             {
//                 return _silenceDetector?.LastRms ?? 0;
//             }
//         }
//     }

//     public bool StartRecording()
//     {
//         lock (_sync)
//         {
//             if (_waveIn is not null)
//             {
//                 return false;
//             }

//             try
//             {
//                 _outputPath = Path.Combine(
//                     Path.GetTempPath(),
//                     $"LocalLlmDesktop-{Guid.NewGuid():N}.wav");

//                 var waveFormat = new WaveFormat(
//                     16000,
//                     16,
//                     1);

//                 var waveIn = new WaveIn
//                 {
//                     DeviceNumber = 0,
//                     WaveFormat = waveFormat
//                 };

//                 var writer = new WaveFileWriter(
//                     _outputPath,
//                     waveFormat);

//                 _recordingStopped = new TaskCompletionSource<Exception?>(
//                     TaskCreationOptions.RunContinuationsAsynchronously);

//                 _silenceDetector = new SilenceDetector(
//                     sampleRate: 16000,
//                     threshold: 480,
//                     requiredSilenceDuration: TimeSpan.FromSeconds(1.5));

//                 _silenceDetected = new TaskCompletionSource<bool>(
//                     TaskCreationOptions.RunContinuationsAsynchronously);

//                 _waveIn = waveIn;
//                 _writer = writer;

//                 waveIn.DataAvailable += OnDataAvailable;
//                 waveIn.RecordingStopped += OnRecordingStopped;

//                 waveIn.StartRecording();

//                 return true;
//             }
//             catch (Exception ex)
//             {
//                 var outputPath = _outputPath;

//                 Cleanup();
//                 TryDeleteFile(outputPath);

//                 throw new InvalidOperationException(
//                     "Failed to start audio recording.",
//                     ex);
//             }
//         }
//     }

//     public async Task<string> RecordUntilSilenceAsync(
//         CancellationToken cancellationToken)
//     {
//         cancellationToken.ThrowIfCancellationRequested();

//         if (!StartRecording())
//         {
//             throw new InvalidOperationException(
//                 "Failed to start audio recording.");
//         }

//         Task silenceTask;

//         lock (_sync)
//         {
//             silenceTask = _silenceDetected!.Task;
//         }

//         try
//         {
//             await silenceTask.WaitAsync(cancellationToken)
//                 .ConfigureAwait(false);
//         }
//         catch (OperationCanceledException)
//             when (cancellationToken.IsCancellationRequested)
//         {
//             try
//             {
//                 var outputPath = await StopRecordingAsync(
//                     CancellationToken.None).ConfigureAwait(false);

//                 TryDeleteFile(outputPath);
//             }
//             catch
//             {
//                 // Preserve the cancellation exception.
//             }

//             throw;
//         }

//         return await StopRecordingAsync(cancellationToken)
//             .ConfigureAwait(false);
//     }   

//     public async Task<string> StopRecordingAsync(
//         CancellationToken cancellationToken)
//     {
//         WaveIn waveIn;
//         Task<Exception?> stoppedTask;
//         string outputPath;

//         lock (_sync)
//         {
//             waveIn = _waveIn
//                 ?? throw new InvalidOperationException(
//                     "Recording has not started.");

//             if (_stopRequested)
//             {
//                 throw new InvalidOperationException(
//                     "Recording is already stopping.");
//             }

//             _stopRequested = true;
//             stoppedTask = _recordingStopped!.Task;
//             outputPath = _outputPath!;
//         }

//         try
//         {
//             waveIn.StopRecording();
//         }
//         catch (Exception ex)
//         {
//             lock (_sync)
//             {
//                 Cleanup();
//             }

//             TryDeleteFile(outputPath);

//             throw new InvalidOperationException(
//                 "Failed to stop audio recording.",
//                 ex);
//         }

//         var error = await stoppedTask.ConfigureAwait(false);

//         if (cancellationToken.IsCancellationRequested)
//         {
//             TryDeleteFile(outputPath);
//             cancellationToken.ThrowIfCancellationRequested();
//         }

//         if (error is not null)
//         {
//             TryDeleteFile(outputPath);

//             throw new InvalidOperationException(
//                 "An error occurred while recording.",
//                 error);
//         }

//         return outputPath;
//     }
//     private void OnRecordingStopped(
//         object? sender,
//         StoppedEventArgs e)
//     {
//         Exception? error = e.Exception;

//         lock (_sync)
//         {
//             try
//             {
//                 _writer?.Dispose();
//             }
//             catch (Exception ex)
//             {
//                 error ??= ex;
//             }
//             finally
//             {
//                 _writer = null;
//             }

//             try
//             {
//                 _waveIn?.Dispose();
//             }
//             catch (Exception ex)
//             {
//                 error ??= ex;
//             }
//             finally
//             {
//                 _waveIn = null;
//                 _stopRequested = false;
//             }

//             _recordingStopped?.TrySetResult(error);
//         }
//     }

//     private void OnDataAvailable(
//         object? sender,
//         WaveInEventArgs e)
//     {
//         lock (_sync)
//         {
//             _writer?.Write(e.Buffer, 0, e.BytesRecorded);

//             if (_silenceDetector?.Process(
//                 e.Buffer.AsSpan(0, e.BytesRecorded)) == true)
//             {
//                 _silenceDetected?.TrySetResult(true);
//             }
//         }
//     }

//     private void Cleanup()
//     {
//         try
//         {
//             _writer?.Dispose();
//         }
//         catch
//         {
//             // Preserve the original recording error.
//         }
//         finally
//         {
//             _writer = null;
//         }

//         try
//         {
//             _waveIn?.Dispose();
//         }
//         catch
//         {
//             // Preserve the original recording error.
//         }
//         finally
//         {
//             _waveIn = null;
//         }

//         _recordingStopped = null;
//         _silenceDetector = null;
//         _silenceDetected = null;
//         _outputPath = null;
//         _stopRequested = false;
//     }

//     private static void TryDeleteFile(string? path)
//     {
//         if (string.IsNullOrEmpty(path))
//         {
//             return;
//         }

//         try
//         {
//             if (File.Exists(path))
//             {
//                 File.Delete(path);
//             }
//         }
//         catch
//         {
//             // Temporary file cleanup is best-effort.
//         }
//     }
// }
