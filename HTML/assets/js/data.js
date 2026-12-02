/*
 * Healing Hideaway POC: mock data store and booking rules.
 *
 * Everything lives in localStorage so the pages can talk to each other with no
 * server. This file stands in for the future .NET API + SQL Server: the public
 * functions below are roughly the API surface the real site will need.
 *
 * Rules match the kiosk (kiosk-core): 30/60/90 min lengths, starts every 30 min,
 * 24 hours' notice, 15 min between clients, lunch and blocks unavailable,
 * closed Tue/Thu/Fri. All times are business-local (America/Chicago).
 *
 * Internally a moment is "absolute minutes": dayNumber * 1440 + minutesIntoDay,
 * where dayNumber counts days since 1970-01-01 for the Central calendar date.
 */
(function () {
  "use strict";

  var TZ = "America/Chicago";
  var KEY = "hh-poc-v1";
  var DAY = 1440;

  // ---------- Schedule (placeholders, same as Schedule::healing_hideaway_default) ----------
  var SCHEDULE = {
    // weekday (0 = Sunday) -> hours in minutes since midnight
    weekly: {
      1: { open: 540, close: 1140, lunch: [720, 750] }, // Monday 9–7
      3: { open: 540, close: 1140, lunch: [720, 750] }, // Wednesday 9–7
      6: { open: 540, close: 1020, lunch: [720, 750] }, // Saturday 9–5
      0: { open: 660, close: 1020, lunch: null }        // Sunday 11–5
    },
    buffer: 15,
    step: 30,
    notice: 24 * 60
  };

  var SERVICES = [
    { id: 1, name: "Swedish", desc: "Long, flowing strokes to relax the whole body", options: [30, 60, 90] },
    { id: 2, name: "Deep tissue", desc: "Firm, focused pressure for tension and knots", options: [60, 90] },
    { id: 3, name: "Hot stone", desc: "Heated stones to warm and loosen muscles", options: [90] },
    { id: 4, name: "Prenatal", desc: "Side-lying and supported for comfort", options: [60] }
  ];

  var REASONS = ["Personal", "Break", "Errand", "Admin"];

  // ---------- Dates ----------
  function pad(n) { return String(n).padStart(2, "0"); }
  function dayNum(date) { var p = date.split("-"); return Math.round(Date.UTC(+p[0], +p[1] - 1, +p[2]) / 864e5); }
  function dateOf(n) { var d = new Date(n * 864e5); return d.getUTCFullYear() + "-" + pad(d.getUTCMonth() + 1) + "-" + pad(d.getUTCDate()); }
  function weekday(date) { return new Date(dayNum(date) * 864e5).getUTCDay(); }
  function addDays(date, n) { return dateOf(dayNum(date) + n); }
  function abs(date, min) { return dayNum(date) * DAY + min; }
  function parseHM(s) { var p = s.split(":"); return +p[0] * 60 + +p[1]; }
  function hm(min) { return pad(Math.floor(min / 60)) + ":" + pad(min % 60); }

  // Debug override: ?now=2026-11-21T09:30 pins "now" (handy for demos).
  function nowCentral() {
    var o = null;
    try { o = new URLSearchParams(location.search).get("now") || sessionStorage.getItem("hh-now"); } catch (e) { /* ignore */ }
    if (o && /^\d{4}-\d{2}-\d{2}T\d{2}:\d{2}$/.test(o)) {
      try { sessionStorage.setItem("hh-now", o); } catch (e) { /* ignore */ }
      return { date: o.slice(0, 10), min: parseHM(o.slice(11)) };
    }
    var parts = new Intl.DateTimeFormat("en-US", {
      timeZone: TZ, year: "numeric", month: "2-digit", day: "2-digit", hour: "2-digit", minute: "2-digit", hourCycle: "h23"
    }).formatToParts(new Date());
    var g = function (t) { return parts.find(function (x) { return x.type === t; }).value; };
    return { date: g("year") + "-" + g("month") + "-" + g("day"), min: (+g("hour") % 24) * 60 + +g("minute") };
  }
  function nowAbs() { var n = nowCentral(); return abs(n.date, n.min); }

  // Central wall time -> real UTC Date (for calendar files).
  function centralToUtc(date, min) {
    var p = date.split("-");
    var guess = Date.UTC(+p[0], +p[1] - 1, +p[2], Math.floor(min / 60), min % 60);
    for (var i = 0; i < 2; i++) {
      var parts = new Intl.DateTimeFormat("en-US", {
        timeZone: TZ, year: "numeric", month: "2-digit", day: "2-digit", hour: "2-digit", minute: "2-digit", hourCycle: "h23"
      }).formatToParts(new Date(guess));
      var g = function (t) { return +parts.find(function (x) { return x.type === t; }).value; };
      var shown = Date.UTC(g("year"), g("month") - 1, g("day"), g("hour") % 24, g("minute"));
      var want = Date.UTC(+p[0], +p[1] - 1, +p[2], Math.floor(min / 60), min % 60);
      guess += want - shown;
    }
    return new Date(guess);
  }

  // ---------- Formatting ----------
  var DOW = ["Sunday", "Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday"];
  var MON = ["January", "February", "March", "April", "May", "June", "July", "August", "September", "October", "November", "December"];
  function fmtTime(min) {
    var h = Math.floor(min / 60) % 24, m = min % 60;
    return ((h + 11) % 12 + 1) + ":" + pad(m) + " " + (h < 12 ? "AM" : "PM");
  }
  function fmtRange(a, b) {
    var ta = fmtTime(a), tb = fmtTime(b);
    if (ta.slice(-2) === tb.slice(-2)) ta = ta.slice(0, -3);
    return ta + " – " + tb;
  }
  function dparts(date) { var p = date.split("-"); return { y: +p[0], m: +p[1], d: +p[2], w: weekday(date) }; }
  function fmtDateLong(date) { var p = dparts(date); return DOW[p.w] + ", " + MON[p.m - 1] + " " + p.d; }
  function fmtDateShort(date) { var p = dparts(date); return DOW[p.w].slice(0, 3) + ", " + MON[p.m - 1].slice(0, 3) + " " + p.d; }
  function fmtMonth(y, m) { return MON[m - 1] + " " + y; }
  function fmtStamp(a) { var d = dateOf(Math.floor(a / DAY)); return fmtDateShort(d) + ", " + fmtTime(a % DAY); }
  function fmtPrice() { return "[PRICE]"; } // real prices aren't known yet
  function ordinal(n) { var s = ["th", "st", "nd", "rd"], v = n % 100; return n + (s[(v - 20) % 10] || s[v] || s[0]); }

  // ---------- Storage ----------
  function uid() { return Math.random().toString(36).slice(2, 10) + Date.now().toString(36).slice(-4); }
  function token() {
    var b = new Uint8Array(16); crypto.getRandomValues(b);
    return btoa(String.fromCharCode.apply(null, b)).replace(/\+/g, "-").replace(/\//g, "_").replace(/=+$/, "");
  }
  function load() {
    var raw = null;
    try { raw = localStorage.getItem(KEY); } catch (e) { /* ignore */ }
    if (raw) { try { return JSON.parse(raw); } catch (e) { /* reseed */ } }
    var db = seed(); save(db); return db;
  }
  function save(db) { try { localStorage.setItem(KEY, JSON.stringify(db)); } catch (e) { /* ignore */ } }
  function reset() { try { localStorage.removeItem(KEY); } catch (e) { /* ignore */ } return load(); }

  function service(id) { return SERVICES.find(function (s) { return s.id === +id; }); }
  function digits(s) { return String(s || "").replace(/\D/g, ""); }

  function isOpenDay(date) { return !!SCHEDULE.weekly[weekday(date)]; }
  function nextOpenDay(date, inclusive) { var d = inclusive ? date : addDays(date, 1); while (!isOpenDay(d)) d = addDays(d, 1); return d; }
  function prevOpenDay(date) { var d = addDays(date, -1); while (!isOpenDay(d)) d = addDays(d, -1); return d; }

  // ---------- Seed: the kiosk's three sample clients, placed around "today" ----------
  function seed() {
    var now = nowCentral();
    var db = { clients: [], bookings: [], notes: [], blocks: [], seededFor: now.date };
    function client(name, phone, email, sinceAbs) { var c = { id: uid(), name: name, phone: phone, email: email, createdAt: sinceAbs }; db.clients.push(c); return c; }
    function booking(c, serviceId, minutes, date, start, paid) {
      var b = { id: uid(), token: token(), serviceId: serviceId, minutes: minutes, date: date, start: start, clientId: c.id, paidAt: null, createdAt: abs(date, start) - 3 * DAY };
      if (paid) b.paidAt = abs(date, start + minutes + 4);
      db.bookings.push(b); return b;
    }
    function note(c, text, at) { db.notes.push({ id: uid(), clientId: c.id, text: text, createdAt: at, editedAt: null }); }

    var avDay = prevOpenDay(addDays(now.date, -13));
    var joDay = prevOpenDay(addDays(now.date, -6));
    var riDay = prevOpenDay(addDays(now.date, -2));
    var avery = client("Avery Example", "555-0101", "avery@example.com", abs(avDay, 600) - 3 * DAY);
    var jordan = client("Jordan Sample", "555-0102", "", abs(joDay, 600) - 3 * DAY);
    var riley = client("Riley Test", "", "riley@example.com", abs(riDay, 600) - 3 * DAY);

    booking(avery, 1, 60, avDay, 600, true);
    note(avery, "Prefers lighter pressure on the shoulders.", abs(avDay, 665));
    note(avery, "Mentioned lower back stiffness from desk work. Check in next visit.", abs(avDay, 666));
    booking(jordan, 2, 90, joDay, 600, false);
    note(jordan, "Allergic to nut oils: use the unscented, nut-free lotion.", abs(joDay, 696));
    booking(riley, 3, 90, riDay, 600, true);

    // A working day: today if open, otherwise the next open day.
    var work = nextOpenDay(now.date, true);
    var workOpen = SCHEDULE.weekly[weekday(work)].open;
    var first = Math.max(workOpen, 540);
    booking(avery, 1, 60, work, first, abs(work, first + 60) <= abs(now.date, now.min));
    booking(jordan, 2, 60, work, first + 90, false);
    booking(riley, 3, 90, work, 780, false);

    // Upcoming: one on the next open day after the notice window, and a part-day block after that.
    var soon = nextOpenDay(addDays(now.date, 2), true);
    booking(avery, 4, 60, soon, 600, false);
    booking(jordan, 1, 30, soon, 690, false);
    var later = nextOpenDay(addDays(soon, 1), true);
    db.blocks.push({ id: uid(), date: later, allDay: false, start: 840, end: 930, reason: "Errand", createdAt: abs(now.date, now.min) });
    // Holiday time off, if it's ahead of us.
    var y = +now.date.slice(0, 4);
    var xmas = dayNum(y + "-12-24") >= dayNum(now.date) ? y : y + 1;
    for (var dd = 24; dd <= 26; dd++) db.blocks.push({ id: uid(), date: xmas + "-12-" + dd, allDay: true, start: null, end: null, reason: "Personal", createdAt: abs(now.date, now.min) });
    return db;
  }

  // ---------- Availability ----------
  function overlaps(a0, a1, b0, b1) { return a0 < b1 && b0 < a1; }
  function bookingsOn(db, date) { return db.bookings.filter(function (b) { return b.date === date; }); }
  function blocksOn(db, date) { return db.blocks.filter(function (b) { return b.date === date; }); }
  function blockRange(blk) { return blk.allDay ? [0, DAY] : [blk.start, blk.end]; }

  /** Every candidate start for `date`: [{start, label, status: "open" | "unavailable"}]. No names, no reasons. */
  function slotsForDay(db, date, minutes, nowA) {
    var h = SCHEDULE.weekly[weekday(date)];
    if (!h) return [];
    var busy = bookingsOn(db, date);
    var blocks = blocksOn(db, date);
    var out = [];
    for (var s = h.open; s + minutes <= h.close; s += SCHEDULE.step) {
      var e = s + minutes;
      var lunch = h.lunch && overlaps(s, e, h.lunch[0], h.lunch[1]);
      var booked = busy.some(function (b) { return overlaps(s, e + SCHEDULE.buffer, b.start, b.start + b.minutes + SCHEDULE.buffer); });
      var blocked = blocks.some(function (blk) { var r = blockRange(blk); return overlaps(s, e, r[0], r[1]); });
      var tooSoon = abs(date, s) < nowA + SCHEDULE.notice;
      out.push({ start: hm(s), min: s, label: fmtTime(s), status: lunch || booked || blocked || tooSoon ? "unavailable" : "open" });
    }
    return out;
  }

  /** Per day of the month: past | closed | open | limited | full. */
  function monthDays(db, y, m, minutes, nowA) {
    var today = dateOf(Math.floor(nowA / DAY));
    var out = [];
    var d = y + "-" + pad(m) + "-01";
    while (+d.slice(5, 7) === m) {
      var status;
      if (dayNum(d) < dayNum(today)) status = "past";
      else if (!isOpenDay(d)) status = "closed";
      else {
        var open = slotsForDay(db, d, minutes, nowA).filter(function (s) { return s.status === "open"; }).length;
        status = open === 0 ? "full" : open <= 2 ? "limited" : "open";
      }
      out.push({ date: d, status: status });
      d = addDays(d, 1);
    }
    return out;
  }

  /** First open time on each of the next `count` days that have one (shortest length). */
  function nextOpen(count) {
    var db = load(), nowA = nowAbs();
    var out = [], d = dateOf(Math.floor(nowA / DAY));
    for (var i = 0; i < 120 && out.length < count; i++, d = addDays(d, 1)) {
      var s = slotsForDay(db, d, 30, nowA).find(function (x) { return x.status === "open"; });
      if (s) out.push({ date: d, label: s.label, start: s.start });
    }
    return out;
  }

  // ---------- Public booking ----------
  function validContact(name, phone, email) {
    if (!String(name || "").trim()) return "Please add your name.";
    var okPhone = digits(phone).length >= 7;
    var okEmail = /^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(String(email || "").trim());
    if (!okPhone && !okEmail) return "Add a phone number or an email so Lindsey can reach you.";
    if (String(email || "").trim() && !okEmail) return "That email doesn't look right.";
    return null;
  }

  function findOrCreateClient(db, name, phone, email) {
    var p = digits(phone), e = String(email || "").trim().toLowerCase();
    var c = db.clients.find(function (x) {
      return (p.length >= 7 && digits(x.phone) === p) || (e && String(x.email).toLowerCase() === e);
    });
    if (!c) { c = { id: uid(), name: "", phone: "", email: "", createdAt: nowAbs() }; db.clients.push(c); }
    c.name = String(name).trim();
    if (String(phone || "").trim()) c.phone = String(phone).trim();
    if (e) c.email = String(email).trim();
    return c;
  }

  /** Re-checks the slot against the latest saved data, then books. Throws {code, message}. */
  function createBooking(req) {
    var db = load(), nowA = nowAbs();
    var svc = service(req.serviceId);
    if (!svc || svc.options.indexOf(+req.minutes) < 0) throw { code: "invalid", message: "Please pick a treatment and length." };
    var problem = validContact(req.name, req.phone, req.email);
    if (problem) throw { code: "invalid", message: problem };
    var slot = slotsForDay(db, req.date, +req.minutes, nowA).find(function (s) { return s.start === req.start; });
    if (!slot || slot.status !== "open") throw { code: "slot_taken", message: "That time was just taken. Please pick another." };
    var c = findOrCreateClient(db, req.name, req.phone, req.email);
    var b = { id: uid(), token: token(), serviceId: svc.id, minutes: +req.minutes, date: req.date, start: parseHM(req.start), clientId: c.id, paidAt: null, createdAt: nowA };
    db.bookings.push(b);
    save(db);
    notify(b, c);
    return b;
  }

  function mask(addr) {
    if (!addr) return "";
    if (addr.indexOf("@") > 0) { var p = addr.split("@"); return p[0].slice(0, 1) + "***@" + p[1]; }
    var d = digits(addr); return "***-" + d.slice(-4);
  }
  // Stand-in for the email/SMS Notifier: logs instead of sending.
  function notify(b, c) {
    var to = c.email || c.phone;
    console.info("[Notifier] Would " + (c.email ? "email " : "text ") + mask(to) + ": Booking confirmed (booking " + b.id + ").");
  }

  /** What a client may see for a token: no name, no contact. Null if unknown or expired. */
  function appointment(tok) {
    var db = load();
    var b = db.bookings.find(function (x) { return x.token === tok; });
    if (!b) return null;
    if (abs(b.date, b.start + b.minutes) <= nowAbs()) return null; // stops working after the appointment
    var svc = service(b.serviceId);
    return {
      token: b.token, id: b.id, serviceName: svc.name, minutes: b.minutes, date: b.date, start: b.start, end: b.start + b.minutes,
      price: fmtPrice(), address: "[ADDRESS]", paid: !!b.paidAt
    };
  }

  // ---------- Calendar files ----------
  function icsEscape(s) { return String(s).replace(/\\/g, "\\\\").replace(/;/g, "\\;").replace(/,/g, "\\,").replace(/\r?\n/g, "\\n"); }
  function utcStamp(d) { return d.toISOString().replace(/[-:]/g, "").replace(/\.\d{3}/, ""); }
  function icsFor(a) {
    var start = centralToUtc(a.date, a.start), end = centralToUtc(a.date, a.end);
    var lines = [
      "BEGIN:VCALENDAR", "VERSION:2.0", "PRODID:-//Healing Hideaway//Booking POC//EN", "CALSCALE:GREGORIAN", "METHOD:PUBLISH",
      "BEGIN:VEVENT",
      "UID:" + a.id + "@healinghideaway.invalid",
      "DTSTAMP:" + utcStamp(new Date()),
      "DTSTART:" + utcStamp(start),
      "DTEND:" + utcStamp(end),
      "SUMMARY:" + icsEscape(a.serviceName + " massage, " + a.minutes + " min"),
      "DESCRIPTION:" + icsEscape("With Lindsey at Healing Hideaway. Payment is taken at your appointment. To change or cancel, call or text [PHONE]."),
      "LOCATION:" + icsEscape(a.address),
      "BEGIN:VALARM", "TRIGGER:-PT2H", "ACTION:DISPLAY", "DESCRIPTION:" + icsEscape("Massage at Healing Hideaway in 2 hours"), "END:VALARM",
      "END:VEVENT", "END:VCALENDAR"
    ];
    return lines.join("\r\n") + "\r\n";
  }
  function googleUrl(a) {
    var start = centralToUtc(a.date, a.start), end = centralToUtc(a.date, a.end);
    var q = new URLSearchParams({
      action: "TEMPLATE",
      text: a.serviceName + " massage at Healing Hideaway",
      dates: utcStamp(start) + "/" + utcStamp(end),
      details: "With Lindsey. Payment is taken at your appointment. To change or cancel, call or text [PHONE].",
      location: a.address
    });
    return "https://calendar.google.com/calendar/render?" + q.toString();
  }

  // ---------- Staff: auth (POC only, not real security) ----------
  var STAFF = { email: "lindsey@example.com", password: "hideaway" };
  var IDLE = 30 * 60 * 1000;
  function signIn(email, password) {
    var key = "hh-fails:" + String(email).toLowerCase();
    var fails = [];
    try { fails = JSON.parse(localStorage.getItem(key) || "[]"); } catch (e) { fails = []; }
    var cutoff = Date.now() - 15 * 60 * 1000;
    fails = fails.filter(function (t) { return t > cutoff; });
    if (fails.length >= 5) throw { code: "rate_limited", message: "Too many attempts. Try again in a few minutes." };
    if (String(email).trim().toLowerCase() !== STAFF.email || password !== STAFF.password) {
      fails.push(Date.now()); localStorage.setItem(key, JSON.stringify(fails));
      throw { code: "bad_credentials", message: "That email and password don't match." };
    }
    localStorage.removeItem(key);
    sessionStorage.setItem("hh-staff", JSON.stringify({ at: Date.now() }));
  }
  function session() {
    var s = null;
    try { s = JSON.parse(sessionStorage.getItem("hh-staff") || "null"); } catch (e) { s = null; }
    if (!s || Date.now() - s.at > IDLE) { sessionStorage.removeItem("hh-staff"); return null; }
    return s;
  }
  function touch() { if (session()) sessionStorage.setItem("hh-staff", JSON.stringify({ at: Date.now() })); }
  function signOut() { sessionStorage.removeItem("hh-staff"); }

  // ---------- Staff: queries ----------
  function clientById(db, id) { return db.clients.find(function (c) { return c.id === id; }); }
  function bookingView(db, b, nowA) {
    var svc = service(b.serviceId), c = clientById(db, b.clientId) || { name: "Unknown", phone: "", email: "" };
    var startA = abs(b.date, b.start);
    return {
      id: b.id, date: b.date, start: b.start, end: b.start + b.minutes, minutes: b.minutes,
      serviceName: svc.name, svcLine: svc.name + ", " + b.minutes + " min", price: fmtPrice(),
      clientId: c.id, clientName: c.name, contact: c.phone || c.email,
      paid: !!b.paidAt, paidAt: b.paidAt, started: startA <= nowA, ended: startA + b.minutes <= nowA, upcoming: startA > nowA,
      startAbs: startA
    };
  }

  /** One day for staff: appointments, blocks, lunch and open gaps, in time order. */
  function staffDay(date) {
    var db = load(), nowA = nowAbs();
    var h = SCHEDULE.weekly[weekday(date)];
    var appts = bookingsOn(db, date).map(function (b) { return bookingView(db, b, nowA); }).sort(function (a, b) { return a.start - b.start; });
    var blocks = blocksOn(db, date).slice().sort(function (a, b) { return (a.allDay ? -1 : a.start) - (b.allDay ? -1 : b.start); });
    var rows = [];
    appts.forEach(function (a) { rows.push({ kind: "appt", at: a.start, appt: a }); });
    blocks.forEach(function (b) { rows.push({ kind: "block", at: b.allDay ? -1 : b.start, block: b }); });
    if (h) {
      if (h.lunch) rows.push({ kind: "lunch", at: h.lunch[0], end: h.lunch[1] });
      // Open gaps: stretches of 30+ min with nothing in them.
      var taken = [];
      appts.forEach(function (a) { taken.push([a.start, a.end]); });
      blocks.forEach(function (b) { var r = blockRange(b); taken.push([Math.max(r[0], h.open), Math.min(r[1], h.close)]); });
      if (h.lunch) taken.push([h.lunch[0], h.lunch[1]]);
      taken.sort(function (a, b) { return a[0] - b[0]; });
      var cur = h.open;
      taken.forEach(function (t) { if (t[0] - cur >= 30) rows.push({ kind: "gap", at: cur, end: t[0] }); cur = Math.max(cur, t[1]); });
      if (h.close - cur >= 30) rows.push({ kind: "gap", at: cur, end: h.close });
    }
    rows.sort(function (a, b) { return a.at - b.at || (a.kind === "gap" ? 1 : -1); });
    return { date: date, hours: h || null, closed: !h, appts: appts, blocks: blocks, rows: rows };
  }

  function staffMonth(y, m) {
    var db = load(), nowA = nowAbs(), today = dateOf(Math.floor(nowA / DAY));
    var out = [], d = y + "-" + pad(m) + "-01";
    while (+d.slice(5, 7) === m) {
      var bs = bookingsOn(db, d), blks = blocksOn(db, d);
      var unpaid = bs.filter(function (b) { return !b.paidAt && abs(b.date, b.start) <= nowA; }).length;
      out.push({
        date: d, closed: !isOpenDay(d), past: dayNum(d) < dayNum(today), today: d === today,
        count: bs.length, unpaid: unpaid, fullBlock: blks.some(function (b) { return b.allDay; }), partBlock: blks.some(function (b) { return !b.allDay; })
      });
      d = addDays(d, 1);
    }
    return out;
  }

  function toMarkPaid() {
    var db = load(), nowA = nowAbs(), today = dateOf(Math.floor(nowA / DAY));
    var list = db.bookings.filter(function (b) { return !b.paidAt && abs(b.date, b.start) <= nowA; })
      .map(function (b) { return bookingView(db, b, nowA); })
      .sort(function (a, b) { return b.startAbs - a.startAbs; });
    return {
      today: list.filter(function (b) { return b.date === today; }),
      earlier: list.filter(function (b) { return b.date !== today; }),
      count: list.length
    };
  }
  function paidToday() {
    var db = load(), nowA = nowAbs(), today = dateOf(Math.floor(nowA / DAY));
    return db.bookings.filter(function (b) { return b.date === today && b.paidAt; }).map(function (b) { return bookingView(db, b, nowA); });
  }

  function listClients(q) {
    var db = load(), nowA = nowAbs();
    var needle = String(q || "").trim().toLowerCase(), nd = digits(q);
    return db.clients.filter(function (c) {
      if (!needle) return true;
      return c.name.toLowerCase().indexOf(needle) >= 0 || String(c.email).toLowerCase().indexOf(needle) >= 0 || (nd.length >= 3 && digits(c.phone).indexOf(nd) >= 0);
    }).map(function (c) {
      var bs = db.bookings.filter(function (b) { return b.clientId === c.id; });
      var next = bs.filter(function (b) { return abs(b.date, b.start) > nowA; }).sort(function (a, b) { return abs(a.date, a.start) - abs(b.date, b.start); })[0];
      return {
        id: c.id, name: c.name, phone: c.phone, email: c.email,
        bookings: bs.length, notes: db.notes.filter(function (n) { return n.clientId === c.id; }).length,
        unpaid: bs.filter(function (b) { return !b.paidAt && abs(b.date, b.start) <= nowA; }).length,
        next: next ? next.date : null
      };
    }).sort(function (a, b) { return a.name.localeCompare(b.name); });
  }

  function clientRecord(id) {
    var db = load(), nowA = nowAbs();
    var c = clientById(db, id);
    if (!c) return null;
    var bs = db.bookings.filter(function (b) { return b.clientId === id; }).map(function (b) { return bookingView(db, b, nowA); })
      .sort(function (a, b) { return b.startAbs - a.startAbs; });
    var notes = db.notes.filter(function (n) { return n.clientId === id; }).sort(function (a, b) { return b.createdAt - a.createdAt; });
    var firstVisit = bs.length ? bs[bs.length - 1].date : null;
    return { client: c, bookings: bs, notes: notes, since: c.createdAt, firstVisit: firstVisit };
  }
  function latestNote(clientId) { return clientRecord(clientId).notes[0] || null; }
  function visitNumber(bookingId) {
    var db = load(), b = db.bookings.find(function (x) { return x.id === bookingId; });
    var mine = db.bookings.filter(function (x) { return x.clientId === b.clientId; }).sort(function (x, y) { return abs(x.date, x.start) - abs(y.date, y.start); });
    return mine.findIndex(function (x) { return x.id === bookingId; }) + 1;
  }

  // ---------- Staff: changes ----------
  function addNote(clientId, text) {
    text = String(text || "").trim(); if (!text) throw { code: "invalid", message: "Write something first." };
    var db = load(); var n = { id: uid(), clientId: clientId, text: text, createdAt: nowAbs(), editedAt: null };
    db.notes.push(n); save(db); return n;
  }
  function editNote(id, text) {
    text = String(text || "").trim(); if (!text) throw { code: "invalid", message: "A note can't be empty." };
    var db = load(); var n = db.notes.find(function (x) { return x.id === id; }); if (!n) return;
    n.text = text; n.editedAt = nowAbs(); save(db);
  }
  function deleteNote(id) { var db = load(); db.notes = db.notes.filter(function (x) { return x.id !== id; }); save(db); }

  /** The toggle: payment itself happens in the third-party app on Lindsey's phone. */
  function setPaid(bookingId, paid) {
    var db = load(); var b = db.bookings.find(function (x) { return x.id === bookingId; }); if (!b) return;
    b.paidAt = paid ? nowAbs() : null; save(db);
  }

  function blockOverlaps(date, allDay, start, end) {
    var db = load(), nowA = nowAbs();
    return bookingsOn(db, date).filter(function (b) { return allDay || overlaps(start, end, b.start, b.start + b.minutes); })
      .map(function (b) { return bookingView(db, b, nowA); }).sort(function (a, b) { return a.start - b.start; });
  }
  function addBlock(date, allDay, start, end, reason) {
    if (REASONS.indexOf(reason) < 0) throw { code: "invalid", message: "Pick a reason." };
    if (!allDay && !(end > start)) throw { code: "invalid", message: "Until must be after From." };
    var db = load();
    var blk = { id: uid(), date: date, allDay: !!allDay, start: allDay ? null : start, end: allDay ? null : end, reason: reason, createdAt: nowAbs() };
    db.blocks.push(blk); save(db); return blk;
  }
  function removeBlock(id) { var db = load(); db.blocks = db.blocks.filter(function (b) { return b.id !== id; }); save(db); }
  function upcomingTimeOff() {
    var db = load(), today = nowCentral().date;
    var days = db.blocks.filter(function (b) { return b.allDay && dayNum(b.date) >= dayNum(today); }).sort(function (a, b) { return dayNum(a.date) - dayNum(b.date); });
    // Group consecutive all-day blocks with the same reason into one range.
    var groups = [];
    days.forEach(function (b) {
      var g = groups[groups.length - 1];
      if (g && g.reason === b.reason && dayNum(b.date) === dayNum(g.to) + 1) { g.to = b.date; g.ids.push(b.id); }
      else groups.push({ from: b.date, to: b.date, reason: b.reason, ids: [b.id] });
    });
    return groups;
  }

  window.HH = {
    TZ: TZ, SCHEDULE: SCHEDULE, SERVICES: SERVICES, REASONS: REASONS,
    load: load, reset: reset, service: service,
    nowCentral: nowCentral, nowAbs: nowAbs, today: function () { return nowCentral().date; },
    dayNum: dayNum, dateOf: dateOf, addDays: addDays, weekday: weekday, abs: abs, hm: hm, parseHM: parseHM, isOpenDay: isOpenDay,
    fmtTime: fmtTime, fmtRange: fmtRange, fmtDateLong: fmtDateLong, fmtDateShort: fmtDateShort, fmtMonth: fmtMonth, fmtStamp: fmtStamp, fmtPrice: fmtPrice, ordinal: ordinal,
    slotsForDay: function (date, minutes) { return slotsForDay(load(), date, minutes, nowAbs()); },
    monthDays: function (y, m, minutes) { return monthDays(load(), y, m, minutes, nowAbs()); },
    nextOpen: nextOpen, validContact: validContact, createBooking: createBooking, appointment: appointment, icsFor: icsFor, googleUrl: googleUrl,
    signIn: signIn, session: session, touch: touch, signOut: signOut, STAFF_HINT: STAFF,
    staffDay: staffDay, staffMonth: staffMonth, toMarkPaid: toMarkPaid, paidToday: paidToday, listClients: listClients, clientRecord: clientRecord,
    latestNote: latestNote, visitNumber: visitNumber, addNote: addNote, editNote: editNote, deleteNote: deleteNote, setPaid: setPaid,
    blockOverlaps: blockOverlaps, addBlock: addBlock, removeBlock: removeBlock, upcomingTimeOff: upcomingTimeOff
  };
})();
