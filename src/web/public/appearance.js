(function () {
  try {
    var stored = localStorage.getItem('aspiready-appearance');
    var schemes = { Light: 'light', Dark: 'dark', System: 'light dark' };

    if (Object.prototype.hasOwnProperty.call(schemes, stored)) {
      document.documentElement.style.colorScheme = schemes[stored];
    }
  } catch {
    return;
  }
})();
