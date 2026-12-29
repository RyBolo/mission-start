// Makes the pictures in src/parts from the AC Parts Sheet wallpaper, using its own models and shading.
//   node tools/bake.js C:\path\to\ac-partsheet\index.html
// Needs Node and Microsoft Edge. Not used when installing or playing.
const fs = require('fs'), os = require('os'), path = require('path'), http = require('http'), { spawn } = require('child_process');
const sheet = process.argv[2], out = path.join(__dirname, '..', 'src', 'parts');
if (!sheet) { console.error('Usage: node tools/bake.js path/to/index.html'); process.exit(1); }

// Runs inside the wallpaper's page, after its own code.
function bake() {
  const BIG = [1300, 1000], SMALL = [520, 640], MOST = 8;
  const line = [];
  // Each part: which way it is seen from, its labels, and where they go (tb: above and below, lr: both sides)
  const SHOTS = [[LBACK, L, 'cannon', 'tb'], [RARM, R, 'rifle', 'tb'], [LARM, L, 'blade', 'tb'], [ARMS, iso(0.6, 0.3), 'armIso', 'lr'], [LEGS, L, 'leg', 'lr'],
    [CORE, iso(0.6, 0.3), 'coreIso', 'lr'], [HEAD, iso(0.6, 0.2), 'head', 'lr'], [RBACK, iso(0.65, 0.3), 'rack', 'lr'], [GEN, iso(0.5, 0.3), 'gen', 'lr'], [BOOST, iso(2.5, 0.25), 'boost', 'lr']];

  function view(id, [yaw, pitch], [w, h]) {
    const Q = rot(yaw, pitch), lo = [1e9, 1e9, 1e9], hi = lo.map(v => -v);
    for (const t of id < 0 ? tri.filter(t => t.part !== JOINT) : TRIS[id]) for (const p of t.p) for (let i = 0; i < 3; i++) { const q = dot(Q[i], p); lo[i] = Math.min(lo[i], q); hi[i] = Math.max(hi[i], q); }
    const c = lo.map((a, i) => (a + hi[i]) / 2), ew = hi[0] - lo[0], eh = hi[1] - lo[1], scale = Math.min((w - 8) / ew, (h - 8) / eh);
    return { id, Q, live: false, ew, eh, scale, w: Math.ceil(ew * scale) + 8, h: Math.ceil(eh * scale) + 8, mid: [0, 1, 2].map(i => Q[0][i] * c[0] + Q[1][i] * c[1] + Q[2][i] * c[2]) };
  }
  // Drawn at twice the size and shrunk, for clean edges
  const use = gl.useProgram.bind(gl); let hideFill = false;
  gl.useProgram = p => { const on = !(hideFill && p === fillP.p); gl.colorMask(on, on, on, on); use(p); };
  function shoot(v, { hot = -1, lines = false } = {}) {
    W = gl.canvas.width = v.w * 2; H = gl.canvas.height = v.h * 2; S = 2;
    heat.fill(0); if (hot >= 0) heat[hot] = 1;
    cfg.lit = lines ? 0 : 1; hideFill = lines;
    gl.colorMask(true, true, true, true); gl.viewport(0, 0, W, H); gl.clearColor(0, 0, 0, 0); gl.depthMask(true);
    gl.enable(gl.DEPTH_TEST); gl.blendFunc(gl.ONE, gl.ONE_MINUS_SRC_ALPHA); gl.clear(gl.COLOR_BUFFER_BIT | gl.DEPTH_BUFFER_BIT);
    drawViews([{ ...v, scale: v.scale * 2, cx: W / 2, cy: H / 2 }], hot < 0 ? 0 : hot, cfg.accent.map(c => c / 255));
    const c = document.createElement('canvas'); c.width = v.w; c.height = v.h;
    const x = c.getContext('2d'); x.imageSmoothingQuality = 'high'; x.drawImage(gl.canvas, 0, 0, v.w, v.h); return c;
  }
  // Only what the red version changes
  function difference(a, b) {
    const x = b.getContext('2d'), p = a.getContext('2d').getImageData(0, 0, a.width, a.height).data, d = x.getImageData(0, 0, b.width, b.height), q = d.data;
    for (let i = 0; i < q.length; i += 4) if (Math.abs(p[i] - q[i]) + Math.abs(p[i + 1] - q[i + 1]) + Math.abs(p[i + 2] - q[i + 2]) < 12) q[i + 3] = 0;
    x.putImageData(d, 0, 0); return b;
  }
  const files = {}, save = (name, c) => { files[name] = c.toDataURL('image/png').split(',')[1]; };

  for (const [id, o, notes, side] of SHOTS) {
    const v = view(id, o, BIG), n = NUM[id];
    save(`${n}.png`, shoot(v)); save(`${n}-lines.png`, shoot(v, { lines: true }));
    const flat = !o[2];
    line.push(['part', n, PARTS[id].name, PARTS[id].code, PARTS[id].mass, EN[id], side, flat ? v.ew.toFixed(2) + ' m' : '', flat ? v.eh.toFixed(2) + ' m' : ''].join('|'));
    const all = NOTE[notes], step = Math.max(1, all.length / MOST);
    for (let i = 0; i < all.length && Math.floor(i / step) < MOST; i++) {
      if (Math.floor(i / step) === Math.floor((i - 1) / step) && i) continue;
      const [name, at, k] = all[i], d = bend(id, at).map((q, j) => q - v.mid[j]);
      line.push(['label', `${n}.${k}`, name.toUpperCase(), ((v.w / 2 + dot(v.Q[0], d) * v.scale) / v.w).toFixed(4), ((v.h / 2 - dot(v.Q[1], d) * v.scale) / v.h).toFixed(4)].join('|'));
    }
  }
  for (const [name, o] of [['front', F], ['side', L]]) {
    const v = view(ALL, o, SMALL), plain = shoot(v); save(`${name}.png`, plain);
    for (const [id] of SHOTS) save(`${name}-${NUM[id]}.png`, difference(plain, shoot(v, { hot: id })));
  }
  files['parts.txt'] = btoa(line.join('\n') + '\n');
  return files;
}

const seed = `<script>{ let s = 7; Math.random = () => (s = s * 16807 % 2147483647) / 2147483647; }</script>`;   // same stains every time
const run = `<script>{ let r; try { r = JSON.stringify((${bake})()); } catch (e) { r = JSON.stringify({ error: String(e.stack) }); } fetch('/done', { method: 'POST', body: r }); }</script>`;
const page = fs.readFileSync(sheet, 'utf8').replace('<head>', () => '<head>' + seed).replace('</body>', () => run + '</body>');
const profile = fs.mkdtempSync(path.join(os.tmpdir(), 'bake-'));
let edge;
const server = http.createServer((q, a) => {
  if (q.url !== '/done') { a.setHeader('content-type', 'text/html'); return a.end(q.url === '/' ? page : ''); }
  const got = []; q.on('data', d => got.push(d)); q.on('end', () => {
    a.end(); const files = JSON.parse(Buffer.concat(got));
    if (files.error) console.error(files.error);
    else { fs.mkdirSync(out, { recursive: true }); for (const f in files) fs.writeFileSync(path.join(out, f), Buffer.from(files[f], 'base64')); console.log(`Wrote ${Object.keys(files).length} files to ${out}`); }
    edge.kill(); server.close(); process.exitCode = files.error ? 1 : 0;
    setTimeout(() => { try { fs.rmSync(profile, { recursive: true, force: true }); } catch { } process.exit(); }, 1500);
  });
}).listen(0, '127.0.0.1', () => {
  const exe = ['C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe', 'C:/Program Files/Microsoft/Edge/Application/msedge.exe'].find(fs.existsSync);
  edge = spawn(exe, ['--headless=new', '--no-first-run', '--user-data-dir=' + profile, '--window-size=1720,720', `http://127.0.0.1:${server.address().port}/`], { stdio: 'ignore' });
  setTimeout(() => { console.error('Timed out.'); edge.kill(); process.exit(1); }, 150000).unref();
});
