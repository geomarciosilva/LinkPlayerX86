using System;
using System.Linq; // Necessário para .Any()
using System.Windows;
using System.Windows.Controls;

namespace LinkPlayer
{
    public partial class SettingsWindow : Window
    {
        private readonly Settings settings;
        private ChannelConfig SelectedChannel => ListChannels.SelectedItem as ChannelConfig;

        public SettingsWindow(Settings s)
        {
            InitializeComponent();

            settings = s ?? SettingsManager.DefaultSettings();

            RefreshChannelsList();

            if (ListChannels.Items.Count > 0)
                ListChannels.SelectedIndex = 0;

            // Inicializa o checkbox de startup com o estado atual
            ChkStartup.IsChecked = StartupManager.IsStartupEnabled();

            // Inicializa estado dos botões Remover e Cancelar Edição
            BtnRemove.Visibility = Visibility.Collapsed;
            BtnCancelEdit.Visibility = Visibility.Collapsed;

            // Atualiza visibilidade do botão "Limpar"
            BtnClearChannelConfig.Visibility = HasChannelConfig(SelectedChannel) ? Visibility.Visible : Visibility.Collapsed;
        }

        private void RefreshChannelsList()
        {
            ListChannels.Items.Clear();
            foreach (var c in settings.Channels)
                ListChannels.Items.Add(c);
        }

        private void RefreshChannelDetails()
        {
            if (SelectedChannel == null)
            {
                ClearChannelDetails();
                BtnClearChannelConfig.Visibility = Visibility.Collapsed;
                return;
            }

            LoadChannelSchedule();
            RefreshLinksList();
            ClearLinkEditor();

            BtnRemove.Visibility = Visibility.Collapsed;
            BtnCancelEdit.Visibility = Visibility.Collapsed;

            // Atualiza visibilidade do botão "Limpar"
            BtnClearChannelConfig.Visibility = HasChannelConfig(SelectedChannel) ? Visibility.Visible : Visibility.Collapsed;
        }

        private void ClearChannelDetails()
        {
            ChkDom.IsChecked = false;
            ChkSeg.IsChecked = false;
            ChkTer.IsChecked = false;
            ChkQua.IsChecked = false;
            ChkQui.IsChecked = false;
            ChkSex.IsChecked = false;
            ChkSab.IsChecked = false;

            TxtStartTime.Text = "";
            TxtEndTime.Text = "";

            ListLinks.ItemsSource = null;

            ClearLinkEditor();
        }

        private void RefreshLinksList()
        {
            if (SelectedChannel == null)
            {
                ListLinks.ItemsSource = null;
                return;
            }

            ListLinks.ItemsSource = null;
            ListLinks.ItemsSource = SelectedChannel.Links;
        }

        private void ClearLinkEditor()
        {
            TxtName.Text = "";
            TxtUrl.Text = "";

            ListLinks.SelectedIndex = -1;

            BtnRemove.Visibility = Visibility.Collapsed;
            BtnCancelEdit.Visibility = Visibility.Collapsed;

            BtnAddOrUpdate.Content = "Adicionar/Atualizar";
        }

        private void LoadChannelSchedule()
        {
            if (SelectedChannel == null) return;

            var days = SelectedChannel.Days ?? new bool[7];
            ChkDom.IsChecked = days[0];
            ChkSeg.IsChecked = days[1];
            ChkTer.IsChecked = days[2];
            ChkQua.IsChecked = days[3];
            ChkQui.IsChecked = days[4];
            ChkSex.IsChecked = days[5];
            ChkSab.IsChecked = days[6];

			TxtStartTime.Text = SelectedChannel.StartTime?.ToString(@"hh\:mm\:ss") ?? "";
			TxtEndTime.Text = SelectedChannel.EndTime?.ToString(@"hh\:mm\:ss") ?? "";
        }

        private void SaveChannelSchedule()
        {
            if (SelectedChannel == null) return;

            SelectedChannel.Days = new bool[7]
            {
                ChkDom.IsChecked == true,
                ChkSeg.IsChecked == true,
                ChkTer.IsChecked == true,
                ChkQua.IsChecked == true,
                ChkQui.IsChecked == true,
                ChkSex.IsChecked == true,
                ChkSab.IsChecked == true
            };

            if (TimeSpan.TryParse(TxtStartTime.Text, out var start))
                SelectedChannel.StartTime = start;
            else
                SelectedChannel.StartTime = null;

            if (TimeSpan.TryParse(TxtEndTime.Text, out var end))
                SelectedChannel.EndTime = end;
            else
                SelectedChannel.EndTime = null;
        }

        private bool HasChannelConfig(ChannelConfig channel)
        {
            if (channel == null)
                return false;

            bool hasDays = channel.Days != null && channel.Days.Any(d => d);
            bool hasStart = channel.StartTime.HasValue;
            bool hasEnd = channel.EndTime.HasValue;
            bool hasLinks = channel.Links != null && channel.Links.Count > 0;

            return hasDays || hasStart || hasEnd || hasLinks;
        }

        private void ListChannels_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            RefreshChannelDetails();
        }

        private void ListLinks_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (!(ListLinks.SelectedItem is LinkItem item))
            {
                ClearLinkEditor();
                return;
            }

            TxtName.Text = item.Name;
            TxtUrl.Text = item.Url;

            BtnRemove.Visibility = Visibility.Visible;
            BtnCancelEdit.Visibility = Visibility.Visible;

            BtnAddOrUpdate.Content = "Atualizar";
        }

        private void BtnAddOrUpdate_Click(object sender, RoutedEventArgs e)
        {
            if (SelectedChannel == null) return;

            string name = TxtName.Text?.Trim();
            string url = TxtUrl.Text?.Trim();

            if (string.IsNullOrWhiteSpace(url))
            {
                MessageBox.Show(this, "Insira a URL do link.", "Erro", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            if (ListLinks.SelectedItem is LinkItem existing)
            {
                existing.Name = name;
                existing.Url = url;
            }
            else
            {
                SelectedChannel.Links.Add(new LinkItem
                {
                    Name = name,
                    Url = url
                });
            }

            RefreshLinksList();
            ClearLinkEditor();

            // Atualiza visibilidade do botão limpar após alteração
            BtnClearChannelConfig.Visibility = HasChannelConfig(SelectedChannel) ? Visibility.Visible : Visibility.Collapsed;
        }

        private void BtnRemove_Click(object sender, RoutedEventArgs e)
        {
            if (SelectedChannel == null) return;

            if (ListLinks.SelectedItem is LinkItem item)
            {
                var result = MessageBox.Show(this, $"Deseja realmente remover o link '{item.Name}'?", "Confirmação", MessageBoxButton.YesNo, MessageBoxImage.Question);
                if (result == MessageBoxResult.Yes)
                {
                    SelectedChannel.Links.Remove(item);
                    RefreshLinksList();
                    ClearLinkEditor();

                    // Atualiza visibilidade do botão limpar após remoção
                    BtnClearChannelConfig.Visibility = HasChannelConfig(SelectedChannel) ? Visibility.Visible : Visibility.Collapsed;
                }
            }
        }

        private void BtnCancelEdit_Click(object sender, RoutedEventArgs e)
        {
            ClearLinkEditor();
        }

        private void BtnSave_Click(object sender, RoutedEventArgs e)
        {
            SaveChannelSchedule();

            try
            {
                if (ChkStartup.IsChecked == true)
                    StartupManager.EnableStartup();
                else
                    StartupManager.DisableStartup();
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "Erro ao alterar inicialização: " + ex.Message, "Erro", MessageBoxButton.OK, MessageBoxImage.Error);
            }

            SettingsManager.Save(settings);

            DialogResult = true;
            Close();
        }

        private void BtnCancel_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }

        private void BtnClearChannelConfig_Click(object sender, RoutedEventArgs e)
        {
            if (SelectedChannel == null) return;

            var result = MessageBox.Show(this, "Deseja realmente limpar a configuração do canal?", "Confirmação", MessageBoxButton.YesNo, MessageBoxImage.Question);
            if (result == MessageBoxResult.Yes)
            {
                SelectedChannel.Days = new bool[7];
                SelectedChannel.StartTime = null;
                SelectedChannel.EndTime = null;
                SelectedChannel.Links.Clear();

                RefreshChannelDetails();

                // Salva automaticamente após limpar
                SettingsManager.Save(settings);
            }
        }
    }
}