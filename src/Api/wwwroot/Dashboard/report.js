(() => {
  const API = "/api/ReadingsApi";
  const KINDS = [
    { key: "temperature", label: "Temperature", unit: "°C" },
    { key: "humidity", label: "Humidity", unit: "%" },
    { key: "light", label: "Light", unit: "lx" }
  ];
  const $ = (id) => document.getElementById(id);
  const esc = (s) => String(s ?? "").replace(/[&<>"]/g, c => ({ "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;" }[c]));
  const num = (v, d = 2) => v == null ? "—" : Number(v).toFixed(d);
  const day = (d) => {
    const p = (n) => String(n).padStart(2, "0");
    return `${d.getFullYear()}-${p(d.getMonth() + 1)}-${p(d.getDate())}`;
  };
  const fmtDur = (ms) => {
    if (!ms || ms < 30e3) return "0 min";
    const min = Math.round(ms / 60e3);
    if (min < 60) return `${min} min`;
    const h = Math.floor(min / 60);
    if (h < 24) return `${h} h ${min % 60} min`;
    return `${Math.floor(h / 24)} d ${h % 24} h`;
  };

  let orgId = window.yukimushiOrgId ?? null;
  let loggers = [], groups = [], current = null;
  document.addEventListener("org-selected", (e) => { orgId = e.detail.id; });

  const base = () => `${API}/organizations/${orgId}`;

  async function get(url) {
    const r = await fetch(url, { headers: { "X-Requested-With": "XMLHttpRequest" } });
    if (r.status === 401) { location.href = "/login"; throw new Error("Not signed in."); }
    if (!r.ok) throw new Error(`Request failed (${r.status}).`);
    return r.json();
  }

  function setMsg(text, error) {
    $("rMsg").textContent = text;
    $("rMsg").className = "form-msg" + (error ? " error" : "");
  }

  // ---------- modal ----------
  const modal = $("reportModal");
  const closeModal = () => { modal.hidden = true; };
  $("rClose").addEventListener("click", closeModal);
  modal.addEventListener("click", (e) => { if (e.target === modal) closeModal(); });
  document.addEventListener("keydown", (e) => { if (e.key === "Escape" && !modal.hidden) closeModal(); });

  function fillGroups() {
    const sel = $("rGroup");
    sel.replaceChildren(new Option("All groups", ""));
    for (const g of groups) sel.append(new Option(g.name, g.id));
    fillDevices();
  }
  function fillDevices() {
    const g = groups.find(x => String(x.id) === $("rGroup").value);
    const list = g ? loggers.filter(l => g.loggerIds.includes(l.id)) : loggers;
    const sel = $("rDevice");
    sel.replaceChildren(new Option("All devices", ""));
    for (const l of list) sel.append(new Option(l.name, l.id));
  }
  $("rGroup").addEventListener("change", fillDevices);

  $("reportBtn").addEventListener("click", async () => {
    if (orgId == null) return;
    const now = new Date();
    if (!$("rFrom").value) $("rFrom").value = day(new Date(now.getTime() - 7 * 864e5));
    if (!$("rTo").value) $("rTo").value = day(now);
    modal.hidden = false;
    try {
      [loggers, groups] = await Promise.all([get(`${base()}/loggers`), get(`${base()}/group-devices`)]);
      fillGroups();
    } catch (e) {
      setMsg(e.message, true);
    }
  });

  // ---------- numbers ----------
  function stats(res, min, max, to) {
    const pts = (res.points || []).filter(p => p[1] != null).map(p => [new Date(p[0]).getTime(), Number(p[1])]);
    if (pts.length === 0) return null;
    const step = Math.max(res.bucketSeconds || 1, 1) * 1000;
    let lo = Infinity, hi = -Infinity, sum = 0, below = 0, above = 0, total = 0;
    pts.forEach(([t, v], i) => {
      lo = Math.min(lo, v); hi = Math.max(hi, v); sum += v;
      const next = i + 1 < pts.length ? pts[i + 1][0] : Math.min(to, t + step);
      const dur = Math.min(next - t, step * 1.5);   // gaps without data are not counted
      total += dur;
      if (min != null && v < min) below += dur;
      if (max != null && v > max) above += dur;
    });
    return { lo, hi, avg: sum / pts.length, n: pts.length, below, above, total };
  }

  // ---------- build ----------
  async function generate() {
    setMsg("");
    const from = new Date($("rFrom").value + "T00:00:00");
    let to = new Date($("rTo").value + "T23:59:59.999");
    if (isNaN(from) || isNaN(to)) return setMsg("Pick both dates.", true);
    if (to > new Date()) to = new Date();
    if (from >= to) return setMsg("The start must be before the end.", true);

    const g = groups.find(x => String(x.id) === $("rGroup").value);
    let list = g ? loggers.filter(l => g.loggerIds.includes(l.id)) : loggers;
    if ($("rDevice").value) list = list.filter(l => String(l.id) === $("rDevice").value);
    if (list.length === 0) return setMsg("No devices in this selection.", true);

    $("rGo").disabled = true;
    $("rPrint").disabled = $("rCsv").disabled = true;
    setMsg("Loading…");

    try {
      const rows = await Promise.all(list.map(async (l) => {
        const q = (kind) => new URLSearchParams({ kind, from: from.toISOString(), to: to.toISOString(), loggerId: l.id });
        const [details, ...series] = await Promise.all([
          get(`${base()}/devices/${l.id}`),
          ...KINDS.map(k => get(`${base()}/series?${q(k.key)}`))
        ]);
        const readings = KINDS.map((k, i) => {
          const t = (details.thresholds || []).find(x => x.kind === k.key);
          const min = t?.min ?? null, max = t?.max ?? null;
          return { ...k, min, max, s: stats(series[i], min, max, to.getTime()) };
        });
        const alerts = (details.alerts || []).filter(a =>
          new Date(a.startedAt) <= to && (!a.resolvedAt || new Date(a.resolvedAt) >= from));
        return { name: l.name, readings, alerts };
      }));

      current = {
        from, to, rows,
        scope: [g ? `Group: ${g.name}` : "All groups", $("rDevice").value ? `Device: ${list[0].name}` : "All devices"].join(", ")
      };
      $("rOut").innerHTML = `<div class="rpt">${buildHtml(current)}</div>`;
      $("rPrint").disabled = $("rCsv").disabled = false;
      setMsg("");
    } catch (e) {
      setMsg(e.message, true);
    } finally {
      $("rGo").disabled = false;
    }
  }
  $("rGo").addEventListener("click", generate);

  function buildHtml(r) {
    const orgName = $("orgSelect")?.selectedOptions[0]?.text ?? "";
    const allAlerts = r.rows.flatMap(x => x.alerts.map(a => ({ device: x.name, ...a })));
    const outCount = r.rows.filter(x => x.readings.some(k => k.s && (k.s.below || k.s.above))).length;
    const openCount = allAlerts.filter(a => !a.resolvedAt).length;

    let h = `<div class="rpt-head"><h1>Cold-chain report</h1>
<p>${esc(orgName)} · ${esc(r.scope)}<br>${r.from.toLocaleString()} → ${r.to.toLocaleString()} · Generated ${new Date().toLocaleString()}</p></div>
<div class="rpt-stats">
<div class="rpt-stat"><b>${r.rows.length}</b><span>Devices</span></div>
<div class="rpt-stat ${outCount ? "bad" : "good"}"><b>${outCount}</b><span>Devices out of limits</span></div>
<div class="rpt-stat ${allAlerts.length ? "bad" : "good"}"><b>${allAlerts.length}</b><span>Alerts</span></div>
<div class="rpt-stat ${openCount ? "bad" : "good"}"><b>${openCount}</b><span>Still open</span></div>
</div>`;

    for (const d of r.rows) {
      h += `<div class="rpt-card"><h2>${esc(d.name)}</h2>
<table><tr><th>Reading</th><th class="num">Min</th><th class="num">Max</th><th class="num">Avg</th><th class="num">Limits</th><th class="num">Below min</th><th class="num">Above max</th><th class="num">In range</th></tr>`;
      for (const k of d.readings) {
        if (!k.s) {
          h += `<tr><td>${k.label}</td><td colspan="7"><span class="pill none">No data</span></td></tr>`;
          continue;
        }
        const bad = k.s.below > 0 || k.s.above > 0;
        const inRange = k.s.total ? Math.round(100 * (1 - (k.s.below + k.s.above) / k.s.total)) : 100;
        const lim = (k.min == null && k.max == null)
          ? "none"
          : `Min ${k.min ?? "—"} | Max ${k.max ?? "—"}`;
        h += `<tr class="${bad ? "bad" : ""}"><td>${k.label} (${k.unit})</td>
<td class="num">${num(k.s.lo)}</td><td class="num">${num(k.s.hi)}</td><td class="num">${num(k.s.avg)}</td>
<td class="num">${lim}</td>
<td class="num ${k.s.below ? "bad-t" : ""}">${fmtDur(k.s.below)}</td>
<td class="num ${k.s.above ? "bad-t" : ""}">${fmtDur(k.s.above)}</td>
<td class="num"><span class="pill ${bad ? "bad" : "ok"}">${inRange}%</span></td></tr>`;
      }
      h += `</table></div>`;
    }

    h += `<div class="rpt-card"><h2>Alerts</h2>`;
    if (allAlerts.length === 0) {
      h += `<div class="rpt-empty">No alerts in this period.</div>`;
    } else {
      h += `<table><tr><th>Device</th><th>Alert</th><th>Started</th><th>Resolved</th><th class="num">Duration</th></tr>`;
      for (const a of allAlerts) {
        const s = new Date(a.startedAt), e = a.resolvedAt ? new Date(a.resolvedAt) : null;
        h += `<tr class="${e ? "" : "bad"}"><td>${esc(a.device)}</td><td>${esc(a.message)}</td><td>${s.toLocaleString()}</td>
<td>${e ? e.toLocaleString() : `<span class="pill bad">Open</span>`}</td><td class="num">${fmtDur((e ?? new Date()) - s)}</td></tr>`;
      }
      h += `</table>`;
    }
    return h;
  }

  // ---------- export ----------
  $("rPrint").addEventListener("click", () => {
    if (!current) return;
    const w = window.open("", "_blank");
    if (!w) { alert("Allow pop-ups to print the report."); return; }
    const css = document.querySelector('link[href*="dashboard.css"]').href;
    w.document.write(`<!doctype html><html><head><meta charset="utf-8"><title>Cold-chain report</title>
<link rel="stylesheet" href="${css}">
<style>html,body{height:auto;overflow:visible;display:block;background:#f9f9f9}body{margin:24px}@media print{tr{page-break-inside:avoid}}</style>
</head><body><div class="rpt">${buildHtml(current)}</div></body></html>`);
    w.document.close();
    setTimeout(() => { w.focus(); w.print(); }, 600);
  });

  $("rCsv").addEventListener("click", () => {
    if (!current) return;
    const q = (v) => `"${String(v ?? "").replace(/"/g, '""')}"`;
    const lines = [["Device", "Reading", "Unit", "Min", "Max", "Avg", "Samples", "Limit min", "Limit max", "Minutes below min", "Minutes above max", "% in range"].map(q).join(",")];
    for (const d of current.rows) {
      for (const k of d.readings) {
        const s = k.s;
        lines.push([d.name, k.label, k.unit, s ? num(s.lo) : "", s ? num(s.hi) : "", s ? num(s.avg) : "", s ? s.n : 0,
        k.min ?? "", k.max ?? "", s ? Math.round(s.below / 60e3) : "", s ? Math.round(s.above / 60e3) : "",
        s && s.total ? Math.round(100 * (1 - (s.below + s.above) / s.total)) : ""].map(q).join(","));
      }
    }
    lines.push("", q("Alerts"), ["Device", "Alert", "Started", "Resolved"].map(q).join(","));
    for (const d of current.rows) for (const a of d.alerts) {
      lines.push([d.name, a.message, new Date(a.startedAt).toISOString(), a.resolvedAt ? new Date(a.resolvedAt).toISOString() : "open"].map(q).join(","));
    }
    const blob = new Blob(["\ufeff" + lines.join("\r\n")], { type: "text/csv;charset=utf-8" });
    const a = document.createElement("a");
    a.href = URL.createObjectURL(blob);
    a.download = `report-${day(current.from)}_${day(current.to)}.csv`;
    a.click();
    URL.revokeObjectURL(a.href);
  });
})();
