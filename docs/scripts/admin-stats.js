// Unlisted admin console for Workshop stats.
// Passphrase gate is client-side obscurity (SHA-256 hash in docs/data/admin-gate.json).
// Thin reader of stats/live.json — same file the Vue hub uses. No Steam POST,
// no r.jina.ai scrape, no localStorage stats cache.

const UNLOCK_KEY = "azrael-admin-stats-unlocked-v1";
const LIVE_JSON =
  "https://raw.githubusercontent.com/AzraelGodKing/rimworld_mods/stats/live.json";

function $(id) {
  return document.getElementById(id);
}

function resolveDocsDataUrl(fileName) {
  return new URL("data/" + fileName, window.location.href).href;
}

function formatValue(value) {
  if (value == null) return "—";
  const num = Number(value);
  if (!Number.isFinite(num)) return "—";
  return num.toLocaleString();
}

function setStatus(el, message, tone) {
  if (!el) return;
  el.textContent = message || "";
  if (tone) el.setAttribute("data-tone", tone);
  else el.removeAttribute("data-tone");
}

async function sha256Hex(text) {
  const data = new TextEncoder().encode(text);
  const digest = await crypto.subtle.digest("SHA-256", data);
  return Array.from(new Uint8Array(digest))
    .map((b) => b.toString(16).padStart(2, "0"))
    .join("");
}

async function loadExpectedHash() {
  const url = resolveDocsDataUrl("admin-gate.json");
  const res = await fetch(url, { cache: "no-store" });
  if (!res.ok) throw new Error("Could not load admin-gate.json (" + res.status + ")");
  const json = await res.json();
  const hash = String(json.passphraseSha256 || "").trim().toLowerCase();
  if (!/^[a-f0-9]{64}$/.test(hash)) throw new Error("admin-gate.json has no valid passphraseSha256");
  return hash;
}

function isUnlocked() {
  try {
    return sessionStorage.getItem(UNLOCK_KEY) === "1";
  } catch {
    return false;
  }
}

function setUnlocked(on) {
  try {
    if (on) sessionStorage.setItem(UNLOCK_KEY, "1");
    else sessionStorage.removeItem(UNLOCK_KEY);
  } catch {
    /* ignore */
  }
}

function showConsole(show) {
  $("gate").classList.toggle("admin-hidden", show);
  $("console").classList.toggle("admin-hidden", !show);
}

function escapeHtml(s) {
  return String(s)
    .replace(/&/g, "&amp;")
    .replace(/</g, "&lt;")
    .replace(/>/g, "&gt;")
    .replace(/"/g, "&quot;");
}

function renderStats(stats) {
  const tbody = $("stats-rows");
  const mods = stats?.mods || {};
  const rows = Object.keys(mods).sort();
  if (!rows.length) {
    tbody.innerHTML = "<tr><td colspan=\"4\">No mods in response.</td></tr>";
  } else {
    tbody.innerHTML = rows
      .map((id) => {
        const m = mods[id];
        return (
          "<tr>" +
          "<td><b>" +
          escapeHtml(m.name || id) +
          "</b></td>" +
          "<td>" +
          formatValue(m.subscriptions) +
          "</td>" +
          "<td>" +
          formatValue(m.favorited) +
          "</td>" +
          "<td>" +
          formatValue(m.views) +
          "</td>" +
          "</tr>"
        );
      })
      .join("");
    const total = stats.site_total || {};
    tbody.innerHTML +=
      "<tr>" +
      "<td><b>Total</b></td>" +
      "<td>" +
      formatValue(total.subscriptions) +
      "</td>" +
      "<td>" +
      formatValue(total.favorited) +
      "</td>" +
      "<td>" +
      formatValue(total.views) +
      "</td>" +
      "</tr>";
  }

  $("stats-json").value = JSON.stringify(stats, null, 2) + "\n";
}

async function fetchLiveJson() {
  const res = await fetch(LIVE_JSON + "?t=" + Date.now(), { cache: "no-store" });
  if (!res.ok) throw new Error("live.json HTTP " + res.status);
  return res.json();
}

async function fetchStaticFallback() {
  const res = await fetch(resolveDocsDataUrl("stats-cache.json"), { cache: "no-store" });
  if (!res.ok) throw new Error("cache HTTP " + res.status);
  return res.json();
}

function fetchedLabel(stats) {
  const d = stats?.lastFetched ? new Date(stats.lastFetched) : null;
  if (!d || Number.isNaN(d.valueOf())) return "unknown time";
  return d.toLocaleString();
}

async function loadLive({ silentUnlock = false } = {}) {
  const status = $("console-status");
  const btn = $("btn-reload");
  if (btn) btn.disabled = true;
  setStatus(status, silentUnlock ? "Loading live.json…" : "Reloading live.json…");
  try {
    const stats = await fetchLiveJson();
    renderStats(stats);
    setStatus(
      status,
      "live.json from " + fetchedLabel(stats) + ".",
      "ok"
    );
  } catch (err) {
    try {
      const fallback = await fetchStaticFallback();
      renderStats(fallback);
      setStatus(
        status,
        "live.json failed (" +
          (err.message || err) +
          "). Showing docs/data/stats-cache.json.",
        "error"
      );
    } catch {
      setStatus(status, "Load failed: " + (err.message || err), "error");
    }
  } finally {
    if (btn) btn.disabled = false;
  }
}

async function onUnlock(event) {
  event.preventDefault();
  const status = $("gate-status");
  setStatus(status, "Checking…");
  try {
    const expected = await loadExpectedHash();
    const given = await sha256Hex($("passphrase").value);
    if (given !== expected) {
      setStatus(status, "Passphrase did not match.", "error");
      return;
    }
    setUnlocked(true);
    $("passphrase").value = "";
    showConsole(true);
    await loadLive({ silentUnlock: true });
  } catch (err) {
    setStatus(status, String(err.message || err), "error");
  }
}

function onLock() {
  setUnlocked(false);
  showConsole(false);
  setStatus($("gate-status"), "Locked.", "ok");
}

document.addEventListener("DOMContentLoaded", () => {
  $("unlock-form").addEventListener("submit", onUnlock);
  $("btn-reload").addEventListener("click", () => loadLive());
  $("btn-lock").addEventListener("click", onLock);

  if (isUnlocked()) {
    showConsole(true);
    loadLive({ silentUnlock: true });
  }
});
