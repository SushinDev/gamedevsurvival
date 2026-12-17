mergeInto(LibraryManager.library, {
  // whether the browser really has the mouse captured. it takes it back on Esc without telling the game
  GameDevHasPointerLock: function () {
    return document.pointerLockElement ? 1 : 0;
  }
});
