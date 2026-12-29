// Envoie à Soundpad les commandes passées en arguments.
const net = require('net');
const cmds = process.argv.slice(2);
const s = net.connect('\\\\.\\pipe\\sp_remote_control');
const ask = c => new Promise(ok => {
  let out = '', t; const t0 = performance.now(); let first;
  const on = d => { first ??= performance.now() - t0; out += d.toString('utf8'); clearTimeout(t); t = setTimeout(end, 120); };
  const end = () => { s.off('data', on); ok({ out, ms: first }); };
  s.on('data', on); t = setTimeout(end, 2000); s.write(c);
});
s.on('error', e => { console.log('ERREUR', e.message); process.exit(1); });
s.on('connect', async () => {
  for (const c of cmds) { const r = await ask(c); console.log(`> ${c}  [${r.ms?.toFixed(1) ?? 'pas de réponse'} ms]\n${r.out.slice(0, 5000)}`); }
  s.end(); process.exit(0);
});
