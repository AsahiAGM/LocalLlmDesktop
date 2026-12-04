
using System.Diagnostics;
using System.Net.Http.Headers;
using System.Text;
using NAudio.Wave;

const string baseUrl = "http://127.0.0.1:50021/";
const int speaker = 8;
const double segmentLength = 0.3;
const int prebufferSegments = 2;
//const int bufferDurationSeconds = 10;

using var httpClient = new HttpClient
{
    BaseAddress = new Uri(baseUrl),
    Timeout = TimeSpan.FromMinutes(3)
};

Console.WriteLine("VOICEVOX Streaming Playback Probe");
Console.WriteLine($"Speaker: {speaker}");
Console.WriteLine($"Segment Length: {segmentLength}");
Console.WriteLine($"Prebuffer: {prebufferSegments} segments");

Console.Write("合成する文章を入力してください: ");
var text = Console.ReadLine();

if (string.IsNullOrWhiteSpace(text))
{
    Console.WriteLine("文章が入力されていません。");
    return;
}

if (!OperatingSystem.IsWindows())
{
    throw new PlatformNotSupportedException(
        "This probe requires Windows.");
}

try
{
    // 1. AudioQuery取得
    var queryUrl =
        $"audio_query?text={Uri.EscapeDataString(text)}&speaker={speaker}";

    using var queryResponse = await httpClient.PostAsync(queryUrl, null);
    var queryJson = await queryResponse.Content.ReadAsStringAsync();

    if (!queryResponse.IsSuccessStatusCode)
    {
        Console.WriteLine($"AudioQuery Error: {(int)queryResponse.StatusCode}");
        Console.WriteLine(queryJson);
        return;
    }

    // 2. Streaming Synthesis開始
    var requestUrl =
        $"streaming_synthesis?speaker={speaker}" +
        "&start_offset=0" +
        $"&segment_length={segmentLength}" +
        "&enable_interrogative_upspeak=false";

    using var request = new HttpRequestMessage(HttpMethod.Post, requestUrl)
    {
        Content = new StringContent(queryJson)
    };

    request.Content.Headers.ContentType =
        new MediaTypeHeaderValue("application/json");

    var totalStopwatch = Stopwatch.StartNew();

    using var response = await httpClient.SendAsync(
        request,
        HttpCompletionOption.ResponseHeadersRead);

    Console.WriteLine($"HTTP Status: {(int)response.StatusCode}");
    Console.WriteLine($"Content-Type: {response.Content.Headers.ContentType}");

    if (!response.IsSuccessStatusCode)
    {
        Console.WriteLine(await response.Content.ReadAsStringAsync());
        return;
    }

    // 3. 再生バッファ初期化
    var waveFormat = new WaveFormat(24000, 16, 1);

    var bufferedProvider = new BufferedWaveProvider(waveFormat)
    {
        ReadFully = true,
        DiscardOnBufferOverflow = false
    };

    var prebufferBytes =
        (int)(waveFormat.AverageBytesPerSecond * segmentLength * prebufferSegments);

    using var waveOut = new WaveOut();
    waveOut.Init(bufferedProvider);

    var playbackStopped =
        new TaskCompletionSource<StoppedEventArgs>(
            TaskCreationOptions.RunContinuationsAsynchronously);

    waveOut.PlaybackStopped += (_, args) =>
    {
        playbackStopped.TrySetResult(args);
    };

    // 4. HTTP Response Streamを取得
    await using var input = await response.Content.ReadAsStreamAsync();

    // 今回のVOICEVOX応答で確認済みの44バイトWAVヘッダーを読む
    var header = new byte[44];
    await input.ReadExactlyAsync(header);

    if (Encoding.ASCII.GetString(header, 0, 4) != "RIFF" ||
        Encoding.ASCII.GetString(header, 8, 4) != "WAVE")
    {
        Console.WriteLine("Unexpected WAV header.");
        return;
    }

    Console.WriteLine("WAV header received.");

    // 5. PCMデータを逐次バッファに追加
    var readBuffer = new byte[81920];

    long totalAudioBytes = 0;
    int readCount = 0;
    bool playbackStarted = false;

    var firstAudioStopwatch = Stopwatch.StartNew();
    var firstAudioDataTime = TimeSpan.Zero;
    var playbackStopwatch = new Stopwatch();

    while (true)
    {
        var bytesRead = await input.ReadAsync(readBuffer);

        if (bytesRead == 0)
            break;

        if (readCount == 0)
        {
            firstAudioDataTime = firstAudioStopwatch.Elapsed;
        }
        readCount++;
        totalAudioBytes += bytesRead;

        // バッファが満杯にならないよう、再生側の消費を待つ
        while (bufferedProvider.BufferedBytes + bytesRead >
               bufferedProvider.BufferLength)
        {
            await Task.Delay(10);
        }

        bufferedProvider.AddSamples(readBuffer, 0, bytesRead);

        if (!playbackStarted &&
            bufferedProvider.BufferedBytes >= prebufferBytes)
        {
            playbackStopwatch.Start();
            waveOut.Play();
            playbackStarted = true;

            Console.WriteLine(
                $"Playback Started: {firstAudioStopwatch.Elapsed.TotalMilliseconds:F2} ms");

            Console.WriteLine(
                $"Prebuffered: {bufferedProvider.BufferedBytes:N0} bytes");
        }
    }

    // 6. 受信完了後、残りの音声を再生して終了させる
    if (playbackStarted)
    {
        bufferedProvider.ReadFully = false;

        var stoppedArgs = await playbackStopped.Task;
        playbackStopwatch.Stop();

        if (stoppedArgs.Exception is not null)
        {
            Console.WriteLine($"Playback Error: {stoppedArgs.Exception}");
        }
    }
    else if (bufferedProvider.BufferedBytes > 0)
    {
        Console.WriteLine("Audio was received but prebuffer threshold was not reached.");
    }

    totalStopwatch.Stop();

    Console.WriteLine();
    Console.WriteLine("=== Result ===");
    Console.WriteLine($"Read Count: {readCount}");
    Console.WriteLine($"Audio Bytes: {totalAudioBytes:N0}");
    Console.WriteLine($"First Audio Data: {firstAudioDataTime.TotalMilliseconds:F2} ms");
    Console.WriteLine($"Playback Started: {playbackStarted}");
    Console.WriteLine($"Playback Duration: {playbackStopwatch.Elapsed.TotalMilliseconds:F2} ms");
    Console.WriteLine($"Total Time: {totalStopwatch.Elapsed.TotalMilliseconds:F2} ms");
}
catch (Exception ex)
{
    Console.WriteLine($"Error: {ex}");
}
