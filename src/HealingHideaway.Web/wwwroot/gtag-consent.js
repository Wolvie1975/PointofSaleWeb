(function () {
  var key = 'hh_consent';
  function apply(granted) {
    if (typeof window.gtag === 'function') {
      window.gtag('consent', 'update', { analytics_storage: granted ? 'granted' : 'denied' });
    }
  }
  function sendPageView() {
    if (typeof window.gtag === 'function') {
      window.gtag('event', 'page_view', { page_location: location.origin + location.pathname });
    }
  }
  function hideBanner() {
    var el = document.getElementById('hh-consent-banner');
    if (el) el.hidden = true;
  }
  function init() {
    var saved = null;
    try { saved = localStorage.getItem(key); } catch (_) {}
    var banner = document.getElementById('hh-consent-banner');
    if (saved === 'granted') {
      apply(true);
      hideBanner();
    } else if (saved === 'denied') {
      apply(false);
      hideBanner();
    } else if (banner) {
      banner.hidden = false;
    }
    var allow = document.getElementById('hh-consent-allow');
    var deny = document.getElementById('hh-consent-deny');
    var reopen = document.getElementById('hh-privacy-choices');
    if (allow) allow.onclick = function () {
      try { localStorage.setItem(key, 'granted'); } catch (_) {}
      apply(true);
      hideBanner();
    };
    if (deny) deny.onclick = function () {
      try { localStorage.setItem(key, 'denied'); } catch (_) {}
      apply(false);
      hideBanner();
    };
    if (reopen) reopen.onclick = function (e) {
      e.preventDefault();
      if (banner) banner.hidden = false;
    };
    sendPageView();
  }
  if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', init);
  else init();
  if (window.Blazor && typeof window.Blazor.addEventListener === 'function') {
    window.Blazor.addEventListener('enhancedload', sendPageView);
  }
})();
