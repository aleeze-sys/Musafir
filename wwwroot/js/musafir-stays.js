(function () {
    'use strict';
    var root = document.getElementById('stays-screen');
    if (!root || !window.L) return;

    var citySelect = document.getElementById('stays-city');
    var status = document.getElementById('stays-status');
    var list = document.getElementById('stays-list');
    var map = L.map('stays-map', { scrollWheelZoom: false }).setView([30.3753, 69.3451], 5);
    L.tileLayer('https://{s}.tile.openstreetmap.org/{z}/{x}/{y}.png', {
        maxZoom: 19,
        attribution: '&copy; OpenStreetMap contributors'
    }).addTo(map);
    var markers = L.featureGroup().addTo(map);
    var stays = [];
    var activeType = 'all';
    var cityCenter = [30.3753, 69.3451];
    var cityName = '';
    var fallbackImage = '/images/place-fallback.svg';
    // The city picked anywhere (home, Plan, Hotels, Explore, Weather) is remembered here and shared between pages.
    var CITY_KEY = 'musafir:city';
    function savedCity() { try { return localStorage.getItem(CITY_KEY) || ''; } catch (_) { return ''; } }
    function saveCity(name) { try { if (name) localStorage.setItem(CITY_KEY, String(name).split(' \u00b7 ')[0].trim()); } catch (_) { /* optional */ } }
    function urlCity() { return new URLSearchParams(location.search).get('city') || ''; }

    function esc(value) {
        return String(value == null ? '' : value).replace(/[&<>"']/g, function (ch) {
            return ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' })[ch];
        });
    }

    function focusStay(stay) {
        if (!stay || !stay.marker) return;
        map.setView(stay.marker.getLatLng(), 15, { animate: true });
        stay.marker.openPopup();
    }

    function render() {
        markers.clearLayers();
        var visible = stays.filter(function (stay) { return activeType === 'all' || stay.type === activeType; });
        visible.forEach(function (stay) { stay.marker = null; });
        list.innerHTML = visible.length ? visible.map(function (stay, index) {
            var stars = stay.stars ? ' · ' + '★'.repeat(Math.min(5, Number(stay.stars))) : '';
            var details = [stay.address, stay.phone].filter(Boolean).join(' · ');
            var website = stay.website && /^https?:\/\//i.test(stay.website) ? '<a href="' + esc(stay.website) + '" target="_blank" rel="noopener noreferrer">Property website ↗</a>' : '';
            var hasCoordinates = stay.latitude != null && stay.longitude != null && Number.isFinite(Number(stay.latitude)) && Number.isFinite(Number(stay.longitude));
            return '<div class="col-md-6"><article class="ms-card ms-interactive h-100" data-stay-index="' + index + '" tabindex="' + (hasCoordinates ? '0' : '-1') + '" aria-label="' + esc(stay.name) + (hasCoordinates ? ', show on map' : '') + '">' +
                '<img class="ms-photo" src="' + fallbackImage + '" data-place="' + esc(stay.name + ' ' + (stay.city || cityName)) + '" referrerpolicy="no-referrer" alt="' + esc(stay.name) + '" loading="lazy">' +
                '<div class="ms-card-body"><div class="ms-eyebrow">' + esc(String(stay.type || 'hotel').replace(/_/g, ' ')) + '</div>' +
                '<h2 class="h6 mt-1 mb-1">' + esc(stay.name) + '</h2><div class="small text-warning mb-2">' + esc(stars) + '</div>' +
                '<p class="small ms-muted">' + esc(details || 'Location details not provided in OpenStreetMap') + '</p>' +
                '<div class="d-flex flex-wrap gap-2 align-items-center">' + website + (hasCoordinates ? '<span class="small text-mz-primary"><i class="bi bi-geo-alt me-1"></i>View on map</span>' : '') + '</div></div></article></div>';
        }).join('') : '<div class="col-12"><div class="ms-card p-4 ms-muted">No mapped stays were found for this city and category. OpenStreetMap coverage varies by location.</div></div>';
        if (window.MusafirImages) window.MusafirImages.hydrate(list);

        visible.forEach(function (stay) {
            stay.marker = null;
            if (stay.latitude == null || stay.longitude == null || !Number.isFinite(Number(stay.latitude)) || !Number.isFinite(Number(stay.longitude))) return;
            var marker = L.marker([Number(stay.latitude), Number(stay.longitude)]).bindPopup('<strong>' + esc(stay.name) + '</strong><br>' + esc(stay.type));
            marker.addTo(markers);
            stay.marker = marker;
        });
        if (markers.getLayers().length) map.fitBounds(markers.getBounds().pad(0.12), { maxZoom: 14 });
        else map.setView(cityCenter, 12, { animate: true });
        window.setTimeout(function () { map.invalidateSize(); }, 80);
    }

    function load(cityId) {
        if (!cityId) return;
        status.textContent = 'Searching OpenStreetMap for hotels, guest houses and resorts…';
        list.innerHTML = '';
        markers.clearLayers();
        fetch(root.dataset.hotelsUrl + '?cityId=' + encodeURIComponent(cityId), { headers: { Accept: 'application/json' } })
            .then(function (response) { if (!response.ok) throw new Error('Stay listings are temporarily unavailable.'); return response.json(); })
            .then(function (data) {
                cityCenter = [Number(data.latitude), Number(data.longitude)];
                cityName = data.city || '';
                map.setView(cityCenter, 12, { animate: true });
                stays = (data.stays || []).map(function (stay) {
                    stay.type = String(stay.type || stay.category || 'hotel').toLowerCase().replace(/-/g, '_');
                    stay.imageUrl = stay.imageUrl || fallbackImage;
                    stay.marker = null;
                    return stay;
                });
                status.textContent = stays.length + ' mapped stays found around ' + data.city + '. Listings are not live availability or price quotes.';
                render();
            })
            .catch(function (error) {
                stays = [];
                render();
                status.textContent = error.message || 'Could not load stays.';
            });
    }

    fetch(root.dataset.citiesUrl, { headers: { Accept: 'application/json' } })
        .then(function (response) { if (!response.ok) throw new Error('Cities unavailable'); return response.json(); })
        .then(function (cities) {
            citySelect.innerHTML = '<option value="">Select a city</option>' + cities.map(function (city) {
                return '<option value="' + Number(city.id) + '">' + esc(city.name) + ' · ' + esc(city.province) + '</option>';
            }).join('');
            citySelect.addEventListener('change', function () { saveCity(citySelect.options[citySelect.selectedIndex].text); load(citySelect.value); });
            var wanted = (urlCity() || savedCity() || 'skardu').toLowerCase();
            var preferred = cities.find(function (city) { return city.name.toLowerCase() === wanted; }) || cities[0];
            if (preferred) { citySelect.value = String(preferred.id); saveCity(preferred.name); load(preferred.id); }
        })
        .catch(function () {
            citySelect.innerHTML = '<option value="">Cities unavailable</option>';
            status.textContent = 'Could not load cities from SQL Server.';
        });

    document.getElementById('stay-filters').addEventListener('click', function (event) {
        var button = event.target.closest('[data-stay-type]');
        if (!button) return;
        activeType = button.dataset.stayType;
        this.querySelectorAll('[data-stay-type]').forEach(function (item) {
            var active = item === button;
            item.classList.toggle('active', active);
            item.setAttribute('aria-pressed', active ? 'true' : 'false');
        });
        render();
    });

    list.addEventListener('click', function (event) {
        if (event.target.closest('a')) return;
        var card = event.target.closest('[data-stay-index]');
        if (!card) return;
        var visible = stays.filter(function (stay) { return activeType === 'all' || stay.type === activeType; });
        focusStay(visible[Number(card.dataset.stayIndex)]);
    });
    list.addEventListener('keydown', function (event) {
        if (event.key !== 'Enter' && event.key !== ' ') return;
        var card = event.target.closest('[data-stay-index]');
        if (!card) return;
        event.preventDefault();
        var visible = stays.filter(function (stay) { return activeType === 'all' || stay.type === activeType; });
        focusStay(visible[Number(card.dataset.stayIndex)]);
    });
})();
