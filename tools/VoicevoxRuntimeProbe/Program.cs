
using System.Diagnostics;
using System.Net.Http;
using System.Text;
using LocalLlmDesktop.Services;

const int repeatCount = 5;

using var httpClient = new HttpClient
{
    BaseAddress = new Uri("http://127.0.0.1:50021/"),
    Timeout = TimeSpan.FromSeconds(60)
};

var service = new VoicevoxService(httpClient, speakerId: 8);

var outputDirectory = Path.Combine(
    Path.GetTempPath(),
    "LocalLlmDesktop_VoicevoxTests");

Directory.CreateDirectory(outputDirectory);

var scenarios = new[]
{
    (
        Name: "短文",
        Text: "こんにちは。今日もよろしくお願いします。",
        FileName: "short.wav"
    ),
    (
        Name: "中程度",
        Text:
            "今日は天気が良いので、少し外を散歩してから作業を始めようと思います。"
            + "午前中に予定していたタスクを確認し、優先順位を決めて一つずつ進めていきます。"
            + "分からない部分があれば、資料を確認しながら原因を調べていきます。",
        FileName: "medium.wav"
    ),
    (
        Name: "長文",
        Text:
            "今日は開発中のアプリケーションに音声合成機能を追加しています。"
            + "音声合成にはVOICEVOX ENGINEを使用し、アプリケーションからHTTP APIを通じて"
            + "音声データを取得する構成にしています。"
            + "まず音声合成のリクエストを送信し、文章に対応する音声クエリを取得します。"
            + "その後、取得したクエリを使って音声合成を実行し、WAV形式のデータを受け取ります。"
            + "今回の検証では、文章の長さによって合成処理時間がどの程度変化するのかを調べます。"
            + "短い文章、中程度の文章、長い文章をそれぞれ複数回合成し、"
            + "処理時間の平均値と最短値、最長値を比較します。"
            + "また、生成された音声データのサイズと形式が正常であることも確認します。"
            + "これらの結果をもとに、実際のチャットアプリケーションで使用した場合に"
            + "十分な応答速度を確保できるかどうかを判断します。",
        FileName: "long.wav"
    )
};

Console.WriteLine("VOICEVOX文章長別性能テスト");
Console.WriteLine($"各文章の実行回数: {repeatCount}");
Console.WriteLine($"保存先: {outputDirectory}");
Console.WriteLine();

foreach (var scenario in scenarios)
{
    var elapsedTimes = new List<double>();
    var audioSizes = new List<int>();

    Console.WriteLine($"=== {scenario.Name} ===");
    Console.WriteLine($"文字数: {scenario.Text.Length}");

    byte[]? lastAudioData = null;

    for (var i = 0; i < repeatCount; i++)
    {
        var stopwatch = Stopwatch.StartNew();

        var audioData = await service.SynthesizeAsync(scenario.Text);

        stopwatch.Stop();

        if (audioData.Length < 12)
        {
            throw new InvalidOperationException(
                $"{scenario.Name} {i + 1}回目: WAVデータが短すぎます。");
        }

        var riffHeader = Encoding.ASCII.GetString(audioData, 0, 4);
        var waveHeader = Encoding.ASCII.GetString(audioData, 8, 4);

        if (riffHeader != "RIFF" || waveHeader != "WAVE")
        {
            throw new InvalidOperationException(
                $"{scenario.Name} {i + 1}回目: WAV形式として認識できません。");
        }

        elapsedTimes.Add(stopwatch.Elapsed.TotalMilliseconds);
        audioSizes.Add(audioData.Length);
        lastAudioData = audioData;

        Console.WriteLine(
            $"{i + 1}回目: {stopwatch.Elapsed.TotalMilliseconds:F2} ms"
            + $" / {audioData.Length:N0} bytes");
    }

    if (lastAudioData is null)
    {
        throw new InvalidOperationException("音声データを取得できませんでした。");
    }

    var outputPath = Path.Combine(
        outputDirectory,
        scenario.FileName);

    await File.WriteAllBytesAsync(outputPath, lastAudioData);

    Console.WriteLine("-- 集計 --");
    Console.WriteLine($"平均: {elapsedTimes.Average():F2} ms");
    Console.WriteLine($"最短: {elapsedTimes.Min():F2} ms");
    Console.WriteLine($"最長: {elapsedTimes.Max():F2} ms");
    Console.WriteLine($"平均WAVサイズ: {audioSizes.Average():N0} bytes");
    Console.WriteLine($"保存先: {outputPath}");
    Console.WriteLine();
}

Console.WriteLine("すべてのテストが完了しました。");
