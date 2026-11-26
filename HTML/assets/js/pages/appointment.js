(function () {
  "use strict";
  var esc = UI.esc;
  // Opened from the kiosk QR code and from the Booked page. Never shows the client's name.
  var a = HH.appointment(UI.qs("t") || "");
  var main = UI.$("#main");
  if (!a) {
    document.title = "This link has expired · Healing Hideaway";
    main.innerHTML = '<h1>This link has expired</h1>' +
      '<p class="muted">Appointment links stop working after the appointment. Need help? Call or text <a href="tel:">[PHONE]</a>.</p>' +
      '<a class="btn primary block" href="index.html">Go to the website</a>';
    return;
  }
  var maps = "https://www.google.com/maps/search/?api=1&query=" + encodeURIComponent(a.address);
  main.innerHTML =
    '<p class="eyebrow">✓ You’re booked</p>' +
    "<h1>Your appointment</h1>" +
    '<dl class="kv card" style="display:grid">' +
    "<dt>Treatment</dt><dd>" + esc(a.serviceName + ", " + a.minutes + " min") + "</dd>" +
    "<dt>Day</dt><dd>" + esc(HH.fmtDateLong(a.date)) + "</dd>" +
    "<dt>Time</dt><dd>" + esc(HH.fmtRange(a.start, a.end)) + "</dd>" +
    "<dt>With</dt><dd>Lindsey</dd>" +
    "<dt>Where</dt><dd>" + esc(a.address) + '<br><a href="' + maps + '" rel="noopener" style="font-weight:400">Get directions ›</a></dd>' +
    "<dt>Price</dt><dd>" + esc(a.price) + '<br><span class="muted" style="font-weight:400">Paid at your appointment</span></dd></dl>' +
    '<h2 style="font-size:1.4rem;margin-top:0.4rem">Add it to your calendar</h2>' +
    '<div class="cal-btns">' + UI.calendarButtons() + "</div>" +
    '<p class="muted small">Includes a reminder 2 hours before.</p>' +
    '<div style="border-top:1px solid var(--border);padding-top:1rem;display:flex;flex-direction:column;gap:0.4rem">' +
    '<p style="font-weight:700">Need to change or cancel?</p><p class="muted">Call or text <a href="tel:">[PHONE]</a>.</p></div>' +
    '<p class="dim small">This link is just for this booking and stops working after your appointment.</p>';
  UI.wireCalendar(main, a);
})();
