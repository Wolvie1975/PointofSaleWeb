(function () {
  "use strict";
  var esc = UI.esc;
  UI.publicHeader();
  UI.publicFooter();

  function lengths(opts) {
    if (opts.length === 1) return opts[0] + " min · " + HH.fmtPrice();
    return opts.slice(0, -1).join(", ") + " or " + opts[opts.length - 1] + " min · from " + HH.fmtPrice();
  }
  UI.$("#svc-grid").innerHTML = HH.SERVICES.map(function (s) {
    return '<article class="card"><h3>' + esc(s.name) + '</h3><p class="desc">' + esc(s.desc) + '.</p><p style="font-weight:700">' + esc(lengths(s.options)) + "</p></article>";
  }).join("");

  var next = HH.nextOpen(3);
  UI.$("#next-list").innerHTML = next.length
    ? next.map(function (n) {
        return '<li><a class="row-tile" href="book.html?date=' + n.date + '"><span>' + esc(HH.fmtDateShort(n.date)) + "</span><strong>" + esc(n.label) + "</strong></a></li>";
      }).join("")
    : '<li><span class="muted">No open times in the next few months. Call or text [PHONE].</span></li>';
})();
