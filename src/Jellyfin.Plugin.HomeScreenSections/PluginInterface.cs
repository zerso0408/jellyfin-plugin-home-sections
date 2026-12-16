using System.Net.Http.Headers;
using System.Reflection;
using System.Runtime.Loader;
using Jellyfin.Plugin.HomeScreenSections.Configuration;
using Jellyfin.Plugin.HomeScreenSections.HomeScreen.Sections;
using Jellyfin.Plugin.HomeScreenSections.Library;
using Jellyfin.Plugin.HomeScreenSections.Model;
using Jellyfin.Plugin.HomeScreenSections.Model.Dto;
using MediaBrowser.Controller;
using MediaBrowser.Model.Dto;
using MediaBrowser.Model.Querying;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Jellyfin.Plugin.HomeScreenSections
{
    public static class PluginInterface
    {
        public static void RegisterSection(JObject rawPayload)
        {
            IHomeScreenManager homeScreenManager = HomeScreenSectionsPlugin.Instance.ServiceProvider.GetRequiredService<IHomeScreenManager>();
            IServerApplicationHost serverApplicationHost = HomeScreenSectionsPlugin.Instance.ServiceProvider.GetRequiredService<IServerApplicationHost>();

            SectionRegisterPayload? payload = rawPayload.ToObject<SectionRegisterPayload>();
            
            if (payload != null)
            {
                homeScreenManager.RegisterResultsDelegate(new PluginDefinedSection(payload.Id, payload.DisplayText!, payload.Route, payload.AdditionalData)
                {
                    OnGetResults = sectionPayload =>
                    {
                        try
                        {
                            return GetRegisteredSectionResults(payload, sectionPayload, serverApplicationHost);
                        }
                        catch (Exception ex)
                        {
                            // A section that throws answered the client's request with a 500 and showed nothing;
                            // an empty row is what it shows anyway, and the log says which one failed.
                            HomeScreenSectionsPlugin.Instance.ServiceProvider.GetService<ILoggerFactory>()?
                                .CreateLogger(typeof(PluginInterface))
                                .LogError(ex, "Home Screen Sections: section '{Section}' failed; answering with an empty row.", payload.Id);
                            return new QueryResult<BaseItemDto>(Array.Empty<BaseItemDto>());
                        }
                    }
                });

                if (payload.EnabledByDefault == true)
                {
                    // Saves the config through UpdateConfiguration, which also clears the section caches.
                    ApplyDefaultSectionSettings(payload);
                }

                // Another plugin added or changed a section (e.g. after saving its settings).
                HomeScreenSectionsPlugin.InvalidateSectionCaches();
            }
        }

        private static QueryResult<BaseItemDto> GetRegisteredSectionResults(
            SectionRegisterPayload payload,
            HomeScreenSectionPayload sectionPayload,
            IServerApplicationHost serverApplicationHost)
        {
            JObject jsonPayload = JObject.FromObject(sectionPayload);
            
            if (payload.ResultsAssembly != null && payload.ResultsClass != null && payload.ResultsMethod != null)
            {
                Type? resultsHandlerClass = AssemblyLoadContext.All.SelectMany(x => x.Assemblies)
                    .FirstOrDefault(x => x.FullName == payload.ResultsAssembly)?.GetTypes()
                    .FirstOrDefault(x => x.FullName == payload.ResultsClass);

                if (resultsHandlerClass != null)
                {
                    object resultsHandler = ActivatorUtilities.CreateInstance(HomeScreenSectionsPlugin.Instance.ServiceProvider, resultsHandlerClass);
                    
                    // The public method of that name taking one parameter, the payload. GetMethod(name) threw
                    // AmbiguousMatchException as soon as the class had an overload of it (Home Sections Plus'
                    // seasonal rows, whose preview takes a date too), and every one of its rows answered 500.
                    MethodInfo? resultsHandlerMethod = resultsHandlerClass
                        .GetMethods(BindingFlags.Public | BindingFlags.Instance)
                        .FirstOrDefault(x => x.Name == payload.ResultsMethod && x.GetParameters().Length == 1);

                    if (resultsHandlerMethod == null)
                    {
                        throw new MissingMethodException(payload.ResultsClass, payload.ResultsMethod);
                    }

                    object? payloadObj = jsonPayload.ToObject(resultsHandlerMethod.GetParameters()[0].ParameterType);

                    if (payloadObj != null)
                    {
                        QueryResult<BaseItemDto>? results = resultsHandlerMethod?.Invoke(resultsHandler, new [] { payloadObj }) as QueryResult<BaseItemDto>;
                        
                        return results ?? new QueryResult<BaseItemDto>();
                    }
                }
            }
            
            if (payload.ResultsEndpoint != null)
            {
                string? publishedServerUrl = serverApplicationHost.GetType()
                    .GetProperty("PublishedServerUrl", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(serverApplicationHost) as string;
        
                HttpClient client = new HttpClient();
                client.BaseAddress = new Uri(publishedServerUrl ?? $"http://localhost:{serverApplicationHost.HttpPort}");
            
                HttpResponseMessage responseMessage = client.PostAsync(payload.ResultsEndpoint, 
                    new StringContent(jsonPayload.ToString(Formatting.None), MediaTypeHeaderValue.Parse("application/json"))).GetAwaiter().GetResult();

                return JsonConvert.DeserializeObject<QueryResult<BaseItemDto>>(responseMessage.Content.ReadAsStringAsync().GetAwaiter().GetResult()) ?? new QueryResult<BaseItemDto>();
            }

            return new QueryResult<BaseItemDto>();
        }

        /// <summary>
        /// Version of this interface, so other plugins can tell what they may use:
        /// 1 = <see cref="RegisterSection"/> only;
        /// 2 = adds the "enabledByDefault" / "lockForUsers" payload options and <see cref="UnregisterSection"/>.
        /// </summary>
        public static int ApiVersion => 2;

        /// <summary>
        /// Removes a section that was added with <see cref="RegisterSection"/>, e.g. when the other plugin's admin
        /// switched it off. Built-in sections can't be removed. The admin's row for it in the section table is kept,
        /// so it comes back with the same settings if it is registered again.
        /// </summary>
        /// <returns>True if a section was removed.</returns>
        public static bool UnregisterSection(string sectionId)
        {
            IHomeScreenManager homeScreenManager = HomeScreenSectionsPlugin.Instance.ServiceProvider.GetRequiredService<IHomeScreenManager>();

            bool removed = homeScreenManager.UnregisterPluginSection(sectionId);
            if (removed)
            {
                HomeScreenSectionsPlugin.InvalidateSectionCaches();
            }

            return removed;
        }

        private static readonly object s_configLock = new object();

        /// <summary>
        /// First registration of a section asking to be on by default: give it an enabled row in the section table
        /// (at the end), with "Allow User Override" off if asked. Happens once per section id; afterwards the row
        /// belongs to the admin, who can change or remove it without it coming back.
        /// </summary>
        private static void ApplyDefaultSectionSettings(SectionRegisterPayload payload)
        {
            lock (s_configLock)
            {
                PluginConfiguration config = HomeScreenSectionsPlugin.Instance.Configuration;

                if (config.AutoEnabledSectionIds.Contains(payload.Id))
                {
                    return;
                }

                List<SectionSettings> rows = config.SectionSettings.ToList();
                SectionSettings? row = rows.FirstOrDefault(x => x.SectionId == payload.Id);

                if (row == null)
                {
                    row = new SectionSettings
                    {
                        SectionId = payload.Id,
                        LowerLimit = 1,
                        UpperLimit = Math.Max(1, payload.Limit ?? 1),
                        OrderIndex = rows.Count == 0 ? 0 : rows.Max(x => x.OrderIndex) + 1
                    };
                    rows.Add(row);
                }

                row.Enabled = true;
                if (payload.LockForUsers == true)
                {
                    row.AllowUserOverride = false;
                }

                config.SectionSettings = rows.ToArray();
                config.AutoEnabledSectionIds = config.AutoEnabledSectionIds.Append(payload.Id).ToArray();

                HomeScreenSectionsPlugin.Instance.UpdateConfiguration(config);
            }
        }

        public static bool IsModularHomePageEnabled(string id)
        {
            if (Assembly.GetCallingAssembly().GetName().Name != "Jellyfin.Plugin.PluginPages")
            {
                throw new InvalidOperationException("IsModularHomePageEnabled can only be called from the PluginPages plugin.");
            }
            
            return HomeScreenSectionsPlugin.Instance.Configuration.AllowUserOverride;
        }
    }
}