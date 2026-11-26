(function () {
  "use strict";
  var esc = UI.esc, $ = UI.$;
  UI.publicHeader({ minimal: true, back: true });
  UI.publicFooter();

  var today = HH.today();
  var st = {
    serviceId: null, minutes: null,
    y: +today.slice(0, 4), m: +today.slice(5, 7),
    date: null, start: null
  };
  var DOW = ["Sun", "Mon", "Tue", "Wed", "Thu", "Fri", "Sat"];

  function len() { return st.minutes || 30; }

  // ---------- Step 1 ----------
  function renderServices() {
    $("#svc-pick").innerHTML = HH.SERVICES.map(function (s) {
      var on = s.id === st.serviceId;
      return '<button type="button" class="svc-btn' + (on ? " on" : "") + '" aria-pressed="' + on + '" data-svc="' + s.id + '">' +
        '<span class="n">' + (on ? "✓ " : "") + esc(s.name) + '</span><span class="d">' + esc(s.desc) + "</span></button>";
    }).join("");
    var svc = HH.service(st.serviceId);
    $("#len-wrap").hidden = !svc;
    $("#lengths").innerHTML = svc ? svc.options.map(function (mins) {
      var on = mins === st.minutes;
      return '<button type="button" class="choice' + (on ? " on" : "") + '" aria-pressed="' + on + '" data-len="' + mins + '">' +
        "<span>" + (on ? "✓ " : "") + mins + ' min</span><span class="sub">' + HH.fmtPrice() + "</span></button>";
    }).join("") : "";
    $("#len-hint").hidden = !!st.minutes;
  }
  $("#svc-pick").addEventListener("click", function (e) {
    var b = e.target.closest("[data-svc]"); if (!b) return;
    st.serviceId = +b.dataset.svc;
    var svc = HH.service(st.serviceId);
    if (svc.options.indexOf(st.minutes) < 0) st.minutes = svc.options.length === 1 ? svc.options[0] : (svc.options.indexOf(60) >= 0 ? 60 : svc.options[0]);
    changedLength();
    var again = $('[data-svc="' + st.serviceId + '"]'); if (again) again.focus();
  });
  $("#lengths").addEventListener("click", function (e) {
    var b = e.target.closest("[data-len]"); if (!b) return;
    st.minutes = +b.dataset.len;
    changedLength();
    var again = $('[data-len="' + st.minutes + '"]'); if (again) again.focus();
  });
  // Changing service or length refetches availability and clears a time that no longer fits.
  function changedLength() {
    if (st.date && st.start) {
      var s = HH.slotsForDay(st.date, len()).find(function (x) { return x.start === st.start; });
      if (!s || s.status !== "open") st.start = null;
    }
    renderAll();
  }

  // ---------- Step 2 ----------
  function renderCalendar() {
    $("#month-h").textContent = HH.fmtMonth(st.y, st.m);
    $("#prev-m").disabled = st.y === +today.slice(0, 4) && st.m === +today.slice(5, 7);
    var days = HH.monthDays(st.y, st.m, len());
    var lead = HH.weekday(days[0].date);
    var html = DOW.map(function (d) { return '<span class="dow" aria-hidden="true">' + d + "</span>"; }).join("");
    for (var i = 0; i < lead; i++) html += "<span></span>";
    days.forEach(function (d) {
      var n = +d.date.slice(8);
      var label = HH.fmtDateLong(d.date);
      if (d.status === "past") html += '<button type="button" class="day off" disabled aria-label="' + label + ', past">' + n + "<small></small></button>";
      else if (d.status === "closed") html += '<button type="button" class="day off" disabled aria-label="' + label + ', closed">' + n + "<small>Closed</small></button>";
      else if (d.status === "full") html += '<button type="button" class="day full" disabled aria-label="' + label + ', full">' + n + "<small>Full</small></button>";
      else {
        var on = d.date === st.date, few = d.status === "limited";
        html += '<button type="button" class="day' + (few ? " few" : "") + (on ? " on" : "") + '" aria-pressed="' + on + '" data-date="' + d.date + '" aria-label="' + label + (few ? ", few left" : "") + '">' +
          n + "<small>" + (on ? "✓" : few ? "Few left" : "") + "</small></button>";
      }
    });
    $("#cal-grid").innerHTML = html;
  }
  $("#cal-grid").addEventListener("click", function (e) {
    var b = e.target.closest("[data-date]"); if (!b) return;
    st.date = b.dataset.date; st.start = null;
    renderAll();
    var again = $('[data-date="' + st.date + '"]'); if (again) again.focus();
  });
  $("#prev-m").addEventListener("click", function () { if (--st.m < 1) { st.m = 12; st.y--; } pickDefaultDay(); renderAll(); });
  $("#next-m").addEventListener("click", function () { if (++st.m > 12) { st.m = 1; st.y++; } pickDefaultDay(); renderAll(); });

  function pickDefaultDay() {
    var d = HH.monthDays(st.y, st.m, len()).find(function (x) { return x.status === "open" || x.status === "limited"; });
    st.date = d ? d.date : null; st.start = null;
  }

  function renderSlots() {
    if (!st.date) {
      $("#day-h").textContent = "No open days this month";
      $("#slots").innerHTML = '<p class="muted">Try the next month.</p>';
      return;
    }
    $("#day-h").textContent = HH.fmtDateLong(st.date);
    var slots = HH.slotsForDay(st.date, len());
    $("#slots").innerHTML = slots.map(function (s) {
      if (s.status !== "open") return '<span class="slot na"><s aria-hidden="true">' + s.label + '</s><small aria-hidden="true">Unavailable</small><span class="sr-only">' + s.label + ", unavailable</span></span>";
      var on = s.start === st.start;
      return '<button type="button" class="slot' + (on ? " on" : "") + '" aria-pressed="' + on + '" data-start="' + s.start + '">' + (on ? "✓ " : "") + s.label + "</button>";
    }).join("");
  }
  $("#slots").addEventListener("click", function (e) {
    var b = e.target.closest("[data-start]"); if (!b) return;
    st.start = b.dataset.start;
    $("#book-error").hidden = true;
    renderSlots(); renderSummary();
    var again = $('[data-start="' + st.start + '"]'); if (again) again.focus();
  });

  // ---------- Summary ----------
  function details() { return { name: $("#w-name").value, phone: $("#w-phone").value, email: $("#w-email").value }; }
  function missing() {
    var d = details();
    if (!st.serviceId) return "Pick a treatment";
    if (!st.start) return "Pick a time";
    if (!d.name.trim()) return "Add your name";
    var bad = HH.validContact(d.name, d.phone, d.email);
    if (bad) return bad.indexOf("email doesn't") >= 0 ? "Check your email" : "Add a phone or email";
    return "";
  }
  function renderSummary() {
    var svc = HH.service(st.serviceId);
    var when = st.date && st.start ? HH.fmtDateShort(st.date) + " at " + HH.fmtTime(HH.parseHM(st.start)) : "—";
    $("#summary").innerHTML =
      "<dt>Treatment</dt><dd>" + (svc ? esc(svc.name + ", " + st.minutes + " min") : "—") + "</dd>" +
      "<dt>When</dt><dd>" + esc(when) + "</dd>" +
      "<dt>With</dt><dd>Lindsey</dd>" +
      "<dt>Price</dt><dd>" + (svc ? HH.fmtPrice() : "—") + "</dd>";
    var m = missing();
    $("#confirm").disabled = !!m;
    $("#missing").textContent = m;
  }
  ["#w-name", "#w-phone", "#w-email"].forEach(function (id) { $(id).addEventListener("input", renderSummary); });

  $("#confirm").addEventListener("click", function () {
    var d = details();
    try {
      var b = HH.createBooking({ serviceId: st.serviceId, minutes: st.minutes, date: st.date, start: st.start, name: d.name, phone: d.phone, email: d.email });
      try { sessionStorage.setItem("hh-sent:" + b.token, d.email.trim() || d.phone.trim()); } catch (e) { /* ignore */ }
      location.href = "booked.html?t=" + encodeURIComponent(b.token);
    } catch (err) {
      var box = $("#book-error");
      box.textContent = err.message || "Something went wrong. Please try again.";
      box.hidden = false;
      if (err.code === "slot_taken") { st.start = null; renderAll(); }
      box.focus && box.setAttribute("tabindex", "-1");
    }
  });

  function renderAll() { renderServices(); renderCalendar(); renderSlots(); renderSummary(); }

  // Start: a day from ?date= (Home's "next open times"), else the first open day this month or next.
  var want = UI.qs("date");
  if (want && /^\d{4}-\d{2}-\d{2}$/.test(want)) { st.y = +want.slice(0, 4); st.m = +want.slice(5, 7); st.date = want; }
  else {
    pickDefaultDay();
    if (!st.date) { if (++st.m > 12) { st.m = 1; st.y++; } pickDefaultDay(); }
  }
  renderAll();
})();
