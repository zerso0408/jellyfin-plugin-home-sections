'use strict';

if (typeof HomeScreenSectionsHandler == 'undefined') {
    const HomeScreenSectionsHandler = {
        init: function() {
            var MutationObserver = window.MutationObserver || window.WebKitMutationObserver;
            var myObserver = new MutationObserver(this.mutationHandler);
            var observerConfig = {childList: true, characterData: true, attributes: true, subtree: true};

            $("body").each(function () {
                myObserver.observe(this, observerConfig);
            });
        },
        mutationHandler: function (mutationRecords) {
            mutationRecords.forEach(function (mutation) {
                if (mutation.addedNodes && mutation.addedNodes.length > 0) {
                    [].some.call(mutation.addedNodes, function (addedNode) {
                        if ($(addedNode).hasClass('discover-card')) {
                            $(addedNode).on('click', '.discover-requestbutton', HomeScreenSectionsHandler.clickHandler);
                        }
                    });
                }
            });
        },
        clickHandler: function(event) {
            window.ApiClient.ajax({
                url: window.ApiClient.getUrl("HomeScreen/DiscoverRequest"),
                type: "POST",
                data: JSON.stringify({
                    UserId: window.ApiClient._currentUser.Id,
                    MediaType: $(this).data('media-type'),
                    MediaId: $(this).data('id'),
                }),
                contentType: 'application/json; charset=utf-8',
                dataType: 'json'
            }).then(function(response) {
                if (response.errors && response.errors.length > 0) {
                    Dashboard.alert("Item request failed. Check browser logs for details.");
                    console.error("Item request failed. Response including errors:");
                    console.error(response);
                } else {
                    Dashboard.alert("Item successfully requested");
                }
            }, function(error) {
                Dashboard.alert("Item request failed");
            })
        }
    };
    
    $(document).ready(function () {
        setTimeout(function () {
            HomeScreenSectionsHandler.init();
        }, 50);
    });
}

if (typeof TopTenSectionHandler == 'undefined') {
    const TopTenSectionHandler = {
        init: function () {
            var MutationObserver = window.MutationObserver || window.WebKitMutationObserver;
            var myObserver = new MutationObserver(this.mutationHandler);
            var observerConfig = {childList: true, characterData: true, attributes: true, subtree: true};

            $("body").each(function () {
                myObserver.observe(this, observerConfig);
            });
        },
        mutationHandler: function (mutationRecords) {
            mutationRecords.forEach(function (mutation) {
                if (mutation.addedNodes && mutation.addedNodes.length > 0) {
                    [].some.call(mutation.addedNodes, function (addedNode) {
                        if ($(addedNode).hasClass('card')) {
                            if ($(addedNode).parents('.top-ten').length > 0) {
                                var index = parseInt($(addedNode).attr('data-index'));
                                $(addedNode).attr('data-number', index + 1);
                            }
                        }
                    });
                }
            });
        }
    }

    setTimeout(function () {
        TopTenSectionHandler.init();
    }, 50);
}

if (typeof HomeSettingsMenuHandler == 'undefined') {
    // Moves the user facing settings page (served by PluginPages at /ModularHomeViews/settings) into
    // Jellyfin's own user settings menu, taking the place of the built in "Home" entry, and removes the
    // duplicate entry PluginPages puts in the sidebar. Everything here is a no-op unless the admin enabled
    // "Show in the user settings menu" and Modular Home is actually active for the current user.
    const HomeSettingsMenuHandler = {
        pageUrl: '/ModularHomeViews/settings',
        entryClass: 'hss-home-settings-entry',
        hiddenClass: 'hss-hidden-menu-entry',
        state: null, // null = unknown, false = leave the menu alone, object = { label }
        loading: false,
        scheduled: false,

        init: function () {
            var MutationObserver = window.MutationObserver || window.WebKitMutationObserver;
            new MutationObserver(HomeSettingsMenuHandler.onMutation).observe(document.body, {
                childList: true,
                subtree: true
            });

            HomeSettingsMenuHandler.apply();
        },

        // Rendering a home screen full of cards fires a lot of mutations, so only look at the result of a
        // batch of them rather than at every single one.
        onMutation: function () {
            if (HomeSettingsMenuHandler.scheduled || HomeSettingsMenuHandler.state === false) {
                return;
            }

            HomeSettingsMenuHandler.scheduled = true;

            window.requestAnimationFrame(function () {
                HomeSettingsMenuHandler.scheduled = false;
                HomeSettingsMenuHandler.apply();
            });
        },

        apply: function () {
            if (HomeSettingsMenuHandler.state === false) {
                return;
            }

            // The settings menu is the only page carrying a "Home" preferences entry. The SPA keeps previously
            // visited pages around, so there can be more than one of them in the document.
            var homeEntries = document.querySelectorAll('.userPreferencesPage .lnkHomePreferences:not(.' + HomeSettingsMenuHandler.hiddenClass + ')');

            if (homeEntries.length === 0) {
                return;
            }

            if (HomeSettingsMenuHandler.state === null) {
                HomeSettingsMenuHandler.loadState();
                return;
            }

            HomeSettingsMenuHandler.hideSidebarEntry();

            homeEntries.forEach(function (homeEntry) {
                // A re-render can hand us back a fresh "Home" entry next to the one we already inserted.
                if (homeEntry.parentNode.querySelector('.' + HomeSettingsMenuHandler.entryClass) === null) {
                    homeEntry.parentNode.insertBefore(HomeSettingsMenuHandler.buildEntry(), homeEntry);
                }

                homeEntry.classList.add(HomeSettingsMenuHandler.hiddenClass);
            });
        },

        // The sidebar entry PluginPages renders for us would be a second way into the same page.
        hideSidebarEntry: function () {
            var entries = document.querySelectorAll('a[data-plugin-pages="true"]');
            var othersVisible = false;

            entries.forEach(function (entry) {
                if ((entry.getAttribute('href') || '').indexOf(HomeSettingsMenuHandler.pageUrl) !== -1) {
                    entry.classList.add(HomeSettingsMenuHandler.hiddenClass);
                } else {
                    othersVisible = true;
                }
            });

            // Without any other plugin page left the separator above them would dangle on its own.
            document.querySelectorAll('hr[data-plugin-pages="true"]').forEach(function (separator) {
                separator.classList.toggle(HomeSettingsMenuHandler.hiddenClass, !othersVisible);
            });
        },

        buildEntry: function () {
            var entry = document.createElement('a');

            entry.setAttribute('is', 'emby-linkbutton');
            entry.setAttribute('data-ripple', 'false');
            entry.className = HomeSettingsMenuHandler.entryClass + ' listItem-border';
            entry.href = '#/userpluginsettings.html?pageUrl=' + encodeURIComponent(HomeSettingsMenuHandler.pageUrl);
            entry.style.display = 'block';
            entry.style.padding = '0';
            entry.style.margin = '0';
            entry.innerHTML = '<div class="listItem">' +
                '<span class="material-icons listItemIcon listItemIcon-transparent home" aria-hidden="true"></span>' +
                '<div class="listItemBody"><div class="listItemBodyText"></div></div>' +
                '</div>';
            entry.querySelector('.listItemBodyText').textContent = HomeSettingsMenuHandler.state.label;

            return entry;
        },

        loadState: function () {
            if (HomeSettingsMenuHandler.loading || typeof window.ApiClient === 'undefined' || window.ApiClient === null) {
                return;
            }

            HomeSettingsMenuHandler.loading = true;

            var language = document.documentElement.lang || navigator.language || 'en';

            window.ApiClient.getJSON(window.ApiClient.getUrl('HomeScreen/Meta')).then(function (meta) {
                if (!meta.ReplaceHomePreferences) {
                    HomeSettingsMenuHandler.state = false;
                    return;
                }

                return window.ApiClient.getDisplayPreferences('usersettings', window.ApiClient.getCurrentUserId(), 'emby')
                    .then(function (userSettings) {
                        var userPreference = userSettings.CustomPrefs['useModularHome'];

                        // Taking over the "Home" entry is only correct while Modular Home actually replaces the
                        // home screen, otherwise the user would lose their way back to the vanilla home settings.
                        var modularHomeActive = meta.AllowUserOverride
                            ? (userPreference === 'true' || (userPreference !== 'false' && meta.Enabled))
                            : meta.Enabled;

                        if (!modularHomeActive) {
                            HomeSettingsMenuHandler.state = false;
                            return;
                        }

                        return window.ApiClient.getJSON(window.ApiClient.getUrl('ModularHomeViews/Translations') + '?language=' + encodeURIComponent(language))
                            .then(function (translations) {
                                HomeSettingsMenuHandler.state = {
                                    label: translations['UserHomeSettingsTitle'] || 'Home'
                                };
                            }, function () {
                                HomeSettingsMenuHandler.state = { label: 'Home' };
                            });
                    });
            }).catch(function (error) {
                console.warn('HomeScreenSections: failed to set up the settings menu entry', error);
                HomeSettingsMenuHandler.state = false;
            }).then(function () {
                HomeSettingsMenuHandler.loading = false;

                if (HomeSettingsMenuHandler.state !== null && HomeSettingsMenuHandler.state !== false) {
                    HomeSettingsMenuHandler.apply();
                }
            });
        }
    };

    setTimeout(function () {
        HomeSettingsMenuHandler.init();
    }, 50);
}
