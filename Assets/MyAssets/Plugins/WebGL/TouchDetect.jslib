mergeInto(LibraryManager.library, {
  // a finger is the main way of pointing: phones and tablets (iPads included, which say they're desktops), not touch laptops
  GameDevIsTouchFirst: function () {
    return window.matchMedia && window.matchMedia('(pointer: coarse)').matches && navigator.maxTouchPoints > 0 ? 1 : 0;
  }
});
