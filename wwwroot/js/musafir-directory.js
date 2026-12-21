(function () {
    'use strict';
    var search = document.getElementById('dest-search');
    var filters = document.getElementById('dest-filters');
    if (search && filters) {
        var items = Array.prototype.slice.call(document.querySelectorAll('.mz-dest'));
        var empty = document.getElementById('dest-empty');
        var region = 'all';
        function apply() {
            var query = search.value.trim().toLowerCase();
            var shown = 0;
            items.forEach(function (element) {
                var matches = (region === 'all' || element.dataset.region === region) && (!query || (element.dataset.name || '').indexOf(query) > -1);
                element.classList.toggle('d-none', !matches);
                if (matches) shown++;
            });
            if (empty) empty.classList.toggle('d-none', shown !== 0);
        }
        search.addEventListener('input', apply);
        filters.addEventListener('click', function (event) {
            var button = event.target.closest('.mz-pill');
            if (!button) return;
            filters.querySelectorAll('.mz-pill').forEach(function (pill) { pill.classList.remove('active'); });
            button.classList.add('active');
            region = button.dataset.region || 'all';
            apply();
        });
    }

    var root = document.getElementById('city-places');
    if (!root) return;
    // The city picked anywhere (home, Plan, Hotels, Explore, Weather) is remembered here and shared between pages.
    var CITY_KEY = 'musafir:city';
    function savedCity() { try { return localStorage.getItem(CITY_KEY) || ''; } catch (_) { return ''; } }
    function saveCity(name) { try { if (name) localStorage.setItem(CITY_KEY, String(name).split(' \u00b7 ')[0].trim()); } catch (_) { /* optional */ } }
    function urlCity() { return new URLSearchParams(location.search).get('city') || ''; }
    var city = document.getElementById('places-city');
    var status = document.getElementById('places-status');
    var places = document.getElementById('places-results');
    var weather = document.getElementById('destination-weather');
    var nearby = document.getElementById('nearby-results');
    var mapElement = document.getElementById('directory-map');
    var directoryMap = null;
    var directoryMarkers = window.L && mapElement ? L.map(mapElement).setView([30.3753, 69.3451], 5) : null;
    if (directoryMarkers) { L.tileLayer('https://{s}.tile.openstreetmap.org/{z}/{x}/{y}.png', { maxZoom: 19, attribution: '&copy; OpenStreetMap contributors' }).addTo(directoryMarkers); directoryMap = L.featureGroup().addTo(directoryMarkers); }
    function esc(value) {
        return String(value == null ? '' : value).replace(/[&<>"']/g, function (ch) {
            return ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' })[ch];
        });
    }
    function placeCard(item, cityName) {
        var mapLink = item.latitude != null && item.longitude != null
            ? '<a href="https://www.openstreetmap.org/?mlat=' + Number(item.latitude) + '&mlon=' + Number(item.longitude) + '#map=16/' + Number(item.latitude) + '/' + Number(item.longitude) + '" target="_blank" rel="noopener noreferrer">View map</a>' : '';
        return '<div class="col-md-6 col-lg-4"><article class="ms-card h-100"><img class="ms-photo" src="/images/place-fallback.svg" data-place="' + esc(item.name + ' ' + cityName) + '" referrerpolicy="no-referrer" alt="' + esc(item.name) + '" loading="lazy"><div class="ms-card-body"><div class="ms-eyebrow">' + esc(item.category) + '</div><h3 class="h6 mt-1">' + esc(item.name) + '</h3><p class="small ms-muted">' + esc(item.description || item.source || 'Place in ' + cityName) + '</p>' + mapLink + '</div></article></div>';
    }

    fetch(root.dataset.citiesUrl).then(function (response) { if (!response.ok) throw new Error(); return response.json(); })
        .then(function (cities) {
            city.innerHTML = '<option value="">Choose a city</option>' + cities.map(function (item) { return '<option value="' + Number(item.id) + '">' + esc(item.name) + ' · ' + esc(item.province) + '</option>'; }).join('');
            var wantedCity = (urlCity() || savedCity()).toLowerCase();
            var match = wantedCity && cities.find(function (item) { return item.name.toLowerCase() === wantedCity; });
            if (match) { city.value = String(match.id); city.dispatchEvent(new Event('change')); }
        })
        .catch(function () { city.innerHTML = '<option value="">Cities unavailable</option>'; status.textContent = 'Could not load cities from SQL Server.'; });

    city.addEventListener('change', function () {
        var id = this.value;
        if (id) saveCity(this.options[this.selectedIndex].text);
        [places, weather, nearby].forEach(function (element) { if (element) element.innerHTML = ''; });
        if (!id) { status.textContent = 'Choose a city to load its live data.'; return; }
        status.textContent = 'Loading destination information…';
        fetch(root.dataset.nearbyUrl + '?cityId=' + encodeURIComponent(id)).then(function (response) { if (!response.ok) throw new Error(); return response.json(); })
            .then(function (data) {
                var entries = data.places || [];
                if (directoryMap) { directoryMap.clearLayers(); directoryMarkers.setView([Number(data.latitude), Number(data.longitude)], 12, { animate: true }); entries.forEach(function (item) { if (item.latitude == null || item.longitude == null) return; var marker = L.marker([Number(item.latitude), Number(item.longitude)]).bindPopup('<strong>' + esc(item.name) + '</strong><br>' + esc(item.category)); marker.addTo(directoryMap); }); if (directoryMap.getLayers().length) directoryMarkers.fitBounds(directoryMap.getBounds().pad(0.12), { maxZoom: 14 }); window.setTimeout(function () { directoryMarkers.invalidateSize(); }, 80); }
                if (nearby) nearby.innerHTML = entries.length ? entries.map(function (item) { return placeCard(item, data.city); }).join('') : '<div class="col-12"><p class="ms-muted">No nearby mapped places were found.</p></div>';
                if (places) places.innerHTML = entries.filter(function (item) { return item.kind === 'attraction'; }).map(function (item) { return placeCard(item, data.city); }).join('');
                [nearby, places].forEach(function (container) { if (container && window.MusafirImages) window.MusafirImages.hydrate(container); });
                status.textContent = entries.length + ' nearby places found around ' + data.city + '.';
            })
            .catch(function () { status.textContent = 'Nearby place data is temporarily unavailable.'; });
        fetch('/Explore/Weather?cityId=' + encodeURIComponent(id)).then(function (response) { if (!response.ok) throw new Error(); return response.json(); })
            .then(function (result) {
                if (!weather) return;
                weather.innerHTML = '<div class="col-12"><article class="ms-card p-3"><div class="ms-eyebrow">Current weather · ' + esc(result.city) + '</div><div class="h3 mt-2">' + Number(result.temperatureC).toFixed(1) + '°C · ' + esc(result.condition) + '</div><p class="small ms-muted mb-0">Feels like ' + Number(result.feelsLikeC).toFixed(1) + '°C · Humidity ' + result.humidityPercent + '% · Wind ' + Number(result.windKmh).toFixed(1) + ' km/h</p></article></div>';
            })
            .catch(function () { if (weather) weather.innerHTML = '<div class="col-12"><p class="small ms-muted">Weather service temporarily unavailable.</p></div>'; });
    });
})();
