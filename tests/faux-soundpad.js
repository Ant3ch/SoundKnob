// Faux Soundpad payant : 50 catégories, 1 200 sons. Usage : node faux-soundpad.js <nom du canal>
const net=require('net'),x='<?xml version="1.0" encoding="UTF-8"?>\n';
const N=['Memes','Rage','Films','Musiques','Jeux','Animaux','Bruitages','Citations','Fails','Animés'];
const cats=Array.from({length:50},(_,c)=>({n:N[c%10]+(c>9?' '+(c/10|0):''),s:Array.from({length:24},(_,k)=>`${N[c%10]} son ${c}-${k}`)}));
const snd=(f,k)=>`<Sound index="${k+1}" url="C:\\sons\\${f}.mp3" title="${f}"${f=='Memes son 0-3'?' hotkeyKey="103" hotkeyKeyModifiers="0"':f=='Memes son 0-5'?' hotkeyKey="116" hotkeyKeyModifiers="2"':''}/>`;
const all=()=>[...new Set(cats.flatMap(c=>c.s))],one=(c,i)=>`<Category index="${i+2}" name="${c.n}">${c.s.map(snd).join('')}</Category>\n`;
function answer(q){const a=(q.match(/\d+/g)||[]).map(Number);
  if(q.startsWith('GetCategories'))return x+'<Categories>\n'+cats.map(one).join('')+'</Categories>\n';
  if(q.startsWith('GetCategory('))return x+'<Categories>'+one(cats[a[0]-2],a[0]-2)+'</Categories>\n';
  if(q.startsWith('GetSoundlist('))return x+'<Soundlist>'+all().map(snd).filter((_,k)=>!a.length||k+1==a[0]).join('')+'</Soundlist>\n';
  if(q=='GetSoundFileCount()')return''+all().length;if(q=='IsTrial()')return'0';
  console.log(q);let m=/DoAddCategory\("(.+)", -1\)/.exec(q);if(m)cats.push({n:m[1],s:[]});
  m=/DoAddSound\("C:\\sons\\(.+)\.mp3", (\d+), (\d+)\)/.exec(q);if(m)cats[m[2]-2].s.splice(m[3]-1,0,m[1]);return'R-200'}
net.createServer(s=>{s.on('data',d=>s.write(answer(d.toString())));s.on('error',()=>{})}).listen('\\\\.\\pipe\\'+process.argv[2]);
setTimeout(()=>process.exit(),+process.argv[3]||60000);
