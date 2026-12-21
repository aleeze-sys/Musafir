(function () {
    'use strict';
    var root = document.getElementById('weather-screen');
    if (!root) return;
    var citySelect = document.getElementById('weather-city');
    var shortcuts = document.getElementById('weather-city-shortcuts');
    var status = document.getElementById('weather-status');
    var content = document.getElementById('weather-content');
    var selectedCityId = null;
    // The city picked anywhere (home, Plan, Hotels, Explore, Weather) is remembered here and shared between pages.
    var CITY_KEY = 'musafir:city';
    function savedCity() { try { return localStorage.getItem(CITY_KEY) || ''; } catch (_) { return ''; } }
    function saveCity(name) { try { if (name) localStorage.setItem(CITY_KEY, String(name).split(' \u00b7 ')[0].trim()); } catch (_) { /* optional */ } }
    function urlCity() { return new URLSearchParams(location.search).get('city') || ''; }
    var cityByName = new Map();
    var cityMarkers = new Map();
    var weatherMap = window.L ? L.map('weather-map').setView([30.3753, 69.3451], 5) : null;
    if (weatherMap) L.tileLayer('https://{s}.tile.openstreetmap.org/{z}/{x}/{y}.png', { maxZoom: 18, attribution: '&copy; OpenStreetMap contributors' }).addTo(weatherMap);
    var fallbackCities = ['Lahore', 'Islamabad', 'Karachi', 'Skardu'];
    var esc = function (value) {
        return String(value == null ? '' : value).replace(/[&<>"']/g, function (ch) {
            return ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' })[ch];
        });
    };
    var formatDay = function (value) { return new Date(value + 'T12:00:00').toLocaleDateString(undefined, { weekday: 'short', day: 'numeric', month: 'short' }); };
    var formatHour = function (value) { return new Date(value).toLocaleTimeString(undefined, { hour: 'numeric' }); };

    function chooseCity(city) {
        if (!city) return;
        selectedCityId = Number(city.id);
        saveCity(city.name);
        citySelect.value = String(city.id);
        var marker = cityMarkers.get(Number(city.id));
        if (marker && weatherMap) { weatherMap.setView(marker.getLatLng(), 9); marker.openPopup(); }
        shortcuts.querySelectorAll('button').forEach(function (button) {
            button.classList.toggle('active', Number(button.dataset.cityId) === selectedCityId);
            button.setAttribute('aria-pressed', Number(button.dataset.cityId) === selectedCityId ? 'true' : 'false');
        });
        loadWeather(selectedCityId);
    }

    function renderWeather(data) {
        document.getElementById('weather-city-name').textContent = data.city + ', Pakistan';
        document.getElementById('weather-current-temp').textContent = Math.round(data.temperatureC) + '°';
        document.getElementById('weather-condition').textContent = data.condition;
        document.getElementById('weather-feels-like').textContent = Number(data.feelsLikeC).toFixed(1);
        document.getElementById('weather-humidity').textContent = data.humidityPercent + '%';
        document.getElementById('weather-wind').textContent = Number(data.windKmh).toFixed(0) + ' km/h';
        document.getElementById('weather-rain').textContent = Number(data.precipitationMm).toFixed(1) + ' mm';
        var hourly = (data.hours || []).slice(0, 24);
        document.getElementById('weather-hourly').innerHTML = hourly.map(function (item) {
            return '<article class="ms-card p-3 text-center flex-shrink-0" style="min-width:112px"><div class="small ms-muted">' + esc(formatHour(item.time)) + '</div><div class="h4 my-2 tabular-nums">' + Math.round(item.temperatureC) + '°</div><div class="small">' + esc(item.condition) + '</div><div class="small ms-muted mt-2">Rain ' + item.rainChance + '%</div></article>';
        }).join('');
        document.getElementById('weather-daily').innerHTML = (data.dates || []).map(function (date, index) {
            return '<div class="col-6 col-md-4 col-lg"><article class="ms-card p-3 h-100"><div class="fw-semibold">' + esc(formatDay(date)) + '</div><div class="h4 my-3 tabular-nums">' + Math.round(data.maxTemps[index]) + '° <span class="fs-6 fw-normal ms-muted">/ ' + Math.round(data.minTemps[index]) + '°</span></div><div class="small ms-muted">Rain chance</div><div class="fw-semibold tabular-nums">' + data.rainChance[index] + '%</div></article></div>';
        }).join('');
        content.classList.remove('d-none');
        status.textContent = 'Forecast updated using the selected city coordinates.';
    }

    function loadWeather(cityId) {
        if (!cityId) return;
        content.classList.add('d-none');
        status.textContent = 'Loading current conditions and forecast…';
        fetch(root.dataset.weatherUrl + '?cityId=' + encodeURIComponent(cityId), { headers: { 'Accept': 'application/json' } })
            .then(function (response) {
                if (!response.ok) throw new Error('Weather service is temporarily unavailable.');
                return response.json();
            })
            .then(renderWeather)
            .catch(function (error) { status.textContent = error.message || 'Could not load the weather forecast.'; });
    }

    fetch(root.dataset.citiesUrl, { headers: { 'Accept': 'application/json' } })
        .then(function (response) { if (!response.ok) throw new Error('Could not load cities.'); return response.json(); })
        .then(function (cities) {
            citySelect.innerHTML = '<option value="">Select a city</option>' + cities.map(function (city) {
                cityByName.set(city.name.toLowerCase(), city);
                return '<option value="' + Number(city.id) + '">' + esc(city.name) + ' · ' + esc(city.province) + '</option>';
            }).join('');
            shortcuts.innerHTML = fallbackCities.map(function (name) {
                var city = cityByName.get(name.toLowerCase());
                return city ? '<button type="button" class="ms-chip" data-city-id="' + Number(city.id) + '" aria-pressed="false">' + esc(city.name) + '</button>' : '';
            }).join('');
            if (weatherMap) {
                cities.forEach(function (city) {
                    if (city.latitude == null || city.longitude == null) return;
                    var marker = L.marker([city.latitude, city.longitude]).addTo(weatherMap).bindPopup('<strong>' + esc(city.name) + '</strong><br><button type="button" class="btn btn-sm btn-mz-soft mt-2" data-weather-city="' + Number(city.id) + '">View forecast</button>');
                    marker.on('click', function () { chooseCity(city); });
                    cityMarkers.set(Number(city.id), marker);
                });
            }
            citySelect.addEventListener('change', function () {
                var city = cities.find(function (item) { return Number(item.id) === Number(citySelect.value); });
                if (city) chooseCity(city);
            });
            shortcuts.addEventListener('click', function (event) {
                var button = event.target.closest('[data-city-id]');
                if (!button) return;
                var city = cities.find(function (item) { return Number(item.id) === Number(button.dataset.cityId); });
                chooseCity(city);
            });
            document.getElementById('weather-map').addEventListener('click', function (event) {
                var button = event.target.closest('[data-weather-city]');
                if (!button) return;
                var city = cities.find(function (item) { return Number(item.id) === Number(button.dataset.weatherCity); });
                chooseCity(city);
            });
            var wanted = (urlCity() || savedCity() || 'lahore').toLowerCase();
            var preferred = cities.find(function (city) { return city.name.toLowerCase() === wanted; }) || cities.find(function (city) { return city.name.toLowerCase() === 'lahore'; }) || cities[0];
            if (preferred) chooseCity(preferred);
        })
        .catch(function (error) { status.textContent = error.message || 'Cities could not be loaded.'; citySelect.innerHTML = '<option value="">Cities unavailable</option>'; });
})();
