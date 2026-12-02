(function () {
  "use strict";
  var esc = UI.esc;
  var shell = UI.staffShell("schedule");
  if (!shell) return;
  var main = shell.main;
  var NOT = ' disabled title="Not in the POC" aria-describedby="poc-note"';
  var S = HH.SCHEDULE;

  function hoursRow(label, days) {
    var h = S.weekly[days[0]];
    if (!h) return '<li class="closed"><strong>' + label + '</strong><span>Closed</span><button type="button" class="btn sm"' + NOT + ">Edit</button></li>";
    return "<li><strong>" + label + "</strong><span>" + HH.fmtTime(h.open) + " – " + HH.fmtTime(h.close) + '<br><span class="meta">' +
      (h.lunch ? "Lunch " + HH.fmtRange(h.lunch[0], h.lunch[1]) : "No lunch break") + '</span></span><button type="button" class="btn sm"' + NOT + ">Edit</button></li>";
  }

  function render() {
    var off = HH.upcomingTimeOff();
    main.innerHTML =
      '<div><h1>Schedule</h1><p class="muted">Clients only ever see open times or “Unavailable”.</p></div>' +
      '<p id="poc-note" class="poc-note">Read-only in the POC. Editing hours, rules and time off comes with the database-driven site. You can block time from the Calendar now.</p>' +
      '<div class="cols">' +
      '<section class="main-col" aria-labelledby="hours-h"><h2 id="hours-h">Weekly hours</h2><ul class="hours">' +
      hoursRow("Monday", [1]) + hoursRow("Tuesday", [2]) + hoursRow("Wednesday", [3]) + hoursRow("Thu &amp; Fri", [4]) +
      hoursRow("Saturday", [6]) + hoursRow("Sunday", [0]) +
      '</ul><p class="meta">Placeholder hours until the business details sheet is filled in.</p></section>' +
      '<div class="side-col">' +
      '<section class="card" aria-labelledby="off-h"><h2 id="off-h">Time off</h2>' +
      (off.length ? off.map(function (g) {
        var range = g.from === g.to ? HH.fmtDateShort(g.from) : HH.fmtDateShort(g.from) + " – " + HH.fmtDateShort(g.to);
        return '<div class="item"><strong>' + esc(range) + '</strong><span class="meta">All day · ' + esc(g.reason) + " (private)</span></div>";
      }).join("") : '<p class="muted">No time off coming up.</p>') +
      '<div style="display:flex;flex-wrap:wrap;gap:0.6rem"><button type="button" class="btn primary"' + NOT + '>Add time off</button><a href="staff-calendar.html" class="btn">Block part of a day ›</a></div></section>' +
      '<section class="card" aria-labelledby="rules-h"><h2 id="rules-h">Booking rules</h2>' +
      '<div class="rule"><span>Time between clients</span><strong>' + S.buffer + " min</strong></div>" +
      '<div class="rule"><span>Minimum notice</span><strong>' + S.notice / 60 + " hours</strong></div>" +
      '<div class="rule"><span>Start times</span><strong>Every ' + S.step + " min</strong></div>" +
      '<div class="rule"><span>Book ahead up to</span><strong>No limit</strong></div>' +
      '<button type="button" class="btn sm" style="align-self:flex-start"' + NOT + ">Edit rules</button></section>" +
      '<section class="card" aria-labelledby="poc-h"><h2 id="poc-h">POC sample data</h2><p class="muted small">Bookings, notes and blocks are saved in this browser only. Reset to start over with the three sample clients.</p>' +
      '<button type="button" class="btn sm" id="reset" style="align-self:flex-start">Reset sample data</button></section>' +
      "</div></div>";
    UI.$("#reset").addEventListener("click", function () {
      UI.openDialog({
        title: "Reset sample data?", sub: "Every booking, note, block and payment made in this browser goes away.",
        actions: [{ label: "Cancel" }, { label: "Reset", primary: true, onClick: function (close) { HH.reset(); close(); shell.refreshNav(); render(); } }]
      });
    });
  }
  render();
})();
