/* Route results: Rome2Rio-style list, timeline, map and stays. Scoped under .mz like the rest of the site. */
.mz.rt - layout { display: grid; grid - template - columns: minmax(0, 1.1fr) minmax(0, .9fr); gap: 1.5rem; align - items: start; }
@media(max - width: 991px) { .mz.rt - layout { grid - template - columns: 1fr; } }
.mz.rt - map - wrap { position: sticky; top: 1rem; }
.mz #rt-map { height: 460px; border-radius: 1rem; border: 1px solid var(--mz-line); background: #e9eef6; }
@media(max-width: 991px) { .mz .rt-map-wrap { position: static; } .mz #rt-map { height: 300px; } }
.mz.rt - heading { margin: 0 0 .75rem; }
.mz.rt - section { margin - bottom: 1.5rem; }
.mz.rt - option { background: var(--mz - card); border: 1px solid var(--mz - line); border - radius: 1rem; margin - bottom: .75rem; overflow: hidden; }
.mz.rt - option.open { border - color: var(--mz - primary); box - shadow: 0 6px 20px rgba(78,87,212,.12); }
.mz.rt - head { width: 100 %; background: none; border: 0; text - align: left; display: flex; gap: 1rem; align - items: center; padding: 1rem 1.1rem; cursor: pointer; }
.mz.rt - head - main { flex: 1; min - width: 0; }
.mz.rt - title { font - weight: 700; font - size: 1.05rem; }
.mz.rt - meta { display: flex; gap: .9rem; align - items: center; color: var(--mz - muted); font - size: .9rem; margin - top: .25rem; }
.mz.rt - modes { color: var(--mz - primary); display: inline - flex; align - items: center; gap: .15rem; }
.mz.rt - sep { font - size: .6rem; color: var(--mz - muted); }
.mz.rt - price { text - align: right; white - space: nowrap; }
.mz.rt - price - main { font - weight: 700; color: var(--mz - primary); }
.mz.rt - caret { transition: transform .2s; color: var(--mz - muted); }
.mz.rt - option.open.rt - caret { transform: rotate(180deg); }
.mz.rt - body { display: none; padding: 0 1.1rem 1.1rem; border - top: 1px solid var(--mz - line); }
.mz.rt - option.open.rt - body { display: block; }
.mz.rt - tag { display: inline - block; font - size: .65rem; font - weight: 700; letter - spacing: .04em; padding: .15rem .5rem; border - radius: 999px; vertical - align: middle; margin - left: .25rem; }
.mz.rt - tag - best {
background: #d3f5df; color: #14623a; }
.mz.rt - tag - cheapest {
    background: #fff0bd; color: #7a5a00; }
.mz.rt - tag - fastest {
        background: #ffe1d1; color: #a3410a; }
.mz.rt - steps { list - style: none; margin: 1rem 0 0; padding: 0; }
.mz.rt - step { position: relative; display: flex; gap: .9rem; padding - bottom: 1.1rem; }
.mz.rt - step:not(:last - child)::before { content: ""; position: absolute; left: 15px; top: 32px; bottom: 0; border - left: 3px solid var(--mz - sky - 2); }
.mz.rt - step - flight:not(:last - child)::before, .mz.rt - step - taxi:not(:last - child)::before { border - left - style: dotted; }
.mz.rt - step - dot {
            flex: 0 0 32px; height: 32px; border - radius: 50 %; background: var(--mz - primary); color: #fff; display: grid; place-items: center; font-size: .95rem; }
.mz.rt - step - taxi.rt - step - dot, .mz.rt - step - local.rt - step - dot {
                background: #f59f00; }
.mz.rt - step - flight.rt - step - dot {
                    background: #e8590c; }
.mz.rt - step - body { flex: 1; min - width: 0; }
.mz.rt - step - fare { color: var(--mz - primary); font - weight: 600; white - space: nowrap; }
.mz.rt - links { display: flex; flex - wrap: wrap; gap: .5rem; }
.mz.rt - book, .mz.rt - links a {
                            font - size: .85rem; padding: .3rem .75rem; border - radius: 999px; border: 1px solid var(--mz - primary); color: var(--mz - primary); text - decoration: none; background: #fff; }
.mz.rt - book:hover, .mz.rt - links a: hover {
                            background: var(--mz - primary); color: #fff !important; }
.mz.rt - empty { background: var(--mz - card); border: 1px dashed var(--mz - line); border - radius: 1rem; padding: 1.1rem; color: var(--mz - muted); }
.mz.rt - summary { background: var(--mz - sky); border: 1px solid var(--mz - sky - 2); border - radius: 1rem; padding: 1rem 1.1rem; margin - bottom: 1.25rem; }
.mz.rt - stays { margin - top: 2rem; }
.mz.rt - stays - head { display: flex; gap: 1rem; align - items: center; }
.mz.rt - dest - photo { width: 120px; height: 80px; object-fit: cover; border - radius: .75rem; flex: 0 0 auto; }
.mz.rt - stay { display: flex; gap: .8rem; background: var(--mz - card); border: 1px solid var(--mz - line); border - radius: .9rem; padding: .7rem; height: 100 %; }
.mz.rt - stay - img { width: 84px; height: 84px; object-fit: cover; border - radius: .6rem; flex: 0 0 auto; }
.mz.rt - stay - ph { display: grid; place - items: center; background: var(--mz - sky); color: var(--mz - primary); font - size: 1.6rem; }
.mz.rt - stars {
                                color: #f59f00; font-size: .8rem; }
.mz.mz - card - img[data - place] { width: 100 %; height: 200px; object-fit: cover; }
.mz.mz - avatar - initials { width: 44px; height: 44px; border - radius: 50 %; background: var(--mz - sky - 2); color: var(--mz - primary); display: grid; place - items: center; font - weight: 700; }
