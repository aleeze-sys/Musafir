// Fills <img data-place="Skardu"> with a real photo from Wikipedia (via /Explore/PlaceImage, cached server-side).
(function (w) {
    'use strict';
    var KEY = 'mz-img:';
    function apply(img, url, source) {
        img.onload = function () { img.style.opacity = 1; };
        img.onerror = function () { img.removeAttribute('src'); };
        img.src = url;
        if (source) { img.dataset.source = source; img.title = 'Photo: Wikipedia / Wikimedia Commons'; }
    }
    function hydrate(root) {
        (root || document).querySelectorAll('img[data-place]').forEach(function (img) {
            if (img.dataset.loaded) return; img.dataset.loaded = '1';
            img.style.background = 'linear-gradient(135deg,#e3e5ff,#f0f1ff)';
            img.style.opacity = 0; img.style.transition = 'opacity .4s';
            var name = img.dataset.place, cached = null;
            try { cached = JSON.parse(sessionStorage.getItem(KEY + name) || 'null'); } catch (e) { }
            if (cached) { apply(img, cached.url, cached.source); return; }
            fetch('/Explore/PlaceImage?name=' + encodeURIComponent(name), { credentials: 'same-origin' })
                .then(function (r) { return r.ok ? r.json() : null; })
                .then(function (d) {
                    if (!d || !d.url) { img.style.opacity = 1; return; }
                    try { sessionStorage.setItem(KEY + name, JSON.stringify(d)); } catch (e) { }
                    apply(img, d.url, d.source);
                })
                .catch(function () { img.style.opacity = 1; });
        });
    }
    w.MusafirImages = { hydrate: hydrate };
    document.addEventListener('DOMContentLoaded', function () { hydrate(document); });
})(window);
