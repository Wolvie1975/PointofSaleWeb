(function () {
  "use strict";
  var esc = UI.esc, $ = UI.$;
  var shell = UI.staffShell("calendar");
  if (!shell) return;
  var main = shell.main;
  var today = HH.today();
  var sel = UI.qs("date");
  if (!sel || !/^\d{4}-\d{2}-\d{2}$/.test(sel)) sel = today;
  var y = +sel.slice(0, 4), m = +sel.slice(5, 7);
  var DOW = ["Sun", "Mon", "Tue", "Wed", "Thu", "Fri", "Sat"];

  main.innerHTML =
    '<div class="cols">' +
    '<section class="main-col" aria-labelledby="month-h" style="flex:3 1 30rem">' +
    '<div class="page-head"><h1 id="month-h"></h1>' +
    '<button type="button" class="btn sm" id="prev" aria-label="Previous month">‹</button>' +
    '<button type="button" class="btn sm" id="tod">Today</button>' +
    '<button type="button" class="btn sm" id="next" aria-label="Next month">›</button></div>' +
    '<div class="scal" id="grid"></div>' +
    '<p class="meta">Closed Tue, Thu, Fri. Dashed days are fully blocked. Clients only ever see blocked times as “Unavailable”.</p>' +
    "</section>" +
    '<section class="side-col" id="day" aria-labelledby="day-h" aria-live="polite" style="flex:2 1 20rem"></section>' +
    "</div>";

  function renderMonth() {
    $("#month-h").textContent = HH.fmtMonth(y, m);
    var days = HH.staffMonth(y, m);
    var html = DOW.map(function (d) { return '<span class="dow" aria-hidden="true">' + d + "</span>"; }).join("");
    for (var i = 0; i < HH.weekday(days[0].date); i++) html += '<span class="cell empty-cell" aria-hidden="true"></span>';
    days.forEach(function (d) {
      var n = +d.date.slice(8);
      var cls = "cell" + (d.closed ? " closed" : "") + (d.past ? " past" : "") + (d.fullBlock ? " blocked" : "") + (d.date === sel ? " on" : "");
      var label = d.closed ? "Closed" : d.fullBlock ? "Blocked" : d.count ? d.count + " booked" : "";
      if (!d.closed && !d.fullBlock && d.partBlock) label += (label ? " · " : "") + "Block";
      var dots = "";
      for (var k = 0; k < Math.min(d.count, 4); k++) dots += "<i></i>";
      var aria = HH.fmtDateLong(d.date) + (label ? ", " + label : "") + (d.unpaid ? ", " + d.unpaid + " unpaid" : "");
      html += '<button type="button" class="' + cls + '" data-date="' + d.date + '" aria-pressed="' + (d.date === sel) + '" aria-label="' + esc(aria) + '">' +
        '<span class="top">' + (d.today ? "Today" : "") + '</span><span class="num">' + n + "</span>" +
        '<small class="long">' + esc(label) + '</small><span class="dots" aria-hidden="true">' + dots + "</span>" +
        '<span class="due">' + (d.unpaid ? d.unpaid + " unpaid" : "") + "</span></button>";
    });
    $("#grid").innerHTML = html;
  }

  function renderDay() {
    var day = HH.staffDay(sel);
    var fullBlock = day.blocks.some(function (b) { return b.allDay; });
    var canBlock = !day.closed && HH.dayNum(sel) >= HH.dayNum(today) && !fullBlock;
    var summary = day.closed ? "Closed" : day.appts.length + " appointment" + (day.appts.length === 1 ? "" : "s") +
      (day.blocks.length ? " · " + day.blocks.length + " block" + (day.blocks.length === 1 ? "" : "s") : "") +
      " · " + HH.fmtRange(day.hours.open, day.hours.close);
    var items = day.rows.filter(function (r) { return r.kind === "appt" || r.kind === "block"; }).map(function (r) {
      if (r.kind === "block") {
        var b = r.block;
        return '<li class="blockrow"><span class="t">' + (b.allDay ? "All day" : HH.fmtTime(b.start)) + '</span><span class="who"><strong>Blocked · ' + (b.allDay ? "whole day" : esc(HH.fmtRange(b.start, b.end))) + "</strong><span>" + esc(b.reason) + ' · private</span></span><span class="acts"><button type="button" class="btn sm" data-remove="' + b.id + '">Remove</button></span></li>';
      }
      var a = r.appt;
      return '<li><span class="t">' + HH.fmtTime(a.start) + '</span><span class="who"><a href="staff-clients.html?id=' + a.clientId + '" style="color:var(--text);font-weight:700">' + esc(a.clientName) + "</a><span>" + esc(a.svcLine) + "</span></span>" +
        '<span class="acts">' + UI.badge(a) + (a.upcoming && !a.paid ? "" : UI.paidButton(a)) + "</span></li>";
    }).join("");
    var empty = day.closed ? '<p class="empty">Closed this day. No appointments.</p>' : !items ? '<p class="empty">No appointments booked yet.</p>' : "";
    $("#day").innerHTML =
      '<div class="page-head"><div><h2 id="day-h">' + esc(HH.fmtDateLong(sel)) + '</h2><p class="meta">' + esc(summary) + "</p></div>" +
      (canBlock ? '<button type="button" class="btn sm primary" id="block-btn">Block time</button>' : "") + "</div>" +
      empty + (items ? '<ul class="agenda">' + items + "</ul>" : "");

    var bb = $("#block-btn"); if (bb) bb.addEventListener("click", function () { openBlock(day); });
    UI.$all("[data-remove]", $("#day")).forEach(function (btn) {
      btn.addEventListener("click", function () {
        HH.removeBlock(btn.dataset.remove);
        refresh();
        var b2 = $("#block-btn"); if (b2) b2.focus();
      });
    });
    UI.wirePaid($("#day"), function (id) { return day.appts.find(function (a) { return a.id === id; }); }, function () { shell.refreshNav(); refresh(); });
  }

  function refresh() { renderMonth(); renderDay(); }

  $("#grid").addEventListener("click", function (e) {
    var b = e.target.closest("[data-date]"); if (!b) return;
    sel = b.dataset.date;
    history.replaceState(null, "", "staff-calendar.html?date=" + sel);
    refresh();
    var again = $('[data-date="' + sel + '"]'); if (again) again.focus();
    if (window.matchMedia("(max-width: 999px)").matches) $("#day").scrollIntoView({ behavior: "smooth", block: "start" });
  });
  $("#prev").addEventListener("click", function () { if (--m < 1) { m = 12; y--; } renderMonth(); });
  $("#next").addEventListener("click", function () { if (++m > 12) { m = 1; y++; } renderMonth(); });
  $("#tod").addEventListener("click", function () { sel = today; y = +today.slice(0, 4); m = +today.slice(5, 7); history.replaceState(null, "", "staff-calendar.html"); refresh(); });

  // ---------- Block time ----------
  function openBlock(day) {
    var h = day.hours;
    var s = Math.min(Math.max(840, h.open), h.close - 90);
    if (s < h.open) s = h.open;
    var st = { allDay: false, start: s, end: Math.min(s + 90, h.close), reason: null };

    var body =
      '<div class="seg" role="radiogroup" aria-label="How much of the day">' +
      '<button type="button" class="choice" role="radio" data-mode="part">Part of the day</button>' +
      '<button type="button" class="choice" role="radio" data-mode="all">All day</button></div>' +
      '<div id="b-part" style="display:flex;flex-wrap:wrap;gap:1rem 2rem">' +
      '<div class="field"><span class="label" id="from-l">From</span><div class="stepper" role="group" aria-labelledby="from-l">' +
      '<button type="button" class="btn" data-step="s-" aria-label="From 30 minutes earlier">‹</button><span class="val" id="s-val" aria-live="polite"></span>' +
      '<button type="button" class="btn" data-step="s+" aria-label="From 30 minutes later">›</button></div></div>' +
      '<div class="field"><span class="label" id="until-l">Until</span><div class="stepper" role="group" aria-labelledby="until-l">' +
      '<button type="button" class="btn" data-step="e-" aria-label="Until 30 minutes earlier">‹</button><span class="val" id="e-val" aria-live="polite"></span>' +
      '<button type="button" class="btn" data-step="e+" aria-label="Until 30 minutes later">›</button></div></div></div>' +
      '<div class="field"><span class="label" id="reason-l">Reason <span class="muted" style="font-weight:400">· private, clients only see “Unavailable”</span></span>' +
      '<div class="seg" role="radiogroup" aria-labelledby="reason-l">' +
      HH.REASONS.map(function (r) { return '<button type="button" class="choice" role="radio" data-reason="' + r + '">' + r + "</button>"; }).join("") +
      "</div></div>" +
      '<div id="b-clash" class="notice warn" role="status" hidden></div>';

    var dlg = UI.openDialog({
      title: "Block time",
      sub: HH.fmtDateLong(day.date) + " · open " + HH.fmtRange(h.open, h.close),
      body: body,
      actions: [{ label: "Cancel" }, { label: "Block", primary: true, id: "b-save", onClick: save }],
      onOpen: function (d) {
        d.addEventListener("click", function (e) {
          var t = e.target.closest("[data-mode],[data-step],[data-reason]"); if (!t) return;
          if (t.dataset.mode) st.allDay = t.dataset.mode === "all";
          if (t.dataset.reason) st.reason = t.dataset.reason;
          if (t.dataset.step === "s-" && st.start - 30 >= h.open) st.start -= 30;
          if (t.dataset.step === "s+" && st.start + 30 < h.close) { st.start += 30; if (st.end <= st.start) st.end = st.start + 30; }
          if (t.dataset.step === "e-" && st.end - 30 > st.start) st.end -= 30;
          if (t.dataset.step === "e+" && st.end + 30 <= h.close) st.end += 30;
          update(d);
        });
        update(d);
      },
      onClose: function () { var b = $("#block-btn"); if (b) b.focus(); }
    });

    function update(d) {
      UI.$all("[data-mode]", d).forEach(function (b) {
        var on = (b.dataset.mode === "all") === st.allDay;
        b.classList.toggle("on", on); b.setAttribute("aria-checked", on);
        b.textContent = (on ? "✓ " : "") + (b.dataset.mode === "all" ? "All day" : "Part of the day");
      });
      UI.$all("[data-reason]", d).forEach(function (b) {
        var on = b.dataset.reason === st.reason;
        b.classList.toggle("on", on); b.setAttribute("aria-checked", on);
        b.textContent = (on ? "✓ " : "") + b.dataset.reason;
      });
      $("#b-part", d).hidden = st.allDay;
      $("#s-val", d).textContent = HH.fmtTime(st.start);
      $("#e-val", d).textContent = HH.fmtTime(st.end);
      $('[data-step="s-"]', d).disabled = st.start - 30 < h.open;
      $('[data-step="s+"]', d).disabled = st.start + 30 >= h.close;
      $('[data-step="e-"]', d).disabled = st.end - 30 <= st.start;
      $('[data-step="e+"]', d).disabled = st.end + 30 > h.close;
      var clash = HH.blockOverlaps(day.date, st.allDay, st.start, st.end);
      var cbox = $("#b-clash", d);
      cbox.hidden = !clash.length;
      if (clash.length) cbox.innerHTML = "<strong>Overlaps a booking:</strong> " + clash.map(function (c) { return esc(c.clientName) + " at " + HH.fmtTime(c.start); }).join(", ") + ". Their booking stays. Contact them if you need to move it.";
      var save = $("#b-save", d);
      save.textContent = st.allDay ? "Block the whole day" : "Block " + HH.fmtTime(st.start) + " – " + HH.fmtTime(st.end);
      save.disabled = !st.reason;
    }
    function save(close) {
      HH.addBlock(day.date, st.allDay, st.start, st.end, st.reason);
      close();
      refresh();
    }
    return dlg;
  }

  refresh();
})();
