// Faux Soundpad payant : 50 catégories, 1 200 sons ; Rage 1 et Films 1 sont dans Memes. Usage : node faux-soundpad.js <nom du canal>
const net=require('net'),x='<?xml version="1.0" encoding="UTF-8"?>\n';
const N=['Memes','Rage','Films','Musiques','Jeux','Animaux','Bruitages','Citations','Fails','Animés'];
const cats=Array.from({length:50},(_,c)=>({n:N[c%10]+(c>9?' '+(c/10|0):''),s:Array.from({length:24},(_,k)=>`${N[c%10]} son ${c}-${k}`)}));
/* comme le vrai : le numéro d'un son compte toute la bibliothèque, mais « jouer » et « choisir » attendent sa place dans la catégorie */
const snd=f=>`<Sound index="${all().indexOf(f)+1}" url="${f.includes(':')?f:`C:\\sons\\${f}.mp3`}" title="${f.includes(':')?'Titre '+f.split('\\').pop():f}"${f=='Memes son 0-3'?' hotkeyKey="103" hotkeyKeyModifiers="0"':f=='Memes son 0-5'?' hotkeyKey="116" hotkeyKeyModifiers="2"':''}/>`;
const extra=[],all=()=>[...new Set([...cats.flatMap(c=>c.s),...extra])],SUB=[11,12],one=(c,i,sub='')=>`<Category index="${i+2}" name="${c.n}">${c.s.map(snd).join('')}${sub}</Category>\n`;let jeu=false,pc=0,ps=0,vol=50;
function answer(q){const a=(q.match(/\d+/g)||[]).map(Number);
  if(q.startsWith('GetCategories'))return x+'<Categories>\n'+cats.map((c,i)=>SUB.includes(i)?'':one(c,i,i?'':SUB.map(k=>one(cats[k],k)).join(''))).join('')+'</Categories>\n';
  if(q.startsWith('GetCategory('))return x+'<Categories>'+one(cats[a[0]-2],a[0]-2)+'</Categories>\n';
  if(q.startsWith('GetSoundlist('))return x+'<Soundlist>'+all().map(snd).filter((_,k)=>!a.length||k+1==a[0]).join('')+'</Soundlist>\n';
  if(q=='GetSoundFileCount()')return''+all().length;if(q=="GetPlayStatus()")return jeu?"PLAYING":"STOPPED";if(q=='IsTrial()')return'0';if(q=='GetVolume()')return''+vol;{const v=/^SetVolume\((\d+)\)/.exec(q);if(v)vol=+v[1]}
  if(q.startsWith('DoPlaySoundFromCategory')&&!(cats[a[0]-2]&&cats[a[0]-2].s[a[1]-1]))return'R-204';console.log(q);if(q.startsWith('DoPlay'))jeu=true;if(q.startsWith('DoStop'))jeu=false;if(q.startsWith('DoSelectCategory'))pc=a[0]-2;if(q.startsWith('DoSelectIndex'))ps=a[0]-1;if(q.startsWith('DoRemoveSelected'))cats[pc].s.splice(ps,1);let m=/DoAddCategory\("(.+)", -1\)/.exec(q);if(m)cats.push({n:m[1],s:[]});
  m=/DoAddSound\("(.+?)"(?:, (\d+), (\d+))?\)/.exec(q);if(m){const f=(/^C:\\sons\\(.+)\.mp3$/.exec(m[1])||[,m[1]])[1];m[2]?cats[m[2]-2].s.splice(m[3]-1,0,f):extra.push(f)}return'R-200'}
net.createServer(s=>{s.on('data',d=>s.write(answer(d.toString())));s.on('error',()=>{})}).listen('\\\\.\\pipe\\'+process.argv[2]);
setTimeout(()=>process.exit(),+process.argv[3]||60000);
