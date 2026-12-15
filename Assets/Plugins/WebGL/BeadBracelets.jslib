mergeInto(LibraryManager.library, {
  BB_Vibrate: function (pattern) {
    try {
      var p = UTF8ToString(pattern).split(',').map(Number);
      if (navigator.vibrate) navigator.vibrate(p);
    } catch (e) {}
  },
  BB_ReducedMotion: function () {
    try { return window.matchMedia('(prefers-reduced-motion: reduce)').matches ? 1 : 0; } catch (e) { return 0; }
  }
});
