(function () {
  "use strict";
  var esc = UI.esc, $ = UI.$;
  var shell = UI.staffShell("today");
  if (!shell) return;
  var main = shell.main;
  var today = HH.today();
  var date = UI.qs("date");
  if (!date || !/^\d{4}-\d{2}-\d{2}$/.test(date)) date = today;

  function go(d) { date = d; history.replaceState(null, "", d === today ? "staff.html" : "staff.html?date=" + d); render(); }

  function render() {
    var day = HH.staffDay(date), nowA = HH.nowAbs();
    var upNext = date === today
      ? day.appts.find(function (a) { return HH.abs(a.date, a.end) > nowA; }) || null
      : day.appts[0] || null;
    var unpaid = day.appts.filter(function (a) { return !a.paid && a.started; }).length;
    var head = HH.fmtDateLong(date);
    var summary = day.closed ? "Closed" : day.appts.length + " appointment" + (day.appts.length === 1 ? "" : "s") + (unpaid ? " · " + unpaid + " to mark paid" : "");

    var rows = day.rows.map(function (r) {
      if (r.kind === "lunch") return '<li class="gap"><span class="t">' + HH.fmtTime(r.at) + "</span><span>Lunch</span></li>";
      if (r.kind === "gap") return '<li class="gap"><span class="t">' + HH.fmtTime(r.at) + "</span><span>Open until " + HH.fmtTime(r.end) + "</span></li>";
      if (r.kind === "block") {
        var b = r.block;
        return '<li class="blockrow"><span class="t">' + (b.allDay ? "All day" : HH.fmtTime(b.start)) + '</span><span class="who"><strong>Blocked' + (b.allDay ? "" : " · " + esc(HH.fmtRange(b.start, b.end))) + "</strong><span>" + esc(b.reason) + " · private</span></span></li>";
      }
      var a = r.appt;
      return '<li><span class="t">' + HH.fmtTime(a.start) + '</span><span class="who"><a href="staff-clients.html?id=' + a.clientId + '" style="color:var(--text);font-weight:700">' + esc(a.clientName) + "</a><span>" + esc(a.svcLine) + (a.id === (upNext && upNext.id) ? " · Up next" : "") + "</span></span>" +
        '<span class="acts">' + UI.badge({ paid: a.paid, upcoming: false }) + UI.paidButton(a) + "</span></li>";
    }).join("");

    var upNextHtml;
    if (upNext) {
      var note = HH.latestNote(upNext.clientId);
      var n = HH.visitNumber(upNext.id);
      upNextHtml = '<section id="upnext" class="card" aria-labelledby="next-h">' +
        '<p class="meta">' + (date === today ? "Up next" : "First appointment") + " · " + HH.fmtTime(upNext.start) + "</p>" +
        '<h2 id="next-h">' + esc(upNext.clientName) + "</h2>" +
        '<p class="meta">' + esc(upNext.svcLine) + " · " + (n === 1 ? "First visit" : HH.ordinal(n) + " visit") + "</p>" +
        '<div class="note-box"><p class="label">Private notes</p><p class="lock">🔒 Staff only. Clients never see these.</p>' +
        "<p>" + (note ? esc(note.text) : '<span class="muted">No notes yet.</span>') + "</p></div>" +
        '<a href="staff-clients.html?id=' + upNext.clientId + '" class="btn block">Open client ›</a></section>';
    } else {
      upNextHtml = '<section id="upnext" class="card" aria-labelledby="next-h"><h2 id="next-h">Up next</h2><p class="muted">' +
        (day.closed ? "Closed this day." : date === today ? "No more appointments today." : "No appointments this day.") + "</p></section>";
    }

    var earlier = HH.toMarkPaid().earlier;
    var attention = '<section id="attention" class="card" aria-labelledby="att-h"><h2 id="att-h">Needs attention</h2>' +
      (earlier.length ? '<ul class="stack" style="gap:0.6rem">' + earlier.slice(0, 4).map(function (b) {
        return '<li style="display:flex;flex-wrap:wrap;align-items:center;gap:0.5rem 0.8rem"><span class="muted" style="flex:1 1 12rem">' + esc(b.clientName) + " · " + esc(HH.fmtDateShort(b.date)) + ' visit</span><span class="badge unpaid">Unpaid</span></li>';
      }).join("") + "</ul>" : '<p class="muted">Nothing earlier is waiting to be marked paid.</p>') +
      '<a href="staff-to-mark-paid.html">See all to mark paid ›</a></section>';

    main.innerHTML =
      '<div class="page-head"><div><h1>' + esc(head) + '</h1><p class="muted">' + esc(summary) + "</p></div>" +
      '<button type="button" class="btn sm" id="prev" aria-label="Previous day">‹</button>' +
      '<button type="button" class="btn sm" id="tod"' + (date === today ? " disabled" : "") + ">Today</button>" +
      '<button type="button" class="btn sm" id="next" aria-label="Next day">›</button></div>' +
      '<div class="cols today-cols">' +
      '<section class="main-col" aria-labelledby="sched-h"><h2 id="sched-h">Schedule</h2>' +
      (day.closed && !day.appts.length ? '<p class="empty">Closed this day. No appointments.</p>' : '<ul class="agenda">' + rows + "</ul>") +
      "</section>" +
      '<div class="side-col">' + upNextHtml + attention + "</div></div>";

    $("#prev", main).addEventListener("click", function () { go(HH.addDays(date, -1)); });
    $("#next", main).addEventListener("click", function () { go(HH.addDays(date, 1)); });
    $("#tod", main).addEventListener("click", function () { go(today); });
    UI.wirePaid(main, function (id) { return day.appts.find(function (a) { return a.id === id; }); }, function () { shell.refreshNav(); render(); });
  }

  render();
})();
