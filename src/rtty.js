// RTTY-decoder (Baudot/ITA2) voor SDR Twente Template Jan Staphorst.
// Twee-toonsdetectie (mark/space) met een bit-lang integratiefilter, ruisreferentie buiten de band,
// asynchrone tekenontvangst (1 start, 5 data, 1,5 stop), automatisch afstemmen en automatische polariteit.
(function (root) {
  'use strict';

  // ITA2: letters- en cijferstand
  var LTRS = ['', 'E', '\n', 'A', ' ', 'S', 'I', 'U', '\r', 'D', 'R', 'J', 'N', 'F', 'C', 'K',
              'T', 'Z', 'L', 'W', 'H', 'Y', 'P', 'Q', 'O', 'B', 'G', null, 'M', 'X', 'V', null];
  var FIGS = ['', '3', '\n', '-', ' ', "'", '8', '7', '\r', '$', '4', '', ',', '!', ':', '(',
              '5', '+', ')', '2', '#', '6', '0', '1', '9', '?', '&', null, '.', '/', '=', null];
  var CODE_FIGS = 27, CODE_LTRS = 31;
  var COMMON = 'ETAOINSRHDLU ';

  function fft2(re, im) {
    var n = re.length, i, j, k, l;
    for (i = 1, j = 0; i < n; i++) {
      var bit = n >> 1;
      for (; j & bit; bit >>= 1) j ^= bit;
      j ^= bit;
      if (i < j) { var t = re[i]; re[i] = re[j]; re[j] = t; t = im[i]; im[i] = im[j]; im[j] = t; }
    }
    for (l = 2; l <= n; l <<= 1) {
      var ang = -2 * Math.PI / l, wr = Math.cos(ang), wi = Math.sin(ang);
      for (i = 0; i < n; i += l) {
        var cr = 1, ci = 0;
        for (k = 0; k < l / 2; k++) {
          var a = i + k, b = a + l / 2;
          var xr = re[b] * cr - im[b] * ci, xi = re[b] * ci + im[b] * cr;
          re[b] = re[a] - xr; im[b] = im[a] - xi; re[a] += xr; im[a] += xi;
          var nr = cr * wr - ci * wi; ci = cr * wi + ci * wr; cr = nr;
        }
      }
    }
  }

  // Een toonkanaal: menger + schuivend somfilter van L monsters (= 1 bit) -> amplitude
  function Chan(f, fs, L) {
    this.w = 2 * Math.PI * f / fs; this.c = 1; this.s = 0;
    this.cw = Math.cos(this.w); this.sw = Math.sin(this.w);
    this.L = L; this.bi = new Float32Array(L); this.bq = new Float32Array(L); this.p = 0;
    this.si = 0; this.sq = 0; this.n = 0;
  }
  Chan.prototype.setFreq = function (f, fs) {
    this.w = 2 * Math.PI * f / fs; this.cw = Math.cos(this.w); this.sw = Math.sin(this.w);
  };
  Chan.prototype.step = function (x) {
    var i = x * this.c, q = -x * this.s;
    var nc = this.c * this.cw - this.s * this.sw; this.s = this.c * this.sw + this.s * this.cw; this.c = nc;
    if ((++this.n & 1023) === 0) { var g = 1 / Math.sqrt(this.c * this.c + this.s * this.s); this.c *= g; this.s *= g; }
    this.si += i - this.bi[this.p]; this.sq += q - this.bq[this.p];
    this.bi[this.p] = i; this.bq[this.p] = q;
    if (++this.p >= this.L) this.p = 0;
    return Math.sqrt(this.si * this.si + this.sq * this.sq);
  };

  // Asynchrone ontvanger voor een polariteit
  function Uart(owner, sign) {
    this.o = owner; this.sign = sign;
    this.state = 0; this.t = 0; this.bits = 0; this.nb = 0; this.prev = 1;
    this.figs = false; this.score = 0; this.out = '';
  }
  Uart.prototype.reset = function () { this.state = 0; this.prev = 1; this.figs = false; };
  Uart.prototype.step = function (d) {
    var o = this.o, v = d * this.sign, T = o.T;
    if (this.state === 0) {                  // wachten op de flank mark -> space (startbit)
      if (this.prev > 0.15 && v < -0.15) { this.state = 1; this.t = 0; this.nb = 0; this.bits = 0; }
      if (v > 0.15) this.prev = 1; else if (v < -0.15) this.prev = -1;
      return;
    }
    this.t++;
    var target = (this.nb + 0.5) * T;
    if (this.t >= target) {
      var bit = v > 0 ? 1 : 0;
      if (this.nb === 0) {
        if (bit !== 0) { this.state = 0; this.prev = 1; return; }    // geen echte startbit
      } else if (this.nb <= 5) {
        this.bits |= bit << (this.nb - 1);
      } else {                                // stopbit
        if (bit === 1) this._char(this.bits);
        else if (o.open) this.score -= 2;
        if (o.open) this.score *= 0.97;
        this.state = 0; this.prev = bit ? 1 : -1;
        return;
      }
      this.nb++;
    }
  };
  Uart.prototype._char = function (code) {
    if (!this.o.open) { if (code === CODE_FIGS) this.figs = true; else if (code === CODE_LTRS) this.figs = false; return; }
    if (code === CODE_FIGS) { this.figs = true; this.score += 0.5; return; }
    if (code === CODE_LTRS) { this.figs = false; this.score += 0.5; return; }
    var c = (this.figs ? FIGS : LTRS)[code];
    if (code === 4 && this.o.usos) this.figs = false;
    this.score += 1;
    if (!this.figs && COMMON.indexOf(c) >= 0) this.score += 0.3;
    if (c === '\r' || c === '') return;
    if (this.o._emitFrom(this, c) === false) return;
  };

  function RttyDecoder() {
    this.onChar = null;        // function(tekst)
    this.baud = 45.45;
    this.shift = 170;
    this.center = 1000;        // Hz (midden tussen mark en space)
    this.autoTune = true;
    this.autoPol = true;
    this.reverse = false;      // alleen gebruikt als autoPol uit staat
    this.usos = true;          // na een spatie terug naar letters
    this.squelch = 8;          // dB signaal/ruis
    this.fs = 0;
    this.spectrum = null; this.FN = 2048;
    this.snr = 0; this.open = false; this.polarity = 1; this.tone = 0;
  }

  RttyDecoder.prototype._init = function (fs) {
    this.fs = fs;
    this.fbuf = new Float32Array(this.FN); this.fpos = 0; this.fcount = 0; this.avg = null;
    this._build();
  };

  RttyDecoder.prototype._build = function () {
    var fs = this.fs; if (!fs) return;
    this.T = fs / this.baud;
    var L = Math.max(4, Math.round(this.T));
    var h = this.shift / 2, off = h + Math.max(3 * this.baud, 120);
    this.cm = new Chan(this.center + h, fs, L);
    this.cs = new Chan(this.center - h, fs, L);
    this.cn1 = new Chan(Math.max(60, this.center - off), fs, L);
    this.cn2 = new Chan(Math.min(fs / 2 - 60, this.center + off), fs, L);
    this.noise = 0; this.sig = 0;
    this.ua = [new Uart(this, 1), new Uart(this, -1)];
    this.active = this.reverse ? 1 : 0;
    this.pend = ['', ''];
  };

  RttyDecoder.prototype.set = function (opt) {
    for (var k in opt) this[k] = opt[k];
    this._build();
  };

  RttyDecoder.prototype._emitFrom = function (u, c) {
    var idx = this.ua.indexOf(u);
    if (!this.open) return false;
    if (this.autoPol) {
      // houd beide polariteiten bij; geef de tekst van de beste door
      var other = this.ua[1 - idx];
      if (idx !== this.active && u.score > other.score + 3) { this.active = idx; }
    } else {
      this.active = this.reverse ? 1 : 0;
    }
    if (idx !== this.active) return false;
    if (this.onChar) this.onChar(c);
    return true;
  };

  RttyDecoder.prototype._spec = function (x) {
    for (var i = 0; i < x.length; i++) {
      this.fbuf[this.fpos] = x[i];
      if (++this.fpos >= this.FN) this.fpos = 0;
      if (++this.fcount >= this.FN / 2) { this.fcount = 0; this._doFft(); }
    }
  };

  RttyDecoder.prototype._doFft = function () {
    var N = this.FN, re = new Float32Array(N), im = new Float32Array(N), i;
    for (i = 0; i < N; i++) {
      var w = 0.5 - 0.5 * Math.cos(2 * Math.PI * i / N);
      re[i] = this.fbuf[(this.fpos + i) % N] * w;
    }
    fft2(re, im);
    if (!this.avg) this.avg = new Float32Array(N / 2);
    for (i = 0; i < N / 2; i++) {
      var p = re[i] * re[i] + im[i] * im[i];
      this.avg[i] = this.avg[i] * 0.8 + p * 0.2;
    }
    var db = new Float32Array(N / 2);
    for (i = 0; i < N / 2; i++) db[i] = 10 * Math.log(this.avg[i] + 1e-12) / Math.LN10;
    this.spectrum = db;
    if (this.autoTune) this._search(db);
  };

  // zoek het paar pieken (mark/space) dat bij de ingestelde shift past
  RttyDecoder.prototype._search = function (db) {
    var binHz = this.fs / this.FN, h = this.shift / 2;
    var lo = Math.ceil((250 + h) / binHz), hi = Math.floor((Math.min(3200, this.fs / 2 - 100) - h) / binHz);
    var sorted = Array.prototype.slice.call(db, Math.floor(200 / binHz), Math.floor(3300 / binHz)).sort(function (a, b) { return a - b; });
    var floor = sorted[sorted.length >> 1];
    var dh = h / binHz, best = -1e9, bc = 0;
    function pk(b) { var i = Math.round(b); return Math.max(db[i - 1], db[i], db[i + 1]); }
    for (var c = lo; c <= hi; c++) {
      var a = pk(c - dh), b = pk(c + dh), mid = db[c];
      var sc = Math.min(a, b) - floor - 0.3 * Math.max(0, mid - Math.min(a, b) + 3);
      if (sc > best) { best = sc; bc = c; }
    }
    if (best < 8) return;                                   // niets duidelijks gevonden
    var f = bc * binHz;
    // verfijnen: zwaartepunt rond beide pieken
    var num = 0, den = 0;
    [-dh, dh].forEach(function (o) {
      for (var j = -3; j <= 3; j++) {
        var i = Math.round(bc + o) + j, p = Math.pow(10, (db[i] - floor) / 10);
        num += (i - o) * binHz * p; den += p;
      }
    });
    if (den > 0) f = num / den;
    if (Math.abs(f - this.center) > Math.max(6, this.baud * 0.15)) this._retune(f);
  };

  // alleen de toonfrequenties verschuiven; de ontvangers lopen door
  RttyDecoder.prototype._retune = function (f) {
    this.center = f;
    if (!this.cm) return;
    var fs = this.fs, h = this.shift / 2, off = h + Math.max(3 * this.baud, 120);
    this.cm.setFreq(f + h, fs); this.cs.setFreq(f - h, fs);
    this.cn1.setFreq(Math.max(60, f - off), fs); this.cn2.setFreq(Math.min(fs / 2 - 60, f + off), fs);
  };

  RttyDecoder.prototype.setCenter = function (hz) { this._retune(hz); };

  RttyDecoder.prototype.process = function (x, fs) {
    if (fs !== this.fs) this._init(fs);
    this._spec(x);
    var ua = this.ua[0], ub = this.ua[1];
    for (var i = 0; i < x.length; i++) {
      var v = x[i];
      var m = this.cm.step(v), s = this.cs.step(v), n1 = this.cn1.step(v), n2 = this.cn2.step(v);
      var tot = m + s + 1e-9, d = (m - s) / tot;
      var sig = Math.max(m, s), nz = 0.5 * (n1 + n2);
      this.sig += (sig * sig - this.sig) * 0.002;
      this.noise += (nz * nz - this.noise) * 0.002;
      ua.step(d); ub.step(d);
      this.tone = d;
    }
    this.snr = 10 * Math.log((this.sig + 1e-12) / (this.noise + 1e-12)) / Math.LN10;
    var was = this.open;
    this.open = this.snr >= this.squelch + (was ? -1.5 : 0);
    if (was && !this.open) { ua.figs = ub.figs = false; }
    this.polarity = this.active === 1 ? -1 : 1;
  };

  root.RttyDecoder = RttyDecoder;
  root.RttyBaudot = { LTRS: LTRS, FIGS: FIGS };
})(typeof window !== 'undefined' ? window : this);
