// Hulpscript voor SDR Twente Template Jan Staphorst.
// Wordt in de WebSDR-pagina geladen voordat de eigen scripts van de pagina starten.
(function () {
  if (window.__sdrHelpers) return;
  window.__sdrHelpers = true;

  // ------------------------------------------------------------------
  // 1. Audio aftappen voor opname (MP3 via lamejs, anders WAV)
  // ------------------------------------------------------------------
  var taps = [], rec = null;
  var AN = window.AudioNode;
  var oc = AN ? AN.prototype.connect : null;

  function post(msg) {
    try { window.chrome.webview.postMessage(msg); } catch (e) { }
  }

  function send(u8) {
    var s = '', CH = 0x8000;
    for (var i = 0; i < u8.length; i += CH)
      s += String.fromCharCode.apply(null, u8.subarray(i, Math.min(i + CH, u8.length)));
    post('rec:' + btoa(s));
  }

  function flush() {
    if (!rec || !rec.size) return;
    var all = new Uint8Array(rec.size), off = 0;
    for (var i = 0; i < rec.parts.length; i++) { all.set(rec.parts[i], off); off += rec.parts[i].length; }
    rec.parts = []; rec.size = 0;
    send(all);
  }

  function push(u8) {
    if (!u8 || !u8.length) return;
    rec.parts.push(new Uint8Array(u8));   // kopie, buffer kan hergebruikt worden
    rec.size += u8.length;
    if (rec.size >= 65536) flush();
  }

  // Audiostromen naar de hulpvensters van het programma:
  //   sstv: ~16 kHz, ft8: ~12 kHz, cw: ~8 kHz, fax: ~12 kHz (mono)  ("<tag>:<samplefrequentie>:<base64 Int16>")
  var feeds = {
    sstv: { on: false, target: 16000, fac: 0, rate: 0, acc: 0, cnt: 0, buf: new Int16Array(1600), n: 0 },
    ft8:  { on: false, target: 12000, fac: 0, rate: 0, acc: 0, cnt: 0, buf: new Int16Array(1600), n: 0 },
    cw:   { on: false, target: 8000,  fac: 0, rate: 0, acc: 0, cnt: 0, buf: new Int16Array(1600), n: 0 },
    rtty: { on: false, target: 8000,  fac: 0, rate: 0, acc: 0, cnt: 0, buf: new Int16Array(1600), n: 0 },
    fax:  { on: false, target: 12000, fac: 0, rate: 0, acc: 0, cnt: 0, buf: new Int16Array(1600), n: 0 }
  };

  function sendFeed(tag, f) {
    var u8 = new Uint8Array(f.buf.buffer, 0, f.n * 2), s = '', CH = 0x8000;
    for (var i = 0; i < u8.length; i += CH)
      s += String.fromCharCode.apply(null, u8.subarray(i, Math.min(i + CH, u8.length)));
    post(tag + ':' + f.rate + ':' + btoa(s));
    f.n = 0;
  }

  function feedAudio(tag, f, L, R, n, sr) {
    if (!f.fac) { f.fac = Math.max(1, Math.round(sr / f.target)); f.rate = Math.round(sr / f.fac); }
    for (var i = 0; i < n; i++) {
      f.acc += (L[i] + R[i]) * 0.5;
      if (++f.cnt >= f.fac) {
        var v = f.acc / f.fac;
        v = v < -1 ? -1 : (v > 1 ? 1 : v);
        f.buf[f.n++] = v * 32767;
        f.acc = 0; f.cnt = 0;
        if (f.n >= f.buf.length) sendFeed(tag, f);
      }
    }
  }

  function anyFeed() { for (var k in feeds) if (feeds[k].on) return true; return false; }

  window.__sdrFeed = function (tag, on) {
    var f = feeds[tag];
    if (!f) return 'unknown';
    f.on = !!on; f.n = 0; f.acc = 0; f.cnt = 0; f.fac = 0;
    return taps.length ? 'ok' : 'notap';
  };
  window.__sdrSstv = function (on) { return window.__sdrFeed('sstv', on); };

  function toPcm(L, R, n) {
    var pcm = new Int16Array(n);
    for (var i = 0; i < n; i++) {
      var v = (L[i] + R[i]) * 0.5;
      v = v < -1 ? -1 : (v > 1 ? 1 : v);
      pcm[i] = v < 0 ? v * 0x8000 : v * 0x7FFF;
    }
    return pcm;
  }

  // onbewerkt geluid -> decoders (SSTV, FT8, CW, weerfax)
  function onRaw(ev) {
    if (!anyFeed()) return;
    var b = ev.inputBuffer, n = b.length;
    var L = b.getChannelData(0), R = b.numberOfChannels > 1 ? b.getChannelData(1) : L;
    for (var tag in feeds) if (feeds[tag].on) feedAudio(tag, feeds[tag], L, R, n, b.sampleRate);
  }

  // bewerkt geluid (zoals je het hoort) -> opname
  function onRec(ev) {
    if (!rec) return;
    var b = ev.inputBuffer, n = b.length;
    var L = b.getChannelData(0), R = b.numberOfChannels > 1 ? b.getChannelData(1) : L;
    var pcm = toPcm(L, R, n);
    if (rec.enc) {
      var o = rec.enc.encodeBuffer(pcm);
      if (o && o.length) push(new Uint8Array(o.buffer, o.byteOffset, o.length));
    } else {
      push(new Uint8Array(pcm.buffer));
    }
  }

  // ------------------------------------------------------------------
  // Notch-filters tegen storingen (tabblad Notch in het programma)
  //   n1/n2: handmatige notches;  auto: zoekt zelf een constante fluittoon
  // ------------------------------------------------------------------
  var AUDIO = { n1: false, f1: 1000, q1: 10, n2: false, f2: 2000, q2: 10, auto: false };
  var autoHz = 0;

  function anyOn() { return !!(AUDIO.n1 || AUDIO.n2 || (AUDIO.auto && autoHz)); }

  function applyAudio(t) {
    var A = AUDIO, now = t.ctx.currentTime, ny = t.ctx.sampleRate / 2 - 50;
    function setv(p, v) { try { p.setTargetAtTime(v, now, 0.02); } catch (e) { p.value = v; } }
    t.n1.type = A.n1 ? 'notch' : 'allpass'; setv(t.n1.frequency, Math.min(ny, A.f1 || 1000)); setv(t.n1.Q, A.q1 || 10);
    t.n2.type = A.n2 ? 'notch' : 'allpass'; setv(t.n2.frequency, Math.min(ny, A.f2 || 2000)); setv(t.n2.Q, A.q2 || 10);
    var au = A.auto && autoHz > 0;
    t.na.type = au ? 'notch' : 'allpass'; if (au) setv(t.na.frequency, Math.min(ny, autoHz)); setv(t.na.Q, 12);
  }

  window.__sdrAudio = function (cfg) {
    try {
      if (typeof cfg === 'string') cfg = JSON.parse(cfg);
      for (var k in cfg) AUDIO[k] = cfg[k];
      if (!AUDIO.auto && autoHz) { autoHz = 0; post('notch:0'); }
      taps.forEach(function (t) { applyAudio(t); route(t); });
      return taps.length ? 'ok' : 'notap';
    } catch (e) { return 'err:' + e; }
  };

  // automatische notch: een smalle piek die minstens 1 s op dezelfde frequentie staat
  var cand = 0, candCount = 0, missCount = 0;
  function autoScan() {
    if (!AUDIO.auto || !taps.length) return;
    var t = taps[0], an = t.analyser, n = an.frequencyBinCount, d = new Float32Array(n);
    an.getFloatFrequencyData(d);
    var binHz = t.ctx.sampleRate / an.fftSize, lo = Math.ceil(150 / binHz), hi = Math.min(n - 3, Math.floor(4000 / binHz));
    var vals = [], best = lo, i;
    for (i = lo; i <= hi; i++) { vals.push(d[i]); if (d[i] > d[best]) best = i; }
    vals.sort(function (a, b) { return a - b; });
    var med = vals[vals.length >> 1];
    // smal: de buren op +-4 bins moeten duidelijk lager liggen
    var narrow = d[best] - Math.max(d[best - 4] || -200, d[best + 4] || -200) > 10;
    var f = best * binHz, found = d[best] - med > 22 && narrow && d[best] > -90;
    if (found && cand && Math.abs(f - cand) <= 2 * binHz) { candCount++; missCount = 0; }
    else if (found) { cand = f; candCount = 1; }
    else { missCount++; }
    if (candCount >= 4 && Math.abs(cand - autoHz) > 2 * binHz) {
      autoHz = cand; taps.forEach(function (x) { applyAudio(x); route(x); }); post('notch:' + Math.round(autoHz));
    }
    // fluittoon weg: na ~3 s de automatische notch loslaten
    if (autoHz && missCount >= 12 && !(found && Math.abs(f - autoHz) <= 2 * binHz)) {
      autoHz = 0; cand = 0; candCount = 0; taps.forEach(function (x) { applyAudio(x); route(x); }); post('notch:0');
    }
  }
  setInterval(autoScan, 250);

  function mark(n) { n.__sdr = true; return n; }

  function tap(ctx) {
    for (var i = 0; i < taps.length; i++) if (taps[i].ctx === ctx) return taps[i];
    var t = { ctx: ctx, input: mark(ctx.createGain()), out: mark(ctx.createGain()) };
    // keten: notch 1 -> notch 2 -> automatische notch
    t.n1 = mark(ctx.createBiquadFilter()); t.n1.type = 'allpass';
    t.n2 = mark(ctx.createBiquadFilter()); t.n2.type = 'allpass';
    t.na = mark(ctx.createBiquadFilter()); t.na.type = 'allpass';
    var chain = [t.input, t.n1, t.n2, t.na, t.out];
    for (i = 0; i + 1 < chain.length; i++) oc.call(chain[i], chain[i + 1]);
    t.analyser = mark(ctx.createAnalyser()); t.analyser.fftSize = 8192; t.analyser.smoothingTimeConstant = 0.6;
    oc.call(t.input, t.analyser);
    t.sources = [];          // knooppunten van de pagina die naar de luidspreker gaan
    t.routed = false;        // true = via de filterketen, false = rechtstreeks (zoals vroeger)
    // aftappen: onbewerkt voor de decoders, bewerkt voor de opname
    var zero = mark(ctx.createGain()); zero.gain.value = 0;
    t.rawProc = mark(ctx.createScriptProcessor(4096, 2, 2));
    t.recProc = mark(ctx.createScriptProcessor(4096, 2, 2));
    oc.call(t.input, t.rawProc); oc.call(t.rawProc, zero);
    oc.call(t.out, t.recProc); oc.call(t.recProc, zero);
    oc.call(zero, ctx.destination);
    t.rawProc.onaudioprocess = onRaw;
    t.recProc.onaudioprocess = onRec;
    taps.push(t);
    applyAudio(t);
    route(t);
    return t;
  }

  var od = AN ? AN.prototype.disconnect : null;
  function tryDisc(node, dest) { try { od.call(node, dest); } catch (e) { } }

  // Filters uit: geluid rechtstreeks naar de luidspreker (zoals voorheen).
  // Filters aan: geluid via de filterketen. De decoders en de opname tappen altijd mee via t.input.
  function route(t) {
    var want = anyOn(), dest = t.ctx.destination;
    if (want === t.routed) return;
    if (want) {
      oc.call(t.out, dest);
      t.sources.forEach(function (n) { tryDisc(n, dest); });
    } else {
      t.sources.forEach(function (n) { try { oc.call(n, dest); } catch (e) { } });
      tryDisc(t.out, dest);
    }
    t.routed = want;
  }

  function isDest(d) { return d && window.AudioDestinationNode && d instanceof AudioDestinationNode; }

  if (AN && oc) {
    AN.prototype.connect = function (dest) {
      if (isDest(dest) && !this.__sdr) {
        try {
          var t = tap(this.context);
          if (t.sources.indexOf(this) < 0) t.sources.push(this);
          oc.call(this, t.input);                       // aftap voor decoders en opname
          if (!t.routed) return oc.apply(this, arguments);   // filters uit: rechtstreeks
          return dest;                                  // filters aan: via de keten (t.out)
        } catch (e) { }
      }
      return oc.apply(this, arguments);
    };
    AN.prototype.disconnect = function (dest) {
      if (!this.__sdr) {
        for (var i = 0; i < taps.length; i++) {
          var t = taps[i], k = t.sources.indexOf(this);
          if (k < 0) continue;
          if (arguments.length === 0 || isDest(dest)) {
            t.sources.splice(k, 1);
            tryDisc(this, t.input);
            if (!t.routed) tryDisc(this, t.ctx.destination);
            if (arguments.length === 0) return od.apply(this, arguments);
            return;
          }
        }
      }
      return od.apply(this, arguments);
    };
  }

  window.__sdrRec = {
    start: function (kbps) {
      if (!taps.length) return 'notap';
      var sr = taps[0].ctx.sampleRate, enc = null;
      try { if (window.lamejs) enc = new lamejs.Mp3Encoder(1, sr, kbps || 128); } catch (e) { enc = null; }
      rec = { enc: enc, parts: [], size: 0 };
      return (enc ? 'mp3:' : 'wav:') + sr;
    },
    stop: function () {
      if (!rec) { post('recend'); return 'idle'; }
      if (rec.enc) {
        try {
          var o = rec.enc.flush();
          if (o && o.length) push(new Uint8Array(o.buffer, o.byteOffset, o.length));
        } catch (e) { }
      }
      flush();
      rec = null;
      post('recend');
      return 'ok';
    },
    active: function () { return !!rec; }
  };

  // ------------------------------------------------------------------
  // 2. Alleen de waterval tonen (incl. frequentieschaal met de gele afstemmarkering)
  //    De pagina blijft intact; het venster wordt op de waterval "bijgesneden".
  // ------------------------------------------------------------------
  // De waterval = het hoogste brede canvas. Daaronder hoort de frequentieschaal
  // (met de gele afstemmarkering en de bandlabels). Wat BOVEN de waterval staat
  // wordt niet meegenomen.
  function measure() {
    var c = document.getElementsByTagName('canvas'), wf = null, i, el;
    for (i = 0; i < c.length; i++) {
      el = c[i];
      if (el.offsetWidth < 300) continue;
      if (!wf || el.offsetHeight > wf.offsetHeight) wf = el;
    }
    if (!wf || wf.offsetHeight < 20) return null;
    var sx = window.pageXOffset, sy = window.pageYOffset, r = wf.getBoundingClientRect();
    var wfTop = r.top + sy, wfBottom = r.bottom + sy;
    var box = { top: wfTop, bottom: wfBottom, left: r.left + sx, right: r.right + sx,
                wf: wf, wfTop: wfTop, wfBottom: wfBottom, below: [] };
    for (i = 0; i < c.length; i++) {
      el = c[i];
      if (el === wf || el.offsetWidth < 150 || el.offsetHeight < 4) continue;
      var q = el.getBoundingClientRect(), dy = el.__sdrDy || 0, t = q.top + sy + dy, b = q.bottom + sy + dy;
      var overlapX = (q.right + sx) > box.left && (q.left + sx) < box.right;
      if (!overlapX) continue;
      // overlay-canvas over de waterval heen (bijv. afstemlijn), mag iets onder de waterval uitsteken
      if (t >= wfTop - 4 && t < wfBottom && b > wfBottom + 1 && b <= wfBottom + 200) {
        if (b > box.bottom) box.bottom = b;
        box.below.push(el);
      }
    }
    // Strook(en) direct onder de waterval: frequentieschaal en de gele afstemmarkering.
    // Herhaal zolang er een smalle strook (canvas of plaatje) aansluit, maar niet verder
    // dan 90 px onder de waterval, zodat de knoppen van de pagina buiten beeld blijven.
    var imgs = document.getElementsByTagName('img'), all = [], grew = true;
    for (i = 0; i < c.length; i++) all.push(c[i]);
    for (i = 0; i < imgs.length; i++) all.push(imgs[i]);
    while (grew) {
      grew = false;
      for (i = 0; i < all.length; i++) {
        el = all[i];
        if (el === wf || el.offsetWidth < 150 || el.offsetHeight < 2 || el.offsetHeight > 60) continue;
        var dy2 = el.__sdrDy || 0, q2 = el.getBoundingClientRect(), t2 = q2.top + sy + dy2, b2 = q2.bottom + sy + dy2;
        if ((q2.right + sx) <= box.left || (q2.left + sx) >= box.right) continue;
        if (t2 >= box.bottom - 4 && t2 <= box.bottom + 20 && b2 > box.bottom && b2 <= wfBottom + 90) {
          box.bottom = b2; grew = true;
          if (box.below.indexOf(el) < 0) box.below.push(el);
        }
      }
    }
    box.bottom += 4;   // de groene lijn onder de afstemmarkering net in beeld
    return box;
  }

  var cropOn = false, cropTimer = null, extraTop = 0, extraBottom = 0, wfPct = 100;

  // Waterval lager maken: het onderste (oudste) deel van de waterval wordt weggeknipt en
  // de frequentieschaal met de gele afstemmarkering schuift omhoog in de vrijgekomen ruimte.
  // De pagina-indeling zelf verandert niet (alleen clip-path en transform).
  var cutEls = [];
  function resetCut() {
    for (var i = 0; i < cutEls.length; i++) {
      var e = cutEls[i];
      e.style.transform = e.__sdrOldTransform || '';
      e.style.clipPath = e.__sdrOldClip || '';
      e.style.zIndex = e.__sdrOldZ || '';
      if (e.__sdrOldPos !== undefined) e.style.position = e.__sdrOldPos;
      e.__sdrDy = 0;
      e.__sdrCut = false;
    }
    cutEls = [];
  }
  function remember(e) {
    if (e.__sdrCut) return;
    e.__sdrCut = true;
    e.__sdrOldTransform = e.style.transform;
    e.__sdrOldClip = e.style.clipPath;
    e.__sdrOldZ = e.style.zIndex;
    cutEls.push(e);
  }
  function applyCut(m) {
    var cut = Math.round((m.wfBottom - m.wfTop) * (100 - wfPct) / 100);
    if (cut < 2) { if (cutEls.length) resetCut(); m.cut = 0; return; }
    var newBottom = m.wfBottom - cut, sy = window.pageYOffset, sx = window.pageXOffset, i, el;
    // alles wat in de waterval ligt onderaan afknippen
    var c = document.getElementsByTagName('canvas');
    for (i = 0; i < c.length; i++) {
      el = c[i];
      if (m.below.indexOf(el) >= 0) continue;
      var q = el.getBoundingClientRect(), t = q.top + sy, b = q.bottom + sy;
      if ((q.right + sx) <= m.left || (q.left + sx) >= m.right) continue;
      if (t < m.wfTop - 4 || b > m.wfBottom + 2 || b <= newBottom) continue;
      remember(el);
      el.style.clipPath = 'inset(0px 0px ' + Math.ceil(b - newBottom) + 'px 0px)';
    }
    // schaal en gele markering omhoog schuiven
    for (i = 0; i < m.below.length; i++) {
      el = m.below[i];
      remember(el);
      if (getComputedStyle(el).position === 'static') {
        if (el.__sdrOldPos === undefined) el.__sdrOldPos = el.style.position;
        el.style.position = 'relative';
      }
      el.style.transform = 'translateY(-' + cut + 'px)';
      el.style.zIndex = '20';
      el.__sdrDy = cut;
    }
    m.cut = cut;
  }

  function applyCrop() {
    if (!cropOn) return null;
    var m = measure();
    if (!m) return null;
    applyCut(m);
    window.scrollTo(Math.max(0, m.left - 2), Math.max(0, m.top - 2 - extraTop));
    return m;
  }

  // on: aan/uit; top/bottom: extra CSS-pixels boven/onder (handmatige bijstelling);
  // pct: hoogte van de waterval in procent (100 = volledig)
  window.__sdrCrop = function (on, top, bottom, pct) {
    var st = document.getElementById('__sdrcrop');
    cropOn = !!on;
    extraTop = +top || 0;
    extraBottom = +bottom || 0;
    wfPct = Math.max(20, Math.min(100, +pct || 100));
    if (!on || wfPct >= 100) resetCut();
    if (!on) {
      if (st) st.parentNode.removeChild(st);
      if (cropTimer) { clearInterval(cropTimer); cropTimer = null; }
      window.scrollTo(0, 0);
      return 'off';
    }
    if (!st) {
      st = document.createElement('style');
      st.id = '__sdrcrop';
      st.textContent = 'html,body{overflow:hidden !important;background:#000 !important}';
      (document.head || document.documentElement).appendChild(st);
    }
    var m = applyCrop();
    if (!cropTimer) cropTimer = setInterval(applyCrop, 1500);
    if (!m) return 'wait';
    var h = Math.max(20, m.bottom - (m.cut || 0) - m.top + 6 + extraTop + extraBottom);
    return Math.round(h) + '|' + window.innerHeight + '|' +
           Math.round(m.right - m.left) + '|' + window.innerWidth;
  };

  // Overzicht van de canvassen op de pagina (voor probleemoplossing)
  window.__sdrInfo = function () {
    var c = document.getElementsByTagName('canvas'), out = [], i;
    var sx = window.pageXOffset, sy = window.pageYOffset;
    out.push('venster ' + window.innerWidth + 'x' + window.innerHeight + ', zoom ' + (window.devicePixelRatio || 1));
    for (i = 0; i < c.length; i++) {
      var q = c[i].getBoundingClientRect();
      out.push('canvas#' + i + ' id=' + (c[i].id || '-') + ' class=' + (c[i].className || '-') +
               ' x=' + Math.round(q.left + sx) + ' y=' + Math.round(q.top + sy) +
               ' w=' + Math.round(q.width) + ' h=' + Math.round(q.height) +
               ' pos=' + getComputedStyle(c[i]).position);
    }
    return out.join('\n');
  };

  // ------------------------------------------------------------------
  // 3. Squelch: zoek de squelch-schakelaar van de WebSDR-pagina
  // ------------------------------------------------------------------
  function findSquelch() {
    var inputs = document.getElementsByTagName('input'), i, el;
    for (i = 0; i < inputs.length; i++) {
      el = inputs[i];
      if (el.type !== 'checkbox') continue;
      var attr = ((el.id || '') + ' ' + (el.name || '') + ' ' +
                  (el.getAttribute('onclick') || '') + ' ' + (el.getAttribute('onchange') || '')).toLowerCase();
      if (attr.indexOf('squelch') >= 0) return el;
    }
    var labels = document.getElementsByTagName('label');
    for (i = 0; i < labels.length; i++) {
      if ((labels[i].textContent || '').toLowerCase().indexOf('squelch') < 0) continue;
      if (labels[i].htmlFor) { el = document.getElementById(labels[i].htmlFor); if (el) return el; }
      el = labels[i].querySelector('input[type=checkbox]');
      if (el) return el;
    }
    for (i = 0; i < inputs.length; i++) {
      el = inputs[i];
      if (el.type !== 'checkbox' || !el.parentNode) continue;
      var txt = (el.parentNode.textContent || '').toLowerCase();
      if (txt.indexOf('squelch') >= 0 && txt.length < 80) return el;
    }
    return null;
  }

  window.__sdrSquelch = function (on) {
    try {
      var cb = findSquelch();
      if (cb) {
        if (cb.checked !== !!on) cb.click();
        return 'ok:' + (cb.checked ? '1' : '0');
      }
      if (typeof window.setsquelch === 'function') { window.setsquelch(on ? 1 : 0); return 'fn'; }
      return 'none';
    } catch (e) { return 'err:' + e; }
  };

  // ------------------------------------------------------------------
  // 4. S-meter: lees de signaalsterkte die de WebSDR-pagina toont ("-93.5 dBm; peak ...")
  // ------------------------------------------------------------------
  var smEl = null;
  var DBM = /(-?\d+(?:[.,]\d+)?)\s*dBm/;
  function findSmeter() {
    var ids = ['numericalsmeter', 'smeternum', 'smeter'], i, el;
    for (i = 0; i < ids.length; i++) {
      el = document.getElementById(ids[i]);
      if (el && el.tagName !== 'CANVAS') return { el: el, own: true };
    }
    // zoek de tekst "dBm" en neem het kleinste element dat er een getal voor heeft
    var w = document.createTreeWalker(document.body, NodeFilter.SHOW_TEXT, null, false), n;
    while ((n = w.nextNode())) {
      if (n.nodeValue.indexOf('dBm') < 0) continue;
      el = n.parentNode;
      for (i = 0; el && i < 3; i++, el = el.parentNode) {
        if (DBM.test(el.textContent || '') || /\?\s*dBm/.test(el.textContent || '')) return { el: el, own: false };
      }
    }
    return null;
  }
  window.__sdrSmeter = function () {
    try {
      if (!smEl || !document.contains(smEl.el)) smEl = findSmeter();
      if (!smEl) return 'none';
      var t = (smEl.el.textContent || '').replace(/\u2212/g, '-');
      var m = smEl.own ? t.match(/-?\d+(?:[.,]\d+)?/) : t.match(DBM);
      if (!m) return 'wait';
      return m[smEl.own ? 0 : 1].replace(',', '.');
    } catch (e) { return 'err:' + e; }
  };
})();
