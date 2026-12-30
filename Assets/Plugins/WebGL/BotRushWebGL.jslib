mergeInto(LibraryManager.library, {
  BotRush_CopyText: function(textPtr) {
    var text = UTF8ToString(textPtr);
    if (window.isSecureContext && navigator.clipboard && navigator.clipboard.writeText) {
      navigator.clipboard.writeText(text).catch(function() {
        try {
          window.prompt("请按 Ctrl+C 复制地图分享码：", text);
        } catch (e) {}
      });
      return 1;
    }

    var textarea = null;
    try {
      textarea = document.createElement("textarea");
      textarea.value = text;
      textarea.readOnly = true;
      textarea.style.position = "fixed";
      textarea.style.top = "-9999px";
      textarea.style.left = "-9999px";
      textarea.style.opacity = "0";
      document.body.appendChild(textarea);
      textarea.focus();
      textarea.select();
      var ok = document.execCommand("copy");
      document.body.removeChild(textarea);
      textarea = null;
      if (ok) {
        return 1;
      }
    } catch (e) {
      if (textarea && textarea.parentNode) {
        try {
          textarea.parentNode.removeChild(textarea);
        } catch (e2) {}
      }
    }

    try {
      window.prompt("请按 Ctrl+C 复制地图分享码：", text);
    } catch (e3) {}
    return 0;
  },

  BotRush_PromptImportText: function(titlePtr) {
    var title = UTF8ToString(titlePtr);
    var res = window.prompt(title, "");
    if (res === null || res === undefined) {
      return 0;
    }
    var size = lengthBytesUTF8(res) + 1;
    var buf = _malloc(size);
    stringToUTF8(res, buf, size);
    return buf;
  },

  BotRush_SyncFilesystem: function() {
    if (typeof FS !== "undefined" && FS.syncfs) {
      FS.syncfs(false, function(err) {
        if (err) {
          console.warn("[BotRush] FS.syncfs error:", err);
        }
      });
    }
  }
});
