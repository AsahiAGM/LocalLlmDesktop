using System;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Diagnostics;
using Microsoft.Extensions.Logging;

namespace LocalLlmDesktop.Services;

public sealed class VoicevoxService : IVoicevoxService
{
    private readonly HttpClient _httpClient;
    private readonly int _speakerId;
    private readonly ILogger<VoicevoxService>? _logger;

    public VoicevoxService(
        HttpClient httpClient,
        int speakerId = 8,
        ILogger<VoicevoxService>? logger = null)
    {
        _httpClient = httpClient
            ?? throw new ArgumentNullException(nameof(httpClient));

        if (_httpClient.BaseAddress is null)
        {
            throw new ArgumentException(
                "HttpClientのBaseAddressが設定されていません。",
                nameof(httpClient));
        }

        if (speakerId < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(speakerId));
        }

        _speakerId = speakerId;

        _logger = logger;
    }

   public async Task<byte[]> SynthesizeAsync(
    string text,
    CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            throw new ArgumentException(
                "音声合成するテキストが空です。",
                nameof(text));
        }

        var totalStopwatch = Stopwatch.StartNew();

        _logger?.LogInformation(
            "VOICEVOX synthesis started. CharacterCount: {CharacterCount}",
            text.Length);

        try
        {
            var encodedText = Uri.EscapeDataString(text);

            var queryUri =
                $"audio_query?speaker={_speakerId}&text={encodedText}";

            var queryStopwatch = Stopwatch.StartNew();

            _logger?.LogInformation(
                "VOICEVOX audio query started.");

            using var queryResponse = await _httpClient.PostAsync(
                queryUri,
                content: null,
                cancellationToken);

            queryResponse.EnsureSuccessStatusCode();

            var queryJson = await queryResponse.Content.ReadAsStringAsync(
                cancellationToken);

            queryStopwatch.Stop();

            _logger?.LogInformation(
                "VOICEVOX audio query completed. ElapsedMs: {ElapsedMilliseconds}",
                queryStopwatch.ElapsedMilliseconds);

            using var queryDocument = JsonDocument.Parse(queryJson);

            if (queryDocument.RootElement.ValueKind != JsonValueKind.Object)
            {
                throw new JsonException(
                    "VOICEVOXのaudio_queryレスポンスが不正です。");
            }

            var synthesisUri = $"synthesis?speaker={_speakerId}";

            using var synthesisContent = new StringContent(
                queryDocument.RootElement.GetRawText(),
                Encoding.UTF8,
                "application/json");

            var synthesisStopwatch = Stopwatch.StartNew();

            _logger?.LogInformation(
                "VOICEVOX audio synthesis started.");

            using var synthesisResponse = await _httpClient.PostAsync(
                synthesisUri,
                synthesisContent,
                cancellationToken);

            synthesisResponse.EnsureSuccessStatusCode();

            var audioData = await synthesisResponse.Content.ReadAsByteArrayAsync(
                cancellationToken);

            if (audioData.Length == 0)
            {
                throw new InvalidOperationException(
                    "VOICEVOXから空の音声データが返されました。");
            }

            synthesisStopwatch.Stop();
            totalStopwatch.Stop();

            _logger?.LogInformation(
                "VOICEVOX audio synthesis completed. ElapsedMs: {ElapsedMilliseconds}, AudioBytes: {AudioBytes}",
                synthesisStopwatch.ElapsedMilliseconds,
                audioData.Length);

            _logger?.LogInformation(
                "VOICEVOX synthesis completed. ElapsedMs: {ElapsedMilliseconds}",
                totalStopwatch.ElapsedMilliseconds);

            return audioData;
        }
        catch (OperationCanceledException)
            when (cancellationToken.IsCancellationRequested)
        {
            totalStopwatch.Stop();

            _logger?.LogInformation(
                "VOICEVOX synthesis canceled. ElapsedMs: {ElapsedMilliseconds}",
                totalStopwatch.ElapsedMilliseconds);

            throw;
        }
        catch (Exception ex)
        {
            totalStopwatch.Stop();

            _logger?.LogError(
                ex,
                "VOICEVOX synthesis failed. ElapsedMs: {ElapsedMilliseconds}",
                totalStopwatch.ElapsedMilliseconds);

            throw;
        }
    }
}