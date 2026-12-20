"use strict";
const $ = (id) => document.getElementById(id),
  all = (q) => [...document.querySelectorAll(q)];
const icons = {
  archive: "M3 4h18v5H3zM5 9v11h14V9M10 13h4",
  help: "M22 12A10 10 0 1 1 2 12a10 10 0 0 1 20 0M9 9a3 3 0 1 1 4.5 2.6c-1 .6-1.5.9-1.5 2.4M12 17h.01",
  plus: "M12 5v14M5 12h14",
  cross: "M6 6l12 12M18 6 6 18",
  grid: "M4 4h6v6H4zM14 4h6v6h-6zM4 14h6v6H4zM14 14h6v6h-6z",
  list: "M8 6h13M8 12h13M8 18h13M3 6h.5M3 12h.5M3 18h.5",
  tile: "M5 4h14q2 0 2 2v12q0 2-2 2H5q-2 0-2-2V6q0-2 2-2zM12 4v16",
  lock: "M6 10h12q2 0 2 2v7q0 2-2 2H6q-2 0-2-2v-7q0-2 2-2zM7 10V8a5 5 0 0 1 10 0v2M12 14v3",
  more: "M5 12h.02M12 12h.02M19 12h.02",
  open: "M7 17 18 6M7 6h11v11",
  focus: "M9 4H4v5M15 4h5v5M4 15v5h5M20 15v5h-5M9 12h6M12 9v6",
};
const icon = (n) =>
  '<svg aria-hidden="true" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="' +
  (n === "more" ? 3.2 : 1.8) +
  '" stroke-linecap="round" stroke-linejoin="round"><path d="' +
  icons[n] +
  '"/></svg>';
all("[data-icon]").forEach((e) =>
  e.insertAdjacentHTML("afterbegin", icon(e.dataset.icon)),
);
const send = (action, other = {}) =>
  window.chrome.webview.postMessage({ action, ...other });
let sessions = [],
  filter = "All",
  view = localStorage.view === "list" ? "list" : "grid",
  editing = null,
  provider = "ChatGPT",
  timer,
  infoMode;
const pressed = (b, v) => b.setAttribute("aria-pressed", String(v));
function waves(app) {
  let s =
    '<svg class="waves" viewBox="0 0 460 112" preserveAspectRatio="none" fill="none" stroke="currentColor" stroke-width=".76" aria-hidden="true">';
  for (let i = 0; i < 25; i++) {
    const t = i / 24;
    const d =
      app === "ChatGPT"
        ? "M120 " +
          (96 + 80 * t) +
          " C240 " +
          (172 - 135 * t) +
          " 300 " +
          (-48 + 155 * t) +
          " 397 " +
          (54 + 65 * t) +
          " S500 " +
          (60 - 74 * t) +
          " 535 10"
        : "M125 " +
          (80 + 68 * t) +
          " C252 " +
          (159 - 47 * t) +
          " 301 " +
          (118 - 175 * t) +
          " 394 " +
          (48 + 55 * t) +
          " S490 " +
          (11 + 115 * t) +
          " 540 38";
    s += '<path d="' + d + '"/>';
  }
  return s + "</svg>";
}
function render() {
  const active = sessions.filter((x) => !x.archived),
    open = active.filter((x) => x.status === "Open").length;
  $("summary").innerHTML =
    active.length +
    " saved " +
    (active.length === 1 ? "session" : "sessions") +
    "<b>·</b>" +
    open +
    " open";
  $("tile").disabled = open < 2;
  $("tile").title =
    open < 2
      ? "Open two or more sessions to tile windows"
      : "Arrange all open sessions on this screen";
  const filters = $("filters");
  filters.replaceChildren();
  for (const app of ["All", "ChatGPT", "Claude"]) {
    const b = document.createElement("button");
    b.innerHTML =
      app +
      " <em>" +
      active.filter((x) => app === "All" || x.app === app).length +
      "</em>";
    pressed(b, app === filter);
    b.onclick = () => {
      filter = app;
      render();
    };
    filters.append(b);
  }
  for (const v of ["grid", "list"]) pressed($(v), v === view);
  const cards = $("cards");
  cards.className = view;
  cards.replaceChildren();
  for (const s of active.filter((x) => filter === "All" || x.app === filter)) {
    const a = document.createElement("article");
    a.className = s.app;
    a.dataset.id = s.id;
    const open = s.status === "Open",
      closed = s.status === "Closed",
      starting = s.status === "Opening";
    a.innerHTML =
      '<div class="identity">' +
      waves(s.app) +
      '<div class="stamp"><i class="logo ' +
      s.app +
      '"></i></div><div class="names"><h3></h3><small>' +
      s.app +
      ' Desktop</small></div></div><div class="bottom"><span class="status ' +
      (open ? "open" : closed ? "closed" : starting ? "opening" : "tray") +
      '">' +
      s.status +
      '</span><button class="launch">' +
      (starting
        ? "Opening…"
        : (closed ? "Open" : open ? "Focus" : "Show") +
          icon(closed ? "open" : "focus")) +
      '</button></div><button class="more icon quiet" title="Rename or archive">' +
      icon("more") +
      "</button>";
    const title = a.querySelector("h3");
    title.textContent = title.title = s.name;
    const more = a.querySelector(".more");
    more.setAttribute("aria-label", "Manage " + s.name);
    more.onclick = () => edit(s);
    const b = a.querySelector(".launch");
    b.disabled = starting;
    b.setAttribute("aria-label", b.textContent + " " + s.name);
    b.onclick = () => send("open", { id: s.id });
    cards.append(a);
  }
  if (!cards.children.length)
    cards.innerHTML =
      '<div class="empty"><h3>No sessions here yet</h3><p>Choose New session to add a desktop profile.</p></div>';
  if (infoMode === "archive" && $("info").open) archive();
}
function suggestion(app) {
  let n = 1;
  while (
    sessions.some((x) => x.name.toLowerCase() === (app + " " + n).toLowerCase())
  )
    n++;
  return app + " " + n;
}
function select(app) {
  const auto =
    !$("label").value.trim() || $("label").value === suggestion(provider);
  provider = app;
  all("[data-provider]").forEach((b) => pressed(b, b.dataset.provider === app));
  if (auto) $("label").value = suggestion(app);
}
function edit(s) {
  editing = s || null;
  $("title").textContent = s ? "Manage session" : "New session";
  $("label").value = s ? s.name : "";
  $("picker").hidden = !!s;
  $("hide").hidden = !s;
  $("save").textContent = s ? "Save changes" : "Create session";
  $("hint").textContent = s
    ? "Renaming keeps this profile. Archiving hides it and keeps its data on this PC."
    : "Creates a separate profile. The app will launch when you choose Open.";
  select(s ? s.app : filter === "All" ? "ChatGPT" : filter);
  if (s) $("label").value = s.name;
  $("editor").showModal();
  $("label").focus();
  $("label").select();
}
function archive() {
  infoMode = "archive";
  $("infoTitle").textContent = "Archived sessions";
  const list = $("details");
  list.innerHTML =
    "<p>Archived profiles stay on this PC. Restore a profile to use it again.</p>";
  for (const s of sessions.filter((x) => x.archived)) {
    const row = document.createElement("div");
    row.className = "archived";
    row.innerHTML =
      '<i class="logo ' + s.app + '"></i><span></span><button>Restore</button>';
    row.querySelector("span").textContent = s.name;
    row.querySelector("button").onclick = () => send("restore", { id: s.id });
    list.append(row);
  }
  if (!list.querySelector("div"))
    list.innerHTML = "<p>You have no archived sessions.</p>";
  if (!$("info").open) $("info").showModal();
}
function help() {
  infoMode = "help";
  $("infoTitle").textContent = "How Parallel works";
  $("details").innerHTML =
    "<b>Open a separate account</b><p>Choose Open and sign in inside the installed desktop app. Finish one sign-in before starting the next. If your browser asks, select the account you want. Use the three dots to name a session.</p><b>Keep your usual setup</b><p>Start ChatGPT and Claude normally to use your regular profiles. Parallel only launches extra profiles on request. Closing Parallel leaves those apps running. To stop one, quit from its own app menu.</p><b>Local storage</b><p>Profiles live under %LOCALAPPDATA%\\ParallelSessions on this Windows account. They share access to your PC and files. Sign out in the desktop app before archiving if you want to end a login.</p><p>Parallel 1.0 · Independent launcher. App updates may affect profile support. Brand icons by Simple Icons. All marks belong to their owners.</p>";
  for (const [n, f] of [
    ["Inter font license", "font"],
    ["WebView2 license", "webview-license"],
    ["WebView2 notices", "webview-notice"],
  ]) {
    const d = document.createElement("details");
    d.innerHTML = "<summary>" + n + "</summary><pre></pre>";
    d.ontoggle = async () => {
      if (d.open)
        d.querySelector("pre").textContent = await (
          await fetch(f + ".txt")
        ).text();
    };
    $("details").append(d);
  }
  $("info").showModal();
}
function error(msg) {
  const t = $("toast");
  clearTimeout(timer);
  (document.querySelector("dialog[open]") || document.body).append(t);
  t.textContent = msg;
  t.hidden = false;
  timer = setTimeout(() => (t.hidden = true), 6500);
}
$("create").onclick = () => edit();
$("archive").onclick = archive;
$("help").onclick = help;
$("tile").onclick = () => send("tile");
for (const v of ["grid", "list"])
  $(v).onclick = () => {
    localStorage.view = view = v;
    render();
  };
all("[data-provider]").forEach(
  (b) => (b.onclick = () => select(b.dataset.provider)),
);
all("[data-close]").forEach(
  (b) => (b.onclick = () => b.closest("dialog").close()),
);
all("dialog").forEach(
  (d) =>
    (d.onclose = () => {
      $("toast").hidden = true;
      document.body.append($("toast"));
    }),
);
$("hide").onclick = () => send("archive", { id: editing.id });
$("editForm").onsubmit = (e) => {
  e.preventDefault();
  send(editing ? "rename" : "create", {
    app: provider,
    id: editing?.id || "",
    name: $("label").value.trim(),
  });
};
window.chrome.webview.addEventListener("message", (e) => {
  const m = e.data;
  if (m.type === "state") {
    sessions = m.sessions;
    render();
  }
  if (m.type === "error") error(m.message);
  if (m.type === "ok") {
    if (["rename", "archive", "create"].includes(m.action)) $("editor").close();
    if (m.action === "create" || m.action === "restore") {
      filter = "All";
      render();
    }
    if (m.action === "create")
      $("cards").lastElementChild.scrollIntoView({ block: "nearest" });
  }
});
send("ready");
