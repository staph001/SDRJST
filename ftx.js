// FT8/FT4-decoder voor SDR Twente Template Jan Staphorst.
// LDPC(174,91)-tabel uit WSJT-X (ldpc_174_91_c_parity), CRC-14 poly 0x2757.
(function (root) {
  'use strict';
  var NM = [[3,30,58,90,91,95,152],[4,31,59,92,114,145,255],[5,23,60,93,121,150,255],[6,32,61,94,95,142,255],[7,24,62,82,92,95,147],[5,31,63,96,125,137,255],[4,33,64,77,97,106,153],[8,34,65,98,138,145,255],[9,35,66,99,106,125,255],[10,36,66,86,100,138,157],[11,37,67,101,104,154,255],[12,38,68,102,148,161,255],[7,39,69,81,103,113,144],[13,40,70,87,101,122,155],[14,41,58,105,122,158,255],[0,32,71,105,106,156,255],[15,42,72,107,140,159,255],[16,36,73,80,108,130,153],[10,43,74,109,120,165,255],[44,54,63,110,129,160,172],[7,45,70,111,118,165,255],[17,35,75,88,112,113,142],[18,37,76,103,115,162,255],[19,46,69,91,137,164,255],[1,47,73,112,127,159,255],[20,44,77,82,116,120,150],[21,46,57,117,126,163,255],[15,38,61,111,133,157,255],[22,42,78,119,130,144,255],[18,34,58,72,109,124,160],[19,35,62,93,135,160,255],[13,30,78,97,131,163,255],[2,43,79,123,126,168,255],[18,45,80,116,134,166,255],[6,48,57,89,99,104,167],[11,49,60,117,118,143,255],[12,50,63,113,117,156,255],[23,51,75,128,147,148,255],[24,52,68,89,100,129,155],[19,45,64,79,119,139,169],[20,53,76,99,139,170,255],[34,81,132,141,170,173,255],[13,29,82,112,124,169,255],[3,28,67,119,133,172,255],[0,3,51,56,85,135,151],[25,50,55,90,121,136,167],[51,83,109,114,144,167,255],[6,49,80,98,131,172,255],[22,54,66,94,171,173,255],[25,40,76,108,140,147,255],[1,26,40,60,61,114,132],[26,39,55,123,124,125,255],[17,48,54,123,140,166,255],[5,32,84,107,115,155,255],[27,47,69,84,104,128,157],[8,53,62,130,146,154,255],[21,52,67,108,120,173,255],[2,12,47,77,94,122,255],[30,68,132,149,154,168,255],[11,42,65,88,96,134,158],[4,38,74,101,135,166,255],[1,53,85,100,134,163,255],[14,55,86,107,118,170,255],[9,43,81,90,110,143,148],[22,33,70,93,126,152,255],[10,48,87,91,141,156,255],[28,33,86,96,146,161,255],[29,49,59,85,136,141,161],[9,52,65,83,111,127,164],[21,56,84,92,139,158,255],[27,31,71,102,131,165,255],[27,28,83,87,116,142,149],[0,25,44,79,127,146,255],[16,26,88,102,115,152,255],[50,56,97,162,164,171,255],[20,36,72,137,151,168,255],[15,46,75,129,136,153,255],[2,23,29,71,103,138,255],[8,39,89,105,133,150,255],[14,57,59,73,110,149,162],[17,41,78,143,145,151,255],[24,37,64,98,121,159,255],[16,41,74,128,169,171,255]];
  var MN = (function () {
    var mn = []; for (var i = 0; i < 174; i++) mn.push([]);
    for (var m = 0; m < 83; m++) for (var j = 0; j < 7; j++) if (NM[m][j] !== 255) mn[NM[m][j]].push(m);
    return mn;
  })();
  var NMR = NM.map(function (r) { return r.filter(function (b) { return b !== 255; }); });

  var GRAY8 = [0, 1, 3, 2, 5, 6, 4, 7], COSTAS8 = [3, 1, 4, 0, 6, 5, 2];
  var GRAY4 = [0, 1, 3, 2];
  var COSTAS4 = [[0, 1, 3, 2], [1, 0, 2, 3], [2, 3, 1, 0], [3, 2, 0, 1]];
  var FT4XOR = (function () {
    var bytes = [0x4A, 0x5E, 0x89, 0xB4, 0xB0, 0x8A, 0x79, 0x55, 0xBE, 0x28], b = [];
    for (var i = 0; i < 77; i++) b.push((bytes[i >> 3] >> (7 - (i & 7))) & 1);
    return b;
  })();

  function inv(a) { var r = {}; for (var i = 0; i < a.length; i++) r[a[i]] = i; return r; }

  var MODES = {
    FT8: { name: 'FT8', sym: 1920, nSym: 79, nData: 58, bps: 3, nTones: 8, slot: 15, t0: 0.5,
      sync: [[0, COSTAS8], [36, COSTAS8], [72, COSTAS8]], gray: GRAY8,
      dataPos: (function () { var p = []; for (var i = 0; i < 58; i++) p.push(i < 29 ? 7 + i : 43 + (i - 29)); return p; })() },
    FT4: { name: 'FT4', sym: 576, nSym: 103, nData: 87, bps: 2, nTones: 4, slot: 7.5, t0: 0.5 + 0.048,
      sync: [[0, COSTAS4[0]], [33, COSTAS4[1]], [66, COSTAS4[2]], [99, COSTAS4[3]]], gray: GRAY4,
      dataPos: (function () { var p = []; for (var i = 0; i < 87; i++) p.push(i < 29 ? 4 + i : (i < 58 ? 37 + (i - 29) : 70 + (i - 58))); return p; })() }
  };

  // ------------------------------------------------------------------ CRC-14
  function crc14(bits) {
    var crc = 0;
    for (var i = 0; i < bits.length; i++) {
      var top = (crc >> 13) & 1;
      crc = ((crc << 1) & 0x3fff) | bits[i];
      if (top) crc ^= 0x2757;
    }
    return crc;
  }
  function crcOf77(a77) {
    var b = a77.slice(0, 77); for (var i = 0; i < 19; i++) b.push(0);
    return crc14(b);
  }
  function bitsToNum(b, s, n) { var v = 0; for (var i = 0; i < n; i++) v = v * 2 + b[s + i]; return v; }
  function bitsToBig(b, s, n) { var v = BigInt(0); for (var i = 0; i < n; i++) v = v * BigInt(2) + BigInt(b[s + i]); return v; }
  function numToBits(v, n) { var r = []; for (var i = n - 1; i >= 0; i--) r.push(Math.floor(v / Math.pow(2, i)) % 2); return r; }
  function bigToBits(v, n) { var r = []; for (var i = n - 1; i >= 0; i--) r.push(Number((v >> BigInt(i)) & BigInt(1))); return r; }

  // ------------------------------------------------------------------ LDPC-encoder (uit H afgeleid)
  var GEN = null;
  function buildGen() {
    var M = [];
    for (var m = 0; m < 83; m++) {
      var row = new Uint8Array(174);
      NMR[m].forEach(function (b) { row[b] = 1; });
      var r2 = new Uint8Array(174);
      for (var j = 0; j < 83; j++) r2[j] = row[91 + j];
      for (j = 0; j < 91; j++) r2[83 + j] = row[j];
      M.push(r2);
    }
    var r = 0;
    for (var c = 0; c < 83; c++) {
      var p = -1; for (var i = r; i < 83; i++) if (M[i][c]) { p = i; break; }
      var t = M[r]; M[r] = M[p]; M[p] = t;
      for (i = 0; i < 83; i++) if (i !== r && M[i][c]) for (j = 0; j < 174; j++) M[i][j] ^= M[r][j];
      r++;
    }
    GEN = M.map(function (row) { return row.slice(83); });
  }
  function ldpcEncode(a91) {
    if (!GEN) buildGen();
    var cw = a91.slice();
    for (var m = 0; m < 83; m++) { var s = 0, g = GEN[m]; for (var j = 0; j < 91; j++) s ^= g[j] & a91[j]; cw.push(s); }
    return cw;
  }

  // ------------------------------------------------------------------ toonopbouw (voor tests)
  function tones(modeName, a77) {
    var M = MODES[modeName], msg = a77.slice();
    if (modeName === 'FT4') for (var i = 0; i < 77; i++) msg[i] ^= FT4XOR[i];
    var a91 = msg.concat(numToBits(crcOf77(msg), 14));
    var cw = ldpcEncode(a91), t = new Array(M.nSym);
    M.sync.forEach(function (s) { for (var k = 0; k < s[1].length; k++) t[s[0] + k] = s[1][k]; });
    for (i = 0; i < M.nData; i++) {
      var v = 0; for (var b = 0; b < M.bps; b++) v = v * 2 + cw[M.bps * i + b];
      t[M.dataPos[i]] = M.gray[v];
    }
    return t;
  }

  // ------------------------------------------------------------------ berichten (77 bits)
  var NTOKENS = 2063592, MAX22 = 4194304, MAXGRID4 = 32400;
  var C1 = ' 0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZ', C2 = '0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZ', C3 = '0123456789', C4 = ' ABCDEFGHIJKLMNOPQRSTUVWXYZ';
  var C38 = ' 0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZ/', C42 = ' 0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZ+-./?';
  var hashTable = {};   // hash -> roepnaam (gevuld met gedecodeerde roepnamen)

  function ihashcall(call, m) {
    var c = (call + '           ').substring(0, 11), n = BigInt(0);
    for (var i = 0; i < 11; i++) { var j = C38.indexOf(c[i]); if (j < 0) j = 0; n = n * BigInt(38) + BigInt(j); }
    n = (n * BigInt('47055833459')) & BigInt('0xFFFFFFFFFFFFFFFF');
    return Number(n >> BigInt(64 - m));
  }
  function remember(call) {
    if (!call || call.indexOf('<') >= 0 || call.length < 3) return;
    hashTable['10:' + ihashcall(call, 10)] = call;
    hashTable['12:' + ihashcall(call, 12)] = call;
    hashTable['22:' + ihashcall(call, 22)] = call;
  }
  function lookup(bitsN, h) { var c = hashTable[bitsN + ':' + h]; return c ? '<' + c + '>' : '<...>'; }

  function unpack28(n) {
    if (n < NTOKENS) {
      if (n === 0) return 'DE';
      if (n === 1) return 'QRZ';
      if (n === 2) return 'CQ';
      if (n <= 1002) return 'CQ ' + ('00' + (n - 3)).slice(-3);
      if (n <= 532443) {
        var k = n - 1003, s = '';
        for (var i = 0; i < 4; i++) { s = C4[k % 27] + s; k = Math.floor(k / 27); }
        return 'CQ ' + s.trim();
      }
      return null;
    }
    n -= NTOKENS;
    if (n < MAX22) return lookup(22, n);
    n -= MAX22;
    var i6 = n % 27; n = Math.floor(n / 27);
    var i5 = n % 27; n = Math.floor(n / 27);
    var i4 = n % 27; n = Math.floor(n / 27);
    var i3 = n % 10; n = Math.floor(n / 10);
    var i2 = n % 36; n = Math.floor(n / 36);
    var i1 = n;
    if (i1 >= 37) return null;
    var call = (C1[i1] + C2[i2] + C3[i3] + C4[i4] + C4[i5] + C4[i6]).trim();
    return call.indexOf(' ') >= 0 ? null : call;
  }

  function reportText(irpt, r) {
    var s = irpt < 0 ? '-' : '+', a = Math.abs(irpt);
    return (r ? 'R' : '') + s + (a < 10 ? '0' : '') + a;
  }

  function unpack77(b) {
    var i3 = bitsToNum(b, 74, 3), n3 = bitsToNum(b, 71, 3);
    if (i3 === 1 || i3 === 2) {
      var n1 = bitsToNum(b, 0, 28), p1 = b[28], n2 = bitsToNum(b, 29, 28), p2 = b[57], ir = b[58], g = bitsToNum(b, 59, 15);
      var c1 = unpack28(n1), c2 = unpack28(n2);
      if (!c1 || !c2) return null;
      var suf = i3 === 1 ? '/R' : '/P';
      if (p1 && c1.indexOf('<') < 0) c1 += suf;
      if (p2 && c2.indexOf('<') < 0) c2 += suf;
      var tail;
      if (g <= MAXGRID4) {
        if (g === MAXGRID4) return null;
        var j4 = g % 10, t = Math.floor(g / 10), j3 = t % 10; t = Math.floor(t / 10);
        var j2 = t % 18, j1 = Math.floor(t / 18);
        if (j1 > 17) return null;
        tail = (ir ? 'R ' : '') + String.fromCharCode(65 + j1) + String.fromCharCode(65 + j2) + j3 + j4;
      } else {
        var irpt = g - MAXGRID4;
        if (irpt === 1) tail = '';
        else if (irpt === 2) tail = 'RRR';
        else if (irpt === 3) tail = 'RR73';
        else if (irpt === 4) tail = '73';
        else tail = reportText(irpt - 35, ir);
      }
      if (c1.indexOf('CQ') !== 0 && c1 !== 'QRZ' && c1 !== 'DE') remember(c1.replace(/\/[RP]$/, ''));
      remember(c2.replace(/\/[RP]$/, ''));
      return (c1 + ' ' + c2 + (tail ? ' ' + tail : '')).trim();
    }
    if (i3 === 4) {
      var h12 = bitsToNum(b, 0, 12), c58 = bitsToBig(b, 12, 58), h1 = b[70], r2 = bitsToNum(b, 71, 2), cq = b[73];
      var s = '';
      for (var i = 0; i < 11; i++) { s = C38[Number(c58 % BigInt(38))] + s; c58 = c58 / BigInt(38); }
      s = s.trim();
      remember(s);
      var other = lookup(12, h12);
      var rr = ['', 'RRR', 'RR73', '73'][r2];
      if (cq) return 'CQ ' + s;
      var a = h1 ? s : other, bb = h1 ? other : s;
      return (a + ' ' + bb + (rr ? ' ' + rr : '')).trim();
    }
    if (i3 === 0 && n3 === 0) {
      var v = bitsToBig(b, 0, 71), txt = '';
      for (i = 0; i < 13; i++) { txt = C42[Number(v % BigInt(42))] + txt; v = v / BigInt(42); }
      return txt.trim();
    }
    if (i3 === 0 && n3 === 5) {
      var hx = bitsToBig(b, 0, 71).toString(16).toUpperCase();
      return hx.replace(/^0+/, '') || '0';
    }
    if (i3 === 0 && n3 === 1) {
      var ca = unpack28(bitsToNum(b, 0, 28)), cb = unpack28(bitsToNum(b, 28, 28)), h10 = bitsToNum(b, 56, 10), r5 = bitsToNum(b, 66, 5);
      if (!ca || !cb) return null;
      return ca + ' RR73; ' + cb + ' ' + lookup(10, h10) + ' ' + reportText(2 * r5 - 30, false);
    }
    return null;   // overige (zeldzame) berichttypen niet tonen: voorkomt valse decoderingen
  }

  // eenvoudige packer (voor tests): standaardberichten en vrije tekst
  function pack28(tok) {
    if (tok === 'DE') return 0; if (tok === 'QRZ') return 1; if (tok === 'CQ') return 2;
    var c = tok;
    if (C3.indexOf(c[2]) >= 0 && c.length <= 6) c = c;
    else if (C3.indexOf(c[1]) >= 0 && c.length <= 5) c = ' ' + c;
    else return -1;
    c = (c + '      ').substring(0, 6);
    var i1 = C1.indexOf(c[0]), i2 = C2.indexOf(c[1]), i3 = C3.indexOf(c[2]), i4 = C4.indexOf(c[3]), i5 = C4.indexOf(c[4]), i6 = C4.indexOf(c[5]);
    if (i1 < 0 || i2 < 0 || i3 < 0 || i4 < 0 || i5 < 0 || i6 < 0) return -1;
    return NTOKENS + MAX22 + ((((i1 * 36 + i2) * 10 + i3) * 27 + i4) * 27 + i5) * 27 + i6;
  }
  function pack77(text) {
    var w = text.trim().toUpperCase().split(/\s+/);
    if (w.length >= 2 && w.length <= 4) {
      var n1 = pack28(w[0]), n2 = pack28(w[1]), ir = 0, g = MAXGRID4 + 1, ok = n1 >= 0 && n2 >= 0;
      var last = w.length > 2 ? w.slice(2).join(' ') : '';
      if (ok) {
        var m;
        if (last === '') g = MAXGRID4 + 1;
        else if (last === 'RRR') g = MAXGRID4 + 2;
        else if (last === 'RR73') g = MAXGRID4 + 3;
        else if (last === '73') g = MAXGRID4 + 4;
        else if ((m = /^(R )?([A-R])([A-R])([0-9])([0-9])$/.exec(last))) {
          ir = m[1] ? 1 : 0;
          g = ((m[2].charCodeAt(0) - 65) * 18 + (m[3].charCodeAt(0) - 65)) * 100 + (+m[4]) * 10 + (+m[5]);
        } else if ((m = /^(R)?([+-])([0-9]{2})$/.exec(last))) {
          ir = m[1] ? 1 : 0;
          g = MAXGRID4 + 35 + (m[2] === '-' ? -1 : 1) * (+m[3]);
        } else ok = false;
      }
      if (ok) return numToBits(n1, 28).concat([0], numToBits(n2, 28), [0], [ir], numToBits(g, 15), numToBits(1, 3));
    }
    var t = (text.toUpperCase() + '             ').substring(0, 13), v = BigInt(0);
    for (var i = 0; i < 13; i++) { var j = C42.indexOf(t[i]); v = v * BigInt(42) + BigInt(j < 0 ? 0 : j); }
    return bigToBits(v, 71).concat([0, 0, 0], [0, 0, 0]);
  }

  // ------------------------------------------------------------------ FFT (willekeurige lengte, mixed radix)
  var fftCache = {};
  function fftPlan(N) {
    if (fftCache[N]) return fftCache[N];
    var cos = new Float64Array(N), sin = new Float64Array(N);
    for (var k = 0; k < N; k++) { cos[k] = Math.cos(2 * Math.PI * k / N); sin[k] = -Math.sin(2 * Math.PI * k / N); }
    var f = [], n = N, p = 2;
    while (n > 1) { while (n % p) p++; f.push(p); n /= p; }
    return (fftCache[N] = { N: N, cos: cos, sin: sin, factors: f });
  }
  function fftRec(plan, re, im, off, stride, N, fi, oRe, oIm, oOff) {
    if (N === 1) { oRe[oOff] = re[off]; oIm[oOff] = im[off]; return; }
    var p = plan.factors[fi], m = N / p, tw = plan.N / N, q, k, r;
    for (q = 0; q < p; q++) fftRec(plan, re, im, off + q * stride, stride * p, m, fi + 1, oRe, oIm, oOff + q * m);
    var tRe = new Float64Array(p), tIm = new Float64Array(p);
    for (k = 0; k < m; k++) {
      for (q = 0; q < p; q++) {
        var idx = (q * k * tw) % plan.N, c = plan.cos[idx], s = plan.sin[idx];
        var xr = oRe[oOff + q * m + k], xi = oIm[oOff + q * m + k];
        tRe[q] = xr * c - xi * s; tIm[q] = xr * s + xi * c;
      }
      for (r = 0; r < p; r++) {
        var sr = 0, si = 0;
        for (q = 0; q < p; q++) {
          var id2 = (((q * r * m) % N) * tw) % plan.N, c2 = plan.cos[id2], s2 = plan.sin[id2];
          sr += tRe[q] * c2 - tIm[q] * s2; si += tRe[q] * s2 + tIm[q] * c2;
        }
        // tijdelijk in hulpbuffer om overschrijven te voorkomen
        plan._bRe[r * m + k] = sr; plan._bIm[r * m + k] = si;
      }
    }
    for (k = 0; k < N; k++) { oRe[oOff + k] = plan._bRe[k]; oIm[oOff + k] = plan._bIm[k]; }
  }
  function fft(re, im) {
    var N = re.length, plan = fftPlan(N);
    if (!plan._bRe) { plan._bRe = new Float64Array(N); plan._bIm = new Float64Array(N); }
    var oRe = new Float64Array(N), oIm = new Float64Array(N);
    fftRec(plan, re, im, 0, 1, N, 0, oRe, oIm, 0);
    return [oRe, oIm];
  }

  // ------------------------------------------------------------------ decoder
  function bpDecode(llr, maxIter) {
    var tov = [], toc = [], plain = new Uint8Array(174), n, k, m, j;
    for (n = 0; n < 174; n++) tov.push([0, 0, 0]);
    for (m = 0; m < 83; m++) toc.push(new Float64Array(NMR[m].length));
    for (var it = 0; it <= maxIter; it++) {
      for (n = 0; n < 174; n++) { var s = llr[n] + tov[n][0] + tov[n][1] + tov[n][2]; plain[n] = s > 0 ? 1 : 0; }
      var err = 0;
      for (m = 0; m < 83; m++) { var x = 0, row = NMR[m]; for (j = 0; j < row.length; j++) x ^= plain[row[j]]; if (x) err++; }
      if (err === 0) return plain;
      if (it === maxIter) break;
      for (m = 0; m < 83; m++) {
        row = NMR[m];
        for (j = 0; j < row.length; j++) {
          n = row[j]; var T = llr[n], mn = MN[n];
          for (k = 0; k < 3; k++) if (mn[k] !== m) T += tov[n][k];
          toc[m][j] = Math.tanh(-T / 2);
        }
      }
      for (n = 0; n < 174; n++) {
        mn = MN[n];
        for (k = 0; k < 3; k++) {
          m = mn[k]; row = NMR[m]; var P = 1;
          for (j = 0; j < row.length; j++) if (row[j] !== n) P *= toc[m][j];
          if (P > 0.9999999) P = 0.9999999; else if (P < -0.9999999) P = -0.9999999;
          tov[n][k] = -2 * 0.5 * Math.log((1 + P) / (1 - P));
        }
      }
    }
    return null;
  }

  function FtxDecoder(modeName) {
    this.M = MODES[modeName];
    this.fs = 12000;
    this.fmin = 150; this.fmax = 3100;
    this.maxCand = modeName === 'FT8' ? 160 : 120;
    this.minScore = 1.5;
  }

  FtxDecoder.prototype.spectrogram = function (x) {
    var M = this.M, sym = M.sym, hop = sym / 2, nfft = sym * 2, binHz = this.fs / nfft;
    var b0 = Math.floor(this.fmin / binHz), b1 = Math.ceil(this.fmax / binHz) + 2 * M.nTones;
    var nb = b1 - b0, frames = [];
    var re = new Float64Array(nfft), im = new Float64Array(nfft);
    for (var s = 0; s + sym <= x.length; s += hop) {
      re.fill(0); im.fill(0);
      for (var i = 0; i < sym; i++) re[i] = x[s + i];
      var X = fft(re, im), row = new Float32Array(nb);
      for (var b = 0; b < nb; b++) { var a = X[0][b0 + b], c = X[1][b0 + b]; row[b] = a * a + c * c; }
      frames.push(row);
    }
    return { frames: frames, b0: b0, nb: nb, binHz: binHz, hopS: hop / this.fs };
  };

  // samples: Float32Array (12 kHz) die begint op tijd 'startSec' t.o.v. het begin van de periode
  FtxDecoder.prototype.decode = function (x, startSec) {
    var M = this.M, S = this.spectrogram(x), F = S.frames, nF = F.length, nb = S.nb;
    if (nF < 2 * M.nSym) return [];
    // dB-waarden
    var D = F.map(function (r) { var d = new Float32Array(r.length); for (var i = 0; i < r.length; i++) d[i] = 10 * Math.log10(r[i] + 1e-12); return d; });
    var span = 2 * (M.nSym - 1), maxT = nF - span - 1, maxB = nb - 2 * (M.nTones - 1) - 1;
    var cands = [];
    for (var t = 0; t <= maxT; t++) {
      for (var f = 0; f <= maxB; f++) {
        var sc = 0, cnt = 0;
        for (var si = 0; si < M.sync.length; si++) {
          var pos = M.sync[si][0], cs = M.sync[si][1];
          for (var k = 0; k < cs.length; k++) {
            var fr = t + 2 * (pos + k), row = D[fr], bin = f + 2 * cs[k], p = row[bin];
            if (cs[k] > 0) { sc += p - row[bin - 2]; cnt++; }
            if (cs[k] < M.nTones - 1) { sc += p - row[bin + 2]; cnt++; }
            if (fr - 2 >= 0) { sc += p - D[fr - 2][bin]; cnt++; }
            if (fr + 2 < nF) { sc += p - D[fr + 2][bin]; cnt++; }
          }
        }
        sc /= cnt;
        if (sc > this.minScore) cands.push({ t: t, f: f, s: sc });
      }
    }
    cands.sort(function (a, b) { return b.s - a.s; });
    var kept = [];
    for (var i = 0; i < cands.length && kept.length < this.maxCand; i++) {
      var c = cands[i], dup = false;
      for (var j = 0; j < kept.length; j++) if (Math.abs(kept[j].t - c.t) <= 1 && Math.abs(kept[j].f - c.f) <= 1) { dup = true; break; }
      if (!dup) kept.push(c);
    }

    var results = {}, out = [];
    for (i = 0; i < kept.length; i++) {
      c = kept[i];
      var r = this._try(D, F, c, S);
      if (!r) continue;
      if (results[r.text] && results[r.text].snr >= r.snr) continue;
      r.dt = startSec + c.t * S.hopS - M.t0;
      r.freq = (S.b0 + c.f) * S.binHz;
      results[r.text] = r;
    }
    for (var key in results) out.push(results[key]);
    out.sort(function (a, b) { return a.freq - b.freq; });
    return out;
  };

  FtxDecoder.prototype._try = function (D, F, c, S) {
    var M = this.M, nb = M.bps, nT = M.nTones, llr = new Float64Array(174), q = 0;
    for (var i = 0; i < M.nData; i++) {
      var row = D[c.t + 2 * M.dataPos[i]], s = [];
      for (var k = 0; k < nT; k++) s.push(row[c.f + 2 * M.gray[k]]);   // s[v] = vermogen van de toon voor waarde v
      for (var b = 0; b < nb; b++) {
        var m1 = -1e9, m0 = -1e9, mask = 1 << (nb - 1 - b);
        for (var v = 0; v < nT; v++) { if (v & mask) { if (s[v] > m1) m1 = s[v]; } else if (s[v] > m0) m0 = s[v]; }
        llr[q++] = m1 - m0;
      }
    }
    var sum = 0, sum2 = 0;
    for (i = 0; i < 174; i++) { sum += llr[i]; sum2 += llr[i] * llr[i]; }
    var vr = sum2 / 174 - (sum / 174) * (sum / 174);
    if (vr <= 0) return null;
    var sc = Math.sqrt(24 / vr);
    for (i = 0; i < 174; i++) llr[i] *= sc;
    var cw = bpDecode(llr, 30);
    if (!cw) return null;
    var a = Array.prototype.slice.call(cw, 0, 91), msg = a.slice(0, 77);
    if (crcOf77(msg) !== bitsToNum(a, 77, 14)) return null;
    if (M.name === 'FT4') for (i = 0; i < 77; i++) msg[i] ^= FT4XOR[i];
    var allZero = true; for (i = 0; i < 77; i++) if (msg[i]) { allZero = false; break; }
    if (allZero) return null;
    var text = unpack77(msg);
    if (!text) return null;
    // SNR-schatting: toonvermogen t.o.v. ruis per bin, omgerekend naar 2500 Hz
    var cwArr = Array.prototype.slice.call(cw), sig = 0, noise = [], fr;
    var tns = new Array(M.nSym);
    M.sync.forEach(function (sy) { for (var k = 0; k < sy[1].length; k++) tns[sy[0] + k] = sy[1][k]; });
    for (i = 0; i < M.nData; i++) { var v2 = 0; for (b = 0; b < nb; b++) v2 = v2 * 2 + cwArr[nb * i + b]; tns[M.dataPos[i]] = M.gray[v2]; }
    for (i = 0; i < M.nSym; i++) {
      fr = F[c.t + 2 * i];
      sig += fr[c.f + 2 * tns[i]];
      // ruis: bins net buiten het signaal
      var lo = c.f - 6, hi = c.f + 2 * nT + 6;
      if (lo >= 0) noise.push(fr[lo]);
      if (hi < fr.length) noise.push(fr[hi]);
    }
    sig /= M.nSym;
    noise.sort(function (x, y) { return x - y; });
    var N0 = noise.length ? noise[noise.length >> 1] / 0.69 : 1e-12;   // mediaan -> gemiddelde (exp. verdeling)
    var snrLin = Math.max(1e-3, (sig - N0) / N0);
    var bw = this.fs / M.sym;   // ruisbandbreedte van een bin
    var snr = Math.round(10 * Math.log10(snrLin) - 10 * Math.log10(2500 / bw));
    if (snr < -30) snr = -30; if (snr > 40) snr = 40;
    return { text: text, snr: snr };
  };

  var api = { MODES: MODES, FtxDecoder: FtxDecoder, pack77: pack77, unpack77: unpack77, tones: tones,
              crcOf77: crcOf77, ldpcEncode: ldpcEncode, fft: fft, numToBits: numToBits };
  root.Ftx = api;
  if (typeof module !== 'undefined' && module.exports) module.exports = api;
})(typeof window !== 'undefined' ? window : this);
