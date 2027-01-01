// Synchronous commits survive a page reload without a final Unity frame.
mergeInto(LibraryManager.library, {
  FarmRead: function (key) {
    var result;
    try {
      var value = window.localStorage.getItem(UTF8ToString(key));
      result = value === null ? "-" : "+" + value;
    } catch (error) {
      result = "!";
    }
    var size = lengthBytesUTF8(result) + 1;
    var ptr = _malloc(size);
    stringToUTF8(result, ptr, size);
    return ptr;
  },

  FarmCommit: function (key, json, previous, recovered) {
    try {
      var storage = window.localStorage;
      var name = UTF8ToString(key);
      var old = previous ? UTF8ToString(previous) : null;
      if (!recovered && storage.getItem(name) !== old) return 0;
      if (old !== null) storage.setItem(name + ".bak", old);
      storage.setItem(name, UTF8ToString(json));
      return 1;
    } catch (error) {
      return 0;
    }
  }
});
