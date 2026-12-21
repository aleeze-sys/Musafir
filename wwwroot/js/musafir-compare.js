(function ($) {
    'use strict';
    const root = $('#saved-trip-comparison');
    if (!root.length) return;
    const $list = $('#saved-trip-list');
    const $status = $('#comparison-status');
    const token = $('input[name="__RequestVerificationToken"]').val();
    const esc = value => $('<div>').text(value == null ? '' : String(value)).html();
    let cityIndex = {};
    $.get(root.data('cities-url')).done(function (cities) { cityIndex = MusafirRoutes.cityIndex(cities); });

    function loadComparison(tripId, $button) {
        $('.compare-saved-trip').prop('disabled', true);
        $button.text('Finding routes...');
        $status.text('Finding the best ways to travel...');
        $.ajax({
            url: root.data('fares-url'),
            method: 'POST',
            data: { tripId: tripId, __RequestVerificationToken: token }
        }).done(function (data) {
            $('#comparison-output').removeClass('d-none');
            $('#comparison-title').text(data.origin + ' \u2192 ' + data.destination);
            MusafirRoutes.render($('#comparison-routes'), data, cityIndex);
            MusafirRoutes.renderStays($('#comparison-stays'), data);
            $status.text('');
            document.getElementById('comparison-output').scrollIntoView({ behavior: 'smooth', block: 'start' });
        }).fail(function (xhr) {
            $status.text(xhr.responseJSON?.message || 'Could not find routes for this trip. Please try again.');
        }).always(function () {
            $('.compare-saved-trip').prop('disabled', false).each(function () { $(this).text('See routes \u2192'); });
        });
    }

    $.get(root.data('mine-url')).done(function (trips) {
        if (!trips.length) {
            $list.html('<div class="col-12"><div class="mz-card p-4"><h2 class="h5">No saved trips yet</h2><p class="text-mz-muted">Find a route first, then save it. It will appear here.</p><a class="btn btn-mz" href="/Trips/Plan">Plan a trip</a></div></div>');
            return;
        }
        $list.html(trips.map(trip => {
            const stops = (trip.stops || []).map(stop => stop.cityName).join(' \u2192 ');
            const route = [trip.originName, stops, trip.destinationName].filter(Boolean).join(' \u2192 ');
            const date = trip.travelDate ? new Date(trip.travelDate).toLocaleDateString() : 'Date not set';
            return `<div class="col-md-6"><article class="mz-card p-4 h-100 d-flex flex-column"><span class="mz-tag">Trip #${trip.id} \u00b7 ${trip.travellers} traveller(s)</span><h2 class="h5 mt-3">${esc(route)}</h2><p class="small text-mz-muted">${date}</p><button type="button" class="btn btn-mz-soft mt-auto align-self-start compare-saved-trip" data-trip-id="${trip.id}">See routes \u2192</button><button type="button" class="btn btn-link text-danger align-self-start px-0 delete-saved-trip" data-trip-id="${trip.id}">Delete trip</button></article></div>`;
        }).join(''));
        const lastTripId = Number(root.data('last-trip-id'));
        if (lastTripId > 0) {
            const $lastTripButton = $list.find(`.compare-saved-trip[data-trip-id="${lastTripId}"]`);
            if ($lastTripButton.length) loadComparison(lastTripId, $lastTripButton);
        }
    }).fail(function () {
        $list.html('<div class="col-12"><p class="text-danger">Your saved trips could not be loaded. Please refresh the page.</p></div>');
    });

    $list.on('click', '.delete-saved-trip', function () {
        if (!window.confirm('Delete this saved trip?')) return;
        $.post(root.data('delete-url'), { tripId: this.dataset.tripId, __RequestVerificationToken: token })
            .done(function () { window.location.reload(); })
            .fail(function () { $status.text('Could not delete this trip. Please try again.'); });
    });

    $list.on('click', '.compare-saved-trip', function () {
        loadComparison(Number(this.dataset.tripId), $(this));
    });
})(jQuery);
