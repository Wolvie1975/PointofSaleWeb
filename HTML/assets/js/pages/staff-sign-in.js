(function () {
  "use strict";
  var $ = UI.$;
  var next = UI.qs("next") || "staff.html";
  if (!/^staff[\w-]*\.html(\?[\w=&%.-]*)?$/.test(next)) next = "staff.html"; // only go to staff pages

  if (HH.session() && !UI.qs("expired")) { location.replace(next); return; }

  var status = $("#status");
  if (UI.qs("expired")) { status.textContent = "You were signed out after 30 minutes without activity."; status.hidden = false; }
  if (UI.qs("signedout")) { status.textContent = "You’re signed out."; status.hidden = false; }

  $("#form").addEventListener("submit", function (e) {
    e.preventDefault();
    var err = $("#error");
    try {
      HH.signIn($("#s-email").value, $("#s-pass").value);
      location.href = next;
    } catch (x) {
      err.textContent = x.message;
      err.hidden = false;
      $("#s-pass").value = "";
      $("#s-pass").focus();
    }
  });
})();
