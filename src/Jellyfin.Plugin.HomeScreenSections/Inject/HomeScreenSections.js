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
    // duplicate entry PluginPages puts in the user menu. Everything here is a no-op unless the admin enabled
    // "Show in the user settings menu" and Modular Home is actually active for the current user.
    const HomeSettingsMenuHandler = {
        pageUrl: '/ModularHomeViews/settings',
        entryClass: 'hss-home-settings-entry',
        hiddenClass: 'hss-hidden-menu-entry',
        ownerClass: 'hss-owns-home-settings',
        state: null, // null = unknown, false = leave the menu alone, object = { label }
        loading: false,
        retryAt: 0,
        scheduled: false,

        init: function () {
            var MutationObserver = window.MutationObserver || window.WebKitMutationObserver;
            new MutationObserver(HomeSettingsMenuHandler.onMutation).observe(document.body, {
                childList: true,
                subtree: true
            });

            window.addEventListener('hashchange', HomeSettingsMenuHandler.onMutation);

            HomeSettingsMenuHandler.apply();
        },

        // Rendering a home screen full of cards fires a lot of mutations, so only look at the result of a
        // batch of them rather than at every single one.
        onMutation: function () {
            if (HomeSettingsMenuHandler.scheduled) {
                return;
            }

            HomeSettingsMenuHandler.scheduled = true;

            window.requestAnimationFrame(function () {
                HomeSettingsMenuHandler.scheduled = false;
                HomeSettingsMenuHandler.apply();
            });
        },

        apply: function () {
            // Independent of everything below: the PluginPages host page can come up empty, see fillUserPage.
            HomeSettingsMenuHandler.fillUserPage();

            if (HomeSettingsMenuHandler.state === false) {
                return;
            }

            if (HomeSettingsMenuHandler.state === null) {
                HomeSettingsMenuHandler.loadState();
                return;
            }

            // The duplicate entry lives in the app shell's user menu, so this has to run on every page rather
            // than only while the settings menu itself is open.
            HomeSettingsMenuHandler.hideDuplicateEntry();

            // The settings menu is the only page carrying a "Home" preferences entry. The SPA keeps previously
            // visited pages around, so there can be more than one of them in the document.
            document.querySelectorAll('.userPreferencesPage .lnkHomePreferences:not(.' + HomeSettingsMenuHandler.hiddenClass + ')')
                .forEach(function (homeEntry) {
                    // A re-render can hand us back a fresh "Home" entry next to the one we already inserted.
                    if (homeEntry.parentNode.querySelector('.' + HomeSettingsMenuHandler.entryClass) === null) {
                        homeEntry.parentNode.insertBefore(HomeSettingsMenuHandler.buildEntry(), homeEntry);
                    }

                    homeEntry.classList.add(HomeSettingsMenuHandler.hiddenClass);
                });
        },

        // The entry PluginPages renders in the user menu is a second way into the same page. The stylesheet
        // hides it by href as soon as the owner class is set, which avoids it flashing up every time
        // PluginPages re-renders the menu; this only keeps the separator above the plugin entries from
        // dangling on its own once ours is gone.
        hideDuplicateEntry: function () {
            document.documentElement.classList.add(HomeSettingsMenuHandler.ownerClass);

            var othersVisible = false;

            document.querySelectorAll('a[data-plugin-pages="true"]').forEach(function (entry) {
                if ((entry.getAttribute('href') || '').indexOf(HomeSettingsMenuHandler.pageUrl) === -1) {
                    othersVisible = true;
                }
            });

            document.querySelectorAll('hr[data-plugin-pages="true"]').forEach(function (separator) {
                separator.classList.toggle(HomeSettingsMenuHandler.hiddenClass, !othersVisible);
            });
        },

        // PluginPages fills its host page from a 100ms timer and gives up silently when the page hasn't been
        // made visible by then, which is what happens when navigating there from another user preferences
        // page - the user then sees a blank page until they reload. Fill it ourselves when it stays empty.
        fillUserPage: function () {
            var hash = window.location.hash || '';

            if (hash.indexOf('userpluginsettings') === -1 || typeof window.ApiClient === 'undefined' || window.ApiClient === null) {
                return;
            }

            var requestedPage = null;

            try {
                requestedPage = new URL(window.location.protocol + '//' + window.location.host + hash.substring(1))
                    .searchParams.get('pageUrl');
            } catch (error) {
                return;
            }

            if (requestedPage !== HomeSettingsMenuHandler.pageUrl) {
                return;
            }

            document.querySelectorAll('.userPluginSettingsContainer').forEach(function (container) {
                if (container.childElementCount > 0 || container.dataset.hssFill === 'pending') {
                    return;
                }

                container.dataset.hssFill = 'pending';

                // Give the PluginPages timer the chance to win before stepping in.
                setTimeout(function () {
                    if (container.childElementCount > 0) {
                        return;
                    }

                    window.ApiClient.ajax({
                        type: 'GET',
                        url: window.ApiClient.getUrl(HomeSettingsMenuHandler.pageUrl)
                    }).then(function (response) {
                        return typeof response === 'string' ? response : response.text();
                    }).then(function (html) {
                        if (container.childElementCount > 0) {
                            return;
                        }

                        // createContextualFragment, unlike innerHTML, runs the scripts in the page.
                        container.appendChild(document.createRange().createContextualFragment(html));
                    }).catch(function (error) {
                        container.dataset.hssFill = '';
                        console.warn('HomeScreenSections: failed to load the settings page', error);
                    });
                }, 300);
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
            if (HomeSettingsMenuHandler.loading || Date.now() < HomeSettingsMenuHandler.retryAt) {
                return;
            }

            if (typeof window.ApiClient === 'undefined' || window.ApiClient === null || !HomeSettingsMenuHandler.isSignedIn()) {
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
                        // home screen, otherwise the user would lose their way back to the vanilla home
                        // settings. Same decision the home screen makes, see isUserUsingHomeScreenSections.
                        var modularHomeActive = meta.AllowUserToggleModularHome === true && userPreference !== undefined
                            ? userPreference === 'true'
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
                // Leave the state unknown so a request that only failed because the session wasn't ready yet
                // gets another chance, just not immediately.
                HomeSettingsMenuHandler.retryAt = Date.now() + 10000;
                console.warn('HomeScreenSections: failed to set up the settings menu entry', error);
            }).then(function () {
                HomeSettingsMenuHandler.loading = false;

                if (HomeSettingsMenuHandler.state !== null && HomeSettingsMenuHandler.state !== false) {
                    HomeSettingsMenuHandler.apply();
                }
            });
        },

        isSignedIn: function () {
            try {
                if (typeof window.ApiClient.isLoggedIn === 'function') {
                    return window.ApiClient.isLoggedIn();
                }

                return !!window.ApiClient.getCurrentUserId();
            } catch (error) {
                return false;
            }
        }
    };

    setTimeout(function () {
        HomeSettingsMenuHandler.init();
    }, 50);
}
