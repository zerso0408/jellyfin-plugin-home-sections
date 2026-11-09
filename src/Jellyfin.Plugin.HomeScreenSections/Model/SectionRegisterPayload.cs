using System.Text.Json.Serialization;

namespace Jellyfin.Plugin.HomeScreenSections.Model
{
    public class SectionRegisterPayload
    {
        [JsonPropertyName("id")]
        public required string Id { get; set; }
        
        [JsonPropertyName("displayText")]
        public string? DisplayText { get; set; }
        
        [JsonPropertyName("limit")]
        public int? Limit { get; set; }
        
        [JsonPropertyName("route")]
        public string? Route { get; set; }
        
        [JsonPropertyName("additionalData")]
        public string? AdditionalData { get; set; }
        
        [JsonPropertyName("resultsEndpoint")]
        public string? ResultsEndpoint { get; set; }
        
        [JsonPropertyName("resultsAssembly")]
        public string? ResultsAssembly { get; set; }
        
        [JsonPropertyName("resultsClass")]
        public string? ResultsClass { get; set; }
        
        [JsonPropertyName("resultsMethod")]
        public string? ResultsMethod { get; set; }

        /// <summary>
        /// When true, the first time this section id is registered it gets an enabled row in the admin
        /// section table (added at the end). After that the admin's settings are left alone.
        /// </summary>
        [JsonPropertyName("enabledByDefault")]
        public bool? EnabledByDefault { get; set; }

        /// <summary>
        /// Together with <see cref="EnabledByDefault"/>: that first row also has "Allow User Override" off, so the
        /// section shows for every user, including users who saved their own home settings before it existed.
        /// </summary>
        [JsonPropertyName("lockForUsers")]
        public bool? LockForUsers { get; set; }
    }
}