mergeInto(LibraryManager.library, {
  FloorReducedMotion: function () {
    return window.matchMedia('(prefers-reduced-motion: reduce)').matches ? 1 : 0;
  },
  FloorCanvasWidth: function () {
    return Module.canvas.getBoundingClientRect().width;
  }
});
