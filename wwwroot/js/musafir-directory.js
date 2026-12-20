(function () {
    'use strict';
    var search = document.getElementById('dest-search');
    var filters = document.getElementById('dest-filters');
    if (search && filters) {
        var items = Array.prototype.slice.call(document.querySelectorAll('.mz-dest'));
        var empty = document.getElementById('dest-empty');
        var region = 'all';
        function apply() {
            var q = search.value.trim().toLowerCase(), shown = 0;
            items.forEach(function (el) {
                var ok = (region === 'all' || el.dataset.region === region) && (!q || el.dataset.name.indexOf(q) > -1);
                el.classList.toggle('d-none', !ok); if (ok) shown++;
            });
            if (empty) empty.classList.toggle('d-none', shown !== 0);
        }
        search.addEventListener('input', apply);
        filters.addEventListener('click', function (e) {
            var b = e.target.closest('.mz-pill'); if (!b) return;
            filters.querySelectorAll('.mz-pill').forEach(function (p) { p.classList.remove('active'); });
            b.classList.add('active'); region = b.dataset.region; apply();
        });
    }

    var root = document.getElementById('city-places');
    if (!root) return;
    var city = document.getElementById('places-city');
    var status = document.getElementById('places-status');
    var places = document.getElementById('places-results');
    var weather = document.getElementById('destination-weather');
    var nearby = document.getElementById('nearby-results');
    function esc(value) { return $('<div>').text(value == null ? '' : String(value)).html(); }
    function card(title, subtitle, detail) {
        return '<div class="col-md-6 col-lg-4"><article class="mz-card p-3 h-100"><h3 class="h6">' + esc(title) + '</h3><div class="mz-label">' + esc(subtitle) + '</div><p class="small text-mz-muted mt-2 mb-0">' + esc(detail || '') + '</p></article></div>';
    }
    $.get(root.dataset.citiesUrl).done(function (cities) {
        city.innerHTML = '<option value="">Choose a city</option>' + cities.map(c => '<option value="' + c.id + '">' + esc(c.name) + ' · ' + esc(c.province) + '</option>').join('');
    }).fail(function () { city.innerHTML = '<option value="">Cities unavailable</option>'; status.textContent = 'Could not load cities.'; });

    city.addEventListener('change', function () {
        var id = this.value; if (places) places.innerHTML = ''; if (weather) weather.innerHTML = ''; if (nearby) nearby.innerHTML = '';
        if (!id) { status.textContent = 'Choose a city to load its live data.'; return; }
        status.textContent = 'Loading destination information...';
        if (places) $.get(root.dataset.placesUrl, { cityId: id }).done(function (data) {
            var entries = (data.attractions || []).concat(data.services || []);
            places.innerHTML = entries.length ? entries.map(x => card(x.name, x.category + ' · ' + x.kind, x.description)).join('') : '<p class="text-mz-muted">No locally stored places for this city.</p>';
            status.textContent = 'Local directory: ' + entries.length + ' entries for ' + data.city.name + '.';
        }).fail(function () { status.textContent = 'Local directory data is unavailable.'; });
        if (weather) $.get('/Explore/Weather', { cityId: id }).done(function (w) {
            var today = w.dates && w.dates.length ? w.dates[0] : '';
            weather.innerHTML = '<div class="col-12"><article class="mz-card p-3"><div class="d-flex flex-wrap justify-content-between gap-3"><div><span class="mz-label">CURRENT WEATHER · ' + esc(w.city) + '</span><h3 class="h3 mb-1">' + Number(w.temperatureC).toFixed(1) + '°C · ' + esc(w.condition) + '</h3><p class="small text-mz-muted mb-0">Feels like ' + Number(w.feelsLikeC).toFixed(1) + '°C · Humidity ' + w.humidityPercent + '% · Wind ' + Number(w.windKmh).toFixed(1) + ' km/h</p></div><div class="text-md-end"><span class="mz-label">RAIN NOW</span><div class="h4 mb-0">' + Number(w.precipitationMm).toFixed(1) + ' mm</div></div></div><div class="row g-2 mt-2">' + w.dates.map((d, i) => '<div class="col"><div class="mz-summary p-2"><small>' + esc(d) + '</small><div><strong>' + Number(w.maxTemps[i]).toFixed(0) + '° / ' + Number(w.minTemps[i]).toFixed(0) + '°</strong></div><small>Rain chance ' + w.rainChance[i] + '%</small></div></div>').join('') + '</div><p class="small text-mz-muted mt-2 mb-0">Weather data by <a href="https://open-meteo.com/" target="_blank" rel="noopener">Open-Meteo</a>. Forecasts are model estimates, not road-safety advisories.</p></article></div>';
        }).fail(function () { weather.innerHTML = '<div class="col-12"><p class="small text-mz-muted">Weather service temporarily unavailable.</p></div>'; });
        if (nearby) $.get('/Explore/Nearby', { cityId: id }).done(function (data) {
            nearby.innerHTML = data.places.length ? data.places.map(p => {
                var map = p.latitude != null && p.longitude != null ? ' · <a target="_blank" rel="noopener" href="https://www.openstreetmap.org/?mlat=' + p.latitude + '&mlon=' + p.longitude + '#map=16/' + p.latitude + '/' + p.longitude + '">Map</a>' : '';
                return '<div class="col-md-6 col-lg-4"><article class="mz-card p-3 h-100"><h3 class="h6">' + esc(p.name) + '</h3><span class="mz-label">' + esc(p.category) + '</span><p class="small text-mz-muted mb-0 mt-2">OpenStreetMap' + map + '</p></article></div>';
            }).join('') : '<div class="col-12"><p class="small text-mz-muted">No mapped places found, or the public map service is busy. Try again later.</p></div>';
        }).fail(function () { nearby.innerHTML = '<div class="col-12"><p class="small text-mz-muted">Nearby map data is temporarily unavailable.</p></div>'; });
    });
})();
