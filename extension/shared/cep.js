/* Chhota wrapper: Premiere (CEP) se baat karne ke liye. Browser preview mein demo mode. */
var QD = window.QD || {};
QD.inCEP = typeof window.__adobe_cep__ !== "undefined";
QD.hasNode = typeof require === "function";

QD.evalScript = function (script) {
  return new Promise(function (resolve) {
    if (!QD.inCEP) { resolve("OK:demo"); return; }
    window.__adobe_cep__.evalScript(script, function (r) { resolve(r == null ? "" : String(r)); });
  });
};
QD.call = function (fn) {
  var args = Array.prototype.slice.call(arguments, 1).map(function (a) { return JSON.stringify(a); });
  return QD.evalScript(fn + "(" + args.join(",") + ")");
};
QD.open = function (id) { if (QD.inCEP) window.__adobe_cep__.requestOpenExtension(id, ""); };
QD.close = function () { if (QD.inCEP) window.__adobe_cep__.closeExtension(); else console.log("[demo] close"); };
QD.on = function (type, fn) { if (QD.inCEP) window.__adobe_cep__.addEventListener(type, fn); };
QD.send = function (type, data) {
  if (!QD.inCEP) return;
  window.__adobe_cep__.dispatchEvent({ type: type, scope: "APPLICATION", appId: "", extensionId: "", data: data || "" });
};
QD.esc = function (s) {
  return String(s).replace(/[&<>"']/g, function (c) { return { "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;", "'": "&#39;" }[c]; });
};
QD.fileUrl = function (p) {
  return "file:///" + encodeURI(String(p).replace(/\\/g, "/")).replace(/#/g, "%23").replace(/\?/g, "%3F");
};
window.QD = QD;
