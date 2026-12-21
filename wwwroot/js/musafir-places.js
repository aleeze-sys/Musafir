(function () {
    'use strict';
    var root = document.getElementById('attractions-screen');
    if (!root || !window.L) return;

    var citySelect = document.getElementById('attractions-city');
    var status = document.getElementById('attractions-status');
    var list = document.getElementById('attractions-list');
    var map = L.map('attractions-map', { scrollWheelZoom: false }).setView([30.3753, 69.3451], 5);
    L.tileLayer('https://{s}.tile.openstreetmap.org/{z}/{x}/{y}.png', {
        maxZoom: 19,
        attribution: '&copy; OpenStreetMap contributors'
    }).addTo(map);
    var markers = L.featureGroup().addTo(map);
    var entries = [];
    var activeFilter = 'all';
    var cityCenter = [30.3753, 69.3451];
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

    function categoryKind(category) {
        return ['restaurant', 'cafe', 'hospital', 'bus_station', 'marketplace'].indexOf(String(category || '').toLowerCase()) >= 0 ? 'service' : 'attraction';
    }

    function focusPlace(item) {
        if (!item || !item.marker) return;
        map.setView(item.marker.getLatLng(), 15, { animate: true });
        item.marker.openPopup();
    }

    function render() {
        markers.clearLayers();
        var visible = entries.filter(function (item) { return activeFilter === 'all' || item.kind === activeFilter; });
        list.innerHTML = visible.length ? visible.map(function (item, index) {
            var hasCoordinates = item.latitude != null && item.longitude != null && Number.isFinite(Number(item.latitude)) && Number.isFinite(Number(item.longitude));
            return '<div class="col-12"><article class="ms-card ms-interactive h-100" data-place-index="' + index + '" tabindex="' + (hasCoordinates ? '0' : '-1') + '" aria-label="' + esc(item.name) + (hasCoordinates ? ', show on map' : '') + '">' +
                '<div class="row g-0"><div class="col-4"><img class="ms-photo h-100" style="min-height:132px" src="' + fallbackImage + '" data-place="' + esc(item.name + ' ' + (item.city || '')) + '" referrerpolicy="no-referrer" alt="' + esc(item.name) + '" loading="lazy"></div>' +
                '<div class="col-8"><div class="ms-card-body"><div class="ms-eyebrow">' + esc(item.category) + '</div><h2 class="h6 mt-1 mb-2">' + esc(item.name) + '</h2>' +
                '<p class="small ms-muted mb-2">' + esc(item.description || item.source || 'Mapped place in ' + (item.city || 'Pakistan')) + '</p>' +
                (hasCoordinates ? '<span class="small text-mz-primary"><i class="bi bi-geo-alt me-1"></i>View location on map</span>' : '<span class="small ms-muted">Listed in the Musafir city directory</span>') +
                '</div></div></div></article></div>';
        }).join('') : '<div class="col-12"><div class="ms-card p-4 ms-muted">No matching places were found for this city and category.</div></div>';
        if (window.MusafirImages) window.MusafirImages.hydrate(list);

        visible.forEach(function (item) {
            item.marker = null;
            if (item.latitude == null || item.longitude == null || !Number.isFinite(Number(item.latitude)) || !Number.isFinite(Number(item.longitude))) return;
            var popup = '<div class=\"mz-map-popup\"><strong>' + esc(item.name) + '</strong><br><span>' + esc(item.category) + '</span></div>';
            var marker = L.marker([Number(item.latitude), Number(item.longitude)]).bindPopup(popup);
            marker.addTo(markers);
            item.marker = marker;
        });
        if (markers.getLayers().length) map.fitBounds(markers.getBounds().pad(0.12), { maxZoom: 13 });
        else map.setView(cityCenter, 12);
        window.setTimeout(function () { map.invalidateSize(); }, 80);
    }

    function loadCity(cityId) {
        if (!cityId) return;
        status.textContent = 'Loading attractions and nearby places…';
        list.innerHTML = '';
        markers.clearLayers();
        fetch(root.dataset.nearbyUrl + '?cityId=' + encodeURIComponent(cityId), { headers: { Accept: 'application/json' } })
            .then(function (response) { if (!response.ok) throw new Error('Nearby place data is temporarily unavailable.'); return response.json(); })
            .then(function (data) {
                cityCenter = [Number(data.latitude), Number(data.longitude)];
                if (Number.isFinite(cityCenter[0]) && Number.isFinite(cityCenter[1])) map.setView(cityCenter, 12, { animate: true });
                entries = (data.places || []).map(function (place) {
                    return {
                        name: place.name,
                        category: place.category,
                        kind: place.kind || categoryKind(place.category),
                        latitude: place.latitude,
                        longitude: place.longitude,
                        imageUrl: place.imageUrl || fallbackImage,
                        description: place.description,
                        source: place.source,
                        city: data.city
                    };
                });
                status.textContent = entries.length + ' places found around ' + data.city + '. Photos are sourced from Wikipedia when available; map coordinates are from OpenStreetMap.';
                render();
            })
            .catch(function (error) {
                entries = [];
                render();
                status.textContent = error.message || 'Could not load places. Please try again.';
            });
    }

    fetch(root.dataset.citiesUrl, { headers: { Accept: 'application/json' } })
        .then(function (response) { if (!response.ok) throw new Error('Cities unavailable'); return response.json(); })
        .then(function (cities) {
            citySelect.innerHTML = '<option value="">Select a city</option>' + cities.map(function (city) {
                return '<option value="' + Number(city.id) + '">' + esc(city.name) + ' · ' + esc(city.province) + '</option>';
            }).join('');
            citySelect.addEventListener('change', function () { saveCity(citySelect.options[citySelect.selectedIndex].text); loadCity(citySelect.value); });
            var wanted = (urlCity() || savedCity() || 'skardu').toLowerCase();
            var preferred = cities.find(function (city) { return city.name.toLowerCase() === wanted; }) || cities.find(function (city) { return city.name.toLowerCase() === 'skardu'; }) || cities[0];
            if (preferred) { citySelect.value = String(preferred.id); saveCity(preferred.name); loadCity(preferred.id); }
        })
        .catch(function () {
            citySelect.innerHTML = '<option value="">Cities unavailable</option>';
            status.textContent = 'Could not load Pakistani cities from SQL Server.';
        });

    root.addEventListener('click', function (event) {
        var filter = event.target.closest('[data-attraction-filter]');
        if (filter) {
            activeFilter = filter.dataset.attractionFilter;
            root.querySelectorAll('[data-attraction-filter]').forEach(function (button) {
                var active = button === filter;
                button.classList.toggle('active', active);
                button.setAttribute('aria-pressed', active ? 'true' : 'false');
            });
            render();
            return;
        }
        var card = event.target.closest('[data-place-index]');
        if (card) {
            var visible = entries.filter(function (item) { return activeFilter === 'all' || item.kind === activeFilter; });
            focusPlace(visible[Number(card.dataset.placeIndex)]);
        }
    });
    root.addEventListener('keydown', function (event) {
        if (event.key !== 'Enter' && event.key !== ' ') return;
        var card = event.target.closest('[data-place-index]');
        if (!card) return;
        event.preventDefault();
        var visible = entries.filter(function (item) { return activeFilter === 'all' || item.kind === activeFilter; });
        focusPlace(visible[Number(card.dataset.placeIndex)]);
    });
})();
