(function () {
  "use strict";
  var esc = UI.esc;
  UI.publicHeader({ minimal: true });
  UI.publicFooter();

  var tok = UI.qs("t") || "";
  var a = HH.appointment(tok);
  var main = UI.$("#main");
  if (!a) {
    main.innerHTML = '<h1>This link has expired</h1><p class="muted">It may be for an appointment that’s already happened. Need help? Call or text [PHONE].</p><a class="btn primary" href="index.html">Go to the website</a>';
    return;
  }
  var sentTo = "";
  try { sentTo = sessionStorage.getItem("hh-sent:" + tok) || ""; } catch (e) { /* ignore */ }

  main.innerHTML =
    '<p class="eyebrow">✓ Confirmed</p>' +
    "<h1>You’re booked</h1>" +
    (sentTo ? '<p class="muted">We’ve sent the details to ' + esc(sentTo) + ".</p>" : "") +
    '<dl class="kv card" style="display:grid">' +
    "<dt>Treatment</dt><dd>" + esc(a.serviceName + ", " + a.minutes + " min") + "</dd>" +
    '<dt>When</dt><dd><span class="only-desktop">' + esc(HH.fmtDateLong(a.date) + " at " + HH.fmtTime(a.start)) + "</span>" +
    '<span class="only-phone" style="flex-direction:column">' + esc(HH.fmtDateShort(a.date)) + "<span>" + esc(HH.fmtRange(a.start, a.end)) + "</span></span></dd>" +
    "<dt>Where</dt><dd>" + esc(a.address) + "</dd>" +
    "<dt>Price</dt><dd>" + esc(a.price) + "</dd></dl>" +
    // Phone: the two calendar buttons right here. Desktop: one button to the appointment page.
    '<div class="only-phone cal-btns"><h2 style="font-size:1.4rem">Add it to your calendar</h2>' + UI.calendarButtons() + "</div>" +
    '<p class="muted">Payment is taken at your appointment. When you’re done, tap <strong style="color:var(--text)">Check out</strong> on the screen in the office.</p>' +
    '<div class="only-desktop" style="display:flex;flex-wrap:wrap;gap:0.8rem;justify-content:center;margin-top:0.4rem">' +
    '<a href="appointment.html?t=' + encodeURIComponent(tok) + '" class="btn primary">Add to calendar</a>' +
    '<a href="index.html" class="btn">Back to home</a></div>' +
    '<p class="muted small">Need to change or cancel? Call or text <a href="tel:">[PHONE]</a>.</p>' +
    '<a href="index.html" class="btn block only-phone">Back to home</a>' +
    '<p class="dim small">Your appointment page: <a href="appointment.html?t=' + encodeURIComponent(tok) + '">open it any time</a> until your visit.</p>';
  UI.wireCalendar(main, a);
})();
