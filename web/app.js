// Mi Launcher page. Talks to Launcher.cs through WebView2 messages:
//   page -> app: {cmd: 'play' | 'set' | 'details' | 'saves' | 'logs', key, value}
//   app -> page: {type: 'init' | 'state' | 'busy' | 'clock' | 'session' | 'details', ...}
'use strict';
const $ = (id) => document.getElementById(id);
const host = window.chrome && window.chrome.webview;
const send = (m) => host && host.postMessage(m);

const settings = { Res: '1920x1080', Fps: '60', Console: 'series-s' };
const RES = { '1280x720': '720p', '1920x1080': '1080p', '2560x1440': '1440p' };
let busy = false, ready = true, hasGame = true;

// ---------- segmented controls
function paintSeg(seg) {
  const v = settings[seg.dataset.key];
  const btns = [...seg.querySelectorAll('button')];
  const i = Math.max(0, btns.findIndex((b) => b.dataset.v === v));
  btns.forEach((b, j) => b.setAttribute('aria-pressed', j === i));
  const thumb = seg.querySelector('.thumb');
  // a button marked data-wide takes two places (Unlimited)
  const size = btns.map((b) => ('wide' in b.dataset ? 2 : 1)), sum = (a) => a.reduce((x, y) => x + y, 0);
  thumb.style.width = `calc((100% - 4px) * ${size[i] / sum(size)})`;
  thumb.style.transform = `translateX(${(sum(size.slice(0, i)) / size[i]) * 100}%)`;
}
// one short line under the settings, only for choices that can cause trouble
function paintNote() {
  const x = settings.Console === 'series-x', big = settings.Res === '2560x1440';
  const t = settings.Fps === '1000' ? 'Unlimited is experimental. If cars or animations look odd, go back to 60.'
    : x && big ? '1440p with Series X needs a lot of video memory. If it stutters, lower one of them.'
    : x ? 'Series X needs more video memory than Series S.'
    : big ? '1440p needs more video memory than 1080p.' : '';
  $('set-note').textContent = t; $('set-note').hidden = !t;
}
document.querySelectorAll('.seg').forEach((seg) => {
  seg.addEventListener('click', (e) => {
    const b = e.target.closest('button'); if (!b || busy) return;
    settings[seg.dataset.key] = b.dataset.v;
    paintSeg(seg); paintNote();
    send({ cmd: 'set', key: seg.dataset.key, value: b.dataset.v });
    if (ready) showReady();
  });
});
const paintAll = () => { document.querySelectorAll('.seg').forEach(paintSeg); paintNote(); };

// ---------- hero status
function setHero(tone, eyebrow, headline, lead) {
  // the title stays the game's name; the line under it carries the status
  $('dot').className = 'dot ' + tone;
  $('lead').textContent = tone === 'ok' && eyebrow === 'Ready' ? lead : `${eyebrow}. ${lead}`;
  const h = document.querySelector('.hero');
  h.animate([{ opacity: .4 }, { opacity: 1 }], { duration: 260, easing: 'ease-out' });
}
function readyLead() {
  const up = { dlss: 'DLSS', fsr: 'FSR' }[settings.Upscaler];
  const fg = up && settings.FrameGen && settings.FrameGen !== 'off' ? ` ${settings.FrameGen}` : '';
  return `${RES[settings.Res] || settings.Res} · ${settings.Fps === '1000' ? 'Unlimited' : settings.Fps} fps · ${settings.Console === 'series-x' ? 'Series X' : 'Series S'}` + (up ? ` · ${up}${fg}` : '');
}
function showReady() {
  ready = true;
  if (!hasGame) setHero('warn', 'Choose the game', '', 'Select the folder of your copy of the game to start.');
  else setHero('ok', 'Ready', 'Ready to play.', readyLead());
}
function showGame(m) {
  hasGame = !!m.game;
  const name = m.gameDir ? m.gameDir.replace(/[\\/]+$/, '').split(/[\\/]/).pop() : '';
  $('game').textContent = hasGame ? name : 'No game folder';
  $('game').title = m.gameDir || '';
  $('game').classList.toggle('bad', !hasGame);
  $('pickgame').textContent = hasGame ? 'Change' : 'Choose';
  $('play').classList.toggle('noicon', busy || !hasGame);
  if (!busy) $('playtext').textContent = hasGame ? 'Play' : 'Choose game folder';
}

function setBusy(b) {
  busy = b;
  document.body.classList.toggle('playing', !!b);   // lighter page while the game runs
  $('play').disabled = b;
  $('opts').disabled = b;
  $('play').classList.toggle('noicon', b || !hasGame);
  $('playtext').textContent = b ? 'Running' : (hasGame ? 'Play' : 'Choose game folder');
  $('pickgame').disabled = b;
  $('timer').hidden = !b;
  document.querySelectorAll('.seg').forEach((s) => s.classList.toggle('disabled', b));
  paintLaunch();   // choices are fixed while the game runs
}

// ---------- last session
function setNum(id, v) { const e = $(id); e.textContent = v ?? '–'; e.classList.toggle('muted', v == null); }
function drawSpark(list) {
  const svg = $('spark');
  const v = (list || []).map(Number);
  svg.innerHTML = '';
  const has = v.length >= 2;
  svg.style.display = has ? 'block' : 'none';
  $('empty').hidden = has;
  if (!has) return;
  const W = 1000, H = 62, pad = 4;
  svg.setAttribute('viewBox', `0 0 ${W} ${H}`);
  const max = Math.max(...v) + 4, lo = Math.max(0, Math.min(...v) - 10), span = Math.max(10, max - lo);
  const y = (f) => pad + (H - 2 * pad) * (1 - (f - lo) / span);
  const pts = v.map((f, i) => [i * W / (v.length - 1), y(f)]);
  // smooth line through the points (Catmull-Rom to Bezier)
  let d = `M${pts[0][0]},${pts[0][1]}`;
  for (let i = 0; i < pts.length - 1; i++) {
    const p0 = pts[i - 1] || pts[i], p1 = pts[i], p2 = pts[i + 1], p3 = pts[i + 2] || p2;
    d += ` C${p1[0] + (p2[0] - p0[0]) / 6},${p1[1] + (p2[1] - p0[1]) / 6} ${p2[0] - (p3[0] - p1[0]) / 6},${p2[1] - (p3[1] - p1[1]) / 6} ${p2[0]},${p2[1]}`;
  }
  const ns = 'http://www.w3.org/2000/svg';
  const el = (n, a) => { const e = document.createElementNS(ns, n); for (const k in a) e.setAttribute(k, a[k]); svg.appendChild(e); return e; };
  const defs = el('defs', {});
  defs.innerHTML = '<linearGradient id="g" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="var(--accent)" stop-opacity=".22"/><stop offset="1" stop-color="var(--accent)" stop-opacity="0"/></linearGradient>';
  if (lo < 30 && max > 30) el('line', { x1: 0, x2: W, y1: y(30), y2: y(30), stroke: 'var(--text-3)', 'stroke-dasharray': '3 5', 'stroke-width': 1, 'vector-effect': 'non-scaling-stroke', fill: 'none' });
  el('path', { d: `${d} L${W},${H} L0,${H} Z`, fill: 'url(#g)', stroke: 'none' });
  el('path', { d, fill: 'none', stroke: 'var(--accent)', 'stroke-width': 2.5, 'vector-effect': 'non-scaling-stroke' });
}
function showSession(s) {
  if (!s) {
    ['fps', 'min', 'vram', 'time'].forEach((k) => setNum(k, null));
    $('ended').textContent = 'No session yet'; $('vramcap').textContent = 'VRAM';
    drawSpark([]); return;
  }
  $('ended').textContent = `Ended ${s.Ended}`;
  setNum('fps', s.FpsAvg || null);
  setNum('min', s.FpsMin || null);
  setNum('vram', s.VramUsedGB ? `${Number(s.VramUsedGB).toFixed(1)} GB` : null);
  $('vramcap').textContent = s.VramBudGB ? `VRAM of ${Math.round(s.VramBudGB)} GB` : 'VRAM';
  setNum('time', s.PlayMinutes ? `${s.PlayMinutes} min` : null);
  drawSpark(s.FpsList);
}

// ---------- details sheet
let detText = '';
function openSheet(m) {
  const d = m.data;
  detText = m.text || '';
  $('det-sub').textContent = d ? `Ended ${d.Ended} · ${d.Minutes} min` : 'No session yet';
  const v = (x, f = (y) => y) => (x === null || x === undefined ? '—' : f(x));
  $('t-avg').textContent = v(d && d.FpsAvg); $('t-min').textContent = v(d && d.FpsMin); $('t-max').textContent = v(d && d.FpsMax);
  $('t-vram').textContent = v(d && d.VramUsedGB, (x) => Number(x).toFixed(1));
  $('t-vbud').textContent = d && d.VramBudGB ? `GB of ${Number(d.VramBudGB).toFixed(1)}` : 'GB';
  const list = (d && d.FpsList) || [];
  $('det-play').textContent = list.length ? `${list.length} min · low ${Math.min(...list)} · high ${Math.max(...list)}` : '';
  const bars = $('bars'); bars.innerHTML = '';
  $('det-empty').hidden = list.length > 0; bars.hidden = !list.length;
  const top = Math.max(...list, 1), avg = d && d.FpsAvg;
  list.forEach((f, i) => {
    const b = document.createElement('div');
    b.className = 'bar' + (avg && f < avg * 0.85 ? ' low' : '');
    b.title = `Minute ${i + 1}: ${f} fps`;
    b.innerHTML = `<i style="height:${Math.max(6, f / top * 100)}%"></i>`;
    bars.appendChild(b);
  });
  const crash = d && d.GpuCrash, errs = d ? d.Errors || 0 : 0;
  $('h-gpu').textContent = crash ? 'Froze during the session' : 'No problems'; $('h-gpu-dot').className = 'hdot ' + (crash ? 'err' : 'ok');
  $('h-err').textContent = d ? errs : '—'; $('h-err-dot').className = 'hdot ' + (!d ? 'info' : errs ? 'warn' : 'ok');
  $('h-len').textContent = d ? `${d.Minutes} min (${d.PlayMinutes || 0} playing)` : '—';
  $('det-copy').disabled = !detText;      // the top bar opened the panel: closing it before this answer keeps it closed
}
$('det-copy').onclick = async () => {
  try { await navigator.clipboard.writeText(detText); $('det-copy').textContent = 'Copied'; } catch { $('det-copy').textContent = 'Could not copy'; }
  setTimeout(() => { $('det-copy').textContent = 'Copy summary'; }, 1500);
};

// ---------- playtime sheet
const fmtTime = (sec) => {
  sec = Math.max(0, Math.round(sec || 0));
  const h = Math.floor(sec / 3600), m = Math.floor(sec % 3600 / 60);
  return h ? `${h}h ${String(m).padStart(2, '0')}m` : m ? `${m}m` : sec ? '<1m' : '0m';
};
const esc = (t) => String(t).replace(/[&<>"]/g, (c) => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;' }[c]));
const IC = {
  save: '<svg viewBox="0 0 24 24"><path d="M19 21H5a2 2 0 0 1-2-2V5a2 2 0 0 1 2-2h11l5 5v11a2 2 0 0 1-2 2z"/><path d="M17 21v-8H7v8M7 3v5h8"/></svg>',
  timer: '<svg viewBox="0 0 24 24"><circle cx="12" cy="13" r="8"/><path d="M12 9v4l2 2M9 2h6"/></svg>',
  edit: '<svg viewBox="0 0 24 24"><path d="M12 20h9M16.5 3.5a2.1 2.1 0 0 1 3 3L7 19l-4 1 1-4Z"/></svg>',
  clock: '<svg viewBox="0 0 24 24"><circle cx="12" cy="12" r="10"/><path d="M12 6v6l4 2"/></svg>',
  reset: '<svg viewBox="0 0 24 24"><path d="M3 12a9 9 0 1 0 3-6.7L3 8"/><path d="M3 3v5h5"/></svg>',
  trash: '<svg viewBox="0 0 24 24"><path d="M3 6h18M8 6V4h8v2M19 6l-1 14H6L5 6"/></svg>',
};
let pt = null, ptAsk = null;
function showPlaytime(m) {
  pt = m;
  $('pt-line').textContent = fmtTime(m.total);
  if (!m.open && $('ptsheet').hidden) return;          // background refresh: only the status line
  $('pt-total').innerHTML = fmtTime(m.total).replace(/(\d+)([hm])/g, '$1<em>$2</em>');
  $('pt-meta').textContent = m.sessions ? `${m.sessions} session${m.sessions === 1 ? '' : 's'} since ${m.since}` + (m.live ? ' · playing now' : '') : (m.live ? 'Playing now' : 'No sessions yet');
  const top = Math.max(1, ...m.saves.map((x) => x.Sec));
  $('pt-saves').innerHTML = m.saves.map((x) => `<div class="prow"><span class="dic">${IC.save}</span><span class="dtx"><b>Save slot ${Number(x.Slot.replace(/\D/g, ''))}</b><small>${x.Last ? 'Last played ' + esc(x.Last) : ''}</small><span class="pt-bar"><i style="width:${x.Sec / top * 100}%"></i></span></span><span class="pt-time">${fmtTime(x.Sec)}</span></div>`).join('');
  $('pt-saves-empty').hidden = m.saves.length > 0;
  $('pt-trackers').innerHTML = m.trackers.map((t) => `<div class="prow trk${t.Active ? ' on' : ''}" data-id="${esc(t.Id)}"><span class="dic">${IC.timer}</span><span class="dtx"><b>${esc(t.Name)}</b><small>${t.Active ? 'Counting' : 'Paused'}${t.Created ? ' · since ' + esc(t.Created) : ''}</small></span><span class="acts"><button data-a="rename" title="Rename">${IC.edit}</button><button data-a="adjust" title="Set hours">${IC.clock}</button><button data-a="reset" title="Set to zero">${IC.reset}</button><button data-a="delete" title="Remove">${IC.trash}</button></span><span class="pt-time">${fmtTime(t.Sec)}</span></div>`).join('');
  const n = $('pt-note');
  n.hidden = !m.note; n.textContent = (m.note || '').replace(/^!/, ''); n.className = 'dnote ' + (m.tone || 'ok');
  if (m.open) { ptClose(); $('ptsheet').hidden = false; }
}
function ptClose() { ptAsk = null; $('pt-confirm').hidden = true; }
const PTQ = {
  rename: (t) => [`Rename \u201c${t.Name}\u201d:`, 'Rename', t.Name],
  adjust: (t) => [`Set \u201c${t.Name}\u201d to this many hours (for example 12.5):`, 'Set', (t.Sec / 3600).toFixed(1)],
  reset: (t) => [`Set \u201c${t.Name}\u201d back to zero?`, 'Set to zero', null],
  delete: (t) => [`Remove the counter \u201c${t.Name}\u201d? Its time is lost.`, 'Remove', null],
};
$('pt-trackers').addEventListener('click', (e) => {
  const row = e.target.closest('.trk'); if (!row) return;
  const t = pt.trackers.find((x) => x.Id === row.dataset.id); if (!t) return;
  const b = e.target.closest('[data-a]');
  if (!b) { send({ cmd: 'playop', op: 'use', id: t.Id }); return; }
  const [q, ok, val] = PTQ[b.dataset.a](t);
  ptAsk = { op: b.dataset.a, id: t.Id };
  $('pt-ask').textContent = q; $('pt-yes').textContent = ok;
  $('pt-yes').classList.toggle('danger', b.dataset.a === 'delete' || b.dataset.a === 'reset');
  $('pt-editrow').hidden = val === null; if (val !== null) $('pt-input').value = val;
  $('pt-note').hidden = true; $('pt-confirm').hidden = false;
  $('pt-confirm').scrollIntoView({ block: 'nearest', behavior: 'smooth' });
  if (val !== null) $('pt-input').focus();
});
$('pt-no').onclick = ptClose;
$('pt-yes').onclick = () => {
  if (!ptAsk) return;
  const v = $('pt-input').value.trim();
  send({ cmd: 'playop', op: ptAsk.op, id: ptAsk.id, name: v, hours: v.replace(',', '.') });
  ptClose();
};
$('pt-input').addEventListener('keydown', (e) => { if (e.key === 'Enter') $('pt-yes').click(); });
$('pt-new').onsubmit = (e) => { e.preventDefault(); const v = $('pt-name').value.trim(); if (!v) return; send({ cmd: 'playop', op: 'new', name: v }); $('pt-name').value = ''; };
$('ptsheet').addEventListener('click', (e) => { if (e.target.id === 'ptsheet' || e.target.closest('[data-close]')) $('ptsheet').hidden = true; });

// ---------- what's new (changelog.json ships with the page)
fetch('changelog.json').then((r) => r.json()).then((list) => {
  // a short look at the last versions; Read more opens the full changelog on the website
  const day = (d) => new Date(d + 'T12:00:00').toLocaleDateString('en-GB', { day: 'numeric', month: 'short' });
  $('news').innerHTML = list.slice(0, 3).map((e, i) => `<div class="news"><div class="nv"><b>v${esc(e.version)}</b>${i ? '' : '<em>Latest</em>'}<small>${day(e.date)}</small></div>
    <p class="nt">${esc(e.title)}</p><ul>${e.changes.slice(0, 2).map((c) => `<li>${esc(c)}</li>`).join('')}</ul>
    <button class="more" data-v="${esc(e.version)}">Read more<svg viewBox="0 0 24 24"><path d="M7 17 17 7M8 7h9v9"/></svg></button></div>`).join('')
    + `<button class="allv" data-v="">All versions on milauncher.click<svg viewBox="0 0 24 24"><path d="M7 17 17 7M8 7h9v9"/></svg></button>`;
  $('news').querySelectorAll('[data-v]').forEach((x) => { x.onclick = () => send({ cmd: 'link', to: 'changelogs', v: x.dataset.v }); });
}).catch(() => {});

// ---------- settings sheet
function setPane(name) {
  document.querySelectorAll('.snav [data-pane]').forEach((b) => b.classList.toggle('on', b.dataset.pane === name));
  document.querySelectorAll('.spane').forEach((x) => { x.hidden = x.dataset.pane !== name; });
}
document.querySelectorAll('.snav [data-pane]').forEach((b) => { b.onclick = () => setPane(b.dataset.pane); });
$('u-check').onclick = () => { $('u-check').disabled = true; $('u-state').textContent = 'Checking…'; send({ cmd: 'checkupdate' }); };
function showSettings(m) {
  paintLaunch();
  $('u-sub').textContent = 'Version ' + (m.version || '—') + (m.engineVersion ? ' · VODKA ' + m.engineVersion : '');
  document.querySelectorAll('#setsheet [data-opt]').forEach((c) => { c.checked = !!m.settings[c.dataset.opt]; c.disabled = !!m.busy; });
  $('about').innerHTML = `Mi Launcher ${esc(m.version || '')}` + (m.engineVersion ? `<br>VODKA ${esc(m.engineVersion)}` : '');
  $('setsheet').hidden = false;
}
document.querySelectorAll('#setsheet [data-opt]').forEach((c) => { c.onchange = () => { settings[c.dataset.opt] = c.checked; send({ cmd: 'set', key: c.dataset.opt, value: c.checked }); }; });
document.querySelectorAll('[data-link]').forEach((b) => { b.onclick = () => send({ cmd: 'link', to: b.dataset.link }); });
$('setsheet').addEventListener('click', (e) => { if (e.target.id === 'setsheet' || e.target.closest('[data-close]')) $('setsheet').hidden = true; });
$('close').onclick = () => { $('sheet').hidden = true; };
$('sheet').addEventListener('click', (e) => { if (e.target.id === 'sheet') $('sheet').hidden = true; });
document.addEventListener('keydown', (e) => { if (e.key === 'Escape') { $('launchsheet').hidden = true; $('sheet').hidden = true; $('datasheet').hidden = true; $('setsheet').hidden = true; $('ptsheet').hidden = true; $('lowsheet').hidden = true; } });

// ---------- game data sheet
const gb = (n) => n >= 1 << 30 ? (n / (1 << 30)).toFixed(1) + ' GB' : n >= 1 << 20 ? (n / (1 << 20)).toFixed(0) + ' MB' : Math.max(1, Math.round(n / 1024)) + ' KB';
function showData(m) {
  $('d-saves').textContent = m.saves ? `${m.saves} save file${m.saves === 1 ? '' : 's'} · ${gb(m.savesBytes)}` + (m.lastBackup ? ` · last backup ${m.lastBackup}` : '') : 'No saves yet';
  $('d-ini').textContent = m.settings ? 'Graphics, controls and audio back to defaults.' : 'Already at defaults.';
  $('d-cache').textContent = m.cacheBytes ? `${gb(m.cacheBytes)} · next start rebuilds shaders` : 'Empty';
  document.querySelectorAll('#datasheet [data-op]').forEach((b) => { b.disabled = !!m.busy && b.dataset.op !== 'openbackups'; });
  $('d-last').textContent = (m.backups ? `${m.backups} backup${m.backups === 1 ? '' : 's'} · ` : 'No backups yet · ') + (m.backupDir || '');
  $('d-last').title = m.backupDir || '';
  const n = $('d-note');
  if (m.busy && !m.note) { m.note = 'Close the game to change saves or settings.'; m.tone = 'warn'; }
  // folder sizes can arrive seconds after a click: they never close a question or wipe a result
  if (m.note) { n.hidden = false; n.textContent = m.note; n.className = 'dnote ' + (m.tone || 'ok'); }
  if (m.note) { disarm(); $('datasheet').querySelector('.dbody').scrollTop = 0; }
}
// options that change something ask first; backing up and opening folders run at once
const ASK = {
  load: ['Load saves from a backup file? You choose the file next. Your current saves are backed up first.', 'Choose file'],
  resetstory: ['Reset story progress? All saves are removed and the story starts from the beginning. A backup is made first.', 'Reset story'],
  resetsettings: ['Reset graphics, controls and audio to their defaults? Saves are not touched.', 'Reset settings'],
  clearcache: ['Clear the shader cache? Only if the game shows graphics errors. The next start rebuilds every shader and takes much longer.', 'Clear cache'],
};
let armed = null;
function disarm() { armed = null; $('d-confirm').hidden = true; document.querySelectorAll('#datasheet .drow').forEach((r) => r.classList.remove('armed')); }
document.querySelectorAll('#datasheet [data-op]').forEach((b) => {
  b.onclick = () => {
    if (!ASK[b.dataset.op]) {
      disarm();
      if (b.dataset.op === 'backup') { const n = $('d-note'); n.hidden = false; n.className = 'dnote ok'; n.textContent = 'Backing up…'; $('datasheet').querySelector('.dbody').scrollTop = 0; }
      send({ cmd: 'dataop', op: b.dataset.op });
      return;
    }
    if (armed === b.dataset.op) { disarm(); return; }
    disarm(); armed = b.dataset.op; b.classList.add('armed');
    const [q, ok] = ASK[armed];
    $('d-ask').textContent = q; $('d-yes').textContent = ok;
    $('d-yes').classList.toggle('danger', b.classList.contains('danger'));
    $('d-note').hidden = true; b.after($('d-confirm')); $('d-confirm').hidden = false;
    $('d-confirm').scrollIntoView({ block: 'nearest' });
  };
});
$('d-no').onclick = disarm;
$('d-opensaves').onclick = () => send({ cmd: 'saves' });
$('d-yes').onclick = () => { const op = armed; disarm(); if (op === 'clearcache') { const n = $('d-note'); n.hidden = false; n.className = 'dnote ok'; n.textContent = 'Clearing the cache…'; } if (op) send({ cmd: 'dataop', op }); };
$('datasheet').addEventListener('click', (e) => { if (e.target.id === 'datasheet' || e.target.closest('[data-close]')) $('datasheet').hidden = true; });

// ---------- update button: appears when the site has a newer version
function showUpdate(m) {
  $('u-check').disabled = false;
  if (m.state === 'none') { $('u-state').textContent = 'You\u2019re up to date'; return; }
  if (m.state === 'offline') { $('u-state').textContent = 'Could not check. Are you online?'; return; }
  // an engine-only update keeps the launcher's version: name the engine instead
  const what = m.launcher === false && m.engine ? `engine ${m.engine}` : m.version;
  if (m.state === 'available') { $('u-state').textContent = m.launcher === false && m.engine ? `VODKA ${m.engine} is available` : `Version ${m.version} is available`; $('s-dot').hidden = false; }
  const b = $('upd'), t = $('upd-text');
  b.hidden = false; b.className = 'upd ' + m.state;
  if (m.state === 'available') { t.textContent = `Update to ${what}`; b.title = m.notes || ''; b.disabled = false; }
  else if (m.state === 'working') { t.textContent = 'Updating…'; b.disabled = true; }
  else if (m.state === 'error') { t.textContent = 'Update failed · retry'; b.title = m.note || ''; b.disabled = false; $('u-state').textContent = m.note || 'The update failed'; }
}
$('upd').onclick = () => { if (!busy) send({ cmd: 'update' }); };

// ---------- commands
// launch options pop-up, shown before Play unless turned off
const LKEYS = ['Upscaler', 'FrameGen', 'Overlay', 'Reflex'];
function paintLaunch() {
  document.querySelectorAll('.pick').forEach((p) => {
    const k = p.dataset.key;
    p.querySelectorAll('button').forEach((b) => { b.disabled = false; b.classList.toggle('on', settings[k] === b.dataset.v); });
  });
  const up = settings.Upscaler;
  document.querySelectorAll('.pick[data-key="FrameGen"] button').forEach((b) => { b.disabled = up === 'off' ? b.dataset.v !== 'off' : up === 'fsr' && (b.dataset.v === '3x' || b.dataset.v === '4x'); });
  if (busy) document.querySelectorAll('.pick button').forEach((b) => { b.disabled = true; });
  const fgText = up === 'off' ? 'Needs DLSS or FSR' : up === 'fsr' ? 'FSR makes up to 2x' : settings.FrameGen === '3x' || settings.FrameGen === '4x' ? 'Smoother picture, slower controls. 2x is safer' : 'Adds extra frames. 2x is recommended';
  $('fg-note').textContent = fgText; document.querySelectorAll('.fgn').forEach((e) => { e.textContent = fgText; });
  $('l-ask').checked = settings.AskBefore !== false;
}
document.querySelectorAll('.pick button').forEach((b) => {
  b.onclick = () => {
    const k = b.parentNode.dataset.key; settings[k] = b.dataset.v;
    if (k === 'Upscaler' && b.dataset.v === 'off') settings.FrameGen = 'off';
    if (k === 'Upscaler' && b.dataset.v === 'fsr' && (settings.FrameGen === '3x' || settings.FrameGen === '4x')) settings.FrameGen = '2x';
    LKEYS.forEach((x) => send({ cmd: 'set', key: x, value: settings[x] }));
    paintLaunch(); refreshLead();
  };
});
$('l-ask').onchange = () => { settings.AskBefore = $('l-ask').checked; send({ cmd: 'set', key: 'AskBefore', value: settings.AskBefore }); };
function openLaunch() { paintLaunch(); $('launchsheet').hidden = false; }
function refreshLead() { if (ready && !busy) showReady(); }
$('l-play').onclick = () => { $('launchsheet').hidden = true; if (!busy) send({ cmd: 'play' }); };
$('opts').onclick = () => { if (!busy) openLaunch(); };
$('launchsheet').addEventListener('click', (e) => { if (e.target.id === 'launchsheet' || e.target.closest('[data-close]')) $('launchsheet').hidden = true; });
$('play').onclick = () => {
  if (busy) return;
  if (!hasGame) { send({ cmd: 'pickgame' }); return; }
  if (settings.AskBefore !== false) openLaunch(); else send({ cmd: 'play' });
};
// Session, Playtime and Data share one drawer: opening one closes the others
const DRAWERS = ['sheet', 'ptsheet', 'datasheet'];
new MutationObserver((list) => {
  // only the drawers themselves count: a question or note appearing inside one must not close it
  list.forEach((r) => { if (DRAWERS.includes(r.target.id) && !r.target.hidden) DRAWERS.forEach((id) => { if (id !== r.target.id) $(id).hidden = true; }); });
}).observe(document.body, { subtree: true, attributes: true, attributeFilter: ['hidden'] });
$('pickgame').onclick = () => { if (!busy) send({ cmd: 'pickgame' }); };
document.querySelectorAll('[data-cmd]').forEach((b) => { b.onclick = () => send({ cmd: b.dataset.cmd }); });
// the top bar opens Session, Playtime and Data: the open one is marked, a second click closes it
// each time Data opens it starts clean
new MutationObserver(() => { if ($('datasheet').hidden) { disarm(); $('d-note').hidden = true; } }).observe($('datasheet'), { attributes: true, attributeFilter: ['hidden'] });
const PANEL = { details: 'sheet', playtime: 'ptsheet', data: 'datasheet' };
const markNav = () => document.querySelectorAll('.nav .link[data-cmd]').forEach((b) => { const id = PANEL[b.dataset.cmd]; b.classList.toggle('on', !!id && !$(id).hidden); });
document.querySelectorAll('.nav .link[data-cmd]').forEach((b) => {
  const id = PANEL[b.dataset.cmd]; if (!id) return;
  // the panel opens at once with what it showed last; fresh numbers fill in a moment later
  b.onclick = () => { if (!$(id).hidden) { $(id).hidden = true; return; } $(id).hidden = false; send({ cmd: b.dataset.cmd }); };
});
new MutationObserver(markNav).observe(document.body, { subtree: true, attributes: true, attributeFilter: ['hidden'] });
document.addEventListener('contextmenu', (e) => e.preventDefault());

// ---------- messages from the app
function onMessage(m) {
  switch (m.type) {
    case 'init':
      Object.assign(settings, m.settings); paintAll();
      showGame(m);
      if (m.version) document.querySelector('.brand .ver').textContent = 'v' + m.version;
      $('engine').textContent = m.engine ? 'Ready' : 'Missing'; $('engine').classList.toggle('bad', !m.engine);
      showReady(); window.scrollTo(0, 0); break;
    case 'state':
      if (m.kind === 'ready') showReady();
      else { ready = false; setHero(m.tone, m.eyebrow, m.headline, m.lead); }
      break;
    case 'game': showGame(m); if (ready) showReady(); break;
    case 'busy': setBusy(m.busy); if (!m.busy) $('clock').textContent = '00:00'; break;
    case 'clock': $('clock').textContent = m.text; break;
    case 'session': showSession(m.data); break;
    case 'details': openSheet(m); break;
    case 'settings': showSettings(m); break;
    case 'playtime': showPlaytime(m); break;
    case 'update': showUpdate(m); break;
    case 'data': showData(m); break;
    case 'lowres': showLow(m.items || []); break;
  }
}
if (host) {
  host.addEventListener('message', (e) => onMessage(e.data));
  send({ cmd: 'ready' });
} else {
  // opened in a normal browser: show sample data so the page can be reviewed
  onMessage({ type: 'init', settings, game: true, engine: true });
  onMessage({ type: 'session', data: { Ended: '14/12 15:24', FpsAvg: 36, FpsMin: 30, VramUsedGB: 7.8, VramBudGB: 10.9, PlayMinutes: 6, FpsList: [31, 35, 40, 37, 38, 30] } });
}
paintAll();
window.addEventListener('resize', paintAll);

// ---------- background slideshow: a new picture every 9 s, paused while the game runs
(() => {
  const N = 6, art = $('art'), dots = $('dots');
  let i = (+localStorage.getItem('bg') + 1) % N || 0, timer;     // start one further than last time
  localStorage.setItem('bg', i);
  const layers = [document.createElement('i'), document.createElement('i')];
  layers.forEach((l) => art.appendChild(l));
  dots.innerHTML = Array.from({ length: N }, (_, k) => `<button aria-label="Background ${k + 1}"></button>`).join('');
  let front = 0;
  const show = (k) => {
    i = (k + N) % N;
    const url = `bg/${i + 1}.webp`, img = new Image();
    img.onload = () => {
      front ^= 1;
      layers[front].style.backgroundImage = `url("${url}")`;
      layers[front].classList.add('on'); layers[front ^ 1].classList.remove('on');
      [...dots.children].forEach((d, n) => d.classList.toggle('on', n === i));
      new Image().src = `bg/${(i + 1) % N + 1}.webp`;                // load the next one early
    };
    img.onerror = () => { dots.hidden = true; clearInterval(timer); };   // no pictures in this copy: plain background
    img.src = url;
  };
  const next = () => { if (!document.hidden && !document.body.classList.contains('playing')) show(i + 1); };
  const start = () => { clearInterval(timer); timer = setInterval(next, 9000); };
  [...dots.children].forEach((d, n) => { d.onclick = () => { show(n); start(); }; });
  show(i); start();
})();

// ---------- not enough memory or disk before Play: explain, then Play anyway or Cancel
const LOWIC = { ram: '<rect x="3" y="6" width="18" height="12" rx="2"/><path d="M7 10v4M11 10v4M15 10v4M7 18v3M17 18v3M7 3v3M17 3v3"/>',
  disk: '<ellipse cx="12" cy="6" rx="8" ry="3"/><path d="M4 6v12c0 1.7 3.6 3 8 3s8-1.3 8-3V6"/>' };
function showLow(items) {
  if (!items.length) { $('lowsheet').hidden = true; send({ cmd: 'play', force: true }); return; }
  $('low-list').innerHTML = items.map((x) => `<div class="low-row"><span class="lic"><svg viewBox="0 0 24 24">${LOWIC[x.kind] || LOWIC.disk}</svg></span><div class="ltx"><b>${esc(x.title)}</b><small>${esc(x.text)}</small></div></div>`).join('');
  $('lowsheet').hidden = false;
}
$('low-play').onclick = () => { $('lowsheet').hidden = true; if (!busy) send({ cmd: 'play', force: true }); };
$('low-retry').onclick = () => { if (!busy) send({ cmd: 'play' }); };
$('lowsheet').addEventListener('click', (e) => { if (e.target.id === 'lowsheet' || e.target.closest('[data-close]')) $('lowsheet').hidden = true; });

// ---------- help: copy the Discord username
$('support').onclick = async () => {
  const s = $('support-sub'), t = s.innerHTML;
  try { await navigator.clipboard.writeText('mhche'); s.textContent = 'Copied: mhche. Paste it in Discord → Add Friend.'; } catch { s.textContent = 'Discord username: mhche'; }
  setTimeout(() => { s.innerHTML = t; }, 2600);
};
