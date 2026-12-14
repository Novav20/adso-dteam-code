using System.Text.Json;
using System.Text.Json.Serialization;
using Dteam.Contracts.Visualization;
using Microsoft.AspNetCore.SignalR.Client;

namespace Dteam.Web.Services;

public enum TelemetryConnectionStatus
{
    Disconnected = 0,
    Connecting = 1,
    Connected = 2,
    Reconnecting = 3,
}

public sealed class TelemetryStreamClient(
    IHttpClientFactory httpClientFactory,
    IConfiguration configuration,
    ILogger<TelemetryStreamClient> logger) : IAsyncDisposable
{
    private static readonly JsonSerializerOptions _jsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    private HubConnection? _hubConnection;
    private bool _disposed;

    public TelemetryConnectionStatus ConnectionStatus { get; private set; } = TelemetryConnectionStatus.Disconnected;

    public event Func<TelemetryReadingDto, Task>? ReadingReceived;
    public event Func<EvacuationAlertDto, Task>? EvacuationAlertReceived;
    public event Func<TelemetryConnectionStatus, Task>? ConnectionStatusChanged;

    public async Task ConnectAsync(CancellationToken ct = default)
    {
        if (_disposed || _hubConnection is not null)
        {
            return;
        }

        string? apiBaseUrl = ResolveApiBaseUrl();
        if (string.IsNullOrWhiteSpace(apiBaseUrl))
        {
            await UpdateStatusAsync(TelemetryConnectionStatus.Disconnected);
            return;
        }

        Uri hubUri = new(new Uri(apiBaseUrl, UriKind.Absolute), TelemetryHubRoutes.TelemetryHub);

        _hubConnection = new HubConnectionBuilder()
            .WithUrl(hubUri)
            .AddJsonProtocol(options =>
                options.PayloadSerializerOptions.Converters.Add(new JsonStringEnumConverter()))
            .WithAutomaticReconnect()
            .Build();

        _hubConnection.On<TelemetryReadingDto>(
            nameof(ITelemetryClient.ReceiveTelemetryReading),
            reading => ReadingReceived?.Invoke(reading) ?? Task.CompletedTask);

        _hubConnection.On<EvacuationAlertDto>(
            nameof(ITelemetryClient.EmergencyEvacuationBroadcast),
            alert => EvacuationAlertReceived?.Invoke(alert) ?? Task.CompletedTask);

        _hubConnection.Reconnecting += _ => UpdateStatusAsync(TelemetryConnectionStatus.Reconnecting);
        _hubConnection.Reconnected += _ => UpdateStatusAsync(TelemetryConnectionStatus.Connected);
        _hubConnection.Closed += _ => UpdateStatusAsync(TelemetryConnectionStatus.Disconnected);

        await UpdateStatusAsync(TelemetryConnectionStatus.Connecting);
        try
        {
            await _hubConnection.StartAsync(ct);
            await UpdateStatusAsync(TelemetryConnectionStatus.Connected);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Could not establish SignalR connection to {HubUri}.", hubUri);
            await UpdateStatusAsync(TelemetryConnectionStatus.Disconnected);
        }
    }

    public async Task<bool> TriggerDemoBurstAsync(bool includeSafetyCriticalSpike = true, CancellationToken ct = default)
    {
        try
        {
            HttpClient http = httpClientFactory.CreateClient("DteamApi");
            using HttpResponseMessage response = await http.PostAsJsonAsync(
                $"{TelemetryHubRoutes.ApiBase}/demo/burst",
                new SimulateTelemetryBurstRequest(IncludeSafetyCriticalSpike: includeSafetyCriticalSpike),
                _jsonOptions,
                ct);
            return response.IsSuccessStatusCode;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Failed to invoke server telemetry burst endpoint; local simulation fallback will be used.");
            return false;
        }
    }

    private string? ResolveApiBaseUrl() =>
        configuration["services:api:https:0"]
        ?? configuration["services:api:http:0"]
        ?? configuration["ApiBaseUrl"];

    private async Task UpdateStatusAsync(TelemetryConnectionStatus status)
    {
        ConnectionStatus = status;
        if (ConnectionStatusChanged is not null)
        {
            await ConnectionStatusChanged.Invoke(status);
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        if (_hubConnection is not null)
        {
            await _hubConnection.DisposeAsync();
            _hubConnection = null;
        }
    }
}
