using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using NAudio.Wave;

namespace LinkPlayer
{
    public class FFmpegAudioPlayer : IDisposable
    {
        private Process ffmpegProcess;
        private BufferedWaveProvider waveProvider;
        private IWavePlayer waveOut;
        private bool disposed;

        private float targetRms = 0.1f;    // Volume médio desejado
        private float currentGain = 1.0f;  // Ganho atual aplicado
        private float smoothing = 0.01f;   // Suavização das variações de ganho
        private float lastGainDb = 0;

        private CancellationTokenSource cts;

        public bool IsPlaying { get; private set; }
        public event Action<double> OnGainChanged;

        public async Task PlayAsync(string streamUrl)
        {
            await StopAsync();

            IsPlaying = true;
            cts = new CancellationTokenSource();
            CancellationToken token = cts.Token;

            string ffmpegPath = GetFFmpegPath();

            _ = Task.Run(async () =>
            {
                while (IsPlaying && !token.IsCancellationRequested)
                {
                    using var process = new Process
                    {
                        StartInfo = new ProcessStartInfo
                        {
                            FileName = ffmpegPath,
                            Arguments = $"-i \"{streamUrl}\" -vn -af \"afftdn\" -ar 44100 -ac 2 -sample_fmt s16 -f wav pipe:1",
                            RedirectStandardOutput = true,
                            UseShellExecute = false,
                            CreateNoWindow = true
                        },
                        EnableRaisingEvents = true
                    };

                    try
                    {
                        process.Start();
                        ffmpegProcess = process;

                        var waveFormat = new WaveFormat(44100, 16, 2);
                        waveProvider = new BufferedWaveProvider(waveFormat)
                        {
                            BufferLength = waveFormat.AverageBytesPerSecond * 20,
                            DiscardOnBufferOverflow = true
                        };

                        waveOut = new WaveOutEvent { DesiredLatency = 200 };
                        waveOut.Init(waveProvider);

                        var output = process.StandardOutput.BaseStream;
                        var buffer = new byte[65536];

                        // Leitura do stream
                        var readingTask = Task.Run(async () =>
                        {
                            try
                            {
                                while (IsPlaying && !process.HasExited && !token.IsCancellationRequested)
                                {
                                    int bytesRead = await output.ReadAsync(buffer, 0, buffer.Length, token);
                                    if (bytesRead == 0) break;

                                    ApplyNormalization(buffer, bytesRead);
                                    waveProvider.AddSamples(buffer, 0, bytesRead);
                                }
                            }
                            catch (OperationCanceledException) { }
                            catch (Exception ex)
                            {
                                Debug.WriteLine($"Erro na leitura do stream: {ex}");
                            }
                        }, token);

                        // Aguarda encher o buffer antes de tocar
                        while (IsPlaying && waveProvider.BufferedDuration < TimeSpan.FromSeconds(2) && !token.IsCancellationRequested)
                            await Task.Delay(100, token);

                        if (IsPlaying && !token.IsCancellationRequested)
                            waveOut.Play();

                        // Mantém enquanto toca
                        while (IsPlaying && !process.HasExited && !token.IsCancellationRequested)
                            await Task.Delay(500, token);

                        await readingTask;
                    }
                    catch (OperationCanceledException)
                    {
                        // Cancelamento normal
                    }
                    catch (Exception ex)
                    {
                        Debug.WriteLine($"Erro FFmpeg: {ex}");
                    }

                    if (IsPlaying && !token.IsCancellationRequested)
                        await Task.Delay(3000, token); // Tenta reconectar
                }
            }, token);
        }

        private void ApplyNormalization(byte[] buffer, int bytesRead)
        {
            int samples = bytesRead / 2;
            double sumSquares = 0;

            for (int i = 0; i < bytesRead; i += 2)
            {
                short s = BitConverter.ToInt16(buffer, i);
                float f = s / 32768f;
                sumSquares += f * f;
            }

            double rms = Math.Sqrt(sumSquares / samples);
            float targetGain = rms > 0.01 ? targetRms / (float)rms : 1.0f;

            float maxGain = 2.0f;
            float minGain = 0.1f;
            targetGain = Math.Max(minGain, Math.Min(maxGain, targetGain));

            currentGain += (targetGain - currentGain) * smoothing;

            float maxPeak = 0.95f;
            for (int i = 0; i < bytesRead; i += 2)
            {
                short s = BitConverter.ToInt16(buffer, i);
                float f = s / 32768f * currentGain;

                if (f > maxPeak) f = maxPeak;
                else if (f < -maxPeak) f = -maxPeak;

                short ns = (short)(f * 32768);
                buffer[i] = (byte)(ns & 0xFF);
                buffer[i + 1] = (byte)((ns >> 8) & 0xFF);
            }

            float gainDb = 20f * (float)Math.Log10(currentGain);
            if (Math.Abs(gainDb - lastGainDb) > 0.2f)
            {
                lastGainDb = gainDb;
                OnGainChanged?.Invoke(gainDb);
            }
        }

        public async Task StopAsync()
        {
            if (!IsPlaying) return;

            IsPlaying = false;
            cts?.Cancel();

            try
            {
                if (waveOut != null)
                {
                    waveOut.Stop();
                    waveOut.Dispose();
                    waveOut = null;
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Erro ao parar waveOut: {ex}");
            }

            try
            {
                if (ffmpegProcess != null && !ffmpegProcess.HasExited)
                {
                    ffmpegProcess.Kill();
                    await Task.Run(() => ffmpegProcess.WaitForExit(2000));
                }
                ffmpegProcess?.Dispose();
                ffmpegProcess = null;
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Erro ao parar FFmpeg: {ex}");
            }

            waveProvider = null;
            cts?.Dispose();
            cts = null;
        }

        private string GetFFmpegPath()
        {
            string basePath = AppDomain.CurrentDomain.BaseDirectory;
            string path = Path.Combine(basePath, "FFmpeg", "ffmpeg.exe");
            if (!File.Exists(path))
                throw new FileNotFoundException("FFmpeg não encontrado em: " + path);
            return path;
        }

        protected virtual void Dispose(bool disposing)
        {
            if (!disposed)
            {
                if (disposing)
                {
                    try { StopAsync().Wait(); }
                    catch { }
                }
                disposed = true;
            }
        }

        public void Dispose()
        {
            Dispose(true);
            GC.SuppressFinalize(this);
        }
    }
}