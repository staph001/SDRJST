// Packetradio-decoder (AX.25, 300 baud AFSK, 200 Hz shift) voor SDR Template Jan Staphorst.
// Luistert op alle toonhoogtes tegelijk: om de 25 Hz een eigen ontvanger, dus precies afstemmen hoeft niet
// en meerdere stations naast elkaar worden samen gedecodeerd. USB of LSB maakt niet uit (NRZI).
// Alleen pakketten met een kloppende controlesom (CRC) en geldige roepnamen worden doorgegeven.
(function (root) {
  'use strict';

  var BAUD = 300, SHIFT = 200, STEP = 25, C_LO = 500, C_HI = 2500;
  var GAINS = [1, 0.5, 2];               // verhouding mark/space, tegen selectieve fading
  var MAXBYTES = 340;

  // ---------------------------------------------------------------- CRC-16/X.25
  var CRCT = new Uint16Array(256);
  (function () {
    for (var i = 0; i < 256; i++) {
      var c = i;
      for (var k = 0; k < 8; k++) c = c & 1 ? (c >> 1) ^ 0x8408 : c >> 1;
      CRCT[i] = c;
    }
  })();
  function crcOk(b, n) {                 // over het hele frame, inclusief FCS
    var c = 0xFFFF;
    for (var i = 0; i < n; i++) c = (c >> 8) ^ CRCT[(c ^ b[i]) & 255];
    return c === 0xF0B8;
  }

  // ---------------------------------------------------------------- AX.25-frame uitpakken
  function address(b, o) {
    var s = '', i, c, end = false;
    for (i = 0; i < 6; i++) {
      if (b[o + i] & 1) return null;
      c = b[o + i] >> 1;
      if (c === 32) { end = true; continue; }
      if (end || !((c >= 48 && c <= 57) || (c >= 65 && c <= 90))) return null;
      s += String.fromCharCode(c);
    }
    if (!s) return null;
    var ssid = (b[o + 6] >> 1) & 15;
    return { call: s, name: s + (ssid ? '-' + ssid : ''), h: !!(b[o + 6] & 0x80), last: !!(b[o + 6] & 1) };
  }

  function utf8(b) {                     // UTF-8 als dat klopt, anders Latin-1
    var s = '', i;
    for (i = 0; i < b.length; i++) s += String.fromCharCode(b[i]);
    try { return decodeURIComponent(escape(s)); } catch (e) { return s; }
  }

  // b: bytes zonder FCS -> object of null
  function parse(b) {
    var a = [], o = 0, x;
    do {
      if (o + 7 > b.length || a.length === 10) return null;
      x = address(b, o); if (!x) return null;
      a.push(x); o += 7;
    } while (!x.last);
    if (a.length < 2 || o >= b.length) return null;
    var ctl = b[o++], r = { to: a[0].name, from: a[1].name, call: a[1].call, via: [], type: '', pid: -1, text: '', info: false };
    var lastH = -1, i;
    for (i = 2; i < a.length; i++) if (a[i].h) lastH = i;
    for (i = 2; i < a.length; i++) r.via.push(a[i].name + (i === lastH ? '*' : ''));
    if (!(ctl & 1)) { r.type = 'I' + ((ctl >> 1) & 7) + ((ctl >> 5) & 7); r.info = true; }
    else if ((ctl & 3) === 1) r.type = ['RR', 'RNR', 'REJ', 'SREJ'][(ctl >> 2) & 3] + ((ctl >> 5) & 7);
    else {
      r.type = { 0x03: 'UI', 0x2F: 'SABM', 0x6F: 'SABME', 0x43: 'DISC', 0x63: 'UA', 0x0F: 'DM', 0x87: 'FRMR', 0xAF: 'XID', 0xE3: 'TEST' }[ctl & 0xEF];
      if (!r.type) return null;
      r.info = r.type === 'UI';
    }
    if (r.info) {
      if (o >= b.length) return null;
      r.pid = b[o++];
      r.text = r.pid === 0xCF ? '' : utf8(Array.prototype.slice.call(b, o));
      if (r.pid === 0xCF) r.type += ' NET/ROM';
    }
    return r;
  }

  // ---------------------------------------------------------------- decoder
  function PacketDecoder() {
    this.onPacket = null;                // function(pakket), met .freq = midden in Hz
    this.fs = 0; this.time = 0;          // tijd in monsters
    this.spectrum = null; this.FN = 2048;
  }

  PacketDecoder.prototype._init = function (fs) {
    var i, nt = (C_HI - C_LO + SHIFT) / STEP + 1, nc = (C_HI - C_LO) / STEP + 1, ns = nc * GAINS.length;
    this.fs = fs; this.time = 0; this.pend = [];
    // tonenbank: menger + schuivende som van een bit
    this.L = Math.round(fs / BAUD); this.p = 0; this.nt = nt; this.nc = nc;
    this.c = new Float64Array(nt).fill(1); this.s = new Float64Array(nt);
    this.cw = new Float64Array(nt); this.sw = new Float64Array(nt);
    for (i = 0; i < nt; i++) {
      var w = 2 * Math.PI * (C_LO - SHIFT / 2 + i * STEP) / fs;
      this.cw[i] = Math.cos(w); this.sw[i] = Math.sin(w);
    }
    this.bi = new Float64Array(nt * this.L); this.bq = new Float64Array(nt * this.L);
    this.si = new Float64Array(nt); this.sq = new Float64Array(nt); this.mag = new Float64Array(nt);
    // bitklok en HDLC per ontvanger
    this.inc = BAUD / fs;
    this.eye = new Float64Array(nc);           // hoe goed de twee tonen hier passen
    this.ph = new Float64Array(ns); this.lev = new Uint8Array(ns); this.prev = new Uint8Array(ns);
    this.ones = new Uint8Array(ns); this.sync = new Uint8Array(ns);
    this.acc = new Uint8Array(ns); this.nb = new Uint8Array(ns); this.len = new Uint16Array(ns);
    this.data = [];
    for (i = 0; i < ns; i++) this.data.push(new Uint8Array(MAXBYTES));
    // spectrum
    this.fbuf = new Float32Array(this.FN); this.fpos = 0; this.fcount = 0; this.avg = null;
  };

  // een ontvangen bit (na NRZI) in de HDLC-ontvanger van kanaal k
  PacketDecoder.prototype._bit = function (k, bit) {
    if (bit) {
      if (this.ones[k] < 7) this.ones[k]++;
      if (this.ones[k] === 7) { this.sync[k] = 0; return; }           // afgebroken / ruis
    } else {
      var o = this.ones[k]; this.ones[k] = 0;
      if (o === 5) return;                                            // ingevoegde nul
      if (o === 6) {                                                  // vlag 01111110
        // de eerste 7 bits van de vlag staan al in de teller
        if (this.sync[k] && this.nb[k] === 7 && this.len[k] >= 17) this._frame(k);
        this.sync[k] = 1; this.nb[k] = 0; this.len[k] = 0; this.acc[k] = 0;
        return;
      }
      if (o === 7) return;
    }
    if (!this.sync[k]) return;
    this.acc[k] = (this.acc[k] >> 1) | (bit << 7);
    if (++this.nb[k] === 8) {
      if (this.len[k] >= MAXBYTES) { this.sync[k] = 0; return; }
      this.data[k][this.len[k]++] = this.acc[k]; this.nb[k] = 0;
    }
  };

  PacketDecoder.prototype._frame = function (k) {
    var n = this.len[k], b = this.data[k], i, q;
    if (!crcOk(b, n)) return;
    var f = b.slice(0, n - 2), key = Array.prototype.join.call(f, ','), j = Math.floor(k / GAINS.length), c = C_LO + j * STEP, w = Math.pow(this.eye[j], 8) + 1e-30;
    for (i = 0; i < this.pend.length; i++) {
      q = this.pend[i];
      if (q.key === key) { q.sum += c * w; q.w += w; return; }
    }
    var r = parse(f);
    if (r) this.pend.push({ key: key, t: this.time, sum: c * w, w: w, r: r });
  };

  // buurkanalen horen hetzelfde pakket: even wachten, dan een keer doorgeven met de gemiddelde toonhoogte
  PacketDecoder.prototype._flush = function () {
    while (this.pend.length && this.time - this.pend[0].t > this.fs * 0.25) {
      var q = this.pend.shift();
      q.r.freq = Math.round(q.sum / q.w);
      if (this.onPacket) this.onPacket(q.r);
    }
  };

  PacketDecoder.prototype.process = function (x, fs) {
    if (fs !== this.fs) this._init(fs);
    var nt = this.nt, nc = this.nc, L = this.L, D = SHIFT / STEP, G = GAINS.length, inc = this.inc;
    var c = this.c, s = this.s, cw = this.cw, sw = this.sw, bi = this.bi, bq = this.bq, si = this.si, sq = this.sq, mag = this.mag;
    var ph = this.ph, lev = this.lev, prev = this.prev, eye = this.eye, j, k, g;
    for (var n = 0; n < x.length; n++) {
      var v = x[n], o = this.p * nt;
      for (j = 0; j < nt; j++) {
        var a = c[j], b = s[j], i = v * a, q = v * b;
        c[j] = a * cw[j] - b * sw[j]; s[j] = a * sw[j] + b * cw[j];
        si[j] += i - bi[o + j]; sq[j] += q - bq[o + j];
        bi[o + j] = i; bq[o + j] = q;
        mag[j] = Math.sqrt(si[j] * si[j] + sq[j] * sq[j]);
      }
      if (++this.p >= L) this.p = 0;
      for (j = 0, k = 0; j < nc; j++) {
        var m = mag[j + D], sp = mag[j];
        eye[j] += (Math.abs(m - sp) - eye[j]) * 0.001;
        for (g = 0; g < G; g++, k++) {
          var l = m > sp * GAINS[g] ? 1 : 0;
          if (l !== lev[k]) {                      // flank: bitklok bijsturen (flank hoort op fase 0)
            lev[k] = l;
            ph[k] -= (ph[k] < 0.5 ? ph[k] : ph[k] - 1) * 0.15;
          }
          var was = ph[k], now = was + inc;
          if (was < 0.5 && now >= 0.5) {           // midden van het bit
            this._bit(k, l === prev[k] ? 1 : 0); prev[k] = l;
          }
          ph[k] = now >= 1 ? now - 1 : now;
        }
      }
      if ((++this.time & 1023) === 0) {
        for (j = 0; j < nt; j++) { var r = 1 / Math.sqrt(c[j] * c[j] + s[j] * s[j]); c[j] *= r; s[j] *= r; }
      }
    }
    this._flush();
    this._spec(x);
  };

  // ---------------------------------------------------------------- spectrum voor de weergave
  PacketDecoder.prototype._spec = function (x) {
    for (var i = 0; i < x.length; i++) {
      this.fbuf[this.fpos] = x[i];
      if (++this.fpos >= this.FN) this.fpos = 0;
      if (++this.fcount >= this.FN / 2) { this.fcount = 0; this._doFft(); }
    }
  };
  PacketDecoder.prototype._doFft = function () {
    var N = this.FN, re = new Float32Array(N), im = new Float32Array(N), i;
    for (i = 0; i < N; i++) re[i] = this.fbuf[(this.fpos + i) % N] * (0.5 - 0.5 * Math.cos(2 * Math.PI * i / N));
    fft2(re, im);
    if (!this.avg) this.avg = new Float32Array(N / 2);
    var db = new Float32Array(N / 2);
    for (i = 0; i < N / 2; i++) {
      this.avg[i] = this.avg[i] * 0.6 + (re[i] * re[i] + im[i] * im[i]) * 0.4;
      db[i] = 10 * Math.log(this.avg[i] + 1e-12) / Math.LN10;
    }
    this.spectrum = db;
  };
  function fft2(re, im) {
    var n = re.length, i, j, k, l, t;
    for (i = 1, j = 0; i < n; i++) {
      var bit = n >> 1;
      for (; j & bit; bit >>= 1) j ^= bit;
      j ^= bit;
      if (i < j) { t = re[i]; re[i] = re[j]; re[j] = t; t = im[i]; im[i] = im[j]; im[j] = t; }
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

  root.PacketDecoder = PacketDecoder;
  root.PacketParse = parse;
})(typeof window !== 'undefined' ? window : this);
