// Shared renderer for route results (Plan and Compare pages). Rome2Rio-style: ways to travel, best first.
(function (w, $) {
    'use strict';
    var esc = function (v) { return String(v == null ? '' : v).replace(/[&<>"']/g, function (c) { return { '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' }[c]; }); };
    var num = function (n) { return Number(n).toLocaleString('en-PK', { maximumFractionDigits: 0 }); };
    var ICON = { bus: 'bi-bus-front', train: 'bi-train-front', flight: 'bi-airplane', taxi: 'bi-taxi-front', local: 'bi-taxi-front', car: 'bi-car-front' };
    var map = null, layer = null;

    function dur(h) {
        var m = Math.round(h * 60); if (m < 60) return m + ' min';
        var hh = Math.floor(m / 60), mm = m % 60; return mm ? hh + ' h ' + mm + ' min' : hh + ' h';
    }
    function range(a, b) { a = Math.round(a); b = Math.round(b); return a === b ? 'PKR ' + num(a) : 'PKR ' + num(a) + '\u2013' + num(b); }
    function icon(kind) { return '<i class="bi ' + (ICON[kind] || 'bi-geo-alt') + '"></i>'; }

    function stepHtml(s) {
        var links = (s.links || []).map(function (l) {
            return '<a class="rt-book" href="' + esc(l.url) + '" target="_blank" rel="noopener noreferrer">' + esc(l.label) + ' <i class="bi bi-box-arrow-up-right"></i></a>';
        }).join('');
        var fare = s.fareMax > 0 ? '<span class="rt-step-fare">' + range(s.fareMin, s.fareMax) + '</span>' : '';
        return '<li class="rt-step rt-step-' + esc(s.kind) + '"><span class="rt-step-dot">' + icon(s.kind) + '</span><div class="rt-step-body">' +
            '<div class="d-flex flex-wrap justify-content-between gap-2"><strong>' + esc(s.title) + '</strong>' + fare + '</div>' +
            '<div class="small text-mz-muted">' + dur(s.hours) + (s.operator ? ' \u00b7 ' + esc(s.operator) : '') + '</div>' +
            (s.note ? '<div class="small text-mz-muted mt-1">' + esc(s.note) + '</div>' : '') +
            (links ? '<div class="rt-links mt-2">' + links + '</div>' : '') + '</div></li>';
    }

    function optionHtml(o, i, travellers) {
        var tags = (o.tags || []).map(function (t) { return '<span class="rt-tag rt-tag-' + t.toLowerCase() + '">' + esc(t) + '</span>'; }).join('');
        var modes = (o.modes || []).map(icon).join('<i class="bi bi-chevron-right rt-sep"></i>');
        var total = travellers > 1 ? '<div class="small text-mz-muted">about ' + range(o.fareMin * travellers, o.fareMax * travellers) + ' for ' + travellers + '</div>' : '';
        return '<article class="rt-option' + (i === 0 ? ' open' : '') + '" data-i="' + i + '" data-mode="' + esc((o.modes || []).join(',')) + '">' +
            '<button type="button" class="rt-head" aria-expanded="' + (i === 0) + '">' +
            '<div class="rt-head-main"><div class="rt-title">' + esc(o.title) + ' ' + tags + '</div>' +
            '<div class="rt-meta"><span class="rt-modes">' + modes + '</span><span>' + dur(o.hours) + '</span></div></div>' +
            '<div class="rt-price"><div class="rt-price-main">' + range(o.fareMin, o.fareMax) + '</div><div class="small text-mz-muted">per person</div>' + total + '</div>' +
            '<i class="bi bi-chevron-down rt-caret"></i></button>' +
            '<div class="rt-body"><ol class="rt-steps">' + (o.steps || []).map(stepHtml).join('') + '</ol></div></article>';
    }

    function drawMap(option, cityIndex) {
        if (!w.L || !document.getElementById('rt-map') || !option) return;
        if (!map) {
            map = L.map('rt-map', { scrollWheelZoom: false }).setView([30.4, 70.5], 5);
            L.tileLayer('https://{s}.tile.openstreetmap.org/{z}/{x}/{y}.png', { maxZoom: 18, attribution: '&copy; OpenStreetMap contributors' }).addTo(map);
        }
        if (layer) layer.remove();
        layer = L.layerGroup().addTo(map);
        var pts = [];
        (option.cities || []).forEach(function (name, idx) {
            var c = cityIndex[name.toLowerCase()]; if (!c) return;
            pts.push(c);
            L.circleMarker(c, { radius: 7, color: '#962313', fillColor: '#fff', fillOpacity: 1, weight: 3 }).addTo(layer).bindTooltip(name, { permanent: true, direction: 'top', offset: [0, -6] });
        });
        for (var k = 0; k < pts.length - 1; k++) {
            var mode = (option.modes || [])[k];
            L.polyline([pts[k], pts[k + 1]], { color: mode === 'flight' ? '#962313' : '#1A6A55', weight: 4, dashArray: mode === 'flight' ? '8 8' : null, opacity: .85 }).addTo(layer);
        }
        if (pts.length) map.fitBounds(L.latLngBounds(pts), { padding: [40, 40] });
        setTimeout(function () { map.invalidateSize(); }, 50);
    }

    function stayHtml(s, city) {
        var stars = s.stars ? '<span class="rt-stars">' + '\u2605'.repeat(s.stars) + '</span>' : '';
        var img = s.imageUrl ? '<img class="rt-stay-img" loading="lazy" referrerpolicy="no-referrer" alt="' + esc(s.name) + '" src="' + esc(s.imageUrl) + '" onerror="this.replaceWith(Object.assign(document.createElement(\'div\'),{className:\'rt-stay-img rt-stay-ph\',innerHTML:\'<i class=&quot;bi bi-building&quot;></i>\'}))" />'
            : '<div class="rt-stay-img rt-stay-ph"><i class="bi bi-building"></i></div>';
        var links = [];
        links.push('<a href="https://www.booking.com/searchresults.html?ss=' + encodeURIComponent(s.name + ' ' + city + ' Pakistan') + '" target="_blank" rel="noopener noreferrer">Check prices</a>');
        if (s.website && /^https?:\/\//i.test(s.website)) links.push('<a href="' + esc(s.website) + '" target="_blank" rel="noopener noreferrer">Website</a>');
        if (s.latitude != null) links.push('<a href="https://www.openstreetmap.org/?mlat=' + s.latitude + '&mlon=' + s.longitude + '#map=17/' + s.latitude + '/' + s.longitude + '" target="_blank" rel="noopener noreferrer">Map</a>');
        return '<div class="col-md-6"><article class="rt-stay">' + img + '<div class="rt-stay-body"><strong>' + esc(s.name) + '</strong> ' + stars +
            '<div class="small text-mz-muted text-capitalize">' + esc(String(s.type).replace('_', ' ')) + (s.address ? ' \u00b7 ' + esc(s.address) : '') + '</div>' +
            (s.phone ? '<div class="small">' + esc(s.phone) + '</div>' : '') + '<div class="rt-links mt-1">' + links.join('') + '</div></div></article></div>';
    }

    function loadStays(box, stays) {
        if (!stays) return;
        var url = box.data('stays-url');
        box.html('<div class="rt-stays-head"><img class="rt-dest-photo" data-place="' + esc(stays.city) + '" alt="' + esc(stays.city) + '" /><div><span class="mz-label">WHERE TO STAY</span><h3 class="h5 mb-1">Hotels in ' + esc(stays.city) + '</h3>' +
            '<div class="rt-links"><a href="' + esc(stays.bookingUrl) + '" target="_blank" rel="noopener noreferrer">Compare on Booking.com <i class="bi bi-box-arrow-up-right"></i></a><a href="' + esc(stays.googleUrl) + '" target="_blank" rel="noopener noreferrer">Google Hotels <i class="bi bi-box-arrow-up-right"></i></a></div></div></div>' +
            '<div class="row g-3 mt-1" id="rt-stay-list"><div class="col-12 small text-mz-muted">Loading mapped hotels...</div></div>' +
            '<p class="small text-mz-muted mt-3 mb-0">Hotel names come from OpenStreetMap volunteers, so coverage varies. We do not show prices we cannot verify: use the links to see live rooms and rates.</p>');
        if (w.MusafirImages) w.MusafirImages.hydrate(box[0]);
        $.get(url, { cityId: stays.cityId }).done(function (d) {
            var list = (d.stays || []);
            $('#rt-stay-list').html(list.length ? list.map(function (s) { return stayHtml(s, stays.city); }).join('')
                : '<div class="col-12 small text-mz-muted">No mapped hotels found yet. Use the Booking.com or Google Hotels links above.</div>');
        }).fail(function () { $('#rt-stay-list').html('<div class="col-12 small text-mz-muted">The hotel map service is busy. Use the links above, or try again shortly.</div>'); });
    }

    function render(root, data, cityIndex) {
        var multi = data.sections.length > 1, html = '';
        html += '<header class="rt-summary"><span class="mz-label">YOUR TRIP OVERVIEW</span><h2 class="h4 mt-1 mb-2">' + esc(data.origin) + ' <span aria-hidden="true">→</span> ' + esc(data.destination) + '</h2>' +
            '<div class="small text-mz-muted">' + (data.travelDate ? esc(new Date(data.travelDate).toLocaleDateString()) + ' · ' : '') + esc(data.travellers) + ' traveller(s) · ' + esc(data.sections.length) + ' travel leg(s)</div>' +
            (data.summary ? '<div class="rt-summary-line mt-2"><strong>Suggested combination: ' + esc(data.summary.title) + '</strong></div><div class="small text-mz-muted">' + dur(data.summary.hours) + ' · ' + range(data.summary.fareMin, data.summary.fareMax) + ' per person</div>' : '') + '</header>';
        data.sections.forEach(function (sec, si) {
            var n = sec.options.length;
            html += '<section class="rt-section" data-s="' + si + '"><h2 class="' + (multi ? 'h5' : 'h4') + ' rt-heading">' +
                (n ? n + (n === 1 ? ' way' : ' ways') + ' to travel from ' : 'Getting from ') + esc(sec.from) + ' to ' + esc(sec.to) + '</h2>';
            if (n) {
                html += '<div class="d-flex flex-wrap gap-2 mb-3 rt-filters" role="group" aria-label="Filter transport options"><button type="button" class="ms-chip active" data-filter="all" aria-pressed="true">All options</button>';
                var modes = Array.from(new Set(sec.options.reduce(function (all, option) { return all.concat(option.modes || []); }, [])));
                modes.forEach(function (mode) { html += '<button type="button" class="ms-chip" data-filter="' + esc(mode) + '" aria-pressed="false">' + esc(mode.charAt(0).toUpperCase() + mode.slice(1)) + '</button>'; });
                html += '</div>';
                html += sec.options.map(function (o, i) { return optionHtml(o, i, data.travellers); }).join('');
            } else {
                html += '<div class="rt-empty">' + esc(sec.message || 'No route found.') + '</div>';
            }
            html += '</section>';
        });
        html += '<p class="small text-mz-muted mt-3">' + esc(data.disclaimer) + (data.networkReviewed ? ' Route table last reviewed ' + esc(data.networkReviewed) + '.' : '') + '</p>';
        root.html(html);

        root.find('.rt-head').on('click', function () {
            var art = $(this).closest('.rt-option'), sec = art.closest('.rt-section');
            var open = !art.hasClass('open');
            sec.find('.rt-option').removeClass('open').find('.rt-head').attr('aria-expanded', 'false');
            if (open) { art.addClass('open'); $(this).attr('aria-expanded', 'true'); }
            if (open) drawMap(data.sections[sec.data('s')].options[art.data('i')], cityIndex);
        });
        root.find('.rt-filters').on('click', '[data-filter]', function () {
            var button = $(this), filter = button.data('filter'), section = button.closest('.rt-section');
            button.siblings('[data-filter]').removeClass('active').attr('aria-pressed', 'false');
            button.addClass('active').attr('aria-pressed', 'true');
            section.find('.rt-option').each(function () {
                var modes = String($(this).data('mode') || '').split(',');
                var show = filter === 'all' || modes.indexOf(filter) >= 0;
                $(this).toggleClass('d-none', !show);
                if (!show) $(this).removeClass('open');
            });
            var firstVisible = section.find('.rt-option:visible').first();
            if (firstVisible.length) {
                firstVisible.addClass('open').find('.rt-head').attr('aria-expanded', 'true');
                drawMap(data.sections[section.data('s')].options[firstVisible.data('i')], cityIndex);
            }
        });
        var first = data.sections.find(function (section) { return section.options.length; });
        if (first) drawMap(first.options[0], cityIndex);
    }

    w.MusafirRoutes = {
        render: render,
        renderStays: function (box, data) { loadStays(box, data.stays); },
        cityIndex: function (cities) { var ix = {}; cities.forEach(function (c) { ix[c.name.toLowerCase()] = [c.latitude, c.longitude]; }); return ix; }
    };
})(window, jQuery);
