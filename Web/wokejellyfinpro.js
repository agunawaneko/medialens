(function () {
    'use strict';

    var PLUGIN_NAME = 'WokeJellyfinPro';
    var SCRIPT_ID = 'wokejellyfinpro-client-script';
    var BADGE_CLASS = 'wokejellyfinpro-badge';
    var DETAILS_BADGE_ID = 'wokejellyfinpro-details-badge';
    var OSD_BADGE_ID = 'wokejellyfinpro-osd-badge';
    var WOKE_DESC_ID = 'wokejellyfinpro-woke-description';
    var CARD_BADGE_CLASS = 'wokejellyfinpro-card-badge';
    var STYLE_ID = 'wokejellyfinpro-style';
    var GRID_TYPES = { Movie: true, Series: true, Episode: true, Season: true, Video: true, Trailer: true, BoxSet: true };
    var MAX_CONCURRENT_GRID_LOOKUPS = 4;

    if (window.__wokeJellyfinProInitialized) {
        return;
    }
    window.__wokeJellyfinProInitialized = true;

    var config = {
        enabled: false,
        enableOnPlayer: false,
        enableOnItemDetails: false,
        enableOnGrid: true,
        enableWokeDescription: true,
        showUnscored: false,
        showImdbScore: false,
        cardBadgeFontSize: 1,
        badgeFontSize: 0.9
    };

    var lastDetailItemId = null;
    var lastOsdItemId = null;
    var pending = {};
    var scoreCache = {};
    var activeGridLookups = 0;
    var gridQueue = [];

    function log() {
        if (window.console && console.debug) {
            var args = ['[' + PLUGIN_NAME + ']'].concat(Array.prototype.slice.call(arguments));
            console.debug.apply(console, args);
        }
    }

    // Jellyfin serializes plugin responses in PascalCase (Enabled, Found, Score...).
    // Read either casing so the script works regardless of the serializer settings.
    function field(obj, name) {
        if (!obj) {
            return undefined;
        }
        if (obj[name] !== undefined) {
            return obj[name];
        }
        return obj[name.charAt(0).toUpperCase() + name.slice(1)];
    }

    function normalizeScore(data) {
        if (!data) {
            return null;
        }
        return {
            found: !!field(data, 'found'),
            score: field(data, 'score'),
            imdbScore: field(data, 'imdbScore'),
            communityRating: field(data, 'communityRating'),
            sourceUrl: field(data, 'sourceUrl'),
            title: field(data, 'title'),
            description: field(data, 'description')
        };
    }

    function ensureStyle() {
        if (document.getElementById(STYLE_ID)) {
            return;
        }

        var style = document.createElement('style');
        style.id = STYLE_ID;
        style.textContent = [
            '.' + BADGE_CLASS + '{display:inline-flex;align-items:center;gap:.3em;text-decoration:none;white-space:nowrap;vertical-align:middle;}',
            '.' + BADGE_CLASS + ':hover{text-decoration:none;}',
            '.wokejellyfinpro-chip{display:inline-flex;align-items:center;padding:.3em .6em;border-radius:999px;font-weight:700;font-size:var(--wokejellyfinpro-badge-font-size,.9rem);line-height:1.2;background:rgba(20,20,20,.72);color:#fff;border:1px solid rgba(255,255,255,.18);backdrop-filter:blur(4px);white-space:nowrap;font-variant-numeric:tabular-nums;}',
            '.wokejellyfinpro-chip.wokejellyfinpro-low{background:rgba(34,139,34,.78);border-color:rgba(34,139,34,.95);}',
            '.wokejellyfinpro-chip.wokejellyfinpro-mid{background:rgba(184,134,11,.82);border-color:rgba(218,165,32,.95);}',
            '.wokejellyfinpro-chip.wokejellyfinpro-high{background:rgba(178,34,34,.82);border-color:rgba(220,20,60,.95);}',
            '.wokejellyfinpro-chip.wokejellyfinpro-none{background:rgba(90,90,90,.72);border-color:rgba(255,255,255,.2);}',
            '#wokejellyfinpro-details-badge{margin:.4em 0;}',
            '#wokejellyfinpro-osd-badge{margin-right:.75em;pointer-events:auto;}',
            '.wokejellyfinpro-osd-wrap{display:inline-flex;align-items:center;}',
            '.' + CARD_BADGE_CLASS + '{position:absolute;top:.35em;left:.35em;z-index:100;display:inline-flex;flex-wrap:wrap;max-width:calc(100% - .7em);align-items:center;gap:.2em;text-decoration:none;white-space:nowrap;pointer-events:auto;}',
            '.' + CARD_BADGE_CLASS + ':hover{text-decoration:none;}',
            '.' + CARD_BADGE_CLASS + ' .wokejellyfinpro-chip{font-size:var(--wokejellyfinpro-card-font-size,1rem);padding:.18em .45em;box-shadow:0 1px 4px rgba(0,0,0,.35);}',
            '.wokejellyfinpro-woke-description{margin:0 0 .75em 0;padding:.55em .8em;border-left:3px solid rgba(184,134,11,.9);background:rgba(184,134,11,.12);border-radius:4px;font-style:italic;opacity:.95;}'
        ].join('');
        document.head.appendChild(style);
    }

    function scoreClass(score) {
        if (score === null || score === undefined) {
            return 'wokejellyfinpro-none';
        }
        if (score >= 7) {
            return 'wokejellyfinpro-high';
        }
        if (score >= 4) {
            return 'wokejellyfinpro-mid';
        }
        return 'wokejellyfinpro-low';
    }

    function ratingText(value) {
        if (typeof value !== 'number' || !isFinite(value) || value <= 0) {
            return null;
        }
        return value % 1 === 0 ? String(value) : value.toFixed(1);
    }

    // Critic (IMDb) and community (Jellyfin) ratings read the opposite way to the
    // Woke score: a high rating is "good", so 7 and up is green and anything
    // below 7 is red. The Woke score keeps its own scale via scoreClass().
    function criticClass(value) {
        if (value === null || value === undefined) {
            return 'wokejellyfinpro-none';
        }
        return value >= 7 ? 'wokejellyfinpro-low' : 'wokejellyfinpro-high';
    }

    function appendChip(parent, className, text) {
        var chip = document.createElement('span');
        chip.className = 'wokejellyfinpro-chip ' + className;
        chip.textContent = text;
        parent.appendChild(chip);
        return chip;
    }

    // One pill per rating, each with its own colour: w<woke>/i<IMDb>/c<community>.
    function renderChips(parent, data) {
        if (!data || !data.found || data.score === null || data.score === undefined) {
            appendChip(parent, 'wokejellyfinpro-none', 'N/A');
            return;
        }

        appendChip(parent, scoreClass(data.score), 'w' + data.score);

        var critic = ratingText(data.imdbScore);
        if (critic) {
            appendChip(parent, criticClass(Number(critic)), 'i' + critic);
        }

        // "Also show community ratings" controls only the Jellyfin rating chip.
        if (!config.showImdbScore) {
            return;
        }

        var community = ratingText(Math.round(data.communityRating));
        if (community) {
            appendChip(parent, criticClass(Number(community)), 'c' + community);
        }
    }

    function makeBadge(id, data, extraClass) {
        var link = document.createElement('a');
        link.id = id;
        link.className = BADGE_CLASS + ' ' + scoreClass(data && data.found ? data.score : null) + (extraClass ? ' ' + extraClass : '');
        link.target = '_blank';
        link.rel = 'noopener noreferrer';
        link.href = (data && data.sourceUrl) ? data.sourceUrl : '#';
        if (!data || !data.sourceUrl) {
            link.addEventListener('click', function (e) { e.preventDefault(); });
        }

        renderChips(link, data);

        var titleParts = ['WokeJellyfinPro score'];
        if (data && data.title) {
            titleParts.push(data.title);
        }
        if (data && data.found && data.score !== null && data.score !== undefined) {
            titleParts.push('Woke: ' + data.score + '/10');
            if (config.showImdbScore) {
                var imdb = ratingText(data.imdbScore);
                if (imdb) {
                    titleParts.push('IMDb: ' + imdb + '/10');
                }
                var community = ratingText(Math.round(data.communityRating));
                if (community) {
                    titleParts.push('Jellyfin rating: ' + community + '/10');
                }
            }
        } else {
            titleParts.push('No score available');
        }
        link.title = titleParts.join(' - ');
        return link;
    }

    
    function makeCardBadge(data) {
        var link = document.createElement('a');
        link.className = CARD_BADGE_CLASS + ' ' + scoreClass(data && data.found ? data.score : null);
        link.target = '_blank';
        link.rel = 'noopener noreferrer';
        link.href = (data && data.sourceUrl) ? data.sourceUrl : '#';
        link.setAttribute('data-wokejellyfinpro-card-badge', '1');
        if (!data || !data.sourceUrl) {
            link.addEventListener('click', function (e) { e.preventDefault(); });
        }
        link.addEventListener('click', function (e) { e.stopPropagation(); });

        renderChips(link, data);

        var titleParts = ['WokeJellyfinPro score'];
        if (data && data.title) {
            titleParts.push(data.title);
        }
        if (data && data.found && data.score !== null && data.score !== undefined) {
            titleParts.push('Woke: ' + data.score + '/10');
            if (config.showImdbScore) {
                var imdb = ratingText(data.imdbScore);
                if (imdb) {
                    titleParts.push('IMDb: ' + imdb + '/10');
                }
                var community = ratingText(Math.round(data.communityRating));
                if (community) {
                    titleParts.push('Jellyfin rating: ' + community + '/10');
                }
            }
        } else {
            titleParts.push('No score available');
        }
        link.title = titleParts.join(' - ');
        return link;
    }


    function removeBadge(id) {
        var existing = document.getElementById(id);
        if (existing && existing.parentNode) {
            existing.parentNode.removeChild(existing);
        }
    }

    function getApiClient() {
        return window.ApiClient || (window.ConnectionManager && typeof window.ConnectionManager.currentApiClient === 'function' ? window.ConnectionManager.currentApiClient() : null);
    }

    function fetchJson(url) {
        var apiClient = getApiClient();
        if (apiClient && typeof apiClient.getJSON === 'function') {
            return apiClient.getJSON(apiClient.getUrl(url));
        }
        if (apiClient && typeof apiClient.fetch === 'function') {
            return apiClient.fetch({ url: apiClient.getUrl(url), type: 'GET', dataType: 'json' });
        }

        var headers = {};
        if (apiClient && typeof apiClient.accessToken === 'function' && apiClient.accessToken()) {
            headers.Authorization = 'MediaBrowser Token="' + apiClient.accessToken() + '"';
        }
        return fetch(url, { credentials: 'same-origin', headers: headers }).then(function (r) {
            if (!r.ok) {
                throw new Error('HTTP ' + r.status);
            }
            return r.json();
        });
    }

    function applyBadgeFontSizes() {
        var cardSize = config.cardBadgeFontSize;
        if (typeof cardSize !== 'number' || cardSize <= 0) {
            cardSize = 1;
        }
        document.documentElement.style.setProperty('--wokejellyfinpro-card-font-size', cardSize + 'rem');

        var badgeSize = config.badgeFontSize;
        if (typeof badgeSize !== 'number' || badgeSize <= 0) {
            badgeSize = 0.9;
        }
        document.documentElement.style.setProperty('--wokejellyfinpro-badge-font-size', badgeSize + 'rem');
    }

    function loadConfig() {
        return fetchJson('WokeJellyfinPro/ClientConfig').then(function (data) {
            config.enabled = !!field(data, 'enabled');
            config.enableOnPlayer = field(data, 'enableOnPlayer') === true;
            config.enableOnItemDetails = field(data, 'enableOnItemDetails') === true;
            config.enableOnGrid = field(data, 'enableOnGrid') !== false;
            config.enableWokeDescription = field(data, 'enableWokeDescription') !== false;
            config.showUnscored = !!field(data, 'showUnscored');
            config.showImdbScore = !!field(data, 'showImdbScore');
            var size = field(data, 'cardBadgeFontSize');
            if (typeof size === 'number' && size > 0) {
                config.cardBadgeFontSize = size;
            }
            var badgeSize = field(data, 'badgeFontSize');
            if (typeof badgeSize === 'number' && badgeSize > 0) {
                config.badgeFontSize = badgeSize;
            }
            applyBadgeFontSizes();
            log('config loaded', config);
            return config;
        }).catch(function (err) {
            log('config load failed', err);
            config.enabled = false;
            return config;
        });
    }

    function getScore(itemId) {
        if (Object.prototype.hasOwnProperty.call(scoreCache, itemId)) {
            return Promise.resolve(scoreCache[itemId]);
        }
        if (pending[itemId]) {
            return pending[itemId];
        }

        pending[itemId] = fetchJson('WokeJellyfinPro/Score/' + encodeURIComponent(itemId)).then(function (data) {
            delete pending[itemId];
            var normalized = normalizeScore(data);
            scoreCache[itemId] = normalized;
            return normalized;
        }).catch(function (err) {
            delete pending[itemId];
            throw err;
        });

        return pending[itemId];
    }

    function parseItemIdFromHash() {
        var hash = window.location.hash || '';
        var queryIndex = hash.indexOf('?');
        if (queryIndex === -1) {
            return null;
        }
        var params = new URLSearchParams(hash.slice(queryIndex + 1));
        return params.get('id');
    }

    function isDetailsView() {
        var hash = (window.location.hash || '').toLowerCase();
        return hash.indexOf('#/details') === 0 || hash.indexOf('#/item') === 0 || hash.indexOf('#!/details') === 0 || hash.indexOf('#!/item') === 0;
    }

    function findDetailsContainer() {
        var selectors = [
            '.detailPagePrimaryContent .itemDetailPage',
            '.detailPagePrimaryContent',
            '#itemDetailPage .detailPagePrimaryContent',
            '#itemDetailPage .detailPageMainContent',
            '#itemDetailPage .nameContainer',
            '.detailPageWrapperContainer .nameContainer'
        ];

        for (var i = 0; i < selectors.length; i++) {
            var el = document.querySelector(selectors[i]);
            if (el) {
                return el;
            }
        }

        var name = document.querySelector('#itemDetailPage .itemName, #itemDetailPage h1, .detailPagePrimaryContainer .itemName');
        return name ? name.parentElement : null;
    }

    function renderDetailsBadge(data) {
        if (!config.enableOnItemDetails) {
            removeBadge(DETAILS_BADGE_ID);
            return;
        }

        if (!data || !data.found || data.score === null || data.score === undefined) {
            if (!config.showUnscored) {
                removeBadge(DETAILS_BADGE_ID);
                return;
            }
        }

        var container = findDetailsContainer();
        if (!container) {
            return;
        }

        removeBadge(DETAILS_BADGE_ID);
        var badge = makeBadge(DETAILS_BADGE_ID, data);

        var meta = container.querySelector('.itemMiscInfo, .mediaInfoPrimary, .itemDetailsGroup');
        if (meta && meta.parentNode) {
            meta.parentNode.insertBefore(badge, meta.nextSibling);
        } else {
            container.appendChild(badge);
        }
    }

    function removeWokeDescription() {
        var existing = document.getElementById(WOKE_DESC_ID);
        if (existing && existing.parentNode) {
            existing.parentNode.removeChild(existing);
        }
    }

    function findOverviewElement() {
        var selectors = [
            '#itemDetailPage .overview',
            '.detailPagePrimaryContent .overview',
            '.itemDetailPage .overview',
            '.itemOverview',
            '.overview'
        ];

        for (var i = 0; i < selectors.length; i++) {
            var el = document.querySelector(selectors[i]);
            if (el) {
                return el;
            }
        }

        return null;
    }

    function renderWokeDescription(data) {
        if (!config.enableWokeDescription) {
            removeWokeDescription();
            return;
        }

        var text = data && data.description;
        if (!text) {
            removeWokeDescription();
            return;
        }

        var overview = findOverviewElement();
        if (!overview || !overview.parentNode) {
            return;
        }

        // The plugin also writes the woke description into the item's overview
        // metadata, so skip the extra block when the overview already shows it.
        var overviewText = (overview.textContent || '').replace(/\s+/g, ' ').trim();
        var wanted = text.replace(/\s+/g, ' ').trim();
        if (overviewText.indexOf(wanted) !== -1) {
            removeWokeDescription();
            return;
        }

        removeWokeDescription();
        var block = document.createElement('div');
        block.id = WOKE_DESC_ID;
        block.className = 'wokejellyfinpro-woke-description';
        block.textContent = text;
        overview.parentNode.insertBefore(block, overview);
    }

    function updateDetails() {
        var wantBadge = config.enabled && config.enableOnItemDetails;
        var wantDescription = config.enabled && config.enableWokeDescription;

        if (!wantBadge) {
            removeBadge(DETAILS_BADGE_ID);
        }
        if (!wantDescription) {
            removeWokeDescription();
        }

        if (!wantBadge && !wantDescription) {
            lastDetailItemId = null;
            return;
        }

        if (!isDetailsView()) {
            lastDetailItemId = null;
            removeBadge(DETAILS_BADGE_ID);
            removeWokeDescription();
            return;
        }

        var itemId = parseItemIdFromHash();
        if (!itemId) {
            return;
        }

        var badgeReady = !wantBadge || !!document.getElementById(DETAILS_BADGE_ID);
        var descriptionReady = !wantDescription || !!document.getElementById(WOKE_DESC_ID);
        if (itemId === lastDetailItemId && badgeReady && descriptionReady) {
            return;
        }

        lastDetailItemId = itemId;
        getScore(itemId).then(function (data) {
            if (parseItemIdFromHash() !== itemId) {
                return;
            }
            if (wantBadge) {
                renderDetailsBadge(data);
            }
            if (wantDescription) {
                renderWokeDescription(data);
            }
        }).catch(function (err) {
            log('details score failed', err);
        });
    }

    function getNowPlayingItemId() {
        try {
            if (window.playbackManager && typeof window.playbackManager.getCurrentItem === 'function') {
                var item = window.playbackManager.getCurrentItem(window.playbackManager.getCurrentPlayer ? window.playbackManager.getCurrentPlayer() : null);
                if (item && item.Id) {
                    return item.Id;
                }
            }
        } catch (e) {
            log('playbackManager lookup failed', e);
        }

        var osd = document.querySelector('.videoOsdBottom, .osdControls');
        if (!osd) {
            return null;
        }

        return null;
    }

    function findOsdContainer() {
        return document.querySelector('.videoOsdBottom .buttons, .osdControls .buttons, .videoOsdBottom .osdSecondaryControls, .videoOsdBottom');
    }

    function renderOsdBadge(data) {
        if (!config.enableOnPlayer) {
            removeBadge(OSD_BADGE_ID);
            return;
        }

        if (!data || !data.found || data.score === null || data.score === undefined) {
            if (!config.showUnscored) {
                removeBadge(OSD_BADGE_ID);
                return;
            }
        }

        var container = findOsdContainer();
        if (!container) {
            return;
        }

        removeBadge(OSD_BADGE_ID);
        var badge = makeBadge(OSD_BADGE_ID, data);
        badge.classList.add('wokejellyfinpro-osd');
        container.insertBefore(badge, container.firstChild);
    }

    function updateOsd() {
        if (!config.enabled || !config.enableOnPlayer) {
            removeBadge(OSD_BADGE_ID);
            return;
        }

        var osdVisible = !!document.querySelector('.videoOsdBottom, .osdControls, .htmlVideoPlayerContainer');
        if (!osdVisible) {
            lastOsdItemId = null;
            removeBadge(OSD_BADGE_ID);
            return;
        }

        var itemId = getNowPlayingItemId();
        if (!itemId) {
            return;
        }

        if (itemId === lastOsdItemId && document.getElementById(OSD_BADGE_ID)) {
            return;
        }

        lastOsdItemId = itemId;
        getScore(itemId).then(function (data) {
            if (getNowPlayingItemId() !== itemId) {
                return;
            }
            renderOsdBadge(data);
        }).catch(function (err) {
            log('osd score failed', err);
        });
    }

    function removeCardBadges() {
        var badges = document.querySelectorAll('.' + CARD_BADGE_CLASS);
        for (var i = 0; i < badges.length; i++) {
            if (badges[i].parentNode) {
                badges[i].parentNode.removeChild(badges[i]);
            }
        }
        var cards = document.querySelectorAll('.card[data-wokejellyfinpro-card-id]');
        for (var j = 0; j < cards.length; j++) {
            cards[j].removeAttribute('data-wokejellyfinpro-card-id');
        }
    }

    function findCardImageContainer(card) {
        return card.querySelector('.cardImageContainer')
            || card.querySelector('.cardOverlayContainer')
            || card.querySelector('.cardScalable')
            || card;
    }

    function isGridCardType(card) {
        var type = card.getAttribute('data-type');
        if (!type) {
            return false;
        }
        return !!GRID_TYPES[type];
    }

    function renderCardBadge(card, data) {
        if (!config.enableOnGrid) {
            return;
        }

        var itemId = card.getAttribute('data-id');
        if (!itemId) {
            return;
        }

        var existing = card.querySelector('.' + CARD_BADGE_CLASS);
        if (existing) {
            if (existing.getAttribute('data-wokejellyfinpro-item-id') === itemId) {
                return;
            }
            if (existing.parentNode) {
                existing.parentNode.removeChild(existing);
            }
        }

        if (!data || !data.found || data.score === null || data.score === undefined) {
            if (!config.showUnscored) {
                return;
            }
        }

        var container = findCardImageContainer(card);
        if (!container) {
            return;
        }

        if (window.getComputedStyle(container).position === 'static') {
            container.style.position = 'relative';
        }

        var badge = makeCardBadge(data);
        badge.setAttribute('data-wokejellyfinpro-item-id', itemId);
        container.appendChild(badge);
        card.setAttribute('data-wokejellyfinpro-card-id', itemId);
    }

    function renderCardBadgesByItemId(itemId, data) {
        var escaped = (window.CSS && CSS.escape) ? CSS.escape(itemId) : itemId.replace(/[^a-zA-Z0-9_-]/g, '\\$&');
        var cards = document.querySelectorAll('.card[data-id="' + escaped + '"]');
        for (var i = 0; i < cards.length; i++) {
            if (isGridCardType(cards[i])) {
                renderCardBadge(cards[i], data);
            }
        }
    }

    function pumpGridQueue() {
        while (activeGridLookups < MAX_CONCURRENT_GRID_LOOKUPS && gridQueue.length > 0) {
            var job = gridQueue.shift();
            if (!job || !job.itemId) {
                continue;
            }
            if (Object.prototype.hasOwnProperty.call(scoreCache, job.itemId)) {
                renderCardBadgesByItemId(job.itemId, scoreCache[job.itemId]);
                continue;
            }

            if (pending[job.itemId]) {
                pending[job.itemId].then(function (itemId, data) {
                    renderCardBadgesByItemId(itemId, data);
                    pumpGridQueue();
                }.bind(null, job.itemId)).catch(function () {
                    pumpGridQueue();
                });
                continue;
            }

            activeGridLookups++;
            getScore(job.itemId).then(function (itemId, data) {
                activeGridLookups--;
                renderCardBadgesByItemId(itemId, data);
                pumpGridQueue();
            }.bind(null, job.itemId)).catch(function (itemId, err) {
                activeGridLookups--;
                log('grid score failed', itemId, err);
                pumpGridQueue();
            }.bind(null, job.itemId));
        }
    }

    function enqueueGridLookup(card, itemId) {
        for (var i = 0; i < gridQueue.length; i++) {
            if (gridQueue[i].itemId === itemId) {
                return;
            }
        }
        gridQueue.push({ card: card, itemId: itemId });
        pumpGridQueue();
    }

    function updateGrid() {
        if (!config.enabled || !config.enableOnGrid) {
            removeCardBadges();
            return;
        }

        var cards = document.querySelectorAll('.card[data-id]');
        for (var i = 0; i < cards.length; i++) {
            var card = cards[i];
            var itemId = card.getAttribute('data-id');
            if (!itemId) {
                continue;
            }
            if (!isGridCardType(card)) {
                continue;
            }

            var existing = card.querySelector('.' + CARD_BADGE_CLASS);
            if (existing && existing.getAttribute('data-wokejellyfinpro-item-id') === itemId) {
                continue;
            }

            if (Object.prototype.hasOwnProperty.call(scoreCache, itemId)) {
                renderCardBadge(card, scoreCache[itemId]);
                continue;
            }

            enqueueGridLookup(card, itemId);
        }
    }

    function scheduleUpdate() {
        window.clearTimeout(scheduleUpdate._timer);
        scheduleUpdate._timer = window.setTimeout(function () {
            updateDetails();
            updateOsd();
            updateGrid();
        }, 150);
    }

    function hookEvents() {
        document.addEventListener('viewshow', scheduleUpdate, true);
        window.addEventListener('hashchange', scheduleUpdate);
        window.addEventListener('popstate', scheduleUpdate);

        if (window.Events && window.playbackManager) {
            try {
                window.Events.on(window.playbackManager, 'playbackstart', scheduleUpdate);
                window.Events.on(window.playbackManager, 'playbackstop', function () {
                    lastOsdItemId = null;
                    removeBadge(OSD_BADGE_ID);
                });
            } catch (e) {
                log('playback event hook failed', e);
            }
        }

        var observer = new MutationObserver(function () {
            scheduleUpdate();
        });
        observer.observe(document.body, { childList: true, subtree: true });
    }

    function waitForBody(fn) {
        if (document.body) {
            fn();
            return;
        }
        document.addEventListener('DOMContentLoaded', fn);
    }

    function waitForApiClient(fn, attempts) {
        attempts = attempts || 0;
        var apiClient = getApiClient();
        if (apiClient && typeof apiClient.getUrl === 'function') {
            fn();
            return;
        }
        if (attempts > 50) {
            log('ApiClient not available, giving up');
            return;
        }
        window.setTimeout(function () { waitForApiClient(fn, attempts + 1); }, 300);
    }

    waitForBody(function () {
        ensureStyle();
        applyBadgeFontSizes();
        waitForApiClient(function () {
            loadConfig().then(function () {
                hookEvents();
                scheduleUpdate();
                window.setInterval(scheduleUpdate, 3000);
            });
        });
    });
})();
