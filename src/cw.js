// CW-decoder (morse naar tekst) voor SDR Twente Template Jan Staphorst.
// Toondetectie met I/Q-menging, adaptieve drempel, automatische snelheid (WPM) en toonzoeker.
(function (root) {
  'use strict';

  var MORSE = {
    '.-': 'A', '-...': 'B', '-.-.': 'C', '-..': 'D', '.': 'E', '..-.': 'F', '--.': 'G', '....': 'H', '..': 'I', '.---': 'J',
    '-.-': 'K', '.-..': 'L', '--': 'M', '-.': 'N', '---': 'O', '.--.': 'P', '--.-': 'Q', '.-.': 'R', '...': 'S', '-': 'T',
    '..-': 'U', '...-': 'V', '.--': 'W', '-..-': 'X', '-.--': 'Y', '--..': 'Z',
    '-----': '0', '.----': '1', '..---': '2', '...--': '3', '....-': '4', '.....': '5', '-....': '6', '--...': '7', '---..': '8', '----.': '9',
    '.-.-.-': '.', '--..--': ',', '..--..': '?', '-..-.': '/', '-...-': '=', '.-.-.': '+', '-....-': '-', '.----.': "'",
    '-.--.-': ')', '---...': ':', '.-..-.': '"', '.--.-.': '@', '-.-.--': '!',
    '...-.-': '<SK>', '-.--.': '<KN>', '.-...': '<AS>', '...-.': '<SN>'
  };
  var ENC = {};
  for (var k in MORSE) if (MORSE[k].length === 1 || MORSE[k] === '<SK>') ENC[MORSE[k]] = k;

  // ---------------------------------------------------------------- radix-2 FFT (voor de toonzoeker)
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

  function CwDecoder() {
    this.onChar = null;      // function(tekst)
    this.tone = 700;         // Hz
    this.auto = true;        // toon automatisch zoeken
    this.squelch = 2.5;      // minimale verhouding signaal/ruis
    this.fs = 0;
    this.spectrum = null;    // Float32Array (dB) 0..fs/2, voor weergave
    this.level = 0;          // 0..1 voor weergave
    this.key = false;
  }

  CwDecoder.prototype._init = function (fs) {
    this.fs = fs;
    this.ph = 0;
    this.N = Math.max(8, Math.round(fs * 0.008));          // 8 ms integratie (~125 Hz bandbreedte)
    this.ri = new Float32Array(this.N); this.rq = new Float32Array(this.N); this.rp = 0; this.si = 0; this.sq = 0;
    this.stepN = Math.max(1, Math.round(fs * 0.002)); this.stepC = 0;   // elke 2 ms een beslissing
    this.noise = 0; this.peak = 0; this.steps = 0;
    this.state = false; this.cand = false; this.candN = 0;
    this.dur = 0;                 // ms in huidige toestand
    this.dot = 60;                // ms (20 WPM)
    this.marks = [];
    this.cur = '';                // huidig teken in punten/strepen
    this.charDone = true; this.wordDone = true;
    this.FN = 4096 * Math.max(1, Math.round(fs / 8000));
    this.fbuf = new Float32Array(this.FN); this.fpos = 0; this.fcount = 0;
    this.avgSpec = null;
  };

  CwDecoder.prototype.setTone = function (hz) { this.tone = hz; };

  CwDecoder.prototype.wpm = function () { return Math.round(1200 / this.dot); };

  CwDecoder.prototype._emit = function (s) { if (this.onChar) this.onChar(s); };

  CwDecoder.prototype._flushChar = function () {
    if (!this.cur) return;
    var c = MORSE[this.cur];
    this._emit(c !== undefined ? c : '\u00B7');   // onbekend teken
    this.cur = '';
  };

  CwDecoder.prototype._mark = function (ms) {
    if (ms < Math.max(8, 0.4 * this.dot)) return;          // storingspiekje
    if (ms < 5 * this.dot) {                                 // alleen plausibele tekens gebruiken voor de snelheid
      this.marks.push(ms);
      if (this.marks.length > 30) this.marks.shift();
    }
    if (this.marks.length >= 6) {
      var s = this.marks.slice().sort(function (a, b) { return a - b; });
      var lo = s[Math.floor(s.length * 0.1)], hi = s[Math.floor(s.length * 0.9)];
      var est;
      if (hi > 2.2 * lo) {                                   // punten en strepen aanwezig
        var split = Math.sqrt(lo * hi), d = [], h = [];
        s.forEach(function (x) { (x < split ? d : h).push(x); });
        // strepen zijn betrouwbaarder (korte storingen trekken de punten omlaag)
        est = h.length >= 3 ? h[h.length >> 1] / 3 : d[d.length >> 1];
      } else {                                               // een soort: punt of streep t.o.v. huidige schatting
        var m = s[s.length >> 1];
        est = m < 2 * this.dot ? m : m / 3;
      }
      est = Math.max(this.dot * 0.8, Math.min(this.dot * 1.25, est));   // geleidelijk aanpassen
      this.dot = this.dot * 0.7 + est * 0.3;
    }
    this.dot = Math.max(15, Math.min(240, this.dot));
    this.cur += ms < 2 * this.dot ? '.' : '-';
    if (this.cur.length > 7) this.cur = this.cur.slice(-7);
  };

  CwDecoder.prototype._tonesearch = function () {
    var N = this.FN, re = new Float32Array(N), im = new Float32Array(N), i;
    for (i = 0; i < N; i++) re[i] = this.fbuf[(this.fpos + i) % N] * (0.5 - 0.5 * Math.cos(2 * Math.PI * i / (N - 1)));
    fft2(re, im);
    var nb = N / 2, sp = new Float32Array(nb);
    for (i = 0; i < nb; i++) sp[i] = re[i] * re[i] + im[i] * im[i];
    if (!this.avgSpec || this.avgSpec.length !== nb) this.avgSpec = sp;
    else for (i = 0; i < nb; i++) this.avgSpec[i] = this.avgSpec[i] * 0.7 + sp[i] * 0.3;
    var db = new Float32Array(nb);
    for (i = 0; i < nb; i++) db[i] = 10 * Math.log10(this.avgSpec[i] + 1e-12);
    this.spectrum = db;
    if (!this.auto) return;
    var binHz = this.fs / N, b0 = Math.round(250 / binHz), b1 = Math.round(1200 / binHz), best = b0, vals = [];
    for (i = b0; i <= b1; i++) { vals.push(db[i]); if (db[i] > db[best]) best = i; }
    vals.sort(function (a, b) { return a - b; });
    var med = vals[vals.length >> 1];
    // alleen wisselen bij een duidelijke toon die sterker is dan wat er op de huidige toon staat
    var cur = Math.round(this.tone / binHz), curDb = -1e9;
    for (i = cur - 3; i <= cur + 3; i++) if (i >= 0 && i < nb && db[i] > curDb) curDb = db[i];
    if (db[best] - med > 15 && db[best] > curDb + 6) {
      var f = best * binHz;
      if (Math.abs(f - this.tone) > 12) { this.tone = f; this.peak = this.noise; this.marks = []; this.cur = ''; }
    }
  };

  // samples: Int16Array of Float32Array; fs: samplefrequentie
  CwDecoder.prototype.process = function (samples, fs) {
    if (fs !== this.fs) this._init(fs);
    var sc = samples instanceof Int16Array ? 1 / 32768 : 1, N = this.N, stepMs = this.stepN * 1000 / fs;
    var dph = 2 * Math.PI * this.tone / fs;
    for (var n = 0; n < samples.length; n++) {
      var x = samples[n] * sc;
      this.fbuf[this.fpos] = x; this.fpos = (this.fpos + 1) % this.FN;
      if (++this.fcount >= this.FN / 4) { this.fcount = 0; this._tonesearch(); dph = 2 * Math.PI * this.tone / fs; }
      this.ph += dph; if (this.ph > 6.283185307) this.ph -= 6.283185307;
      var i = x * Math.cos(this.ph), q = x * Math.sin(this.ph);
      this.si += i - this.ri[this.rp]; this.sq += q - this.rq[this.rp];
      this.ri[this.rp] = i; this.rq[this.rp] = q; this.rp = (this.rp + 1) % N;
      if (++this.stepC < this.stepN) continue;
      this.stepC = 0;
      var env = Math.sqrt(this.si * this.si + this.sq * this.sq) / N;
      // ruisvloer en signaalniveau volgen (de eerste seconde sneller)
      this.steps++;
      if (this.steps === 1) { this.noise = env; this.peak = env; }
      var slow = this.steps < 500 ? 0.01 : 0.0015;
      this.noise += (env - this.noise) * (env < this.noise ? 0.05 : slow);
      this.peak += (env - this.peak) * (env > this.peak ? 0.3 : slow);
      if (this.peak < this.noise) this.peak = this.noise;
      var open = this.peak > this.noise * this.squelch;
      var hiT = this.noise + 0.5 * (this.peak - this.noise), loT = this.noise + 0.35 * (this.peak - this.noise);
      var want = open && (this.state ? env > loT : env > hiT);
      this.level = Math.min(1, env / (this.peak * 1.1 + 1e-9));
      // ontdendering: nieuwe toestand moet 2 stappen (4 ms) aanhouden
      if (want !== this.state) {
        if (++this.candN >= 2) {
          var d = this.dur + (this.candN - 1) * stepMs;
          if (this.state) this._mark(d);
          this.state = want; this.dur = stepMs; this.candN = 0;
          if (want) { this.charDone = false; this.wordDone = false; }
        } else continue;
      } else { this.candN = 0; this.dur += stepMs; }
      this.key = this.state;
      if (!this.state) {
        if (!this.charDone && this.dur > 2.0 * this.dot) { this._flushChar(); this.charDone = true; }
        if (!this.wordDone && this.dur > 5.0 * this.dot) { this._emit(' '); this.wordDone = true; }
      }
    }
  };

  // voor tests: tekst -> lijst van [aan?, duur in ms]
  CwDecoder.keying = function (text, wpm) {
    var dot = 1200 / wpm, out = [];
    text.toUpperCase().split(' ').forEach(function (w, wi) {
      if (wi) out.push([false, 7 * dot]);
      var chars = w.match(/<[A-Z]+>|./g) || [];
      chars.forEach(function (c, ci) {
        if (ci) out.push([false, 3 * dot]);
        var code = ENC[c] || '';
        code.split('').forEach(function (s, si) {
          if (si) out.push([false, dot]);
          out.push([true, s === '.' ? dot : 3 * dot]);
        });
      });
    });
    return out;
  };

  root.CwDecoder = CwDecoder;
  if (typeof module !== 'undefined' && module.exports) module.exports = CwDecoder;
})(typeof window !== 'undefined' ? window : this);
