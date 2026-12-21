(function ($) {
    'use strict';
    const quickPlanner = document.getElementById('mz-planner');
    if (quickPlanner) {
        const origin = document.getElementById('mz-origin');
        const destination = document.getElementById('mz-dest');
        const stopBox = document.getElementById('mz-stops');
        const stopHint = document.getElementById('mz-stops-hint');
        const addButton = document.getElementById('mz-add-stop');
        const submitButton = document.getElementById('mz-submit');
        let cityNames = [];
        function escapeHtml(value) {
            return String(value ?? '').replace(/[&<>"']/g, ch => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' }[ch]));
        }
        function refreshQuickStops() {
            const rows = stopBox.querySelectorAll('select');
            rows.forEach((select, index) => { select.setAttribute('aria-label', 'Stop ' + (index + 1)); });
            addButton.disabled = rows.length >= 3;
            stopHint.textContent = rows.length ? rows.length + ' stop(s), in the order shown.' : 'Direct journey. Add up to three intermediate stops.';
        }
        function addQuickStop(value) {
            if (stopBox.querySelectorAll('select').length >= 3) return;
            const row = document.createElement('div'); row.className = 'mz-chip';
            const select = document.createElement('select'); select.name = 'stops'; select.className = 'form-select form-select-sm w-auto';
            select.innerHTML = '<option value="">Choose stop</option>' + cityNames.map(name => `<option value="${escapeHtml(name)}">${escapeHtml(name)}</option>`).join('');
            if (value) select.value = value;
            const remove = document.createElement('button'); remove.type = 'button'; remove.className = 'btn-close'; remove.setAttribute('aria-label', 'Remove stop');
            remove.addEventListener('click', () => { row.remove(); refreshQuickStops(); });
            row.append(select, remove); stopBox.appendChild(row); refreshQuickStops();
        }
        addButton?.addEventListener('click', () => addQuickStop());
        document.getElementById('mz-swap-cities')?.addEventListener('click', () => {
            const value = origin.value; origin.value = destination.value; destination.value = value;
        });
        fetch(quickPlanner.dataset.citiesUrl, { headers: { 'Accept': 'application/json' } })
            .then(response => { if (!response.ok) throw new Error('Could not load cities.'); return response.json(); })
            .then(cities => {
                cityNames = cities.map(city => city.name);
                const options = '<option value="">Choose a city</option>' + cities.map(city => `<option value="${escapeHtml(city.name)}">${escapeHtml(city.name)} · ${escapeHtml(city.province)}</option>`).join('');
                origin.innerHTML = options;
                destination.innerHTML = options;
                const findName = name => cityNames.find(value => value.toLowerCase() === String(name || '').toLowerCase());
                origin.value = findName('Lahore') || cityNames[0] || '';
                destination.value = findName('Skardu') || cityNames[1] || '';
                (quickPlanner.dataset.defaultStops || '').split(',').filter(Boolean).forEach(name => { const match = findName(name.trim()); if (match) addQuickStop(match); });
                submitButton.disabled = cities.length < 2;
                refreshQuickStops();
            })
            .catch(() => {
                origin.innerHTML = '<option value="">Cities unavailable</option>';
                destination.innerHTML = '<option value="">Cities unavailable</option>';
                stopHint.textContent = 'Pakistani cities could not be loaded from SQL Server. Please refresh later.';
            });
    }

    const dashboardTrips = document.getElementById('dashboard-saved-trips');
    if (dashboardTrips) {
        $.get(dashboardTrips.dataset.summaryUrl)
            .done(function (data) {
                if (!data.trips || data.trips.length === 0) {
                    dashboardTrips.innerHTML = '<div class="col-12"><div class="mz-card p-4"><h3 class="h5">No saved journeys yet</h3><p class="text-mz-muted mb-3">Your saved itineraries will appear here after you create your first trip.</p><a class="btn btn-mz" href="/Trips/Plan">Plan your first trip</a></div></div>';
                    return;
                }
                dashboardTrips.innerHTML = data.trips.map(function (trip) {
                    const stops = (trip.stops || []).map(x => x.cityName).join(' → ');
                    const route = [trip.originName, stops, trip.destinationName].filter(Boolean).join(' → ');
                    const date = trip.travelDate ? new Date(trip.travelDate).toLocaleDateString() : 'Date not set';
                    return '<div class="col-md-6"><article class="mz-card p-4 h-100"><span class="mz-tag">' + (trip.travellers || 1) + ' traveller(s) · ' + date + '</span><h3 class="h5 mt-3">' + escapeHtml(route) + '</h3><p class="small text-mz-muted mb-0">Saved itinerary · Trip #' + trip.id + '</p></article></div>';
                }).join('');
            })
            .fail(function () { dashboardTrips.innerHTML = '<div class="col-12"><p class="text-danger">Saved trips could not be loaded. Please refresh.</p></div>'; });
    }

    const root = document.getElementById('trip-planner');
    if (!root) return;

    const urls = { cities: root.dataset.citiesUrl, find: root.dataset.findUrl, save: root.dataset.saveUrl };
    const $origin = $('#trip-origin');
    const $destination = $('#trip-destination');
    const $stops = $('#trip-stops');
    const $message = $('#planner-message');
    const $find = $('#find-routes');
    const $save = $('#save-trip');
    const $saveGuest = $('#save-trip-guest');
    let cities = [];
    let cityIndex = {};
    const token = $('input[name="__RequestVerificationToken"]').val();

    function message(text, isError) {
        $message.text(text).toggleClass('text-danger', !!isError).toggleClass('text-mz-muted', !isError);
    }
    function optionList(selected) {
        return '<option value="">Choose a city</option>' + cities.map(c =>
            `<option value="${c.id}" ${String(c.id) === String(selected) ? 'selected' : ''}>${escapeHtml(c.name)} \u00b7 ${escapeHtml(c.province)}</option>`
        ).join('');
    }
    function escapeHtml(value) {
        return String(value ?? '').replace(/[&<>"']/g, ch => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' }[ch]));
    }
    function addStop(selectedId) {
        if ($stops.children().length >= 3) { message('You can add up to three stops.', true); return; }
        const $row = $('<div class="d-flex gap-2 align-items-center"></div>');
        const $select = $('<select class="form-select form-select-sm trip-stop-select" aria-label="Stop"></select>').html(optionList(selectedId));
        const $remove = $('<button type="button" class="btn btn-outline-secondary btn-sm" aria-label="Remove stop">Remove</button>');
        $remove.on('click', function () { $row.remove(); $save.addClass('d-none'); $saveGuest.addClass('d-none'); });
        $row.append($select, $remove);
        $stops.append($row);
    }
    function stopIds() { return $stops.find('select').map(function () { return this.value; }).get(); }
    function validateRoute() {
        const route = [$origin.val(), ...stopIds(), $destination.val()];
        if (route.some(x => !x)) return 'Choose where you start, where you are going, and complete every stop.';
        if (new Set(route).size !== route.length) return 'Each city can appear only once.';
        const travellers = Number($('#trip-travellers').val());
        if (!Number.isInteger(travellers) || travellers < 1 || travellers > 12) return 'Travellers must be between 1 and 12.';
        return '';
    }
    function request() {
        return {
            OriginCityId: Number($origin.val()),
            DestinationCityId: Number($destination.val()),
            StopCityIds: stopIds().join(','),
            TravelDate: $('#trip-date').val() || null,
            Travellers: Number($('#trip-travellers').val()),
            __RequestVerificationToken: token
        };
    }

    // Remember the chosen From/To so the Hotels, Explore, Weather and Directory pages open on the same city.
    function cityName(select) { return $(select).find('option:selected').text().split(' \u00b7 ')[0].trim(); }
    function rememberCities() {
        try {
            if ($destination.val()) localStorage.setItem('musafir:city', cityName($destination));
            if ($origin.val()) localStorage.setItem('musafir:origin', cityName($origin));
        } catch (_) { /* optional */ }
    }
    $origin.add($destination).on('change', rememberCities);
    $('#swap-trip-cities').on('click', rememberCities);
    $('#add-trip-stop').on('click', () => addStop());
    $('#swap-trip-cities').on('click', function () {
        const currentOrigin = $origin.val();
        $origin.val($destination.val());
        $destination.val(currentOrigin);
        $save.addClass('d-none');
        $saveGuest.addClass('d-none');
    });
    $origin.add($destination).add('#trip-date').add('#trip-travellers').on('change', () => { $save.addClass('d-none'); $saveGuest.addClass('d-none'); });

    $find.on('click', function () {
        const error = validateRoute();
        if (error) { message(error, true); return; }
        $find.prop('disabled', true).text('Searching...');
        message('Finding the best ways to travel...', false);
        $.post(urls.find, request())
            .done(function (data) {
                $('#trip-results').removeClass('d-none');
                MusafirRoutes.render($('#trip-routes'), data, cityIndex);
                MusafirRoutes.renderStays($('#trip-stays'), data);
                $save.removeClass('d-none').prop('disabled', false).text('Save this trip');
                $saveGuest.removeClass('d-none');
                message('', false);
                document.getElementById('trip-results').scrollIntoView({ behavior: 'smooth', block: 'start' });
            })
            .fail(function (xhr) { message(xhr.responseJSON?.message || 'We could not search this route. Please try again.', true); })
            .always(function () { $find.prop('disabled', false).text('Find routes'); });
    });

    $save.on('click', function () {
        $save.prop('disabled', true).text('Saving...');
        $.post(urls.save, request())
            .done(function () { message('Trip saved. You can find it under Compare fares.', false); $save.text('Saved'); })
            .fail(function (xhr) { message(xhr.responseJSON?.message || 'We could not save this trip.', true); $save.prop('disabled', false).text('Save this trip'); });
    });

    $.get(urls.cities)
        .done(function (result) {
            cities = result;
            cityIndex = MusafirRoutes.cityIndex(cities);
            const findCityId = name => cities.find(c => c.name.toLowerCase() === String(name || '').toLowerCase())?.id;
            const query = new URLSearchParams(window.location.search);
            const remembered = key => { try { return localStorage.getItem(key) || ''; } catch (_) { return ''; } };
            const originId = findCityId(query.get('origin')) || findCityId(remembered('musafir:origin')) || findCityId('Lahore');
            const destinationId = findCityId(query.get('dest')) || findCityId(remembered('musafir:city')) || findCityId('Skardu');
            $origin.html(optionList()).val(String(originId || ''));
            $destination.html(optionList()).val(String(destinationId || ''));
            rememberCities();
            query.getAll('stops').slice(0, 3).forEach(name => { const id = findCityId(name); if (id) addStop(id); });
            $find.prop('disabled', false);
            message('Choose your route, then press Find best routes.', false);
            // Arriving from the home page with a route chosen: search straight away.
            $find.trigger('click'); // show routes and map straight away, as in the design
        })
        .fail(function () { message('Could not load cities. Check that the database is running and refresh the page.', true); });
})(jQuery);
