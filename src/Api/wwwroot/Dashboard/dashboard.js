(() => {
    const API = "/api/ReadingsApi";
    const DAY = 864e5;
    const LIMIT = 730 * DAY;      // how far back the enlarged graph can be zoomed out
    const PAD = 5 * 60e3;         // empty space to the right of "now"
    const ORG_KEY = "yukimushi.orgId";
    const COLORS = ["#29ca8e", "#292E49", "#e8833a", "#536976", "#c0392b", "#8e44ad", "#2980b9", "#d4ac0d"];

    const BUILTIN = {
        temperature: { label: "Temperature", unit: "°C", color: "#e8833a" },
        humidity: { label: "Humidity", unit: "%", color: "#2980b9" },
        light: { label: "Light", unit: "lx", color: "#d4ac0d" }
    };

    const $ = (id) => document.getElementById(id);
    const state = {
        orgId: null, orgs: [], loggers: [], groups: [], eventKinds: [],
        kind: "all", cards: [], ws: null
    };

    function h(tag, cls, text) {
        const e = document.createElement(tag);
        if (cls) e.className = cls;
        if (text != null) e.textContent = text;
        return e;
    }

    async function api(url) {
        // this header makes the server answer 401 instead of redirecting to the login page
        const res = await fetch(url, { headers: { "X-Requested-With": "XMLHttpRequest" } });
        if (res.status === 401) {
            window.location.href = "/login";
            throw new Error("Not signed in.");
        }
        if (!res.ok) {
            throw new Error(res.status === 403 ? "You don't have access to this organization." : `Request failed (${res.status}).`);
        }
        return res.json();
    }

    function setStatus(text, isError = false) {
        const el = $("status");
        el.textContent = text;
        el.classList.toggle("error", isError);
    }

    function base() { return `${API}/organizations/${state.orgId}`; }

    function filters() { return { logger: $("logger").value, group: $("group").value }; }

    function query(extra) {
        const q = new URLSearchParams();
        for (const [k, v] of Object.entries(extra)) {
            q.set(k, k === "from" || k === "to" ? new Date(v).toISOString() : v);
        }
        const f = filters();
        if (f.logger) q.set("loggerId", f.logger);
        if (f.group) q.set("groupId", f.group);
        return q;
    }

    function loggerName(id) {
        const l = state.loggers.find(x => x.id === id);
        return l ? l.name : `Device ${id}`;
    }

    function loggerColor(id) {
        const idx = state.loggers.findIndex(l => l.id === id);
        return COLORS[(idx >= 0 ? idx : id) % COLORS.length];
    }

    function meta(kind) {
        if (kind === "location") return { label: "Location", map: true };
        return BUILTIN[kind.toLowerCase()] ?? { label: kind, unit: "", color: "#29ca8e", bool: true };
    }

    function allKinds() {
        const extra = state.eventKinds.filter(k => !BUILTIN[k.toLowerCase()] && k !== "location");
        return ["temperature", "humidity", "light", ...extra, "location"];
    }

    // ---------- graph card (ECharts) ----------
    function seriesCard(kind, big) {
        const m = meta(kind);
        const el = h("div", "card chart-card" + (big ? " big" : ""));

        const head = h("div", "chart-head");
        const lastEl = h("span", "last");
        head.append(h("h2", null, m.unit ? `${m.label} (${m.unit})` : m.label), lastEl);
        if (big) {
            const reset = h("button", "btn ghost", "Reset view");
            reset.type = "button";
            reset.addEventListener("click", () => {
                if (!chart) return;
                const now = Date.now();
                chart.dispatchAction({ type: "dataZoom", startValue: Math.max(now - DAY, axisMin()), endValue: now + PAD });
            });
            head.append(reset);
        }

        const box = h("div", "chart-box");
        const plot = h("div", "plot");
        box.append(plot);
        if (!big) {
            const overlay = h("div", "card-overlay");
            overlay.title = "Click to enlarge";
            overlay.addEventListener("click", () => setKind(kind));
            box.append(overlay);
        }
        el.append(head, box);

        const MIN_SPAN = 10 * 60e3;
        let chart = null;
        let loaded = null;
        let win = [0, 0];
        let axisMax = 0;
        let seq = 0;
        let zoomTimer = null;
        let ro = null;
        let dataStart = null;

        const firstTime = (pts) => pts.length ? new Date(pts[0][0]).getTime() : null;
        const axisMin = () => dataStart == null ? Date.now() - DAY : Math.min(dataStart, Date.now() - MIN_SPAN);
        const fmt = (v) => v == null ? "—" : `${Number(v).toFixed(2)} ${m.unit}`;

        // numeric readings: insert a null point where data is missing so the line breaks
        function withGaps(points, bucketSeconds) {
            if (points.length < 3) return points;

            const times = points.map(p => new Date(p[0]).getTime());
            const deltas = [];
            for (let i = 1; i < times.length; i++) deltas.push(times[i] - times[i - 1]);
            const sorted = [...deltas].sort((a, b) => a - b);
            const median = sorted[Math.floor(sorted.length / 2)];
            const limit = Math.max(median * 3, bucketSeconds * 2000);

            const out = [points[0]];
            for (let i = 1; i < points.length; i++) {
                if (times[i] - times[i - 1] > limit) out.push([times[i - 1] + 1, null]);
                out.push(points[i]);
            }
            return out;
        }

        // events: turn on/off points into [start, end] stretches
        function toSegments(points, bucketSeconds) {
            const ms = Math.max(bucketSeconds, 1) * 1000;
            const segs = [];
            for (const p of points) {
                if (!(p[1] > 0)) continue;
                const t = new Date(p[0]).getTime();
                const last = segs[segs.length - 1];
                if (last && t <= last[1] + 1) last[1] = Math.max(last[1], t + ms);
                else segs.push([t, t + ms]);
            }
            return segs;
        }

        function option(s, e) {
            const zoom = { xAxisIndex: 0, startValue: s, endValue: e, minValueSpan: 60e3, filterMode: "none" };
            const common = {
                animation: false,
                grid: { left: 48, right: 8, top: 12, bottom: 24 },
                xAxis: { type: "time", min: big ? axisMin() : s, max: e },
                dataZoom: big ? [{ type: "inside", ...zoom }] : []
            };

            if (m.bool) {
                return {
                    ...common,
                    tooltip: {
                        trigger: "item",
                        confine: true,
                        formatter: (p) => `${new Date(p.value[0]).toLocaleString()}<br>→ ${new Date(p.value[1]).toLocaleString()}`
                    },
                    yAxis: { type: "value", min: 0, max: 1, show: false },
                    series: [{
                        type: "custom",
                        data: [],
                        encode: { x: [0, 1] },
                        renderItem: (params, api) => {
                            const a = api.coord([api.value(0), 0]);
                            const b = api.coord([api.value(1), 0]);
                            const cs = params.coordSys;
                            return {
                                type: "rect",
                                shape: { x: a[0], y: cs.y + cs.height * 0.2, width: Math.max(b[0] - a[0], 3), height: cs.height * 0.6 },
                                style: { fill: m.color }
                            };
                        }
                    }]
                };
            }

            return {
                ...common,
                tooltip: { trigger: "axis", confine: true, valueFormatter: (v) => fmt(v) },
                yAxis: { type: "value", scale: true },
                series: [{
                    type: "line",
                    data: [],
                    showSymbol: false,
                    lineStyle: { width: 2, color: m.color },
                    itemStyle: { color: m.color },
                    areaStyle: big ? undefined : { color: m.color, opacity: 0.08 }
                }]
            };
        }

        function visible() {
            if (!big) return win;
            const z = chart.getOption().dataZoom[0];
            return [z.startValue, z.endValue];
        }

        async function fetchInto(s, e) {
            const id = ++seq;
            const now = Date.now();
            const span = e - s;
            const from = big ? Math.max(now - LIMIT, s - span) : s;
            const to = Math.min(now, big ? e + span : e);
            if (to <= from) return;

            let res;
            try {
                res = await api(`${base()}/series?${query({ kind, from, to })}`);
            } catch (err) {
                if (id === seq) setStatus(err.message, true);
                return;
            }
            if (id !== seq || !chart) return;

            setStatus("");
            loaded = { from, to, bucket: res.bucketSeconds };

            const segs = m.bool ? toSegments(res.points, res.bucketSeconds) : null;
            chart.setOption({ series: [{ data: m.bool ? segs : withGaps(res.points, res.bucketSeconds) }] });

            if (!big) {
                const first = firstTime(res.points);
                const young = first != null && first - from > Math.max(res.bucketSeconds * 2000, 5 * 60e3);
                dataStart = young ? first : null;
                chart.setOption({ xAxis: { min: young ? Math.min(first, Date.now() - MIN_SPAN) : from } });
            }

            if (m.bool) {
                const lastSeg = segs[segs.length - 1];
                lastEl.textContent = lastSeg ? `last: ${new Date(lastSeg[0]).toLocaleString()}` : "no events";
            } else {
                const lastPoint = res.points[res.points.length - 1];
                lastEl.textContent = lastPoint ? fmt(lastPoint[1]) : "no data";
            }
        }

        function onZoom() {
            clearTimeout(zoomTimer);
            zoomTimer = setTimeout(() => {
                if (!chart || !loaded) return;
                const [s, e] = visible();
                const span = e - s;
                if (span <= 0) return;

                const bucketMs = loaded.bucket * 1000;
                const outside = s < loaded.from - bucketMs || Math.min(e, Date.now()) > loaded.to + bucketMs;
                const coarse = loaded.bucket > 1 && span / bucketMs < 250;
                if (outside || coarse) fetchInto(s, e);
            }, 250);
        }

        async function init() {
            chart = echarts.init(plot);
            ro = new ResizeObserver(() => { if (chart) chart.resize(); });
            ro.observe(plot);

            if (big) {
                const t = Date.now();
                try {
                    const all = await api(`${base()}/series?${query({ kind, from: t - LIMIT, to: t })}`);
                    dataStart = firstTime(all.points);
                } catch {
                    dataStart = Date.now() - LIMIT;
                }
                if (!chart) return;
            }

            const now = Date.now();
            axisMax = now + PAD;
            win = [big ? Math.max(now - DAY, axisMin()) : now - DAY, axisMax];
            chart.setOption(option(win[0], win[1]));
            if (big) chart.on("datazoom", onZoom);
            await fetchInto(win[0], win[1]);
        }

        async function refresh() {
            if (!chart) return;
            const now = Date.now();
            const newMax = now + PAD;
            let [s, e] = visible();

            if (big) {
                if (e >= axisMax - 1000) {
                    s += newMax - e;
                    e = newMax;
                }
                axisMax = newMax;
                chart.setOption({
                    xAxis: { max: axisMax },
                    dataZoom: [{ startValue: s, endValue: e }]
                });
            } else {
                axisMax = newMax;
                win = [now - DAY, newMax];
                [s, e] = win;
                chart.setOption({ xAxis: { max: e } });
            }
            await fetchInto(s, e);
        }

        function destroy() {
            clearTimeout(zoomTimer);
            seq++;
            if (ro) { ro.disconnect(); ro = null; }
            if (chart) { chart.dispose(); chart = null; }
        }

        function resize() { if (chart) chart.resize(); }

        return { el, kind, init, refresh, destroy, resize };
    }

    // ---------- map card (Leaflet) ----------
    function mapCard(big) {
        const el = h("div", "card chart-card" + (big ? " big" : ""));

        const head = h("div", "chart-head");
        head.append(h("h2", null, "Location (last 24 hours)"));
        el.append(head);

        const box = h("div", "chart-box");
        const plot = h("div", "plot");
        box.append(plot);
        if (!big) {
            const overlay = h("div", "card-overlay");
            overlay.title = "Click to enlarge";
            overlay.addEventListener("click", () => setKind("location"));
            box.append(overlay);
        }
        el.append(box);

        let map = null;
        let layer = null;
        let seq = 0;
        let ro = null;

        async function refresh() {
            if (!map) return;
            const id = ++seq;
            const to = Date.now();

            let points;
            try {
                points = await api(`${base()}/locations?${query({ from: to - DAY, to })}`);
            } catch (err) {
                if (id === seq) setStatus(err.message, true);
                return;
            }
            if (id !== seq || !map) return;

            setStatus("");
            if (layer) layer.remove();
            layer = L.featureGroup().addTo(map);

            const byLogger = new Map();
            for (const p of points) {
                if (!byLogger.has(p.loggerId)) byLogger.set(p.loggerId, []);
                byLogger.get(p.loggerId).push(p);
            }

            for (const [loggerId, list] of byLogger) {
                const color = loggerColor(loggerId);
                const coords = list.map(p => [Number(p.latitude), Number(p.longitude)]);
                L.polyline(coords, { color, weight: 3, opacity: 0.8 }).addTo(layer);

                const last = list[list.length - 1];
                L.circleMarker(coords[coords.length - 1], { radius: 8, color: "#ffffff", weight: 3, fillColor: color, fillOpacity: 1 })
                    .bindPopup(`<b>${loggerName(loggerId)}</b><br>${new Date(last.at).toLocaleString()}<br>${Number(last.latitude).toFixed(5)}, ${Number(last.longitude).toFixed(5)}`)
                    .addTo(layer);
            }

            if (points.length > 0) {
                map.fitBounds(layer.getBounds(), { padding: [24, 24], maxZoom: 16 });
            }
        }

        async function init() {
            map = L.map(plot, {
                zoomControl: big, dragging: big, scrollWheelZoom: big,
                doubleClickZoom: big, boxZoom: big, keyboard: big, touchZoom: big
            });
            L.tileLayer("https://tile.openstreetmap.org/{z}/{x}/{y}.png", {
                maxZoom: 19,
                attribution: "&copy; OpenStreetMap contributors"
            }).addTo(map);
            map.setView([0, 0], 2);
            ro = new ResizeObserver(() => { if (map) map.invalidateSize(); });
            ro.observe(plot);
            await refresh();
        }

        function destroy() {
            seq++;
            if (ro) { ro.disconnect(); ro = null; }
            if (map) { map.remove(); map = null; }
        }

        function resize() { if (map) map.invalidateSize(); }

        return { el, kind: "location", init, refresh, destroy, resize };
    }

    // ---------- grid ----------
    function destroyCards() {
        for (const c of state.cards) {
            c.dead = true;
            clearTimeout(c.pending);
            c.destroy();
        }
        state.cards = [];
    }

    function renderCards() {
        destroyCards();
        const box = $("cards");
        box.replaceChildren();
        if (state.orgId == null) return;

        const made = [];
        const make = (k, big) => {
            const card = k === "location" ? mapCard(big) : seriesCard(k, big);
            state.cards.push(card);
            made.push(card);
            return card.el;
        };

        const single = state.kind !== "all";
        box.classList.toggle("single", single);

        if (!single) {
            const kinds = allKinds();
            box.style.setProperty("--cols", String(Math.max(1, Math.ceil(kinds.length / 2))));
            for (const k of kinds) box.append(make(k, false));
        } else {
            const main = h("div", "main");
            const side = h("div", "side");
            main.append(make(state.kind, true));
            for (const k of allKinds()) {
                if (k !== state.kind) side.append(make(k, false));
            }
            box.append(main, side);
        }

        made.forEach(c => c.init());
    }

    function setKind(kind) {
        state.kind = kind;
        $("kind").value = kind;
        renderCards();
    }

    // ---------- selects ----------
    function fillKinds() {
        const select = $("kind");
        select.replaceChildren(new Option("All readings", "all"));
        for (const k of allKinds()) select.append(new Option(meta(k).label, k));
        if (![...select.options].some(o => o.value === state.kind)) state.kind = "all";
        select.value = state.kind;
    }

    // a group is selected by default: the first one. "All groups" stays available.
    function fillGroups(keep) {
        const select = $("group");
        const previous = select.value;

        select.replaceChildren(new Option("All groups", ""));
        for (const g of state.groups) select.append(new Option(g.name, g.id));

        if (keep && previous === "") select.value = "";
        else if (keep && state.groups.some(g => String(g.id) === previous)) select.value = previous;
        else select.value = state.groups.length > 0 ? String(state.groups[0].id) : "";
    }

    // only the devices of the selected group are listed
    function fillLoggers() {
        const select = $("logger");
        const previous = select.value;
        const group = state.groups.find(g => String(g.id) === $("group").value);
        const list = group ? state.loggers.filter(l => group.loggerIds.includes(l.id)) : state.loggers;

        select.replaceChildren(new Option("All devices", ""));
        for (const l of list) select.append(new Option(l.name, l.id));
        if ([...select.options].some(o => o.value === previous)) select.value = previous;
    }

    $("kind").addEventListener("change", () => setKind($("kind").value));
    $("logger").addEventListener("change", renderCards);
    $("group").addEventListener("change", () => { fillLoggers(); renderCards(); });

    // ---------- organization ----------
    $("orgSelect").addEventListener("change", () => selectOrg(Number($("orgSelect").value)));

    async function selectOrg(id) {
        state.orgId = id;
        try { localStorage.setItem(ORG_KEY, String(id)); } catch { }
        $("orgSelect").value = String(id);

        window.yukimushiOrgId = id;
        document.dispatchEvent(new CustomEvent("org-selected", { detail: { id } }));

        $("logger").value = "";

        let loaded;
        try {
            loaded = await Promise.all([
                api(`${base()}/loggers`),
                api(`${base()}/group-devices`),
                api(`${base()}/kinds`)
            ]);
        } catch (e) {
            loaded = [[], [], []];
            setStatus(e.message, true);
        }
        if (state.orgId !== id) return;   // another organization was picked meanwhile

        [state.loggers, state.groups, state.eventKinds] = loaded;

        fillGroups(false);
        fillLoggers();
        fillKinds();
        connectSocket(id);
        renderCards();
    }

    // the device popup saved: groups may have been created, deleted or changed
    document.addEventListener("groups-changed", async () => {
        if (state.orgId == null) return;
        const id = state.orgId;

        try {
            const groups = await api(`${base()}/group-devices`);
            if (id !== state.orgId) return;
            state.groups = groups;
        } catch { return; }

        fillGroups(true);
        fillLoggers();
        renderCards();
    });

    // a device was added
    document.addEventListener("devices-changed", async () => {
        if (state.orgId == null) return;
        const id = state.orgId;

        try {
            const loggers = await api(`${base()}/loggers`);
            if (id !== state.orgId) return;
            state.loggers = loggers;
            fillLoggers();
        } catch { }
    });

    // ---------- live updates ----------
    function setLive(on) { $("live").classList.toggle("on", on); }

    function connectSocket(orgId) {
        if (state.ws) {
            const old = state.ws;
            state.ws = null;
            old.close();
        }

        const proto = location.protocol === "https:" ? "wss" : "ws";
        const ws = new WebSocket(`${proto}://${location.host}/ws/readings?organizationId=${orgId}`);
        state.ws = ws;

        ws.onopen = () => setLive(true);
        ws.onmessage = (e) => {
            try { handleLive(JSON.parse(e.data)); } catch { }
        };
        ws.onclose = () => {
            if (state.ws !== ws) return;
            setLive(false);
            setTimeout(() => {
                if (state.ws === ws && state.orgId === orgId) connectSocket(orgId);
            }, 3000);
        };
    }

    function matches(m) {
        const f = filters();
        if (f.logger && m.loggerId != null && Number(f.logger) !== Number(m.loggerId)) return false;
        if (f.group && Array.isArray(m.groupIds) && !m.groupIds.map(Number).includes(Number(f.group))) return false;
        return true;
    }

    function handleLive(m) {
        document.dispatchEvent(new CustomEvent("live-reading", { detail: m }));
        if (!matches(m)) return;

        const kind = m.kind == null ? null : String(m.kind).toLowerCase();

        for (const card of state.cards) {
            let hit;
            if (m.type === "geo") hit = card.kind === "location";
            else if (kind == null) hit = card.kind !== "location";
            else hit = card.kind.toLowerCase() === kind;

            if (!hit || card.pending) continue;

            card.pending = setTimeout(() => {
                card.pending = null;
                if (!card.dead) card.refresh();
            }, 2000);
        }
    }

    // keeps the sliding 24 hour windows current even when nothing arrives
    setInterval(() => state.cards.forEach(c => c.refresh()), 60000);

    window.addEventListener("resize", () => state.cards.forEach(c => c.resize()));

    // ---------- start ----------
    (async () => {
        const right = document.querySelector(".topbar-right");
        if (right) right.prepend($("orgSelect"));

        try {
            state.orgs = await api(`${API}/organizations`);
        } catch {
            return;
        }

        if (state.orgs.length === 0) {
            $("noOrg").hidden = false;
            $("barControls").hidden = true;
            return;
        }

        $("panel-data").hidden = false;
        for (const o of state.orgs) $("orgSelect").append(new Option(o.name, o.id));

        let saved = null;
        try { saved = Number(localStorage.getItem(ORG_KEY)); } catch { }
        const remembered = state.orgs.find(o => o.id === saved);

        await selectOrg((remembered ?? state.orgs[0]).id);
    })();

})();
