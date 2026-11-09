using System.Xml.Serialization;
using MediaBrowser.Model.Plugins;

namespace Jellyfin.Plugin.HomeScreenSections.Configuration
{
    public class PluginConfiguration : BasePluginConfiguration
    {
        public bool Enabled { get; set; } = false;

        public bool LazyLoadEnabled { get; set; } = false;

        public int NumSectionsPerPage { get; set; } = 10;
        
        public bool AllowUserOverride { get; set; } = true;

        /// <summary>
        /// Let users turn Modular Home on and off for themselves. When this is off the home screen always
        /// follows <see cref="Enabled"/>, no matter what a user picked before, and the toggle on the user
        /// page is shown greyed out. Users can still choose their sections as long as
        /// <see cref="AllowUserOverride"/> is on.
        /// </summary>
        public bool AllowUserToggleModularHome { get; set; } = false;

        /// <summary>
        /// Show the user facing settings page inside Jellyfin's own user preferences menu (replacing the
        /// built in "Home" entry) instead of in the Plugin Pages sidebar section.
        /// </summary>
        public bool ReplaceHomePreferences { get; set; } = true;

        public string? LibreTranslateUrl { get; set; } = "";

        public string? LibreTranslateApiKey { get; set; } = "";
        
        public string? JellyseerrUrl { get; set; } = "";

        public string? JellyseerrExternalUrl { get; set; } = "";

        public string? JellyseerrApiKey { get; set; } = "";
        
        public string? JellyseerrPreferredLanguages { get; set; } = "en";
        
        public string? DefaultMoviesLibraryId { get; set; } = "";
        
        public string? DefaultTVShowsLibraryId { get; set; } = "";
        
        public string? DefaultMusicLibraryId { get; set; } = "";
        
        public string? DefaultBooksLibraryId { get; set; } = "";
        
        public string? DefaultMusicVideosLibraryId { get; set; } = "";

        public ArrConfig Sonarr { get; set; } = new ArrConfig { UpcomingTimeframeValue = 1, UpcomingTimeframeUnit = TimeframeUnit.Weeks };

        public ArrConfig Radarr { get; set; } = new ArrConfig { UpcomingTimeframeValue = 3, UpcomingTimeframeUnit = TimeframeUnit.Months };

        public ArrConfig Lidarr { get; set; } = new ArrConfig { UpcomingTimeframeValue = 6, UpcomingTimeframeUnit = TimeframeUnit.Months };

        public ArrConfig Readarr { get; set; } = new ArrConfig { UpcomingTimeframeValue = 1, UpcomingTimeframeUnit = TimeframeUnit.Years };

        public string DateFormat { get; set; } = "YYYY/MM/DD";

        public string DateDelimiter { get; set; } = "/";

        public bool FilterUpcomingByLibraryAccess { get; set; } = true;

        public bool DeveloperMode { get; set; } = false;

        public int CacheBustCounter { get; set; } = 0;

        public int CacheTimeoutSeconds { get; set; } = 86400;

        public bool OverrideStreamyfinHome { get; set; } = false;

        public int MaxImageCacheEntries { get; set; } = 10000;

        public int MaxImageWidth { get; set; } = 600;

        public int ImageJpegQuality { get; set; } = 85;

        public SectionSettings[] SectionSettings { get; set; } = Array.Empty<SectionSettings>();

        /// <summary>
        /// Ids of plugin-registered sections whose "enabled by default" row was already set up once. Such a
        /// section never touches its row again, so the admin can change or remove it for good.
        /// </summary>
        public string[] AutoEnabledSectionIds { get; set; } = Array.Empty<string>();
    }

    public enum SectionViewMode
    {
        Portrait,
        Landscape,
        Square,
        Small
    }

    public enum TimeframeUnit
    {
        Days,
        Weeks,
        Months,
        Years
    }
    
    public class SectionSettings
    {
        public string SectionId { get; set; } = string.Empty;
        
        public bool Enabled { get; set; }
        
        public bool AllowUserOverride { get; set; }

        public int LowerLimit { get; set; }
        
        public int UpperLimit { get; set; }

        public int OrderIndex { get; set; }
        
        public SectionViewMode ViewMode { get; set; } = SectionViewMode.Landscape;

        public bool HideWatchedItems { get; set; } = false;
        
        [XmlArray("PluginConfigurations")]
        [XmlArrayItem("Entry")]
        public PluginConfigurationEntry[] PluginConfigurations { get; set; } = Array.Empty<PluginConfigurationEntry>();
        
        public T? GetAdminConfig<T>(string key, T? defaultValue = default)
        {
            PluginConfigurationEntry? entry = PluginConfigurations.FirstOrDefault(x => x.Key == key);
            if (entry?.Value == null) 
            {
                return defaultValue;
            }
            
            try
            {
                T? result = entry.Type.ToLower() switch
                {
                    "boolean" or "bool" or "checkbox" => (T)(object)bool.Parse(entry.Value),
                    "integer" or "int32" or "int" => (T)(object)int.Parse(entry.Value),
                    "double" or "number" or "numberbox" => (T)(object)double.Parse(entry.Value),
                    "decimal" => (T)(object)decimal.Parse(entry.Value),
                    "string" => (T)(object)entry.Value,
                    _ => ConvertValue<T>(entry.Value, defaultValue)
                };
                
                return result;
            }
            catch
            {
                return defaultValue;
            }
        }

        private static T? ConvertValue<T>(string value, T? defaultValue)
        {
            try
            {
                return (T?)Convert.ChangeType(value, typeof(T));
            }
            catch
            {
                return defaultValue;
            }
        }
    }
    
    public class ArrConfig
    {
        public string? ApiKey { get; set; } = "";
        public string? Url { get; set; } = "";
        public int UpcomingTimeframeValue { get; set; }
        public TimeframeUnit UpcomingTimeframeUnit { get; set; }
        public bool ConsiderCinemaRelease { get; set; } = false;
        public bool ConsiderPhysicalRelease { get; set; } = false;
        public bool ConsiderDigitalRelease { get; set; } = true;
    }   
}