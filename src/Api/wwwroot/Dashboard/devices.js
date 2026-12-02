(() => {
  const API = "/api/ReadingsApi";
  const REFRESH_MS = 30000;
  const MAX_TOASTS = 5;

  const KINDS = [
    { key: "temperature", label: "Temperature", unit: "°C", last: "lastTemperatureC", at: "lastTemperatureAt" },
    { key: "humidity", label: "Humidity", unit: "%", last: "lastHumidityPercent", at: "lastHumidityAt" },
    { key: "light", label: "Light", unit: "lx", last: "lastLightLux", at: "lastLightAt" }
  ];

  const $ = (id) => document.getElementById(id);
  const state = { orgId: null, tiles: [], seen: new Set(), timer: null, liveTimer: null };
  let modalDirty = false;

  function el(tag, cls, text) {
    const e = document.createElement(tag);
    if (cls) e.className = cls;
    if (text != null) e.textContent = text;
    return e;
  }

  async function call(url, options = {}) {
    const headers = { "X-Requested-With": "XMLHttpRequest" };
    if (options.body) headers["Content-Type"] = "application/json";

    const res = await fetch(url, { ...options, headers });
    if (res.status === 401) {
      window.location.href = "/login";
      throw new Error("Not signed in.");
    }
    if (!res.ok) {
      let text = "";
      if (res.status === 400 || res.status === 409) {
        text = await res.text();
        try { const j = JSON.parse(text); if (typeof j === "string") text = j; } catch { }
      }
      throw new Error(text || (res.status === 403
        ? "You don't have access to this organization."
        : `Request failed (${res.status}).`));
    }
    return res.status === 204 ? null : res.json();
  }

  function ago(iso) {
    if (!iso) return "never";
    const sec = Math.max(0, (Date.now() - Date.parse(iso)) / 1000);
    if (sec < 60) return "just now";
    if (sec < 3600) return `${Math.floor(sec / 60)} min ago`;
    if (sec < 86400) return `${Math.floor(sec / 3600)} h ago`;
    return `${Math.floor(sec / 86400)} d ago`;
  }

  // ---------- tiles ----------
  function tempState(t) {
    if (!t.isOnline || t.lastTemperatureC == null) return "none";
    return t.alerts.some(a => a.kind === "temperature") ? "bad" : "ok";
  }

  function renderTiles() {
    const box = $("deviceTiles");
    box.replaceChildren();

    for (const t of state.tiles) {
      const hasAlert = t.alerts.length > 0;
      const tile = el("button", "tile" + (hasAlert ? " alert" : "") + (t.isOnline ? "" : " offline"));
      tile.type = "button";

      const top = el("div", "tile-top");
      top.append(
        el("span", "tile-name", t.name),
        el("span", "state " + (t.isOnline ? "online" : "offline"), t.isOnline ? "Online" : "Offline")
      );

      const temp = el("div", "tile-temp");
      temp.append(
        el("span", "dot " + tempState(t)),
        el("span", "temp-val", t.lastTemperatureC == null ? "—" : `${Number(t.lastTemperatureC).toFixed(1)} °C`)
      );

      tile.append(top, temp, el("div", "tile-sub",
        t.lastTemperatureAt ? `Temperature ${ago(t.lastTemperatureAt)}` : "No temperature reading"));

      const badge = el("span", "tile-badge" + (hasAlert ? " on" : ""), String(t.alerts.length));
      badge.title = `${t.alerts.length} alert${t.alerts.length === 1 ? "" : "s"}`;
      tile.append(badge);

      tile.append(el("div", "tile-hover", "Click for details and settings"));
      tile.addEventListener("click", () => openDevice(t.id));
      box.append(tile);
    }

    const add = el("button", "tile add-tile");
    add.type = "button";
    add.append(el("span", "plus", "+"), el("span", null, "Add device"));
    add.addEventListener("click", openAddDevice);
    box.append(add);
  }

  // ---------- alert sound ----------
  let audioCtx = null;
  function unlockAudio() {
    try {
      if (!audioCtx) audioCtx = new (window.AudioContext || window.webkitAudioContext)();
      if (audioCtx.state === "suspended") audioCtx.resume();
    } catch { }
  }
  ["pointerdown", "keydown"].forEach(ev => document.addEventListener(ev, unlockAudio));

  function playAlertSound() {
    if (!audioCtx || audioCtx.state !== "running") return;
    const t0 = audioCtx.currentTime;
    [880, 660, 880].forEach((freq, i) => {
      const start = t0 + i * 0.25;
      const osc = audioCtx.createOscillator();
      const gain = audioCtx.createGain();
      osc.type = "sine";
      osc.frequency.value = freq;
      gain.gain.setValueAtTime(0.0001, start);
      gain.gain.exponentialRampToValueAtTime(0.3, start + 0.02);
      gain.gain.exponentialRampToValueAtTime(0.0001, start + 0.2);
      osc.connect(gain).connect(audioCtx.destination);
      osc.start(start);
      osc.stop(start + 0.22);
    });
  }

  // ---------- alert pop-ups ----------
  function notify(tile, alert) {
    const box = $("toasts");

    const toast = el("div", "toast");
    const text = el("div");
    text.append(el("b", null, `⚠ ${tile.name}`), alert.message);

    const x = el("button", "toast-x", "×");
    x.type = "button";
    x.addEventListener("click", (ev) => { ev.stopPropagation(); toast.remove(); });

    toast.append(text, x);
    toast.addEventListener("click", () => { toast.remove(); openDevice(tile.id); });

    box.append(toast);
    while (box.children.length > MAX_TOASTS) box.firstChild.remove();
  }

  async function load() {
    if (state.orgId == null) return;
    const orgId = state.orgId;

    try {
      const tiles = await call(`${API}/organizations/${orgId}/devices`);
      if (orgId !== state.orgId) return;

      state.tiles = tiles;
      renderTiles();

      let fresh = false;
      for (const t of tiles) {
        for (const a of t.alerts) {
          if (!state.seen.has(a.id)) {
            state.seen.add(a.id);
            notify(t, a);
            fresh = true;
          }
        }
      }
      if (fresh) playAlertSound();
    } catch (e) {
      if (orgId === state.orgId) $("deviceTiles").replaceChildren(el("p", "muted", e.message));
    }
  }

  async function setOrg(id) {
    state.orgId = id;
    state.tiles = [];
    state.seen.clear();
    $("toasts").replaceChildren();
    closeModal(true);

    clearInterval(state.timer);
    await load();
    state.timer = setInterval(load, REFRESH_MS);
  }

  document.addEventListener("org-selected", (e) => setOrg(e.detail.id));
  if (window.yukimushiOrgId != null) setOrg(window.yukimushiOrgId);

  // a reading arrived: refresh the tiles (throttled)
  document.addEventListener("live-reading", () => {
    if (state.liveTimer) return;
    state.liveTimer = setTimeout(() => { state.liveTimer = null; load(); }, 3000);
  });

  // ---------- bubbles with a "+" menu ----------
  let openMenu = null;

  function closeMenus() {
    if (openMenu) { openMenu.remove(); openMenu = null; }
  }
  document.addEventListener("click", closeMenus);

  // items(): [{ key, label }]   onRemove(item): clicking a bubble removes it
  // buildMenu(menu, rerender): fills the menu behind the "+" bubble
  function bubbleEditor({ items, empty, onRemove, buildMenu }) {
    const root = el("div", "bubbles");
    const members = el("span", "bubbles-inner");

    const refresh = () => {
      members.replaceChildren();
      const list = items();
      if (list.length === 0) members.append(el("span", "muted", empty));

      for (const it of list) {
        const b = el("button", "bubble", it.label);
        b.type = "button";
        b.title = "Click to remove";
        b.append(el("span", "bubble-x", "×"));
        b.addEventListener("click", async (ev) => {
          ev.stopPropagation();
          b.disabled = true;
          try { await onRemove(it); } catch (e) { alert(e.message); }
          refresh();
        });
        members.append(b);
      }
    };

    const wrap = el("span", "menu-wrap");
    const plus = el("button", "bubble add", "+");
    plus.type = "button";
    plus.title = "Add";

    plus.addEventListener("click", (ev) => {
      ev.stopPropagation();
      const wasOpen = openMenu && openMenu.parentElement === wrap;
      closeMenus();
      if (wasOpen) return;

      const menu = el("div", "menu");
      menu.addEventListener("click", (e) => e.stopPropagation());
      wrap.append(menu);
      openMenu = menu;

      const rerender = () => { menu.replaceChildren(); buildMenu(menu, rerender); };
      rerender();
    });

    wrap.append(plus);
    root.append(members, wrap);
    refresh();
    return { el: root, refresh };
  }

  // onCreate(name) returns an error text, or nothing when the group was added to the draft
  function createGroupForm(onCreate) {
    const form = el("form", "menu-create");
    const input = document.createElement("input");
    input.type = "text";
    input.maxLength = 256;
    input.placeholder = "New group name";
    const button = el("button", "btn", "Add");
    button.type = "submit";
    const msg = el("span", "form-msg");
    form.append(input, button, msg);

    form.addEventListener("submit", (ev) => {
      ev.preventDefault();
      const name = input.value.trim();
      if (!name) return;

      const error = onCreate(name);
      if (error) {
        msg.textContent = error;
        msg.className = "form-msg error";
      } else {
        input.value = "";
        msg.textContent = "";
      }
    });

    return form;
  }

  // ---------- popup ----------
  function closeModal(force = false) {
    if (!force && modalDirty && !confirm("Discard your unsaved changes?")) return;
    modalDirty = false;
    closeMenus();
    $("deviceModal").hidden = true;
  }

  $("deviceModal").addEventListener("click", (e) => {
    if (e.target === $("deviceModal")) closeModal();
  });
  document.addEventListener("keydown", (e) => {
    if (e.key === "Escape" && !$("deviceModal").hidden) closeModal();
  });

  function modalHead(title, extra) {
    const head = el("div", "modal-head");
    const close = el("button", "modal-close", "×");
    close.type = "button";
    close.setAttribute("aria-label", "Close");
    close.addEventListener("click", () => closeModal());
    head.append(el("h2", null, title));
    if (extra) head.append(extra);
    head.append(close);
    return head;
  }

  // ---------- add a device ----------
  function openAddDevice() {
    modalDirty = false;
    const card = $("deviceCard");
    card.replaceChildren();

    const form = el("form");
    const body = el("div", "modal-body");

    const nameLabel = el("label", "field", "Name");
    const name = document.createElement("input");
    name.type = "text";
    name.required = true;
    name.maxLength = 256;
    name.placeholder = "The name the device uses in its MQTT topic";
    nameLabel.append(name);

    const modelLabel = el("label", "field", "Model (optional)");
    const model = document.createElement("input");
    model.type = "text";
    model.maxLength = 256;
    modelLabel.append(model);

    body.append(nameLabel, modelLabel);

    const foot = el("div", "modal-foot");
    const submit = el("button", "btn", "Add device");
    submit.type = "submit";
    const msg = el("span", "form-msg");
    foot.append(submit, msg);

    form.append(body, foot);
    card.append(modalHead("Add a device"), form);
    $("deviceModal").hidden = false;
    name.focus();

    form.addEventListener("submit", async (ev) => {
      ev.preventDefault();
      submit.disabled = true;
      msg.textContent = "";
      msg.className = "form-msg";

      try {
        const created = await call(`${API}/organizations/${state.orgId}/devices`, {
          method: "POST",
          body: JSON.stringify({ name: name.value.trim(), model: model.value.trim() || null })
        });
        closeModal(true);
        await load();
        document.dispatchEvent(new Event("devices-changed"));
        openDevice(created.id);   // so its groups and limits can be set right away
      } catch (e) {
        msg.textContent = e.message;
        msg.className = "form-msg error";
        submit.disabled = false;
      }
    });
  }

  // ---------- device details ----------
  async function openDevice(id) {
    const orgId = state.orgId;
    const card = $("deviceCard");
    modalDirty = false;
    card.replaceChildren(el("p", "modal-body muted", "Loading…"));
    $("deviceModal").hidden = false;

    try {
      const details = await call(`${API}/organizations/${orgId}/devices/${id}`);
      if ($("deviceModal").hidden || orgId !== state.orgId) return;
      renderModal(details);
    } catch (e) {
      card.replaceChildren(el("p", "modal-body muted", e.message));
    }
  }

  function infoItem(label, value, sub) {
    const item = el("div", "info-item");
    item.append(el("b", null, value), el("span", null, label));
    if (sub) item.append(el("small", null, sub));
    return item;
  }

  function numberInput(value) {
    const input = document.createElement("input");
    input.type = "number";
    input.step = "any";
    if (value != null) input.value = value;
    return input;
  }

  function cell(content) {
    const td = el("td");
    td.append(content);
    return td;
  }

  function parseLimit(input) {
    const v = input.value.trim();
    if (v === "") return null;
    const n = Number(v);
    if (!Number.isFinite(n)) throw new Error("Limits must be numbers.");
    return n;
  }

  function renderModal(d, notice) {
    modalDirty = false;
    const card = $("deviceCard");
    card.replaceChildren();

    const foot = el("div", "modal-foot");
    const save = el("button", "btn", "Save");
    save.type = "button";
    const msg = el("span", "form-msg");
    foot.append(save, msg);

    const setMsg = (text, cls) => { msg.className = "form-msg " + (cls || ""); msg.textContent = text; };
    const markDirty = () => { modalDirty = true; setMsg("Unsaved changes."); };
    if (notice) setMsg(notice, "ok");

    const state_ = el("span", "state " + (d.isOnline ? "online" : "offline"), d.isOnline ? "Online" : "Offline");
    const body = el("div", "modal-body");

    // info
    body.append(el("h3", null, "Info"));
    const grid = el("div", "info-grid");
    grid.append(
      infoItem("Model", d.model ?? "—", null),
      infoItem("Last alive", d.lastAliveAt ? ago(d.lastAliveAt) : "never",
        d.lastAliveAt ? new Date(d.lastAliveAt).toLocaleString() : null)
    );
    for (const k of KINDS) {
      const v = d[k.last];
      grid.append(infoItem(
        `Last ${k.label.toLowerCase()}`,
        v == null ? "—" : `${Number(v).toFixed(2)} ${k.unit}`,
        d[k.at] ? ago(d[k.at]) : null
      ));
    }
    body.append(grid);

    // alerts
    body.append(el("h3", null, "Alerts"));
    if (d.alerts.length === 0) {
      body.append(el("p", "muted", "No alerts recorded."));
    } else {
      const ul = el("ul", "alert-list");
      for (const a of d.alerts) {
        const li = el("li", "alert-item" + (a.resolvedAt ? "" : " open"));
        const when = a.resolvedAt
          ? `${new Date(a.startedAt).toLocaleString()} → resolved ${new Date(a.resolvedAt).toLocaleString()}`
          : `Since ${new Date(a.startedAt).toLocaleString()}`;
        li.append(a.message, el("small", null, when));
        ul.append(li);
      }
      body.append(ul);
    }

    // limits
    body.append(el("h3", null, "Limits (leave empty for no limit)"));
    const table = el("table", "limits");
    const headRow = el("tr");
    for (const t of ["Reading", "Minimum", "Maximum"]) headRow.append(el("th", null, t));
    table.append(headRow);

    const inputs = {};
    for (const k of KINDS) {
      const stored = d.thresholds.find(t => t.kind === k.key);
      const min = numberInput(stored?.min);
      const max = numberInput(stored?.max);
      min.addEventListener("input", markDirty);
      max.addEventListener("input", markDirty);
      inputs[k.key] = { min, max };

      const row = el("tr");
      row.append(cell(document.createTextNode(`${k.label} (${k.unit})`)), cell(min), cell(max));
      table.append(row);
    }
    body.append(table);

    // groups: a draft that is only written when Save is pressed
    body.append(el("h3", null, "Groups"));
    const groups = d.groups.map(g => ({
      id: g.id, name: g.name, member: g.isMember, isNew: false, deleted: false
    }));
    const live = () => groups.filter(g => !g.deleted);

    const editor = bubbleEditor({
      items: () => live().filter(g => g.member).map(g => ({ key: g, label: g.name })),
      empty: "No groups",
      onRemove: (it) => { it.key.member = false; markDirty(); },
      buildMenu: (menu, rerender) => {
        menu.append(el("div", "menu-title", "Add to this device"));
        if (live().length === 0) menu.append(el("p", "muted", "No groups yet."));

        for (const g of live()) {
          const row = el("div", "menu-row");

          const pick = el("button", "menu-item", g.member ? `${g.name} ✓` : g.name);
          pick.type = "button";
          pick.disabled = g.member;
          pick.addEventListener("click", () => {
            g.member = true;
            markDirty();
            editor.refresh();
            rerender();
          });

          const del = el("button", "menu-del", "🗑");
          del.type = "button";
          del.title = "Delete this group (applied when you save)";
          del.addEventListener("click", () => {
            if (g.isNew) {
              groups.splice(groups.indexOf(g), 1);
            } else {
              g.deleted = true;
              g.member = false;
            }
            markDirty();
            editor.refresh();
            rerender();
          });

          row.append(pick, del);
          menu.append(row);
        }

        menu.append(el("div", "menu-title", "Create a group"));
        menu.append(createGroupForm((name) => {
          if (live().some(g => g.name.toLowerCase() === name.toLowerCase())) {
            return "A group with this name already exists.";
          }
          groups.push({ id: null, name, member: true, isNew: true, deleted: false });
          markDirty();
          editor.refresh();
          rerender();
          return null;
        }));
      }
    });
    body.append(editor.el);

    // save everything at once
    save.addEventListener("click", async () => {
      setMsg("");

      let thresholds;
      try {
        thresholds = KINDS.map(k => ({
          kind: k.key,
          min: parseLimit(inputs[k.key].min),
          max: parseLimit(inputs[k.key].max)
        }));
      } catch (e) {
        setMsg(e.message, "error");
        return;
      }

      for (const t of thresholds) {
        if (t.min != null && t.max != null && t.min > t.max) {
          setMsg(`${t.kind}: the minimum is above the maximum.`, "error");
          return;
        }
      }

      const payload = {
        groupIds: groups.filter(g => !g.isNew && !g.deleted && g.member).map(g => g.id),
        newGroups: groups.filter(g => g.isNew).map(g => ({ name: g.name, join: g.member })),
        deleteGroupIds: groups.filter(g => !g.isNew && g.deleted).map(g => g.id),
        thresholds
      };

      const removing = payload.deleteGroupIds.length;
      if (removing > 0 && !confirm(
        `Saving will delete ${removing} group${removing === 1 ? "" : "s"} and remove ${removing === 1 ? "it" : "them"} from every device. Continue?`)) {
        return;
      }

      save.disabled = true;
      try {
        await call(`${API}/organizations/${state.orgId}/devices/${d.id}`, {
          method: "PUT",
          body: JSON.stringify(payload)
        });

        modalDirty = false;
        await load();
        document.dispatchEvent(new Event("groups-changed"));

        const fresh = await call(`${API}/organizations/${state.orgId}/devices/${d.id}`);
        if (!$("deviceModal").hidden) renderModal(fresh, "Saved. Alerts are re-checked every 30 seconds.");
      } catch (e) {
        setMsg(e.message, "error");
        save.disabled = false;
      }
    });

    card.append(modalHead(d.name, state_), body, foot);
  }
})();
