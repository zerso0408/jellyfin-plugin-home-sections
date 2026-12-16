using Jellyfin.Plugin.HomeScreenSections.Configuration;

namespace Jellyfin.Plugin.HomeScreenSections.Helpers
{
    /// <summary>
    /// Places the sections in a user's own order instead of the admin's.
    /// </summary>
    public static class UserSectionOrder
    {
        /// <summary>
        /// The order each section goes in for the user. The sections the user ordered take their place in it,
        /// one apiece; the rest follow, in the admin's order, and keep sharing an order index where the admin
        /// gave them one (those are shuffled among each other, as before). Without a user order this is the
        /// admin's order unchanged.
        /// </summary>
        public static IEnumerable<(SectionSettings Settings, int Order)> Apply(IEnumerable<SectionSettings> sections, IReadOnlyList<string>? userOrder)
        {
            if (userOrder == null || userOrder.Count == 0)
            {
                return sections.Select(x => (x, x.OrderIndex));
            }

            Dictionary<string, int> positions = new Dictionary<string, int>();
            for (int i = 0; i < userOrder.Count; i++)
            {
                positions.TryAdd(userOrder[i], i);
            }

            int afterOrdered = positions.Count;
            return sections.Select(x => (x, positions.TryGetValue(x.SectionId, out int position)
                ? position
                : afterOrdered + Math.Max(0, x.OrderIndex)));
        }
    }
}
