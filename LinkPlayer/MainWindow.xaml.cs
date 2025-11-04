using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Resources;
using System.Windows.Threading;
using Drawing = System.Drawing;
using Forms = System.Windows.Forms;

namespace LinkPlayer
{
    public partial class MainWindow : Window
    {
        private readonly List<Channel> channels = new List<Channel>();
        private readonly DispatcherTimer schedulerTimer;
        private readonly Settings settings;
        private DateTime lastCheckDay;

        private readonly Forms.NotifyIcon notifyIcon;
        private bool _isExiting = false;

        public MainWindow()
        {
            InitializeComponent();

            settings = SettingsManager.Load();

            for (int i = 0; i < 5; i++)
            {
                var cfg = settings.GetChannelConfig(i);
                var ch = new Channel(i + 1, cfg, GetRetrySeconds);
                ch.OnStateChanged += Channel_OnStateChanged;
                channels.Add(ch);
            }

            lastCheckDay = DateTime.Now.Date;

            schedulerTimer = new DispatcherTimer
            {
                Interval = TimeSpan.FromSeconds(GetRetrySeconds())
            };
            schedulerTimer.Tick += SchedulerTimer_Tick;
            schedulerTimer.Start();

            // Carregar ícone embutido
            Drawing.Icon icon = null;
            try
            {
                var uri = new Uri("pack://application:,,,/Assets/Icons/windowicon.ico", UriKind.Absolute);
                StreamResourceInfo info = Application.GetResourceStream(uri);
                if (info != null)
                {
                    icon = new Drawing.Icon(info.Stream);
                }
            }
            catch
            {
                // fallback
            }

            notifyIcon = new Forms.NotifyIcon
            {
                Icon = icon ?? System.Drawing.SystemIcons.Application,
                Visible = true,
                Text = "LinkPlayer"
            };

            var contextMenu = new Forms.ContextMenuStrip();

            var menuRestore = new Forms.ToolStripMenuItem("Restaurar");
            menuRestore.Click += (s, e) => Dispatcher.Invoke(RestoreWindow);

            var menuExit = new Forms.ToolStripMenuItem("Sair");
            menuExit.Click += (s, e) => Dispatcher.Invoke(ExitApplication);

            contextMenu.Items.Add(menuRestore);
            contextMenu.Items.Add(menuExit);
            notifyIcon.ContextMenuStrip = contextMenu;

            notifyIcon.DoubleClick += (s, e) => Dispatcher.Invoke(RestoreWindow);

            UpdateUiFromChannels();
        }

        private int GetRetrySeconds()
        {
            if (int.TryParse(TxtRetrySeconds.Text, out int s) && s >= 0) return s;
            return 5;
        }

        private void UpdateSchedulerInterval()
        {
            if (schedulerTimer != null)
            {
                schedulerTimer.Interval = TimeSpan.FromSeconds(GetRetrySeconds());
            }
        }

        private void TxtRetrySeconds_TextChanged(object sender, TextChangedEventArgs e)
        {
            UpdateSchedulerInterval();
        }

        private async void SchedulerTimer_Tick(object sender, EventArgs e)
        {
            var now = DateTime.Now;

            if (now.Date > lastCheckDay)
            {
                ResetManualOverrides();
                lastCheckDay = now.Date;
            }

            foreach (var ch in channels)
            {
                try
                {
                    await ch.EvaluateScheduleAsync(now);
                }
                catch
                {
                    ch.SetCustomStatus("Erro no timer");
                }
            }

            UpdateUiFromChannels();
        }

        private void ResetManualOverrides()
        {
            foreach (var ch in channels)
            {
                ch.ResetManualOverride();
            }
        }

        private void Channel_OnStateChanged(Channel ch)
        {
            Dispatcher.Invoke(UpdateUiFromChannels);
        }

        private void UpdateUiFromChannels()
        {
            var btns = new[] { BtnChannel1, BtnChannel2, BtnChannel3, BtnChannel4, BtnChannel5 };
            var lbls = new[] { LblLink1, LblLink2, LblLink3, LblLink4, LblLink5 };
            var stats = new[] { Status1, Status2, Status3, Status4, Status5 };
            var icons = new[] { Icon1, Icon2, Icon3, Icon4, Icon5 };
            var iconsDb = new[] { IconDb1, IconDb2, IconDb3, IconDb4, IconDb5 };
            var txtDb = new[] { TxtDb1, TxtDb2, TxtDb3, TxtDb4, TxtDb5 };

            for (int i = 0; i < channels.Count; i++)
            {
                var ch = channels[i];

                // Toggle e fundo
                btns[i].IsChecked = ch.IsPlaying;
                btns[i].Background = ch.IsPlaying ? Brushes.LightBlue : Brushes.Transparent;

                // Nome do link: mostra o link atual, ou o próximo link configurado, ou mensagem padrão
                if (ch.CurrentLink != null)
                {
                    lbls[i].Text = ch.CurrentLink.Name;
                }
                else if (ch.Links != null && ch.Links.Count > 0)
                {
                    lbls[i].Text = ch.Links[ch.CurrentLinkIndex].Name;
                }
                else
                {
                    lbls[i].Text = "Link não configurado";
                }

                // Status com agendamento
                var tb = stats[i];
                tb.Inlines.Clear();
                tb.Inlines.Add(new Run(ch.StatusMessage ?? ""));
                if (!ch.IsPlaying)
                {
                    if (ch.HasScheduleToday())
                        tb.Inlines.Add(new Run(" Agendamento programado") { Foreground = Brushes.Green, FontWeight = FontWeights.Normal });
                    else
                        tb.Inlines.Add(new Run(" Sem agendamento") { Foreground = Brushes.Black, FontWeight = FontWeights.Normal });
                }

                // Cor do elipse de status
                if (ch.IsPlaying)
                    icons[i].Fill = Brushes.DodgerBlue;
                else if (ch.HasScheduleToday())
                    icons[i].Fill = Brushes.Green;
                else if (!ch.IsHealthy)
                    icons[i].Fill = Brushes.Red;
                else
                    icons[i].Fill = Brushes.Gray;

                // Indicadores de ganho (dB)
                if (iconsDb[i] != null && txtDb[i] != null)
                {
                    Brush gainBrush = ch.GainColor switch
                    {
                        "Red" => Brushes.Red,
                        "Yellow" => Brushes.Gold,
                        "Green" => Brushes.LimeGreen,
                        "Gray" => Brushes.Gray,
                        _ => Brushes.Gray
                    };
                    iconsDb[i].Fill = gainBrush;
                    txtDb[i].Text = $"{ch.CurrentGainDb:+0.0;-0.0;0.0} dB";
                }
            }
        }


        private async void ChannelToggle_Click(object sender, RoutedEventArgs e)
        {
            if (sender is ToggleButton tb)
            {
                int idx = tb.Name switch
                {
                    "BtnChannel1" => 0,
                    "BtnChannel2" => 1,
                    "BtnChannel3" => 2,
                    "BtnChannel4" => 3,
                    "BtnChannel5" => 4,
                    _ => -1
                };
                if (idx >= 0)
                {
                    var ch = channels[idx];
                    if (tb.IsChecked == true)
                        await ch.StartManualAsync();
                    else
                        await ch.StopManualAsync();

                    UpdateUiFromChannels();
                }
            }
        }

        private void BtnSettings_Click(object sender, RoutedEventArgs e)
        {
            OpenSettings();
        }

        private void OpenSettings()
        {
            var win = new SettingsWindow(settings) { Owner = this };
            if (win.ShowDialog() == true)
            {
                SettingsManager.Save(settings);
                for (int i = 0; i < 5; i++)
                    channels[i].UpdateConfig(settings.GetChannelConfig(i));
                UpdateUiFromChannels();
            }
        }

        private async void BtnExit_Click(object sender, RoutedEventArgs e)
        {
            await ExitApplicationAsync();
        }

        private async Task ExitApplicationAsync()
        {
            _isExiting = true;

            foreach (var ch in channels)
            {
                try { await ch.StopAutoAsync(); }
                catch { }
                ch.Dispose();
            }

            notifyIcon.Visible = false;
            notifyIcon.Dispose();

            Application.Current.Shutdown();
        }

        private void ExitApplication()
        {
            _ = ExitApplicationAsync(); // dispara sem bloquear
        }

        protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
        {
            if (_isExiting)
            {
                base.OnClosing(e);
                return;
            }

            e.Cancel = true;
            Hide();

            notifyIcon.BalloonTipTitle = "LinkPlayer ainda está em execução";
            notifyIcon.BalloonTipText = "Clique duas vezes no ícone para reabrir.";
            notifyIcon.ShowBalloonTip(2000);
        }

        protected override void OnClosed(EventArgs e)
        {
            base.OnClosed(e);
            notifyIcon?.Dispose();
        }

        public void RestoreWindow()
        {
            Dispatcher.Invoke(() =>
            {
                if (WindowState == WindowState.Minimized)
                    WindowState = WindowState.Normal;

                Show();
                Activate();
                Topmost = true;
                Topmost = false;
                Focus();
            });
        }
    }
}