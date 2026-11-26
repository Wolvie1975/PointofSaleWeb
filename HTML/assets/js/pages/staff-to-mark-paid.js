(function () {
  "use strict";
  var esc = UI.esc;
  var shell = UI.staffShell("pay");
  if (!shell) return;
  var main = shell.main;

  function ago(date) {
    var d = HH.dayNum(HH.today()) - HH.dayNum(date);
    if (d < 7) return d === 1 ? "yesterday" : d + " days ago";
    var w = Math.floor(d / 7); return w === 1 ? "1 week ago" : w + " weeks ago";
  }
  function row(b, extra) {
    return '<li><span><a href="staff-clients.html?id=' + b.clientId + '" style="color:var(--text);font-weight:700">' + esc(b.clientName) + '</a><span class="meta">' + esc(b.contact || "") + "</span></span>" +
      "<span><span>" + esc(HH.fmtDateShort(b.date) + ", " + HH.fmtTime(b.start)) + '</span><span class="meta">' + esc(b.svcLine) + (extra ? " · " + esc(extra) : "") + "</span></span>" +
      "<strong>" + b.price + "</strong>" +
      '<span class="acts">' + (b.paid ? '<span class="badge paid">Paid ' + esc(HH.fmtTime(b.paidAt % 1440)) + "</span>" : '<span class="badge unpaid">Unpaid</span>') + UI.paidButton(b) + "</span></li>";
  }

  function render() {
    var list = HH.toMarkPaid();
    var paidToday = HH.paidToday();
    var all = list.today.concat(list.earlier, paidToday);
    var todayRows = list.today.map(function (b) { return row(b, b.ended ? "Ended " + HH.fmtTime(b.end) : "Ends " + HH.fmtTime(b.end)); })
      .concat(paidToday.map(function (b) { return row(b); })).join("");
    main.innerHTML =
      '<div><h1>To mark paid</h1><p class="muted">Visits that have happened but aren’t marked paid. Take payment on your phone first, then mark it paid here.</p></div>' +
      '<section class="stack" aria-labelledby="today-h"><h2 id="today-h">Today</h2>' +
      (todayRows ? '<ul class="paylist">' + todayRows + "</ul>" : '<p class="empty">Nothing from today yet.</p>') + "</section>" +
      '<section class="stack" aria-labelledby="past-h"><h2 id="past-h">Earlier visits</h2>' +
      (list.earlier.length ? '<ul class="paylist">' + list.earlier.map(function (b) { return row(b, ago(b.date)); }).join("") + "</ul>" : '<p class="empty">All earlier visits are marked paid.</p>') + "</section>" +
      '<p class="meta">Upcoming visits aren’t listed here: clients pay at their appointment.</p>';
    UI.wirePaid(main, function (id) { return all.find(function (b) { return b.id === id; }); }, function () { shell.refreshNav(); render(); });
  }
  render();
})();
