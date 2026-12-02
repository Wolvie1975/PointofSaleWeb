/* Shared UI helpers: escaping, public header/footer, staff shell, dialogs. */
(function () {
  "use strict";

  function esc(s) {
    return String(s == null ? "" : s).replace(/[&<>"']/g, function (c) {
      return { "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;", "'": "&#39;" }[c];
    });
  }
  function $(sel, root) { return (root || document).querySelector(sel); }
  function $all(sel, root) { return Array.prototype.slice.call((root || document).querySelectorAll(sel)); }
  function qs(name) { return new URLSearchParams(location.search).get(name); }

  // ---------- Dialog (native <dialog>: focus stays inside, Esc closes) ----------
  /**
   * openDialog({ title, sub, body: html, actions: [{label, primary, disabled, id, onClick(close)}], onOpen(dlg), onClose() })
   * On phones the CSS turns it into a bottom sheet.
   */
  function openDialog(opts) {
    var d = document.createElement("dialog");
    d.className = "dlg";
    d.setAttribute("aria-labelledby", "dlg-title");
    d.innerHTML =
      '<div class="dlg-body">' +
      '<div><h2 id="dlg-title">' + esc(opts.title) + "</h2>" + (opts.sub ? '<p class="muted" style="margin-top:0.3rem">' + esc(opts.sub) + "</p>" : "") + "</div>" +
      (opts.body || "") +
      '<div class="dlg-actions">' +
      (opts.actions || []).map(function (a, i) {
        return '<button type="button" class="btn' + (a.primary ? " primary" : "") + '" data-i="' + i + '"' + (a.id ? ' id="' + a.id + '"' : "") + (a.disabled ? " disabled" : "") + ">" + esc(a.label) + "</button>";
      }).join("") +
      "</div></div>";
    document.body.appendChild(d);
    function close() { if (d.open) d.close(); }
    d.addEventListener("close", function () { d.remove(); if (opts.onClose) opts.onClose(); });
    d.addEventListener("click", function (e) {
      if (e.target === d) { close(); return; } // tap on the backdrop
      var b = e.target.closest("[data-i]");
      if (b && !b.disabled) { var a = opts.actions[+b.dataset.i]; if (a.onClick) a.onClick(close); else close(); }
    });
    d.showModal();
    if (opts.onOpen) opts.onOpen(d);
    return { el: d, close: close };
  }

  // ---------- Public chrome ----------
  var PHONE = "[PHONE]", ADDRESS = "[ADDRESS]", EMAIL = "[EMAIL]";

  function publicHeader(opts) {
    opts = opts || {};
    var h = document.createElement("header");
    h.className = "site-header";
    var nav = opts.minimal
      ? (opts.back ? '<nav class="site-nav" aria-label="Main"><a href="index.html">‹ Back to home</a></nav>' : "")
      : '<nav class="site-nav" aria-label="Main">' +
        '<a href="index.html#services">Services</a><a href="index.html#visit">Hours &amp; location</a><a href="index.html#lindsey">About Lindsey</a>' +
        '<a class="btn primary" href="book.html">Book a massage</a></nav>';
    var phone = opts.minimal
      ? (opts.back ? '<div class="phone-actions"><a href="index.html">‹ Home</a></div>' : "")
      : '<div class="phone-actions"><a class="btn primary sm" href="book.html">Book</a>' +
        '<button type="button" class="btn icon" id="menu-btn" aria-label="Menu" aria-haspopup="dialog">' +
        '<svg aria-hidden="true" width="20" height="20" viewBox="0 0 20 20" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round"><path d="M3 5h14M3 10h14M3 15h14"/></svg></button></div>';
    h.innerHTML = '<div class="wrap"><a class="brand" href="index.html">Healing Hideaway</a>' + nav + phone + "</div>";
    document.body.prepend(h);
    var mb = $("#menu-btn", h);
    if (mb) mb.addEventListener("click", function () {
      openDialog({
        title: "Menu",
        body: '<nav class="sheet-nav" aria-label="Menu">' +
          '<a class="btn primary block" href="book.html">Book a massage</a>' +
          '<a class="btn block" href="index.html#services">Services</a>' +
          '<a class="btn block" href="index.html#visit">Hours &amp; location</a>' +
          '<a class="btn block" href="index.html#lindsey">About Lindsey</a></nav>',
        actions: [{ label: "Close" }],
        onOpen: function (d) { $all("a", d).forEach(function (a) { a.addEventListener("click", function () { d.close(); }); }); }
      });
    });
  }

  function publicFooter() {
    var f = document.createElement("footer");
    f.className = "site-footer";
    f.innerHTML = '<div class="wrap"><span class="brand-sm">Healing Hideaway</span><span class="grow">' + ADDRESS + " · " + PHONE + '</span><a href="staff-sign-in.html">Staff sign-in</a></div>';
    document.body.appendChild(f);
  }

  // ---------- Staff shell ----------
  var ICONS = {
    today: '<path d="M4 6h12M4 10h12M4 14h8"/>',
    calendar: '<rect x="3" y="4.5" width="14" height="12" rx="2"/><path d="M3 8.5h14M7 3v3M13 3v3"/>',
    clients: '<circle cx="8" cy="7.5" r="2.8"/><path d="M2.8 16c.9-2.6 2.8-4 5.2-4s4.3 1.4 5.2 4"/><path d="M13.5 5.2a2.6 2.6 0 0 1 0 4.8M15 12.3c1.2.6 2 1.8 2.4 3.7"/>',
    pay: '<rect x="2.5" y="5" width="15" height="10" rx="2"/><path d="M2.5 8.5h15M6 12h3"/>',
    schedule: '<circle cx="10" cy="10" r="7"/><path d="M10 6v4l2.5 2"/>'
  };
  function icon(name) {
    return '<svg class="ic" aria-hidden="true" width="22" height="22" viewBox="0 0 20 20" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round">' + ICONS[name] + "</svg>";
  }

  /** Redirects to sign-in without a session. Builds header + nav; returns the <main>. */
  function staffShell(section) {
    if (!HH.session()) {
      location.replace("staff-sign-in.html?next=" + encodeURIComponent(location.pathname.split("/").pop() + location.search));
      return null;
    }
    HH.touch();
    ["click", "keydown", "input"].forEach(function (ev) { document.addEventListener(ev, function () { HH.touch(); }, { passive: true }); });
    // Idle timeout: check every 30 s.
    setInterval(function () { if (!HH.session()) location.replace("staff-sign-in.html?expired=1"); }, 30000);

    var items = [
      { key: "today", href: "staff.html", label: "Today", short: "Today", icon: "today" },
      { key: "calendar", href: "staff-calendar.html", label: "Calendar", short: "Calendar", icon: "calendar" },
      { key: "clients", href: "staff-clients.html", label: "Clients", short: "Clients", icon: "clients" },
      { key: "pay", href: "staff-to-mark-paid.html", label: "To mark paid", short: "To pay", icon: "pay", count: true },
      { key: "schedule", href: "staff-schedule.html", label: "Schedule", short: "Schedule", icon: "schedule" }
    ];
    var current = items.find(function (i) { return i.key === section; });
    var top = document.createElement("header");
    top.className = "staff-top";
    top.innerHTML =
      '<a class="brand" href="index.html" title="Open the public website">Healing Hideaway</a>' +
      '<span class="where">Staff<span class="full"> · ' + esc(current.label) + "</span></span>" +
      '<span class="acct"><button type="button" class="btn sm" id="acct-btn">Sign out</button></span>';
    var body = document.createElement("div");
    body.className = "staff-body";
    var nav = document.createElement("nav");
    nav.className = "staff-nav";
    nav.setAttribute("aria-label", "Staff sections");
    var main = document.createElement("main");
    main.className = "staff-main";
    main.id = "main";
    body.appendChild(nav);
    body.appendChild(main);
    document.body.prepend(body);
    document.body.prepend(top);

    function renderNav() {
      var n = HH.toMarkPaid().count;
      nav.innerHTML = items.map(function (i) {
        var cnt = i.count && n ? '<span class="count" aria-label="' + n + ' to mark paid">' + n + "</span>" : "";
        return '<a class="btn" href="' + i.href + '"' + (i.key === section ? ' aria-current="page"' : "") + ">" + icon(i.icon) +
          '<span class="label-long">' + esc(i.label) + '</span><span class="label-short">' + esc(i.short) + "</span>" + cnt + "</a>";
      }).join("");
    }
    renderNav();
    $("#acct-btn", top).addEventListener("click", function () {
      openDialog({
        title: "Signed in as Lindsey",
        sub: "Staff sessions end after 30 minutes without activity.",
        actions: [{ label: "Cancel" }, { label: "Sign out", primary: true, onClick: function () { HH.signOut(); location.href = "staff-sign-in.html?signedout=1"; } }]
      });
    });
    document.title = "Staff · " + current.label + " · Healing Hideaway";
    return { main: main, refreshNav: renderNav };
  }

  function badge(b) {
    if (b.paid) return '<span class="badge paid">Paid</span>';
    if (b.upcoming) return '<span class="badge soon">Upcoming</span>';
    return '<span class="badge unpaid">Unpaid</span>';
  }

  /** The paid toggle. Payment itself is taken in the third-party app on Lindsey's phone. */
  function togglePaid(b, done) {
    if (b.paid) {
      openDialog({
        title: "Mark as unpaid?",
        sub: b.clientName + " · " + b.svcLine + " · " + HH.fmtDateShort(b.date) + ", " + HH.fmtTime(b.start),
        body: '<p class="muted">Use this if it was marked paid by mistake.</p>',
        actions: [{ label: "Cancel" }, { label: "Mark unpaid", primary: true, onClick: function (close) { HH.setPaid(b.id, false); close(); done(); } }]
      });
    } else {
      openDialog({
        title: "Payment taken?",
        sub: b.clientName + " · " + b.svcLine + " · " + HH.fmtDateShort(b.date) + ", " + HH.fmtTime(b.start) + " · " + b.price,
        body: '<p class="muted">Take payment on your phone first, then mark it paid here.</p>',
        actions: [{ label: "Cancel" }, { label: "Yes, mark paid", primary: true, onClick: function (close) { HH.setPaid(b.id, true); close(); done(); } }]
      });
    }
  }
  function paidButton(b, sm) {
    return '<button type="button" class="btn' + (sm === false ? "" : " sm") + '" data-paid="' + b.id + '">' + (b.paid ? "Mark unpaid" : "Mark paid") + "</button>";
  }
  /** Wires [data-paid] buttons inside root to the toggle. `lookup(id)` returns the booking view. */
  function wirePaid(root, lookup, done) {
    $all("[data-paid]", root).forEach(function (btn) {
      btn.addEventListener("click", function () { togglePaid(lookup(btn.dataset.paid), done); });
    });
  }

  // ---------- Add to calendar ----------
  function calendarButtons() {
    return '<a class="btn primary block" data-cal="ics" href="#" download="healing-hideaway-appointment.ics">Apple Calendar or Outlook</a>' +
      '<a class="btn block" data-cal="google" href="#" target="_blank" rel="noopener">Google Calendar</a>';
  }
  /** Points the calendar buttons at a .ics file and a Google Calendar link for appointment `a`. */
  function wireCalendar(root, a) {
    var blobUrl = URL.createObjectURL(new Blob([HH.icsFor(a)], { type: "text/calendar;charset=utf-8" }));
    $all('[data-cal="ics"]', root).forEach(function (el) { el.href = blobUrl; });
    $all('[data-cal="google"]', root).forEach(function (el) { el.href = HH.googleUrl(a); });
  }

  window.UI = {
    calendarButtons: calendarButtons, wireCalendar: wireCalendar,
    esc: esc, $: $, $all: $all, qs: qs, openDialog: openDialog,
    publicHeader: publicHeader, publicFooter: publicFooter, staffShell: staffShell,
    badge: badge, togglePaid: togglePaid, paidButton: paidButton, wirePaid: wirePaid, icon: icon,
    PHONE: PHONE, ADDRESS: ADDRESS, EMAIL: EMAIL
  };
})();
