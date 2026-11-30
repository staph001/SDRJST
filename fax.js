// Weerfax-decoder (HF-FAX, WMO: IOC 576, 120/60/90 LPM, 1500 Hz zwart - 2300 Hz wit)
// voor SDR Twente Template Jan Staphorst. Automatische start (300 Hz-toon), uitlijning op de
// phasing-pulsen inclusief scheefstandcorrectie, en stop (450 Hz-toon).
(function (root) {
  'use strict';
  var RING = 1 << 23, MASK = RING - 1;     // ~11,6 minuten bij 12 kHz

  function FaxDecoder() {
    this.lpm = 120;
    this.W = 1200;            // pixels per lijn
    this.slantPpm = 0;        // handmatige scheefstandcorrectie
    this.shiftPx = 0;         // handmatige horizontale verschuiving
    this.autoStart = true;
    this.onStatus = null; this.onStart = null; this.onRow = null; this.onDone = null;
    this.fs = 0;
  }

  FaxDecoder.prototype._init = function (fs) {
    this.fs = fs;
    var N = 31, fc = 1100 / fs, h = new Float32Array(N), sum = 0, m = (N - 1) / 2;
    for (var k = 0; k < N; k++) {
      var x = k - m, s = x === 0 ? 2 * fc : Math.sin(2 * Math.PI * fc * x) / (Math.PI * x);
      h[k] = s * (0.54 - 0.46 * Math.cos(2 * Math.PI * k / (N - 1))); sum += h[k];
    }
    for (k = 0; k < N; k++) h[k] /= sum;
    this.h = h; this.N = N; this.bi = new Float32Array(N); this.bq = new Float32Array(N); this.bp = 0;
    this.ph = 0; this.pI = 0; this.pQ = 0; this.dph = 2 * Math.PI * 1900 / fs; this.k2 = fs / (2 * Math.PI);
    this.lum = new Float32Array(RING); this.total = 0;
    this.blk = Math.round(fs * 0.25); this.bf = new Float32Array(this.blk); this.bn = 0;
    this.r300 = []; this.r450 = [];
    this.state = 'idle'; this.lineLen = fs * 60 / this.lpm;
    this._status('Wachten op een weerfax-uitzending (starttoon)...');
  };

  FaxDecoder.prototype._status = function (t) { if (this.onStatus) this.onStatus(t); };
  FaxDecoder.prototype.nominal = function () { return this.fs * 60 / this.lpm; };

  function goertzelRatio(x, n, f, fs) {
    var w = 2 * Math.PI * f / fs, c = 2 * Math.cos(w), s0 = 0, s1 = 0, s2 = 0, mean = 0, v = 0, i;
    for (i = 0; i < n; i++) mean += x[i];
    mean /= n;
    for (i = 0; i < n; i++) { var y = x[i] - mean; v += y * y; s0 = y + c * s1 - s2; s2 = s1; s1 = s0; }
    var p = s1 * s1 + s2 * s2 - c * s1 * s2;
    return v > 0 ? 2 * p / (n * v) : 0;
  }

  FaxDecoder.prototype.process = function (samples, fs) {
    if (fs !== this.fs) this._init(fs);
    var sc = samples instanceof Int16Array ? 1 / 32768 : 1, h = this.h, N = this.N, bi = this.bi, bq = this.bq;
    for (var n = 0; n < samples.length; n++) {
      var x = samples[n] * sc;
      this.ph += this.dph; if (this.ph > 6.283185307179586) this.ph -= 6.283185307179586;
      bi[this.bp] = x * Math.cos(this.ph); bq[this.bp] = -x * Math.sin(this.ph);
      var yI = 0, yQ = 0, j = this.bp;
      for (var k = 0; k < N; k++) { yI += h[k] * bi[j]; yQ += h[k] * bq[j]; j = j === 0 ? N - 1 : j - 1; }
      this.bp = this.bp + 1 === N ? 0 : this.bp + 1;
      var d = Math.atan2(yQ * this.pI - yI * this.pQ, yI * this.pI + yQ * this.pQ);
      this.pI = yI; this.pQ = yQ;
      var f = 1900 + d * this.k2;
      var l = (f - 1500) / 800; l = l < 0 ? 0 : (l > 1 ? 1 : l);
      this.lum[this.total & MASK] = l; this.total++;
      this.bf[this.bn++] = f < 1000 ? 1000 : (f > 2800 ? 2800 : f);
      if (this.bn === this.blk) { this.bn = 0; this._block(); }
    }
    if (this.state === 'phasing') this._phasing();
    if (this.state === 'image') this._image();
  };

  // starttoon (300 Hz) en stoptoon (450 Hz) herkennen in het gedemoduleerde signaal
  FaxDecoder.prototype._block = function () {
    var a = goertzelRatio(this.bf, this.blk, 300, this.fs), b = goertzelRatio(this.bf, this.blk, 450, this.fs);
    this.r300.push(a); this.r450.push(b);
    if (this.r300.length > 40) { this.r300.shift(); this.r450.shift(); }
    var L = this.r300.length;
    function run(arr, thr) { var c = 0; for (var i = arr.length - 1; i >= 0 && arr[i] > thr; i--) c++; return c; }
    if (this.state === 'idle' && this.autoStart && run(this.r300, 0.45) >= 6) {
      this.state = 'start'; this._status('Starttoon ontvangen. Wachten op de synchronisatie (phasing)...');
    } else if (this.state === 'start' && this.r300[L - 1] < 0.2 && this.r300[L - 2] < 0.2) {
      this.state = 'phasing'; this.t0 = this.total - this.blk; this.pLine = 0; this.pts = []; this.lineLen = this.nominal();
      this.phaseStart = this.total;
    } else if ((this.state === 'image' || this.state === 'phasing') && run(this.r450, 0.45) >= 6) {
      this._finish(true);
    }
  };

  // lijnprofiel van W/4 vakjes voor lijn die begint bij sample s
  FaxDecoder.prototype._profile = function (s, len, bins) {
    var p = new Float32Array(bins);
    for (var i = 0; i < bins; i++) {
      var a = Math.floor(s + i * len / bins), b = Math.floor(s + (i + 1) * len / bins), sum = 0;
      for (var j = a; j < b; j++) sum += this.lum[j & MASK];
      p[i] = sum / Math.max(1, b - a);
    }
    return p;
  };

  // zoek de witte puls van een phasing-lijn; geeft het midden (in samples vanaf s) of -1
  FaxDecoder.prototype._pulse = function (s, len) {
    var bins = 400, p = this._profile(s, len, bins), mean = 0, i;
    for (i = 0; i < bins; i++) mean += p[i];
    mean /= bins;
    if (mean > 0.35) return -1;
    var white = 0; for (i = 0; i < bins; i++) if (p[i] > 0.6) white++;
    if (white < bins * 0.01 || white > bins * 0.12) return -1;
    // circulair zwaartepunt van de witte vakjes
    var cx = 0, cy = 0;
    for (i = 0; i < bins; i++) if (p[i] > 0.6) { var ang = 2 * Math.PI * i / bins; cx += Math.cos(ang); cy += Math.sin(ang); }
    var a = Math.atan2(cy, cx); if (a < 0) a += 2 * Math.PI;
    return a / (2 * Math.PI) * len;
  };

  FaxDecoder.prototype._phasing = function () {
    var L = this.nominal();
    while (this.state === 'phasing' && this.t0 + (this.pLine + 1) * L < this.total) {
      var s = this.t0 + this.pLine * L, pos = this._pulse(s, L);
      if (pos >= 0) {
        // pulsmidden = lijnbegin; uitpakken t.o.v. vorige meting
        var abs = s + pos;
        if (this.pts.length) {
          var prev = this.pts[this.pts.length - 1], exp = prev.t + (this.pLine - prev.n) * L;
          while (abs - exp > L / 2) abs -= L;
          while (exp - abs > L / 2) abs += L;
        }
        this.pts.push({ n: this.pLine, t: abs });
      } else if (this.pts.length >= 5 || (this.total - this.phaseStart) > this.fs * 45) {
        this._beginImage(this.pLine);
        return;
      }
      this.pLine++;
      if (this.pLine % 4 === 0) this._status('Synchroniseren op de phasing-pulsen... (' + this.pts.length + ' lijnen)');
    }
  };

  FaxDecoder.prototype._beginImage = function (fromLine) {
    var L = this.nominal(), pts = this.pts;
    var start = this.t0 + fromLine * L, len = L;
    if (pts.length >= 5) {
      var n = pts.length, sx = 0, sy = 0, sxx = 0, sxy = 0;
      pts.forEach(function (p) { sx += p.n; sy += p.t; sxx += p.n * p.n; sxy += p.n * p.t; });
      var b = (n * sxy - sx * sy) / (n * sxx - sx * sx), a = (sy - b * sx) / n;
      if (Math.abs(b / L - 1) < 0.003) len = b; else b = L;
      start = a + len * fromLine;
      while (start < this.t0 + fromLine * L - len / 2) start += len;
    }
    this.imgStart = start; this.autoLen = len; this.row = 0;
    this.state = 'image';
    if (this.onStart) this.onStart(this.W);
    this._status('Weerkaart wordt ontvangen' + (pts.length >= 5 ? ' (uitgelijnd op ' + pts.length + ' phasing-lijnen, correctie ' + Math.round((len / L - 1) * 1e6) + ' ppm)' : '') + '...');
  };

  FaxDecoder.prototype.lineLenEff = function () { return this.autoLen * (1 + this.slantPpm * 1e-6); };

  FaxDecoder.prototype._renderRow = function (y) {
    var len = this.lineLenEff(), W = this.W, s = this.imgStart + y * len + this.shiftPx * len / W;
    var row = new Uint8ClampedArray(W * 4);
    for (var i = 0; i < W; i++) {
      var a = Math.floor(s + i * len / W), b = Math.floor(s + (i + 1) * len / W), sum = 0;
      for (var j = a; j < b; j++) sum += this.lum[j & MASK];
      var v = 255 * sum / Math.max(1, b - a);
      row[4 * i] = row[4 * i + 1] = row[4 * i + 2] = v; row[4 * i + 3] = 255;
    }
    if (this.onRow) this.onRow(y, row);
  };

  FaxDecoder.prototype._image = function () {
    var len = this.lineLenEff();
    while (this.state === 'image' && this.imgStart + (this.row + 1) * len + Math.abs(this.shiftPx) * len / this.W + 2 < this.total) {
      this._renderRow(this.row);
      this.row++;
      if (this.row % 20 === 0) this._status('Weerkaart wordt ontvangen... lijn ' + this.row);
      if (this.row >= 4000) { this._finish(true); return; }
    }
  };

  // alles opnieuw tekenen met nieuwe scheefstand/verschuiving (zolang de audio nog in het geheugen staat)
  FaxDecoder.prototype.redraw = function () {
    if (this.state !== 'image' && !this.lastImage) return;
    if (this.state !== 'image') { this.imgStart = this.lastImage.start; this.autoLen = this.lastImage.len; }
    if (this.total - this.imgStart > RING) return;
    var rows = this.state === 'image' ? this.row : this.lastImage.rows;
    for (var y = 0; y < rows; y++) this._renderRow(y);
  };

  FaxDecoder.prototype.manualStart = function () {
    if (!this.fs) return;
    this.t0 = this.total; this.pts = []; this.phaseStart = this.total;
    this.state = 'phasing'; this.pLine = 0;
    this._status('Handmatig gestart: zoeken naar phasing-pulsen, anders direct beginnen...');
  };

  FaxDecoder.prototype.stop = function () { if (this.state !== 'idle') this._finish(false); };

  FaxDecoder.prototype._finish = function (complete) {
    var wasImage = this.state === 'image';
    if (wasImage) this.lastImage = { start: this.imgStart, len: this.autoLen, rows: this.row };
    this.state = 'idle';
    this.r300 = []; this.r450 = [];
    if (this.onDone && wasImage) this.onDone(complete, this.row);
    this._status(wasImage ? (complete ? 'Weerkaart compleet (stoptoon ontvangen). Wachten op de volgende...' : 'Gestopt.') : 'Wachten op een weerfax-uitzending (starttoon)...');
  };

  root.FaxDecoder = FaxDecoder;
  if (typeof module !== 'undefined' && module.exports) module.exports = FaxDecoder;
})(typeof window !== 'undefined' ? window : this);
