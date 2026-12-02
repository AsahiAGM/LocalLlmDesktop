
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

                _waveIn = waveIn;
                _writer = writer;

                waveIn.DataAvailable += OnDataAvailable;
                waveIn.RecordingStopped += OnRecordingStopped;

                waveIn.StartRecording();

                return true;
            }
            catch
            {
                Cleanup();
                return false;
            }
        }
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

            stoppedTask = _recordingStopped!.Task;
            outputPath = _outputPath!;
        }

        waveIn.StopRecording();

        var error = await stoppedTask.WaitAsync(cancellationToken);

        if (error is not null)
        {
            throw new InvalidOperationException(
                "An error occurred while recording.",
                error);
        }

        return outputPath;
    }

    private void OnDataAvailable(
        object? sender,
        WaveInEventArgs e)
    {
        lock (_sync)
        {
            _writer?.Write(e.Buffer, 0, e.BytesRecorded);
        }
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

            _writer = null;

            _waveIn?.Dispose();
            _waveIn = null;

            _recordingStopped?.TrySetResult(error);
        }
    }

    private void Cleanup()
    {
        _writer?.Dispose();
        _writer = null;

        _waveIn?.Dispose();
        _waveIn = null;

        _recordingStopped = null;
        _outputPath = null;
    }
}
