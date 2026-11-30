// SSTV-decoder voor SDR Twente Template Jan Staphorst.
// Ondersteunt: Martin M1/M2, Scottie S1/S2/DX, Robot 36/72, PD50/90/120/180.
// Automatische modeherkenning via de VIS-code, en lijn-voor-lijn synchronisatie
// (corrigeert scheefstand door kleine verschillen in samplefrequentie).
(function (root) {
  'use strict';

  // Tijden in milliseconden. segs: start (vanaf lijnbegin), duur, kanaal.
  function martin(name, vis, scan) {
    var g = 5.434, b = g + scan + 0.572, r = b + scan + 0.572;
    return { name: name, vis: vis, kind: 'rgb', w: 320, lines: 256, rows: 256,
      lineMs: r + scan + 0.572, syncMs: 4.862, syncOff: 0, startExtra: 0,
      segs: [{ s: g, d: scan, c: 'g' }, { s: b, d: scan, c: 'b' }, { s: r, d: scan, c: 'r' }] };
  }
  function scottie(name, vis, scan) {
    var g = 1.5, b = g + scan + 1.5, sync = b + scan, r = sync + 9 + 1.5;
    return { name: name, vis: vis, kind: 'rgb', w: 320, lines: 256, rows: 256,
      lineMs: r + scan, syncMs: 9, syncOff: sync, startExtra: 9,
      segs: [{ s: g, d: scan, c: 'g' }, { s: b, d: scan, c: 'b' }, { s: r, d: scan, c: 'r' }] };
  }
  function pd(name, vis, scan, w, rows) {
    var y1 = 22.08, cr = y1 + scan, cb = cr + scan, y2 = cb + scan;
    return { name: name, vis: vis, kind: 'pd', w: w, lines: rows / 2, rows: rows,
      lineMs: y2 + scan, syncMs: 20, syncOff: 0, startExtra: 0,
      segs: [{ s: y1, d: scan, c: 'y' }, { s: cr, d: scan, c: 'cr' }, { s: cb, d: scan, c: 'cb' }, { s: y2, d: scan, c: 'y2' }] };
  }

  var MODES = [
    martin('Martin M1', 44, 146.432),
    martin('Martin M2', 40, 73.216),
    scottie('Scottie S1', 60, 138.24),
    scottie('Scottie S2', 56, 88.064),
    scottie('Scottie DX', 76, 345.6),
    { name: 'Robot 36', vis: 8, kind: 'robot36', w: 320, lines: 240, rows: 240,
      lineMs: 150, syncMs: 9, syncOff: 0, startExtra: 0,
      segs: [{ s: 12, d: 88, c: 'y' }, { s: 100, d: 4.5, c: 'sep' }, { s: 106, d: 44, c: 'ch' }] },
    { name: 'Robot 72', vis: 12, kind: 'robot72', w: 320, lines: 240, rows: 240,
      lineMs: 300, syncMs: 9, syncOff: 0, startExtra: 0,
      segs: [{ s: 12, d: 138, c: 'y' }, { s: 156, d: 69, c: 'cr' }, { s: 231, d: 69, c: 'cb' }] },
    pd('PD50', 93, 91.52, 320, 256),
    pd('PD90', 99, 170.24, 320, 256),
    pd('PD120', 95, 121.6, 640, 496),
    pd('PD180', 96, 183.04, 640, 496)
  ];

  function modeByVis(v) { for (var i = 0; i < MODES.length; i++) if (MODES[i].vis === v) return MODES[i]; return null; }
  function modeByName(n) { for (var i = 0; i < MODES.length; i++) if (MODES[i].name === n) return MODES[i]; return null; }

  var BUF = 1 << 19, MASK = BUF - 1;      // ~32 s bij 16 kHz
  var BLK = 512, BMASK = BLK - 1;
  var SYNC_LOW = 1350;

  function clamp255(v) { return v < 0 ? 0 : (v > 255 ? 255 : v); }

  function SstvDecoder() {
    this.onStatus = null;   // function(tekst)
    this.onStart = null;    // function(mode)
    this.onRow = null;      // function(y, Uint8ClampedArray rgba)
    this.onDone = null;     // function(mode, volledig)
    this.fs = 0;
    this.reset();
  }

  SstvDecoder.MODES = MODES;

  SstvDecoder.prototype.reset = function () {
    this.freq = new Float32Array(BUF);
    this.total = 0;
    this.blocks = new Float32Array(BLK);
    this.nBlocks = 0;
    this.bSum = 0; this.bCnt = 0;
    this.mode = null;
    this.ph = 0; this.pI = 0; this.pQ = 0;
    if (this.fs) this._design(this.fs);
  };

  SstvDecoder.prototype._design = function (fs) {
    this.fs = fs;
    this.msS = fs / 1000;
    var N = 63, fc = 800 / fs, h = new Float32Array(N), sum = 0, m = (N - 1) / 2;
    for (var k = 0; k < N; k++) {
      var x = k - m;
      var sinc = x === 0 ? 2 * fc : Math.sin(2 * Math.PI * fc * x) / (Math.PI * x);
      var win = 0.54 - 0.46 * Math.cos(2 * Math.PI * k / (N - 1));
      h[k] = sinc * win; sum += h[k];
    }
    for (k = 0; k < N; k++) h[k] /= sum;
    this.h = h; this.N = N;
    this.bi = new Float32Array(N); this.bq = new Float32Array(N); this.bp = 0;
    this.blockLen = Math.round(fs * 0.01);
    this.dph = 2 * Math.PI * 1700 / fs;
    this.k2 = fs / (2 * Math.PI);
  };

  SstvDecoder.prototype._status = function (t) { if (this.onStatus) this.onStatus(t); };

  // samples: Float32Array (-1..1) of Int16Array; fs: samplefrequentie
  SstvDecoder.prototype.process = function (samples, fs) {
    if (fs !== this.fs) { this._design(fs); this.reset(); }
    var scale = samples instanceof Int16Array ? 1 / 32768 : 1;
    var h = this.h, N = this.N, bi = this.bi, bq = this.bq;
    for (var n = 0; n < samples.length; n++) {
      var x = samples[n] * scale;
      this.ph += this.dph;
      if (this.ph > 6.283185307179586) this.ph -= 6.283185307179586;
      bi[this.bp] = x * Math.cos(this.ph);
      bq[this.bp] = -x * Math.sin(this.ph);
      var yI = 0, yQ = 0, j = this.bp;
      for (var k = 0; k < N; k++) {
        yI += h[k] * bi[j]; yQ += h[k] * bq[j];
        j = j === 0 ? N - 1 : j - 1;
      }
      this.bp = this.bp + 1 === N ? 0 : this.bp + 1;
      var d = Math.atan2(yQ * this.pI - yI * this.pQ, yI * this.pI + yQ * this.pQ);
      this.pI = yI; this.pQ = yQ;
      var f = 1700 + d * this.k2;
      if (f < 900) f = 900; else if (f > 2600) f = 2600;
      this.freq[this.total & MASK] = f;
      this.total++;

      this.bSum += f;
      if (++this.bCnt >= this.blockLen) {
        this.blocks[this.nBlocks & BMASK] = this.bSum / this.bCnt;
        this.nBlocks++;
        this.bSum = 0; this.bCnt = 0;
        this._checkVis();
      }
    }
    if (this.mode) this._decodeLines();
  };

  // gemiddelde toonfrequentie van de laatste ~100 ms (voor de afstemhulp)
  SstvDecoder.prototype.toneHz = function () {
    if (this.nBlocks < 10) return 0;
    var s = 0;
    for (var i = 1; i <= 10; i++) s += this.blocks[(this.nBlocks - i) & BMASK];
    return s / 10;
  };

  SstvDecoder.prototype._blk = function (i) { return this.blocks[(this.nBlocks - 60 + i) & BMASK]; };

  SstvDecoder.prototype._checkVis = function () {
    if (this.nBlocks < 60) return;
    var B = this, i, ok = 0;
    function sym(j) {   // mediaan van de 3 blokken van een symbool van 30 ms
      var a = B._blk(j - 1), b = B._blk(j), c = B._blk(j + 1);
      return Math.max(Math.min(a, b), Math.min(Math.max(a, b), c));
    }
    for (i = 3; i <= 27; i++) if (Math.abs(B._blk(i) - 1900) < 130) ok++;
    if (ok < 17) return;
    if (Math.abs(sym(31) - 1200) > 110) return;
    if (Math.abs(sym(58) - 1200) > 110) return;
    var code = 0, ones = 0, bits = [];
    for (i = 0; i < 8; i++) {
      var v = sym(34 + 3 * i);
      if (v < 980 || v > 1420) return;
      var bit = v < 1200 ? 1 : 0;
      bits.push(bit);
      if (i < 7) code |= bit << i;
      ones += bit;
    }
    if (ones % 2 !== 0) return;           // even pariteit
    var mode = modeByVis(code);
    var visEnd = this.nBlocks * this.blockLen;
    if (this.mode) {
      // Dezelfde VIS een paar blokken later: zelfde uitzending, begintijd middelen.
      if (mode === this.mode && this.line < 3 && visEnd - this.visEnd <= 4 * this.blockLen) {
        this.visHits++;
        this.visSum += visEnd;
        this.t0 = this.visSum / this.visHits + mode.startExtra * this.msS;
        this.visEnd = visEnd;
        return;
      }
      // Tijdens een goed lopend beeld een VIS negeren (kan toevallig in de beelddata zitten).
      if (this.bad < 3) return;
    }
    if (!mode) { if (!this.mode) this._status('Onbekende VIS-code ' + code + ' (mode niet ondersteund)'); return; }
    this.start(mode, visEnd + mode.startExtra * this.msS, 25);
    this.visEnd = visEnd; this.visHits = 1; this.visSum = visEnd;
  };

  // Start het decoderen van een beeld. t0 = absolute sample van lijnbegin 0.
  SstvDecoder.prototype.start = function (mode, t0, acquireMs) {
    if (typeof mode === 'string') mode = modeByName(mode);
    if (!mode || !this.fs) return false;
    if (this.mode) this._finish(false);
    if (t0 === undefined) t0 = this.total;
    this.mode = mode;
    this.t0 = t0;
    this.bNom = mode.lineMs * this.msS;
    this.line = 0;
    this.pts = [];
    this.fitA = 0; this.fitB = this.bNom; this.fitOk = false;
    this.bad = 0;
    this.acquire = (acquireMs || mode.lineMs / 2) * this.msS;
    this.lastCr = null; this.lastCb = null; this.prevY = null;
    if (this.onStart) this.onStart(mode);
    this._status('Ontvangen: ' + mode.name);
    return true;
  };

  SstvDecoder.prototype.stop = function () { if (this.mode) this._finish(false); };

  SstvDecoder.prototype._finish = function (complete) {
    var m = this.mode;
    this.mode = null;
    if (this.onDone) this.onDone(m, complete);
    this._status(complete ? m.name + ' ontvangen. Wachten op volgend beeld...' : 'Gestopt. Wachten op SSTV-signaal (VIS)...');
  };

  SstvDecoder.prototype._predict = function (n) {
    if (this.fitOk) return this.fitA + this.fitB * n;
    if (this.pts.length) { var p = this.pts[this.pts.length - 1]; return p.t + (n - p.n) * this.bNom; }
    return this.t0 + n * this.bNom;
  };

  SstvDecoder.prototype._fit = function () {
    var pts = this.pts.slice(-40);
    if (pts.length < 3) { this.fitOk = false; return; }
    var self = this;
    function ls(arr) {
      var n = arr.length, sx = 0, sy = 0, sxx = 0, sxy = 0;
      for (var i = 0; i < n; i++) { sx += arr[i].n; sy += arr[i].t; sxx += arr[i].n * arr[i].n; sxy += arr[i].n * arr[i].t; }
      var den = n * sxx - sx * sx;
      if (Math.abs(den) < 1e-9) return null;
      var b = (n * sxy - sx * sy) / den;
      return { b: b, a: (sy - b * sx) / n };
    }
    var r = ls(pts);
    if (!r) return;
    var tol = 2 * self.msS;
    var good = pts.filter(function (p) { return Math.abs(p.t - (r.a + r.b * p.n)) < tol; });
    if (good.length >= 3) { var r2 = ls(good); if (r2) r = r2; }
    if (Math.abs(r.b / this.bNom - 1) > 0.02) {
      // onwaarschijnlijke scheefstand: nominale lijnduur houden
      var med = pts.map(function (p) { return p.t - p.n * self.bNom; }).sort(function (a, b) { return a - b; });
      r = { a: med[med.length >> 1], b: this.bNom };
    }
    this.fitA = r.a; this.fitB = r.b; this.fitOk = true;
  };

  SstvDecoder.prototype._f = function (i) { return this.freq[i & MASK]; };

  SstvDecoder.prototype._findSync = function (center, win) {
    var S = Math.round(this.mode.syncMs * this.msS);
    var S2 = Math.max(1, Math.round(Math.min(this.mode.syncMs, 2) * this.msS));
    var from = Math.floor(center - win) - S2, to = Math.ceil(center + win) + S + S2;
    if (from < this.total - BUF + 1) from = this.total - BUF + 1;
    var len = to - from + 1;
    if (len <= 0) return { ok: false };
    var pre = new Int32Array(len + 1);
    for (var i = 0; i < len; i++) pre[i + 1] = pre[i] + (this._f(from + i) < SYNC_LOW ? 1 : 0);
    function L(a, b) { a -= from; b -= from; if (a < 0) a = 0; if (b > len) b = len; return b > a ? pre[b] - pre[a] : 0; }
    var best = -1e9, bestT = 0, bestIn = 0;
    var t0 = Math.floor(center - win), t1 = Math.ceil(center + win);
    for (var t = t0; t <= t1; t++) {
      var inS = L(t, t + S) / S;
      var sc = inS - (L(t - S2, t) + L(t + S, t + S + S2)) / (2 * S2);
      if (sc > best + 1e-9) { best = sc; bestT = t; bestIn = inS; }
    }
    return { ok: bestIn >= 0.55 && best >= 0.35, t: bestT };
  };

  SstvDecoder.prototype._decodeLines = function () {
    var m = this.mode;
    while (this.mode === m) {
      if (this.line >= m.lines) { this._finish(true); return; }
      var n = this.line;
      var pred = this._predict(n);
      var win = this.pts.length === 0 ? this.acquire : (this.pts.length < 5 ? 15 * this.msS : 6 * this.msS);
      var need = pred + this.bNom * 1.03 + win + (m.syncMs + 4) * this.msS;
      if (need >= this.total) return;           // nog niet genoeg audio

      var s = this._findSync(pred + m.syncOff * this.msS * (this.fitOk ? this.fitB / this.bNom : 1), win);
      if (s.ok) {
        var k0 = this.fitOk ? this.fitB / this.bNom : 1;
        this.pts.push({ n: n, t: s.t - m.syncOff * this.msS * k0 });
        if (this.pts.length > 80) this.pts.shift();
        this._fit();
        this.bad = 0;
      } else {
        this.bad++;
      }
      var start = this._predict(n);
      var k = this.fitOk ? this.fitB / this.bNom : 1;
      this._renderLine(n, start, k);
      this.line++;
      if (this.line % 8 === 0) this._status('Ontvangen: ' + m.name + '  lijn ' + this.line + ' / ' + m.lines);
      if (this.bad > 30) { this._finish(false); this._status('Signaal verloren. Wachten op SSTV-signaal (VIS)...'); return; }
    }
  };

  SstvDecoder.prototype._scan = function (start, k, seg, W) {
    var out = new Float32Array(W);
    var a0 = start + seg.s * this.msS * k, d = seg.d * this.msS * k;
    for (var i = 0; i < W; i++) {
      var fa = a0 + i * d / W, fb = a0 + (i + 1) * d / W;
      var ia = Math.floor(fa), ib = Math.max(ia + 1, Math.ceil(fb));
      var sum = 0;
      for (var j = ia; j < ib; j++) sum += this._f(j);
      out[i] = clamp255((sum / (ib - ia) - 1500) / 800 * 255);
    }
    return out;
  };

  SstvDecoder.prototype._avgHz = function (start, k, seg) {
    var a0 = Math.floor(start + seg.s * this.msS * k), n = Math.max(1, Math.round(seg.d * this.msS * k)), s = 0;
    for (var j = 0; j < n; j++) s += this._f(a0 + j);
    return s / n;
  };

  function ycc(Y, Cr, Cb, W) {
    var row = new Uint8ClampedArray(W * 4);
    for (var i = 0; i < W; i++) {
      var y = Y[i], cr = (Cr ? Cr[i] : 128) - 128, cb = (Cb ? Cb[i] : 128) - 128;
      row[i * 4] = y + 1.402 * cr;
      row[i * 4 + 1] = y - 0.344136 * cb - 0.714136 * cr;
      row[i * 4 + 2] = y + 1.772 * cb;
      row[i * 4 + 3] = 255;
    }
    return row;
  }

  SstvDecoder.prototype._emit = function (y, row) { if (this.onRow) this.onRow(y, row); };

  SstvDecoder.prototype._renderLine = function (n, start, k) {
    var m = this.mode, W = m.w, self = this, ch = {};
    m.segs.forEach(function (seg) {
      if (seg.c === 'sep') ch.sep = self._avgHz(start, k, seg);
      else ch[seg.c] = self._scan(start, k, seg, W);
    });
    if (m.kind === 'rgb') {
      var row = new Uint8ClampedArray(W * 4);
      for (var i = 0; i < W; i++) { row[i * 4] = ch.r[i]; row[i * 4 + 1] = ch.g[i]; row[i * 4 + 2] = ch.b[i]; row[i * 4 + 3] = 255; }
      this._emit(n, row);
    } else if (m.kind === 'robot72') {
      this._emit(n, ycc(ch.y, ch.cr, ch.cb, W));
    } else if (m.kind === 'pd') {
      this._emit(2 * n, ycc(ch.y, ch.cr, ch.cb, W));
      this._emit(2 * n + 1, ycc(ch.y2, ch.cr, ch.cb, W));
    } else if (m.kind === 'robot36') {
      // scheidingstoon 1500 Hz = R-Y, 2300 Hz = B-Y; chroma wordt gedeeld door 2 lijnen
      if (ch.sep > 1900) this.lastCb = ch.ch; else this.lastCr = ch.ch;
      this._emit(n, ycc(ch.y, this.lastCr, this.lastCb, W));
      if (n > 0 && this.prevY) this._emit(n - 1, ycc(this.prevY, this.lastCr, this.lastCb, W));
      this.prevY = ch.y;
    }
  };

  root.SstvDecoder = SstvDecoder;
  if (typeof module !== 'undefined' && module.exports) module.exports = SstvDecoder;
})(typeof window !== 'undefined' ? window : this);
