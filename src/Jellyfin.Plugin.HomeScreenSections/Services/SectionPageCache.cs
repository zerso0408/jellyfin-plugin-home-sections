using System.Collections.Concurrent;
using MediaBrowser.Model.Dto;

namespace Jellyfin.Plugin.HomeScreenSections.Services
{
    /// <summary>
    /// Keeps a section's full result for a few minutes so the web client can load a long row page by page
    /// without the section being computed again for every page.
    /// </summary>
    internal static class SectionPageCache
    {
        private static readonly TimeSpan s_lifetime = TimeSpan.FromMinutes(10);
        private const int c_maxEntries = 500;

        private static readonly ConcurrentDictionary<string, (DateTime Expires, IReadOnlyList<BaseItemDto> Items)> s_entries = new();

        public static void Set(string key, IReadOnlyList<BaseItemDto> items)
        {
            DateTime now = DateTime.UtcNow;

            if (s_entries.Count >= c_maxEntries)
            {
                foreach (KeyValuePair<string, (DateTime Expires, IReadOnlyList<BaseItemDto> Items)> entry in s_entries)
                {
                    if (entry.Value.Expires <= now)
                    {
                        s_entries.TryRemove(entry.Key, out _);
                    }
                }

                if (s_entries.Count >= c_maxEntries)
                {
                    s_entries.Clear();
                }
            }

            s_entries[key] = (now + s_lifetime, items);
        }

        public static IReadOnlyList<BaseItemDto>? Get(string key)
        {
            if (s_entries.TryGetValue(key, out (DateTime Expires, IReadOnlyList<BaseItemDto> Items) entry) && entry.Expires > DateTime.UtcNow)
            {
                return entry.Items;
            }

            return null;
        }
    }
}
