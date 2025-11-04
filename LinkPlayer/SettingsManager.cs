using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;

namespace LinkPlayer
{
    [DataContract]
    public class Settings
    {
        [DataMember]
        public List<ChannelConfig> Channels { get; set; } = new List<ChannelConfig>();
    }

    [DataContract]
    public class ChannelConfig
    {
        [DataMember]
        public int ChannelId { get; set; }

        // Dias da semana habilitados (domingo=0 ... sábado=6)
        [DataMember]
        public bool[] Days { get; set; } = new bool[7];

        // Horários em string "HH:mm"
        [DataMember]
        public string StartTimeStr { get; set; }

        [DataMember]
        public string EndTimeStr { get; set; }

        // Propriedades auxiliares para uso interno
		public TimeSpan? StartTime
		{
			get
			{
				if (TimeSpan.TryParse(StartTimeStr, out var t)) return t;
				return null;
			}
			set
			{
				StartTimeStr = value?.ToString(@"hh\:mm\:ss");
			}
		}

		public TimeSpan? EndTime
		{
			get
			{
				if (TimeSpan.TryParse(EndTimeStr, out var t)) return t;
				return null;
			}
			set
			{
				EndTimeStr = value?.ToString(@"hh\:mm\:ss");
			}
		}

        [DataMember]
        public List<LinkItem> Links { get; set; } = new List<LinkItem>();

        public override string ToString() => $"Canal {ChannelId}";

        public bool IsWithinSchedule(DateTime now)
        {
            int dayIndex = (int)now.DayOfWeek;

            if (Days == null || Days.Length != 7 || !Days[dayIndex])
                return false;

            if (!StartTime.HasValue || !EndTime.HasValue)
                return false;

            var timeOfDay = now.TimeOfDay;

            if (StartTime <= EndTime)
                return timeOfDay >= StartTime && timeOfDay <= EndTime;
            else
                return timeOfDay >= StartTime || timeOfDay <= EndTime;
        }
    }

    [DataContract]
    public class LinkItem
    {
        [DataMember]
        public string Url { get; set; }

        [DataMember]
        public string Name { get; set; }

        public override string ToString()
        {
            if (!string.IsNullOrWhiteSpace(Name)) return Name;
            if (!string.IsNullOrWhiteSpace(Url)) return Url;
            return "(sem nome)";
        }
    }

    public static class SettingsManager
    {
        private static string FilePath =>
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "LinkPlayer", "settings.json");

        // Método para carregar as configurações
        public static Settings Load()
        {
            try
            {
                if (!File.Exists(FilePath)) return DefaultSettings();

                using var fs = File.OpenRead(FilePath);
                var serializer = new DataContractJsonSerializer(typeof(Settings));
                return (Settings)serializer.ReadObject(fs);
            }
            catch
            {
                return DefaultSettings();
            }
        }

        // Método para salvar as configurações
        public static void Save(Settings settings)
        {
            try
            {
                // Garantir que o diretório exista
                var directory = Path.GetDirectoryName(FilePath);
                if (!Directory.Exists(directory))
                {
                    Directory.CreateDirectory(directory);
                }

                using var fs = File.Create(FilePath);
                var serializer = new DataContractJsonSerializer(typeof(Settings));
                serializer.WriteObject(fs, settings);
            }
            catch
            {
                // Ignora falhas de escrita
            }
        }

        // Método que retorna as configurações padrão
        public static Settings DefaultSettings()
        {
            var settings = new Settings();
            for (int i = 0; i < 5; i++)
                settings.Channels.Add(new ChannelConfig { ChannelId = i + 1 });
            return settings;
        }

        // Método para obter a configuração de um canal específico
        public static ChannelConfig GetChannelConfig(this Settings settings, int index)
        {
            if (index < 0) index = 0;

            if (settings?.Channels == null)
                return new ChannelConfig { ChannelId = index + 1 };

            if (index >= settings.Channels.Count)
                return new ChannelConfig { ChannelId = index + 1 };

            return settings.Channels[index];
        }
    }
}