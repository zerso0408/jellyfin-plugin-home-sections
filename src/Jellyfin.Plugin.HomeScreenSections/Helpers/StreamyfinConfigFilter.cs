using System.Collections.Concurrent;
using Jellyfin.Plugin.HomeScreenSections.Configuration;
using Jellyfin.Plugin.HomeScreenSections.Library;
using Jellyfin.Plugin.HomeScreenSections.Model.Dto;
using Jellyfin.Plugin.HomeScreenSections.Services;
using MediaBrowser.Controller.Library;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Primitives;
using Newtonsoft.Json.Linq;

namespace Jellyfin.Plugin.HomeScreenSections.Helpers;

/// <summary>
/// When "Override Streamyfin Home" is on, swaps the home sections in the Streamyfin plugin's config response
/// (GET /streamyfin/config) for the requesting user's Home Screen Sections. The Streamyfin app then loads each
/// row from /HomeScreen/Section/{id}. Runs as an MVC result filter, so it needs neither Harmony nor a reference
/// to the Streamyfin plugin, and does nothing when that plugin isn't installed.
/// </summary>
public class StreamyfinConfigFilter : IAsyncResultFilter
{
    private const string c_streamyfinController = "Jellyfin.Plugin.Streamyfin.Api.StreamyfinController";
    private const string c_streamyfinConfigAction = "getConfig";

    // The app asks for its config on every start and every return to the foreground. Checking which sections
    // have items runs every section once, so the result is kept for a few minutes. Saving any home screen
    // setting makes it stale right away (see HomeScreenSectionService.CacheGeneration).
    private static readonly TimeSpan s_cacheDuration = TimeSpan.FromMinutes(5);

    private readonly HomeScreenSectionService m_sectionService;
    private readonly IHomeScreenManager m_homeScreenManager;
    private readonly IUserManager m_userManager;
    private readonly ILogger<StreamyfinConfigFilter> m_logger;
    private readonly ConcurrentDictionary<(Guid UserId, string Language), CachedSections> m_cache = new();

    public StreamyfinConfigFilter(
        HomeScreenSectionService sectionService,
        IHomeScreenManager homeScreenManager,
        IUserManager userManager,
        ILogger<StreamyfinConfigFilter> logger)
    {
        m_sectionService = sectionService;
        m_homeScreenManager = homeScreenManager;
        m_userManager = userManager;
        m_logger = logger;
    }

    public async Task OnResultExecutionAsync(ResultExecutingContext context, ResultExecutionDelegate next)
    {
        if (HomeScreenSectionsPlugin.Instance?.Configuration.OverrideStreamyfinHome == true &&
            IsStreamyfinConfigRequest(context) &&
            context.Result is ContentResult { Content: not null } contentResult &&
            UserAuthorizationHelper.TryGetUserId(context.HttpContext.User, m_userManager, null, out Guid userId))
        {
            try
            {
                JArray sections = GetSectionsForUser(userId, GetLanguage(context));
                contentResult.Content = ReplaceHomeSections(contentResult.Content, sections);
            }
            catch (Exception ex)
            {
                // Never break the Streamyfin config: on any error the app gets the unchanged config.
                m_logger.LogWarning(ex, "Could not replace the Streamyfin home sections, sending the original config");
            }
        }

        await next();
    }

    private static bool IsStreamyfinConfigRequest(ResultExecutingContext context) =>
        context.ActionDescriptor is ControllerActionDescriptor action &&
        action.ControllerTypeInfo.FullName == c_streamyfinController &&
        action.ActionName == c_streamyfinConfigAction;

    private static string GetLanguage(ResultExecutingContext context)
    {
        // "de-DE,de;q=0.9,en;q=0.8" -> "de"
        string? first = context.HttpContext.Request.Headers.AcceptLanguage.ToString()
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .FirstOrDefault()?
            .Split(';')[0]
            .Split('-')[0];

        return string.IsNullOrWhiteSpace(first) || first == "*" ? "en" : first.ToLowerInvariant();
    }

    private JArray GetSectionsForUser(Guid userId, string language)
    {
        int generation = m_sectionService.CacheGeneration;

        if (m_cache.TryGetValue((userId, language), out CachedSections? cached) &&
            cached.Generation == generation &&
            cached.Expires > DateTime.UtcNow)
        {
            return (JArray)cached.Sections.DeepClone();
        }

        JArray sections = BuildSections(userId, language);
        m_cache[(userId, language)] = new CachedSections(sections, generation, DateTime.UtcNow + s_cacheDuration);

        return (JArray)sections.DeepClone();
    }

    private JArray BuildSections(Guid userId, string language)
    {
        List<HomeScreenSectionInfo> sections = (m_sectionService.MonitorLiveUpdatedSectionsForUser(userId, language, 1)
            ?? new List<HomeScreenSectionInfo>())
            .Where(info => IsSupportedByStreamyfin(info.Section))
            .ToList();

        // The web client hides a section without items, the Streamyfin app shows it as an empty row. So only
        // sections that have items right now go into the app's home, e.g. a seasonal section only in its season.
        bool[] hasItems = new bool[sections.Count];
        Parallel.For(0, sections.Count, new ParallelOptions { MaxDegreeOfParallelism = 4 },
            i => hasItems[i] = HasItems(sections[i], userId, language));

        JArray result = new JArray();
        for (int i = 0; i < sections.Count; i++)
        {
            if (hasItems[i])
            {
                result.Add(ToStreamyfinSection(sections[i], language));
            }
        }

        return result;
    }

    private bool HasItems(HomeScreenSectionInfo info, Guid userId, string language)
    {
        try
        {
            HomeScreenSectionPayload payload = new HomeScreenSectionPayload
            {
                UserId = userId,
                AdditionalData = info.AdditionalData
            };

            // Same query the app sends later for this row.
            Dictionary<string, StringValues> query = new Dictionary<string, StringValues>
            {
                ["userId"] = userId.ToString("N"),
                ["language"] = language
            };
            if (!string.IsNullOrEmpty(info.AdditionalData))
            {
                query["additionalData"] = info.AdditionalData;
            }

            return m_homeScreenManager.InvokeResultsDelegate(info.Section!, payload, new QueryCollection(query)).Items.Count > 0;
        }
        catch (Exception ex)
        {
            // A section that fails here would fail in the app too; leave it out.
            m_logger.LogDebug(ex, "Section '{Section}' failed while checking it for the Streamyfin home", info.Section);
            return false;
        }
    }

    private static JObject ToStreamyfinSection(HomeScreenSectionInfo info, string language)
    {
        JObject query = new JObject { { "language", language } };
        if (!string.IsNullOrEmpty(info.AdditionalData))
        {
            query["additionalData"] = info.AdditionalData;
        }

        return new JObject
        {
            { "title", info.DisplayText ?? info.Section },
            { "orientation", info.ViewMode == SectionViewMode.Portrait ? "vertical" : "horizontal" },
            {
                "custom", new JObject
                {
                    { "endpoint", $"/HomeScreen/Section/{Uri.EscapeDataString(info.Section!)}" },
                    { "query", query }
                }
            }
        };
    }

    private static string ReplaceHomeSections(string configJson, JArray sections)
    {
        JObject config = JObject.Parse(configJson);

        // Create settings.home.value.sections when the admin hasn't set a home in Streamyfin, otherwise the
        // override would silently do nothing. An existing "locked" flag is kept.
        JObject settings = GetOrAddObject(config, "settings");
        JObject home = GetOrAddObject(settings, "home");
        if (home["locked"] == null || home["locked"]!.Type == JTokenType.Null)
        {
            home["locked"] = false;
        }

        GetOrAddObject(home, "value")["sections"] = sections;

        return config.ToString(Newtonsoft.Json.Formatting.None);
    }

    // The app shows each row as a list of library items. These sections return other data (requests from the
    // *arr apps, library tiles), which the app can't show.
    private static bool IsSupportedByStreamyfin(string? section) =>
        !string.IsNullOrEmpty(section) &&
        !section.StartsWith("Discover", StringComparison.Ordinal) &&
        !section.StartsWith("Upcoming", StringComparison.Ordinal) &&
        section != "MyMedia";

    private static JObject GetOrAddObject(JObject parent, string name)
    {
        if (parent[name] is JObject existing)
        {
            return existing;
        }

        JObject created = new JObject();
        parent[name] = created;
        return created;
    }

    private sealed record CachedSections(JArray Sections, int Generation, DateTime Expires);
}
