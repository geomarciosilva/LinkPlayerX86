using LinkPlayer;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

public class Channel : IDisposable
{
    public int Id { get; }
    private ChannelConfig config;
    private readonly Func<int> getRetrySeconds;
    private readonly FFmpegAudioPlayer player = new FFmpegAudioPlayer();

    private int currentLinkIndex = 0;
    private int retryCount = 0;
    public IReadOnlyList<LinkItem> Links => config?.Links;
    public int CurrentLinkIndex => currentLinkIndex;

    public bool IsPlaying { get; private set; }
    public bool IsHealthy { get; private set; }
    public string StatusMessage { get; private set; }
    public LinkItem CurrentLink { get; private set; }

    private bool isManualOverride = false;

    // === CAMPOS RELACIONADOS AO NORMALIZADOR ===
    public double CurrentGainDb { get; private set; } = 0.0;
    public string GainColor { get; private set; } = "Gray";

    public event Action<Channel> OnStateChanged;

    public Channel(int id, ChannelConfig cfg, Func<int> retrySecondsProvider)
    {
        Id = id;
        UpdateConfig(cfg);
        getRetrySeconds = retrySecondsProvider;

        player.OnGainChanged += (gainDb) =>
        {
            CurrentGainDb = Math.Round(gainDb, 1);

            if (!IsPlaying)
                GainColor = "Gray";
            else if (gainDb > 0.5)
                GainColor = "Yellow";
            else if (gainDb < -0.5)
                GainColor = "Red";
            else
                GainColor = "Green";

            OnStateChanged?.Invoke(this);
        };
    }

    public void UpdateConfig(ChannelConfig cfg)
    {
        config = cfg;
    }

    public async Task EvaluateScheduleAsync(DateTime now)
    {
        if (isManualOverride) return;
        if (config == null) return;

        int dayIndex = (int)now.DayOfWeek;

        if (config.Days == null || config.Days.Length != 7)
        {
            await StartIfNotPlayingAsync();
            return;
        }

        if (!config.Days[dayIndex])
        {
            await StopIfPlayingAsync();
            return;
        }

        if (config.StartTime.HasValue && config.EndTime.HasValue)
        {
            TimeSpan currentTime = now.TimeOfDay;
            TimeSpan start = config.StartTime.Value;
            TimeSpan end = config.EndTime.Value;

            bool inInterval = start <= end
                ? currentTime >= start && currentTime <= end
                : currentTime >= start || currentTime <= end;

            if (inInterval)
                await StartIfNotPlayingAsync();
            else
                await StopIfPlayingAsync();
        }
        else
        {
            await StartIfNotPlayingAsync();
        }
    }

    private async Task StartIfNotPlayingAsync()
    {
        if (!IsPlaying)
            await StartAsync(true);
    }

    private async Task StopIfPlayingAsync()
    {
        if (IsPlaying)
            await StopAsync(true);
    }

    public async Task StartAutoAsync() { if (!isManualOverride) await StartAsync(true); }
    public async Task StopAutoAsync() { if (!isManualOverride) await StopAsync(true); }
    public async Task StartManualAsync() { isManualOverride = true; await StartAsync(false); }
    public async Task StopManualAsync() { isManualOverride = true; await StopAsync(false); }
    public void ResetManualOverride() { isManualOverride = false; }

    private async Task StartAsync(bool isAuto)
    {
        if (config?.Links != null && config.Links.Count > 0)
        {
            bool success = false;
            retryCount = 0;

            while (!success)
            {
                try
                {
                    CurrentLink = config.Links[currentLinkIndex];
                    await player.PlayAsync(CurrentLink.Url);

                    IsHealthy = true;
                    StatusMessage = isAuto ? "Iniciado automaticamente" : "Iniciado manualmente";
                    IsPlaying = true;
                    GainColor = "Green";
                    CurrentGainDb = 0.0;
                    success = true;
                }
                catch
                {
                    retryCount++;
                    IsHealthy = false;
                    StatusMessage = $"Erro ao reproduzir: {CurrentLink.Name}. Tentativa {retryCount} de 3.";

                    if (retryCount < 3)
                    {
                        int retrySeconds = getRetrySeconds();
                        StatusMessage += $" Tentando novamente em {retrySeconds} segundos...";
                        OnStateChanged?.Invoke(this);
                        await Task.Delay(retrySeconds * 1000);
                    }
                    else
                    {
                        StatusMessage = "Falha 3 vezes, tentando o próximo link.";
                        currentLinkIndex = (currentLinkIndex + 1) % config.Links.Count;
                        retryCount = 0;
                        if (currentLinkIndex == 0)
                            StatusMessage = "Tentando novamente a partir do primeiro link.";
                    }
                }
            }
        }
        else
        {
            CurrentLink = null;
            StatusMessage = "(sem link)";
        }

        OnStateChanged?.Invoke(this);
    }

    private async Task StopAsync(bool isAuto)
    {
        await player.StopAsync();
        IsPlaying = false;
        CurrentGainDb = 0.0;
        GainColor = "Gray";
        StatusMessage = isAuto ? "Parado automaticamente" : "Parado manualmente";
        OnStateChanged?.Invoke(this);
    }

    public void SetCustomStatus(string msg)
    {
        StatusMessage = msg;
        OnStateChanged?.Invoke(this);
    }

    public bool HasScheduleToday()
    {
        if (config?.Days == null || config.Days.Length != 7)
            return false;

        int dayIndex = (int)DateTime.Now.DayOfWeek;
        if (!config.Days[dayIndex])
            return false;

        if (!config.StartTime.HasValue || !config.EndTime.HasValue)
            return true; // sem horário definido, considera o dia todo

        TimeSpan now = DateTime.Now.TimeOfDay;
        TimeSpan start = config.StartTime.Value;
        TimeSpan end = config.EndTime.Value;

        // Considera agendamento ativo se ainda não passou do end
        bool inFutureOrNow = start <= end ? now <= end : now <= end || now >= start;
        return inFutureOrNow;
    }

    public void Dispose()
    {
        player.Dispose();
    }
}