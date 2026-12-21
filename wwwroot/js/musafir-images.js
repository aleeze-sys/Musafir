// Hydrates destination and landmark images from the cached Wikipedia/Wikimedia Commons search endpoint.
(function (w) {
    'use strict';
    var KEY = 'musafir-image:v6:';
    var FALLBACK = '/images/place-fallback.svg';

    function escapeKey(value) { return String(value || '').trim().toLocaleLowerCase(); }
    function fallback(img) {
        img.onerror = null;
        img.src = FALLBACK;
        img.dataset.imageState = 'fallback';
    }
    function apply(img, result) {
        if (!result || !result.url || result.fallback) { fallback(img); return; }
        img.onerror = function () { fallback(img); };
        img.onload = function () { img.dataset.imageState = 'loaded'; };
        // No Referer header, so Wikimedia's hotlink protection does not block localhost.
        img.referrerPolicy = 'no-referrer';
        img.src = result.url;
        if (result.source) {
            img.dataset.source = result.source;
            img.title = 'Photo source: ' + result.source;
        }
    }
    function hydrate(scope) {
        (scope || document).querySelectorAll('img[data-place]').forEach(function (img) {
            if (img.dataset.imageState === 'loading' || img.dataset.imageState === 'loaded' || img.dataset.imageState === 'fallback') return;
            var name = (img.dataset.place || '').trim();
            if (!name) { fallback(img); return; }
            img.dataset.imageState = 'loading';
            img.onerror = function () { fallback(img); };
            var cacheKey = KEY + escapeKey(name);
            var cached = null;
            try { cached = JSON.parse(sessionStorage.getItem(cacheKey) || 'null'); } catch (_) { cached = null; }
            if (cached) { apply(img, cached); return; }
            fetch('/Explore/PlaceImage?name=' + encodeURIComponent(name), {
                credentials: 'same-origin',
                headers: { Accept: 'application/json' }
            }).then(function (response) {
                if (!response.ok) throw new Error('Wikipedia image lookup failed');
                return response.json();
            }).then(function (result) {
                if (result && result.url && !result.fallback) try { sessionStorage.setItem(cacheKey, JSON.stringify(result)); } catch (_) { /* Optional browser cache. */ }
                apply(img, result);
            }).catch(function () { fallback(img); });
        });
    }
    w.MusafirImages = { hydrate: hydrate };
    if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', function () { hydrate(document); });
    else hydrate(document);
})(window);
