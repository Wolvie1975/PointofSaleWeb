(function () {
  "use strict";
  var esc = UI.esc, $ = UI.$;
  var shell = UI.staffShell("clients");
  if (!shell) return;
  var main = shell.main;
  var id = UI.qs("id");
  var q = UI.qs("q") || "";
  var editing = null; // note id being edited
  if (id) document.body.classList.add("has-client");

  main.innerHTML =
    '<div class="clients-layout">' +
    '<section class="client-list" aria-label="Client list">' +
    '<h1 class="only-phone-h">Clients</h1>' +
    '<div class="field"><label for="q">Search clients</label><input id="q" class="input" type="search" placeholder="Name, phone or email" autocomplete="off"></div>' +
    '<p class="meta" id="count" aria-live="polite"></p><ul class="stack" style="gap:0.5rem" id="list"></ul></section>' +
    '<section class="client-detail" id="detail" aria-live="polite"></section></div>';
  $("#q").value = q;

  function renderList() {
    var rows = HH.listClients(q);
    $("#count").textContent = rows.length + " client" + (rows.length === 1 ? "" : "s");
    if (!id && rows.length && !window.matchMedia("(max-width: 699px)").matches) current = rows[0].id;
    $("#list").innerHTML = rows.length ? rows.map(function (c) {
      var contact = [c.phone, c.email].filter(Boolean).join(" · ");
      var facts = c.bookings + " booking" + (c.bookings === 1 ? "" : "s") + " · " + (c.notes ? c.notes + " note" + (c.notes === 1 ? "" : "s") : "no notes") + (c.next ? " · Next: " + HH.fmtDateShort(c.next) : "");
      return '<li><a class="crow" href="staff-clients.html?id=' + c.id + (q ? "&q=" + encodeURIComponent(q) : "") + '"' + (c.id === current ? ' aria-current="true"' : "") + ">" +
        '<span class="name">' + esc(c.name) + (c.unpaid ? ' <span class="badge unpaid">' + c.unpaid + " unpaid</span>" : "") + "</span>" +
        '<span class="meta">' + esc(contact) + '</span><span class="meta">' + esc(facts) + "</span></a></li>";
    }).join("") : '<li class="empty">No clients match “' + esc(q) + "”.</li>";
  }

  function renderDetail() {
    var d = $("#detail");
    if (!current) { d.innerHTML = '<p class="empty">Pick a client to see their notes and bookings.</p>'; return; }
    var rec = HH.clientRecord(current);
    if (!rec) { d.innerHTML = '<p class="empty">That client wasn’t found.</p><a href="staff-clients.html">‹ All clients</a>'; return; }
    var c = rec.client;
    var contact = [c.phone, c.email].filter(Boolean).join(" · ");
    var since = rec.firstVisit ? " · Client since " + HH.fmtDateShort(rec.firstVisit).replace(/^\w+, /, "") : "";
    var tel = String(c.phone || "").replace(/[^\d+]/g, "");

    var notes = rec.notes.map(function (n) {
      if (n.id === editing) {
        return '<div class="item"><label class="sr-only" for="edit-' + n.id + '">Edit note</label><textarea class="input" id="edit-' + n.id + '" rows="3">' + esc(n.text) + "</textarea>" +
          '<span class="acts"><button type="button" class="btn sm primary" data-save="' + n.id + '">Save</button><button type="button" class="btn sm" data-cancel="1">Cancel</button></span></div>';
      }
      return '<div class="item"><p>' + esc(n.text) + '</p><p class="meta">' + esc(HH.fmtStamp(n.createdAt)) + (n.editedAt ? " · edited " + esc(HH.fmtStamp(n.editedAt)) : "") + "</p>" +
        '<span class="acts"><button type="button" class="btn sm" data-edit="' + n.id + '">Edit</button><button type="button" class="btn sm" data-del="' + n.id + '">Delete</button></span></div>';
    }).join("");

    var bookings = rec.bookings.map(function (b) {
      return '<div class="item"><span class="line"><strong>' + esc(HH.fmtDateShort(b.date) + ", " + HH.fmtTime(b.start)) + "</strong>" + UI.badge(b) + "</span>" +
        '<span class="meta">' + esc(b.svcLine) + " · " + b.price + (b.upcoming ? " · Upcoming" : "") + (b.paid ? " · Paid " + esc(HH.fmtStamp(b.paidAt)) : "") + "</span>" +
        (b.started ? '<span class="acts">' + UI.paidButton(b) + "</span>" : "") + "</div>";
    }).join("") || '<p class="empty">No bookings.</p>';

    d.innerHTML =
      '<a class="back-link" href="staff-clients.html' + (q ? "?q=" + encodeURIComponent(q) : "") + '">‹ All clients</a>' +
      "<div><h1>" + esc(c.name) + '</h1><p class="muted">' + esc(contact + since) + "</p></div>" +
      (tel ? '<div class="call-text"><a class="btn" href="tel:' + esc(tel) + '">Call</a><a class="btn" href="sms:' + esc(tel) + '">Text</a></div>' : "") +
      '<div class="cols">' +
      '<section class="main-col" aria-labelledby="notes-h"><h2 id="notes-h">Private notes</h2><p class="lock">🔒 Staff only. Clients never see these.</p>' +
      '<div class="field"><label for="note">New note</label><textarea id="note" class="input" rows="3" placeholder="Add a note about this client…"></textarea></div>' +
      '<button type="button" class="btn primary" id="add-note" style="align-self:flex-start" disabled>Save note</button>' +
      (notes || '<p class="empty">No notes yet.</p>') + "</section>" +
      '<section class="side-col" aria-labelledby="book-h"><h2 id="book-h">Bookings</h2>' + bookings + "</section></div>";

    var ta = $("#note", d), add = $("#add-note", d);
    ta.addEventListener("input", function () { add.disabled = !ta.value.trim(); });
    add.addEventListener("click", function () { HH.addNote(current, ta.value); renderAll(); $("#note").focus(); });
    UI.$all("[data-edit]", d).forEach(function (b) { b.addEventListener("click", function () { editing = b.dataset.edit; renderDetail(); var t = $("#edit-" + editing); t.focus(); t.setSelectionRange(t.value.length, t.value.length); }); });
    UI.$all("[data-cancel]", d).forEach(function (b) { b.addEventListener("click", function () { editing = null; renderDetail(); }); });
    UI.$all("[data-save]", d).forEach(function (b) {
      b.addEventListener("click", function () {
        try { HH.editNote(b.dataset.save, $("#edit-" + b.dataset.save).value); editing = null; renderAll(); }
        catch (x) { alert(x.message); }
      });
    });
    UI.$all("[data-del]", d).forEach(function (b) {
      b.addEventListener("click", function () {
        UI.openDialog({
          title: "Delete this note?", sub: "This can’t be undone.",
          actions: [{ label: "Cancel" }, { label: "Delete note", primary: true, onClick: function (close) { HH.deleteNote(b.dataset.del); close(); renderAll(); } }]
        });
      });
    });
    UI.wirePaid(d, function (bid) { return rec.bookings.find(function (x) { return x.id === bid; }); }, function () { shell.refreshNav(); renderAll(); });
  }

  var current = id;
  function renderAll() { renderList(); renderDetail(); }
  $("#q").addEventListener("input", function () {
    q = $("#q").value;
    history.replaceState(null, "", "staff-clients.html" + (id || q ? "?" : "") + [id ? "id=" + id : "", q ? "q=" + encodeURIComponent(q) : ""].filter(Boolean).join("&"));
    renderList();
    if (!id) renderDetail();
  });
  renderAll();
})();
