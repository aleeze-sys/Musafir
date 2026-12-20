(function () {
    var tabs = document.getElementById('stay-tabs');
    if (!tabs) return;
    var skardu = document.getElementById('stay-skardu');
    var other = document.getElementById('stay-other');
    var label = document.getElementById('stay-other-city');
    tabs.addEventListener('click', function (e) {
        var b = e.target.closest('.mz-pill'); if (!b) return;
        tabs.querySelectorAll('.mz-pill').forEach(function (p) { p.classList.remove('active'); });
        b.classList.add('active');
        var isSkardu = b.dataset.city === 'Skardu';
        skardu.classList.toggle('d-none', !isSkardu);
        other.classList.toggle('d-none', isSkardu);
        label.textContent = b.dataset.city;
    });
})();
