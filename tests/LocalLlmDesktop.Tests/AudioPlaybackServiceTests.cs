using System;
using System.IO;
using System.Runtime.Versioning;
using System.Threading;
using System.Threading.Tasks;
using LocalLlmDesktop.Services;
using Xunit;
using NAudio.Wave;
using System.Buffers.Binary;

namespace LocalLlmDesktop.Tests;

[SupportedOSPlatform("windows")]
public class AudioPlaybackServiceTests
{
    [Fact]
    public async Task PlayAsync_throws_when_audio_stream_is_null()
    {
        var service = new AudioPlaybackService();

        await Assert.ThrowsAsync<ArgumentNullException>(
            () => service.PlayAsync(null!));
    }

    [Fact]
    public async Task PlayAsync_throws_when_audio_stream_is_empty()
    {
        var service = new AudioPlaybackService();

        using var audioStream = new MemoryStream();

        await Assert.ThrowsAsync<ArgumentException>(
            () => service.PlayAsync(audioStream));
    }

    [Fact]
    public async Task PlayAsync_cancels_before_playback_starts()
    {
        var service = new AudioPlaybackService();

        using var cancellationTokenSource =
            new CancellationTokenSource();

        await cancellationTokenSource.CancelAsync();

        using var audioStream = new MemoryStream(
            new byte[] { 1, 2, 3, 4 });

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => service.PlayAsync(
                audioStream,
                cancellationTokenSource.Token));
    }
    [Fact]
    public async Task PlayAsync_cancels_during_playback()
    {
        var player = new FakeWavePlayer();
        var service = new AudioPlaybackService(() => player);

        using var cancellationTokenSource =
            new CancellationTokenSource();

        using var audioStream = CreateTestWaveStream();

        var playTask = service.PlayAsync(
            audioStream,
            cancellationTokenSource.Token);

        await cancellationTokenSource.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => playTask);

        Assert.Equal(1, player.StopCallCount);
    }

    [Fact]
    public async Task PlayAsync_throws_when_stop_fails_during_cancellation()
    {
        var expectedException = new InvalidOperationException(
            "Simulated Stop failure.");

        var player = new FakeWavePlayer
        {
            StopException = expectedException
        };

        var service = new AudioPlaybackService(() => player);

        using var cancellationTokenSource =
            new CancellationTokenSource();

        using var audioStream = CreateTestWaveStream();

        var playTask = service.PlayAsync(
            audioStream,
            cancellationTokenSource.Token);

        await cancellationTokenSource.CancelAsync();

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => playTask);

        Assert.Equal(
            "Failed to stop audio playback.",
            exception.Message);

        Assert.Same(expectedException, exception.InnerException);
    }

    [Fact]
    public async Task PlayAsync_throws_when_playback_stopped_with_error()
    {
        var expectedException = new InvalidOperationException(
            "Simulated playback failure.");

        var player = new FakeWavePlayer();
        var service = new AudioPlaybackService(() => player);

        using var audioStream = CreateTestWaveStream();

        var playTask = service.PlayAsync(audioStream);

        player.Complete(expectedException);

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => playTask);

        Assert.Equal(
            "Audio playback failed.",
            exception.Message);

        Assert.Same(expectedException, exception.InnerException);
    }

    [Fact]
    public async Task PlayAsync_throws_when_finite_audio_data_ends_early()
    {
        var player = new FakeWavePlayer();
        var service = new AudioPlaybackService(() => player);

        using var audioStream = CreateTruncatedTestWaveStream();

        var exception = await Assert.ThrowsAsync<EndOfStreamException>(
            () => service.PlayAsync(audioStream));

        Assert.Equal(
            "Unexpected end of WAV audio data.",
            exception.Message);

        Assert.Equal(1, player.StopCallCount);
    }

    [Fact]
    public async Task PlayAsync_cancels_producer_when_playback_fails()
    {
        var expectedException = new InvalidOperationException(
            "Simulated playback failure.");

        var player = new FakeWavePlayer();
        var service = new AudioPlaybackService(() => player);

        using var audioStream = CreateBlockingTestWaveStream();

        var playTask = service.PlayAsync(audioStream);

        await player.PlayCalled.Task.WaitAsync(
            TimeSpan.FromSeconds(5));

        await audioStream.ReadBlocked.Task.WaitAsync(
            TimeSpan.FromSeconds(5));

        player.Complete(expectedException);

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => playTask);

        Assert.Equal(
            "Audio playback failed.",
            exception.Message);

        Assert.Same(expectedException, exception.InnerException);

        await audioStream.ReadCancellation.Task.WaitAsync(
            TimeSpan.FromSeconds(5));
    }

    [Fact]
    public async Task PlayAsync_cancels_producer_and_disposes_output_when_canceled()
    {
        var player = new FakeWavePlayer();
        var service = new AudioPlaybackService(() => player);

        using var cancellationTokenSource =
            new CancellationTokenSource();

        using var audioStream = CreateBlockingTestWaveStream();

        var playTask = service.PlayAsync(
            audioStream,
            cancellationTokenSource.Token);

        await player.PlayCalled.Task.WaitAsync(
            TimeSpan.FromSeconds(5));

        await audioStream.ReadBlocked.Task.WaitAsync(
            TimeSpan.FromSeconds(5));

        await cancellationTokenSource.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => playTask);

        await audioStream.ReadCancellation.Task.WaitAsync(
            TimeSpan.FromSeconds(5));

        Assert.Equal(1, player.StopCallCount);
        Assert.Equal(1, player.DisposeCallCount);
    }

    [Fact]
    public async Task PlayAsync_completes_when_unknown_length_audio_reaches_eof()
    {
        var player = new FakeWavePlayer();
        var service = new AudioPlaybackService(() => player);

        using var audioStream = CreateEofTestWaveStream();

        var playTask = service.PlayAsync(audioStream);

        await player.PlayCalled.Task.WaitAsync(
            TimeSpan.FromSeconds(5));

        await audioStream.EofReached.Task.WaitAsync(
            TimeSpan.FromSeconds(5));

        player.Complete();

        await playTask;

        Assert.Equal(1, player.DisposeCallCount);
    }

    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    public async Task PlayAsync_skips_unknown_chunks_with_correct_padding(
        uint chunkSize)
    {
        var player = new FakeWavePlayer();
        var service = new AudioPlaybackService(() => player);

        using var audioStream =
            CreateWaveStreamWithUnknownChunk(chunkSize);

        var playTask = service.PlayAsync(audioStream);

        await player.PlayCalled.Task.WaitAsync(
            TimeSpan.FromSeconds(5));

        player.Complete();

        await playTask;
    }

    [Fact]
    public async Task PlayAsync_throws_when_unknown_chunk_size_overflows_during_padding_calculation()
    {
        var data = new byte[20];

        "RIFF"u8.CopyTo(data.AsSpan(0, 4));

        BinaryPrimitives.WriteUInt32LittleEndian(
            data.AsSpan(4, 4),
            uint.MaxValue);

        "WAVE"u8.CopyTo(data.AsSpan(8, 4));
        "JUNK"u8.CopyTo(data.AsSpan(12, 4));

        BinaryPrimitives.WriteUInt32LittleEndian(
            data.AsSpan(16, 4),
            uint.MaxValue);

        using var audioStream = new MemoryStream(
            data,
            writable: false);

        var service = new AudioPlaybackService();

        var exception = await Assert.ThrowsAsync<EndOfStreamException>(
            () => service.PlayAsync(audioStream));

        Assert.Equal(
            "Unexpected end of WAV chunk.",
            exception.Message);
    }

    [Fact]
    public async Task PlayAsync_reads_wave_stream_when_reads_return_partial_data()
    {
        var player = new FakeWavePlayer();
        var service = new AudioPlaybackService(() => player);

        using var audioStream = new PartialReadStream(
            CreateWaveStreamWithUnknownChunk(3),
            maxReadSize: 3);

        var playTask = service.PlayAsync(audioStream);

        await player.PlayCalled.Task.WaitAsync(
            TimeSpan.FromSeconds(5));

        player.Complete();

        await playTask;

        Assert.True(audioStream.ReadCallCount > 1);
    }

    [Fact]
    public async Task PlayAsync_throws_when_chunk_header_ends_early()
    {
        var data = new byte[16];

        "RIFF"u8.CopyTo(data.AsSpan(0, 4));

        BinaryPrimitives.WriteUInt32LittleEndian(
            data.AsSpan(4, 4),
            8);

        "WAVE"u8.CopyTo(data.AsSpan(8, 4));
        "JUNK"u8.CopyTo(data.AsSpan(12, 4));

        using var audioStream = new MemoryStream(
            data,
            writable: false);

        var service = new AudioPlaybackService();

        var exception = await Assert.ThrowsAsync<EndOfStreamException>(
            () => service.PlayAsync(audioStream));

        Assert.Equal(
            "Unexpected end of WAV stream.",
            exception.Message);
    }

    [Fact]
    public async Task PlayAsync_throws_when_unknown_chunk_data_ends_early()
    {
        var player = new FakeWavePlayer();
        var service = new AudioPlaybackService(() => player);

        using var completeStream =
            CreateWaveStreamWithUnknownChunk(4);

        var data = completeStream.ToArray();

        // JUNKチャンクのデータ本体を4バイト中2バイトだけ残す。
        Array.Resize(ref data, 46);

        using var audioStream = new MemoryStream(
            data,
            writable: false);

        var exception = await Assert.ThrowsAsync<EndOfStreamException>(
            () => service.PlayAsync(audioStream));

        Assert.Equal(
            "Unexpected end of WAV chunk.",
            exception.Message);
    }

    [Fact]
    public async Task PlayAsync_throws_when_unknown_chunk_padding_ends_early()
    {
        using var completeStream =
            CreateWaveStreamWithUnknownChunk(3);

        var data = completeStream.ToArray();

        // JUNKチャンクのデータ3バイトは残し、パディング1バイトを欠落させる。
        Array.Resize(ref data, 47);

        using var audioStream = new MemoryStream(
            data,
            writable: false);

        var service = new AudioPlaybackService();

        var exception = await Assert.ThrowsAsync<EndOfStreamException>(
            () => service.PlayAsync(audioStream));

        Assert.Equal(
            "Unexpected end of WAV chunk.",
            exception.Message);
    }

    private static MemoryStream CreateWaveStreamWithUnknownChunk(
    uint chunkSize)
    {
        var paddedChunkSize = (int)(chunkSize + (chunkSize % 2));
        var dataOffset = 44 + paddedChunkSize;
        var dataLength = 320;

        var data = new byte[dataOffset + 8 + dataLength];

        "RIFF"u8.CopyTo(data.AsSpan(0, 4));
        BinaryPrimitives.WriteUInt32LittleEndian(
            data.AsSpan(4, 4),
            (uint)(data.Length - 8));

        "WAVE"u8.CopyTo(data.AsSpan(8, 4));

        "fmt "u8.CopyTo(data.AsSpan(12, 4));
        BinaryPrimitives.WriteUInt32LittleEndian(
            data.AsSpan(16, 4),
            16);

        BinaryPrimitives.WriteUInt16LittleEndian(
            data.AsSpan(20, 2),
            1);
        BinaryPrimitives.WriteUInt16LittleEndian(
            data.AsSpan(22, 2),
            1);
        BinaryPrimitives.WriteUInt32LittleEndian(
            data.AsSpan(24, 4),
            16000);
        BinaryPrimitives.WriteUInt32LittleEndian(
            data.AsSpan(28, 4),
            32000);
        BinaryPrimitives.WriteUInt16LittleEndian(
            data.AsSpan(32, 2),
            2);
        BinaryPrimitives.WriteUInt16LittleEndian(
            data.AsSpan(34, 2),
            16);

        "JUNK"u8.CopyTo(data.AsSpan(36, 4));
        BinaryPrimitives.WriteUInt32LittleEndian(
            data.AsSpan(40, 4),
            chunkSize);

        "data"u8.CopyTo(data.AsSpan(dataOffset, 4));
        BinaryPrimitives.WriteUInt32LittleEndian(
            data.AsSpan(dataOffset + 4, 4),
            (uint)dataLength);

        return new MemoryStream(data, writable: false);
    }

    private static MemoryStream CreateTestWaveStream()
    {
        using var stream = new MemoryStream();

        using (var writer = new WaveFileWriter(
            stream,
            new WaveFormat(16000, 16, 1)))
        {
            writer.Write(new byte[320]);
        }

        return new MemoryStream(
            stream.ToArray(),
            writable: false);
    }

    private static MemoryStream CreateTruncatedTestWaveStream()
    {
        using var stream = new MemoryStream();

        using (var writer = new WaveFileWriter(
            stream,
            new WaveFormat(16000, 16, 1)))
        {
            writer.Write(new byte[6400]);
        }

        var data = stream.ToArray();

        Array.Resize(
            ref data,
            data.Length - 2400);

        return new MemoryStream(
            data,
            writable: false);
    }

    private static BlockingReadStream CreateBlockingTestWaveStream()
    {
        using var stream = new MemoryStream();

        using (var writer = new WaveFileWriter(
            stream,
            new WaveFormat(16000, 16, 1)))
        {
            writer.Write(new byte[3200]);
        }

        var data = stream.ToArray();

        BinaryPrimitives.WriteUInt32LittleEndian(
            data.AsSpan(40, 4),
            uint.MaxValue);

        return new BlockingReadStream(data);
    }

    private sealed class PartialReadStream : Stream
    {
        private readonly Stream _innerStream;
        private readonly int _maxReadSize;

        public int ReadCallCount { get; private set; }

        public PartialReadStream(
            Stream innerStream,
            int maxReadSize)
        {
            ArgumentNullException.ThrowIfNull(innerStream);

            if (maxReadSize <= 0)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(maxReadSize));
            }

            _innerStream = innerStream;
            _maxReadSize = maxReadSize;
        }

        public override bool CanRead => true;

        public override bool CanSeek => false;

        public override bool CanWrite => false;

        public override long Length =>
            throw new NotSupportedException();

        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        public override int Read(
            byte[] buffer,
            int offset,
            int count)
        {
            ReadCallCount++;

            return _innerStream.Read(
                buffer,
                offset,
                Math.Min(count, _maxReadSize));
        }

        public override ValueTask<int> ReadAsync(
            Memory<byte> buffer,
            CancellationToken cancellationToken = default)
        {
            ReadCallCount++;

            var limitedBuffer = buffer[
                ..Math.Min(buffer.Length, _maxReadSize)];

            return _innerStream.ReadAsync(
                limitedBuffer,
                cancellationToken);
        }

        public override void Flush()
        {
        }

        public override long Seek(
            long offset,
            SeekOrigin origin)
        {
            throw new NotSupportedException();
        }

        public override void SetLength(long value)
        {
            throw new NotSupportedException();
        }

        public override void Write(
            byte[] buffer,
            int offset,
            int count)
        {
            throw new NotSupportedException();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _innerStream.Dispose();
            }

            base.Dispose(disposing);
        }
    }

    private static EofTrackingStream CreateEofTestWaveStream()
    {
        using var stream = new MemoryStream();

        using (var writer = new WaveFileWriter(
            stream,
            new WaveFormat(16000, 16, 1)))
        {
            writer.Write(new byte[320]);
        }

        var data = stream.ToArray();

        BinaryPrimitives.WriteUInt32LittleEndian(
            data.AsSpan(40, 4),
            uint.MaxValue);

        return new EofTrackingStream(data);
    }

        private sealed class EofTrackingStream : Stream
    {
        private readonly MemoryStream _innerStream;

        public EofTrackingStream(byte[] data)
        {
            _innerStream = new MemoryStream(
                data,
                writable: false);
        }

        public TaskCompletionSource<bool> EofReached { get; } =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        public override bool CanRead => true;

        public override bool CanSeek => false;

        public override bool CanWrite => false;

        public override long Length =>
            throw new NotSupportedException();

        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        public override int Read(
            byte[] buffer,
            int offset,
            int count)
        {
            var bytesRead = _innerStream.Read(
                buffer,
                offset,
                count);

            if (bytesRead == 0)
            {
                EofReached.TrySetResult(true);
            }

            return bytesRead;
        }

        public override async ValueTask<int> ReadAsync(
            Memory<byte> buffer,
            CancellationToken cancellationToken = default)
        {
            var bytesRead = await _innerStream.ReadAsync(
                buffer,
                cancellationToken);

            if (bytesRead == 0)
            {
                EofReached.TrySetResult(true);
            }

            return bytesRead;
        }

        public override void Flush()
        {
        }

        public override long Seek(
            long offset,
            SeekOrigin origin)
        {
            throw new NotSupportedException();
        }

        public override void SetLength(long value)
        {
            throw new NotSupportedException();
        }

        public override void Write(
            byte[] buffer,
            int offset,
            int count)
        {
            throw new NotSupportedException();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _innerStream.Dispose();
            }

            base.Dispose(disposing);
        }
    }

    private sealed class BlockingReadStream : Stream
    {
        private readonly MemoryStream _innerStream;

        public BlockingReadStream(byte[] data)
        {
            _innerStream = new MemoryStream(
                data,
                writable: false);
        }

        public TaskCompletionSource<bool> ReadBlocked { get; } =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        public TaskCompletionSource<bool> ReadCancellation { get; } =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        public override bool CanRead => true;

        public override bool CanSeek => false;

        public override bool CanWrite => false;

        public override long Length =>
            throw new NotSupportedException();

        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        public override int Read(
            byte[] buffer,
            int offset,
            int count)
        {
            return _innerStream.Read(buffer, offset, count);
        }

        public override async ValueTask<int> ReadAsync(
            Memory<byte> buffer,
            CancellationToken cancellationToken = default)
        {
            var bytesRead = await _innerStream.ReadAsync(
                buffer,
                cancellationToken);

            if (bytesRead > 0)
            {
                return bytesRead;
            }

            ReadBlocked.TrySetResult(true);

            try
            {
                await Task.Delay(
                    Timeout.InfiniteTimeSpan,
                    cancellationToken);
            }
            catch (OperationCanceledException)
                when (cancellationToken.IsCancellationRequested)
            {
                ReadCancellation.TrySetResult(true);
                throw;
            }

            return 0;
        }

        public override void Flush()
        {
        }

        public override long Seek(long offset, SeekOrigin origin)
        {
            throw new NotSupportedException();
        }

        public override void SetLength(long value)
        {
            throw new NotSupportedException();
        }

        public override void Write(
            byte[] buffer,
            int offset,
            int count)
        {
            throw new NotSupportedException();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _innerStream.Dispose();
            }

            base.Dispose(disposing);
        }
    }
    private sealed class FakeWavePlayer : IWavePlayer
    {
        public int StopCallCount { get; private set; }

        public int DisposeCallCount { get; private set; }

        public Exception? StopException { get; init; }

        public TaskCompletionSource<bool> PlayCalled { get; } =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        public PlaybackState PlaybackState { get; private set; }

        public float Volume { get; set; } = 1.0f;

        public WaveFormat OutputWaveFormat =>
            WaveFormat.CreateIeeeFloatWaveFormat(16000, 1);

        public event EventHandler<StoppedEventArgs>? PlaybackStopped;

        public void Init(IWaveProvider waveProvider)
        {
        }

        public void Play()
        {
            PlaybackState = PlaybackState.Playing;
            PlayCalled.TrySetResult(true);
        }

        public void Pause()
        {
            PlaybackState = PlaybackState.Paused;
        }

        public void Stop()
        {
            StopCallCount++;

            if (StopException is not null)
            {
                throw StopException;
            }

            PlaybackState = PlaybackState.Stopped;
            Complete();
        }

        public void Complete(Exception? exception = null)
        {
            PlaybackState = PlaybackState.Stopped;

            PlaybackStopped?.Invoke(
                this,
                new StoppedEventArgs(exception));
        }

        public void Dispose()
        {
            DisposeCallCount++;
        }
    }
}