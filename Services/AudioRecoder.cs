
using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using NAudio.Wave;
using System.Runtime.Versioning;

namespace LocalLlmDesktop.Services;

[SupportedOSPlatform("windows")]
public class AudioRecorder : IAudioRecorder
{
    private readonly object _sync = new();

    private WaveIn? _waveIn;
    private WaveFileWriter? _writer;
    private TaskCompletionSource<Exception?>? _recordingStopped;
    private string? _outputPath;
    private bool _stopRequested;
    private SilenceDetector? _silenceDetector;
    private TaskCompletionSource<bool>? _silenceDetected;
    public double CurrentRms
    {
        get
        {
            lock (_sync)
            {
                return _silenceDetector?.LastRms ?? 0;
            }
        }
    }

    public bool StartRecording()
    {
        lock (_sync)
        {
            if (_waveIn is not null)
            {
                return false;
            }

            try
            {
                _outputPath = Path.Combine(
                    Path.GetTempPath(),
                    $"LocalLlmDesktop-{Guid.NewGuid():N}.wav");

                var waveFormat = new WaveFormat(
                    16000,
                    16,
                    1);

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

                _silenceDetector = new SilenceDetector(
                    sampleRate: 16000,
                    threshold: 480,
                    requiredSilenceDuration: TimeSpan.FromSeconds(1.5));

                _silenceDetected = new TaskCompletionSource<bool>(
                    TaskCreationOptions.RunContinuationsAsynchronously);

                _waveIn = waveIn;
                _writer = writer;

                waveIn.DataAvailable += OnDataAvailable;
                waveIn.RecordingStopped += OnRecordingStopped;

                waveIn.StartRecording();

                return true;
            }
            catch (Exception ex)
            {
                var outputPath = _outputPath;

                Cleanup();
                TryDeleteFile(outputPath);

                throw new InvalidOperationException(
                    "Failed to start audio recording.",
                    ex);
            }
        }
    }

    public async Task<string> RecordUntilSilenceAsync(
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (!StartRecording())
        {
            throw new InvalidOperationException(
                "Failed to start audio recording.");
        }

        Task silenceTask;

        lock (_sync)
        {
            silenceTask = _silenceDetected!.Task;
        }

        try
        {
            await silenceTask.WaitAsync(cancellationToken)
                .ConfigureAwait(false);
        }
        catch (OperationCanceledException)
            when (cancellationToken.IsCancellationRequested)
        {
            try
            {
                var outputPath = await StopRecordingAsync(
                    CancellationToken.None).ConfigureAwait(false);

                TryDeleteFile(outputPath);
            }
            catch
            {
                // Preserve the cancellation exception.
            }

            throw;
        }

        return await StopRecordingAsync(cancellationToken)
            .ConfigureAwait(false);
    }   

    public async Task<string> StopRecordingAsync(
        CancellationToken cancellationToken)
    {
        WaveIn waveIn;
        Task<Exception?> stoppedTask;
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

            _stopRequested = true;
            stoppedTask = _recordingStopped!.Task;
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
                Cleanup();
            }

            TryDeleteFile(outputPath);

            throw new InvalidOperationException(
                "Failed to stop audio recording.",
                ex);
        }

        var error = await stoppedTask.ConfigureAwait(false);

        if (cancellationToken.IsCancellationRequested)
        {
            TryDeleteFile(outputPath);
            cancellationToken.ThrowIfCancellationRequested();
        }

        if (error is not null)
        {
            TryDeleteFile(outputPath);

            throw new InvalidOperationException(
                "An error occurred while recording.",
                error);
        }

        return outputPath;
    }
    private void OnRecordingStopped(
        object? sender,
        StoppedEventArgs e)
    {
        Exception? error = e.Exception;

        lock (_sync)
        {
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
                _stopRequested = false;
            }

            _recordingStopped?.TrySetResult(error);
        }
    }

    private void OnDataAvailable(
        object? sender,
        WaveInEventArgs e)
    {
        lock (_sync)
        {
            _writer?.Write(e.Buffer, 0, e.BytesRecorded);

            if (_silenceDetector?.Process(
                e.Buffer.AsSpan(0, e.BytesRecorded)) == true)
            {
                _silenceDetected?.TrySetResult(true);
            }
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

        _recordingStopped = null;
        _silenceDetector = null;
        _silenceDetected = null;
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
