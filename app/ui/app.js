'use strict';
const $=(s,r=document)=>r.querySelector(s),$$=(s,r=document)=>[...r.querySelectorAll(s)];
window.__err=[];addEventListener('error',e=>__err.push(e.message+' @'+e.lineno));addEventListener('unhandledrejection',e=>__err.push(String(e.reason)));
const host=window.chrome&&chrome.webview,post=m=>host&&host.postMessage(m);
const esc=t=>String(t).replace(/[&<>"]/g,c=>({'&':'&amp;','<':'&lt;','>':'&gt;','"':'&quot;'}[c]));
const svg=n=>`<svg viewBox="0 0 24 24" aria-hidden="true"><path d="${ICONS[n]}"/></svg>`;

/* ── état : S réglages, P soundboards, reçus de l'application ── */
let S=null,P=[],LIB=[],TRIAL=true,HOT={},LINK={},cur=0,active=0,find='',cap=null,view='sons',step=-1,demo='sel',live={},saveT=0,picked=null,actId=-1;
const p=()=>P[cur],real=()=>P.length&&P[0].id>=0;
function save(){if(!S)return;clearTimeout(saveT);saveT=setTimeout(()=>{saveT=0;push()},150);preview()}
/* seulement ce qui se modifie ici : les listes de sons viennent de Soundpad */
const push=()=>post({t:'save',S,P:P.map(({id,n,i,c,cc,cat,s,m,x,y,z,as,img,off,own,add,g})=>({id,n,i,c,cc,cat,s,m,x,y,z,as,img,off,own,add,g}))});
const knob=()=>P.filter(q=>!q.off);
function preview(){pt=0;const f=$('#screen iframe'),k=knob();if(S&&f.contentWindow)f.contentWindow.postMessage({t:'state',S,P:k.length?k:P.slice(0,1),act:Math.max(0,k.indexOf(p())),demo},location.origin)}

/* ── touches ── */
const PAD=['/','*','-','7','8','9','+','4','5','6','1','2','3','e','0','.'],num=k=>/^[1-9]$/.test(k);
const ACT={pin:'Afficher ou ranger la soundboard',mute:'Tout couper',dice:'Au hasard',again:'Rejouer le dernier',next:'Soundboard suivante',prev:'Soundboard précédente',quiet:'Mode discret',show:'Montrer les touches'};
const actName=f=>f=='hide'?'Masquer les touches':ACT[f]||'Aller à '+((P.find(q=>'p'+q.id==f)||{}).n||'?');
const keyName=k=>{const x=S.extra.find(q=>q.id==k);return x?x.l:k=='e'?'Pavé Entrée':PAD.includes(k)?'Pavé '+(k=='-'?'−':k):k};
const capText='Appuie sur une touche';
/* touche déjà donnée : on l'ouvre ; sinon on la définit */
const keyBtns=(ks,attr,name)=>ks.length?ks.map(k=>`<button class="kb" data-k="${esc(k)}" ${attr} aria-label="${esc(name)} : ${esc(keyName(k))}">${esc(keyName(k))}</button>`).join(''):`<button class="set" data-cap ${attr} aria-label="Définir la touche de ${esc(name)}">Définir</button>`;
const actKeys=f=>Object.keys(S.fn).filter(k=>S.fn[k]==f);
/** Une touche ajoutée puis abandonnée ne reste pas dans la liste. */
const prune=()=>{S.extra=S.extra.filter(x=>S.fn[x.id]||P.some(q=>sound(q,x.id)))};
function assignAct(k,f){S.fn={...S.fn};for(const x of actKeys(f))delete S.fn[x];S.fn[k]=f;prune();save();view=='sons'?sons():regl();toast(`${keyName(k)} : ${actName(f)}.`)}
function clearKey(k){if(S.fn[k]){S.fn={...S.fn};delete S.fn[k]}else put(p(),k,'');prune();save();view=='sons'?sons():regl()}
const sound=(q,k)=>(num(k)?q.s[k-1]:(q.m||{})[k])||'';
const put=(q,k,v)=>{if(num(k))q.s[k-1]=v;else{q.m={...q.m};if(v)q.m[k]=v;else delete q.m[k]}};
const keysOf=(q,l)=>[...PAD,...S.extra.map(x=>x.id)].filter(k=>!S.fn[k]&&sound(q,k)==l);
/** Donne une touche à un son. Comme dans Soundpad, un son n'a qu'une touche. */
function assign(k,l){
  const q=p(),was=S.fn[k];if(was){S.fn={...S.fn};delete S.fn[k]}
  const old=sound(q,k),from=keysOf(q,l)[0];
  for(const x of keysOf(q,l))put(q,x,'');
  if(from&&from!=k&&old)put(q,from,old); /* échange, rien ne se perd */
  put(q,k,l);prune();save();sons();toast(`${keyName(k)} joue maintenant « ${l} ».`+(was&&was!='none'?` Elle ne fait plus « ${actName(was)} ».`:old&&old!=l?` « ${old} » ${from?`passe sur ${keyName(from)}`:'n’a plus de touche'}.`:''))}

/* ── vue Sons ── */
const thumb=q=>`<span class="th ${q.sp&&!q.img?q.cc?'spc':'sp':''}" style="${q.sp&&!q.img&&!q.cc?'':`background-color:color-mix(in srgb,${q.c} 58%,#17181b);`}${q.img?`background-image:url('${q.img}');background-size:${(q.as>=1?q.as:1)*q.z}% ${(q.as>=1?1:1/q.as)*q.z}%;background-position:${q.x}% ${q.y}%`:''}">${q.img?'':q.sp?`<img alt="" src="data:image/png;base64,${q.sp}">`:svg(q.i)}</span>`;
const tip=t=>`<button class="i" data-tip="${esc(t)}" aria-label="${esc(t)}"></button>`;
/** Une sous-catégorie affichée loin de sa catégorie dit d'où elle vient. */
const inside=q=>q.up?`<small>dans ${esc((P.find(x=>!x.own&&x.cat==q.up)||{n:q.up}).n)}</small>`:'';
const SIDE=12;let catFind='';
function cats(){
  const y=$('#cats .scroll')?$('#cats .scroll').scrollTop:0,typing=document.activeElement&&document.activeElement.id=='catfind',f=catFind.toLowerCase();
  const line=(q,d=0)=>{const i=P.indexOf(q),k=q.off?'':actKeys('p'+q.id)[0],run=!q.off&&q.id==actId;return`<div class="cat ${i==cur?'on':''} ${q.off?'out':''}" style="--in:${d}" draggable="true" data-row="${i}"><button class="go" data-cat="${i}">${thumb(q)}<span class="n">${esc(q.n)}${d?'':inside(q)}</span>${run?'<i class="run" data-tip="Soundboard en cours : ses touches jouent."></i>':''}${k?`<kbd>${esc(keyName(k))}</kbd>`:''}<span class="mut">${q.t}</span></button><button class="ib side" data-side="${i}" data-tip="${q.off?'Mettre sur le knob':'Retirer du knob'}" aria-label="${q.off?'Mettre sur le knob':'Retirer du knob'} : ${esc(q.n)}">${q.off?'+':'−'}</button></div>`};
  const show=q=>q.n.toLowerCase().includes(f),on=P.filter(q=>!q.off&&show(q)),off=P.filter(q=>q.off&&show(q)),
    tree=(q,d)=>line(q,d)+off.filter(x=>x!=q&&!q.own&&x.up&&x.up==q.cat).map(x=>tree(x,d+1)).join(''),roots=off.filter(q=>!q.up||!off.some(x=>x!=q&&!x.own&&x.cat==q.up));
  $('#cats').innerHTML=!real()?'<div class="scroll"></div><button class="btn new" data-do="new">Nouvelle soundboard</button>':`${P.length>SIDE?`<input type="search" id="catfind" placeholder="Rechercher" aria-label="Rechercher une soundboard" value="${esc(catFind)}">`:''}<div class="scroll">
  <div data-zone="on"><h3><span>Sur le knob</span><span>${knob().length}</span></h3>${on.map(q=>line(q)).join('')||(f?'':`<div class="hint warn">Le knob n’a rien à faire défiler. Clique sur + à côté d’une soundboard.${P.some(q=>q.t)&&P.length<=12?'<button class="btn" data-do="allon">Tout mettre</button>':''}</div>`)}</div>
  <div data-zone="off">${off.length?`<h3><span>Autres catégories</span><span>${P.length-knob().length}</span></h3>${roots.map(q=>tree(q,0)).join('')}`:''}</div></div>
  <button class="btn new" data-do="new">Nouvelle soundboard</button>`;
  if($('#cats .scroll'))$('#cats .scroll').scrollTop=y;if(typing){const e=$('#catfind');e&&(e.focus(),e.setSelectionRange(99,99))}}
/** Passe une soundboard sur le knob ou hors du knob ; « before » donne sa place. */
function move(q,off,before){const sel=p();P.splice(P.indexOf(q),1);q.off=off;let j=before?P.indexOf(before):-1;if(j<0){j=P.findLastIndex(x=>!x.off)+1;if(off)j=P.findIndex(x=>x.off),j=j<0?P.length:j}P.splice(j,0,q);cur=P.indexOf(sel);save();sons()}
function rows(){
  const q=p(),f=find.toLowerCase(),hot=HOT[q.cat]||{},all=q.all.filter(l=>l.toLowerCase().includes(f));
  if(!real())return`<div class="empty">${S&&S.src=='solo'?'':'Ouvre Soundpad pour voir tes sons, ou '}${S&&S.src=='solo'?'Dépose':'dépose'} ici des fichiers audio.</div>`;
  if(!q.all.length)return`<div class="empty">${'Aucun son. Dépose des fichiers ici ou clique sur « Ajouter des sons ».'}</div>`;
  return all.map(l=>{const ks=keysOf(q,l),c=cap&&cap.l==l,i=q.all.indexOf(l),mine=(q.add||[]).includes(q.urls[l]);
    return`<div class="snd ${c?'cap':''} ${picked==l?'sel':''}" draggable="true" data-l="${i}"><button class="ib play" data-listen="${i}" aria-label="Écouter ${esc(l)}"><svg viewBox="0 0 12 12"><path d="M1 0l11 6-11 6z"/></svg></button><span class="n">${esc(l)}</span>${mine&&LINK.linked?'<span class="mut out" data-tip="Ce son n’est pas dans Soundpad. SoundKnob le joue lui-même : tes amis l’entendent seulement si tu as choisi une sortie dans Réglages, Sons.">Hors Soundpad</span>':''}<span class="key">${c?`<em>${capText}</em>`:(hot[l]?`<kbd class="sp" data-tip="Raccourci réglé dans Soundpad. Il continue de marcher.">${esc(hot[l])}</kbd>`:'')+(ks.length||!hot[l]?keyBtns(ks,`data-i="${i}"`,l):'')}</span>${q.own&&!q.top||mine?`<button class="ib x" data-out="${i}" aria-label="Retirer ${esc(l)}">×</button>`:''}</div>`}).join('')||'<div class="empty">Aucun son trouvé.</div>'}
function list(){
  const a=document.activeElement&&document.activeElement.id=='find',y=$('#rows')?$('#rows').scrollTop:0;
  $('#list').innerHTML=`<div class="bar"><h2>${esc(real()?p().n:'Sons')}</h2><input type="search" id="find" placeholder="Rechercher" aria-label="Rechercher un son" value="${esc(find)}">${real()&&!p().top?'<button class="btn" data-do="addto">Ajouter des sons</button>':''}${real()?`<button class="ib" data-menu aria-label="Options de la soundboard" data-tip="Nom, image, couleur, jeu">⋯</button>`:''}</div>${real()?state_():''}<div class="cols"><span>Nom</span><span id="kh"></span></div><div class="scroll" id="rows">${rows()}</div>`;
  $('#rows').scrollTop=y;if(a){const f=$('#find');f.focus();f.setSelectionRange(99,99)}mark()}
/** Pourquoi les touches de cette soundboard ne jouent pas en ce moment. */
const state_=()=>{const q=p();return q.off?`<div class="note"><span>Pas sur le knob : ses touches ne jouent pas.</span><button class="btn" data-b="off">Mettre sur le knob</button></div>`:q.id!=actId?`<div class="note"><span>Une autre soundboard est en cours.</span><button class="btn" data-do="use">Utiliser celle-ci</button></div>`:''};
/* son sélectionné : la prochaine touche devient la sienne */
function mark(){if(picked!=null&&!p().all.includes(picked))picked=null;$$('#rows .snd').forEach(r=>r.classList.toggle('sel',p().all[r.dataset.l]==picked));const h=$('#kh');h.className=picked!=null?'ask':'';h.innerHTML=picked!=null?capText:'Touche'+tip('Clique sur un son, puis appuie sur la touche à lui donner. Suppr retire sa touche.')}
function pickRow(l){picked=l;post({t:'capture',on:l!=null});if($('#kh'))mark()}
addEventListener('blur',()=>post({t:'capture',on:false}));addEventListener('focus',()=>{if(cap||picked!=null)post({t:'capture',on:true})});
function sons(){cats();list()}

/* ── vue Réglages ── */
const RG={myVol:[0,100,2,v=>v+' %'],veil:[0,90,5,v=>v+' %'],ring:[0,8,.5,v=>v?String(v).replace('.',',')+' px':'Aucun'],crans:[1,24,1,v=>v+(v>1?' crans':' cran')],size:[50,180,5,v=>v+' %'],qsize:[50,160,5,v=>v+' %'],padSize:[50,170,5,v=>v+' %'],op:[40,100,1,v=>v+' %'],r:[0,100,5,v=>v+' %'],t:[0,500,10,v=>v?v+' ms':'Aucune'],dwell:[200,2000,50,v=>(v/1000).toFixed(1).replace('.',',')+' s'],padTime:[300,6000,100,v=>(v/1000).toFixed(1).replace('.',',')+' s'],dim:[0,70,5,v=>v+' %'],gap:[0,600,20,v=>v+' ms'],forget:[200,2000,100,v=>(v/1000).toFixed(1).replace('.',',')+' s']};
const row=(l,c,t)=>`<div class="row"><span class="lb">${l}${t?tip(t):''}</span>${c}</div>`;
const rg=k=>`<span class="rg"><input type="range" data-s="${k}" min="${RG[k][0]}" max="${RG[k][1]}" step="${RG[k][2]}" value="${S[k]}" aria-label="${k}"><output>${RG[k][3](S[k])}</output></span>`;
const ck=k=>`<input type="checkbox" data-s="${k}" ${S[k]?'checked':''}>`;
const se=(k,o)=>`<select data-s="${k}">${o.map(([v,t])=>`<option value="${v}" ${S[k]==v?'selected':''}>${t}</option>`).join('')}</select>`;
const ps=k=>`<span class="pos">${['Haut gauche','Haut centre','Haut droite','Milieu gauche','Centre','Milieu droite','Bas gauche','Bas centre','Bas droite'].map((n,v)=>`<button data-pos="${k}" data-v="${v}" aria-pressed="${S[k]==v}" aria-label="${n}"></button>`).join('')}</span>`;
const MODES=[['press','Appuyer et tourner'],['always','Tourner simplement'],['hold','Tenir une touche et tourner'],['click','Cliquer pour basculer']];
const PADON=[['off','Quand Verr Num est éteint'],['on','Quand Verr Num est allumé'],['always','Toujours'],['never','Jamais']];
const MODET={press:'Tourner sans appuyer règle le volume.',always:'Le knob ne règle plus le volume.',hold:'Sans la touche, le knob règle le volume.',click:'Un clic passe du volume aux soundboards, un autre revient.'};
const COL=['#dc2638','#ff6a2b','#3fb950','#3d8bff','#ff5fa2'];
const PAGES=[['knob','Knob'],['ecran','Affichage'],['themes','Thèmes'],['touches','Touches'],['jeux','Jeux'],['sons','Sons'],['app','Application'],['info','À propos']];
let pg='knob',cssOpen=false,GAMES=null,gf='',gAll=false;
const FORMATS=[['band','Bandeau'],['caro','Grande image'],['wheel','Cadran'],['list','Liste'],['mini','Une ligne'],['none','Rien']];
const PG={
themes:()=>{const L=look(),k=allThemes().findIndex(t=>same(L,t.l)),t=allThemes()[k],own=(S.themes||[]).length;mineCss();
  const bar=naming?`<input type="text" id="tname" maxlength="30" placeholder="Nom du thème" aria-label="Nom du thème" value="${esc(t&&t.own?t.n:suggest())}"><button class="btn main" data-do="tsave">Enregistrer</button><button class="btn" data-do="tno">Annuler</button>`
    :`<button class="btn" data-do="tedit">Modifier</button>${k<0?'<button class="btn" data-do="tkeep">Enregistrer</button>':''}${t&&t.own?'<button class="btn" data-do="tshare">Partager</button><button class="btn" data-do="tdel">Supprimer</button>':''}<button class="btn" data-do="tload">Importer</button>${tip('Pars d’un thème et modifie-le : l’original reste intact. Enregistre ensuite ta version sous ton nom.')}`;
  return`<div class="tbar">${bar}</div><div class="themes">${k<0||S.mine?card(-1,k<0?L:S.mine,'La mienne',k<0):''}${allThemes().map((t,i)=>S.quiet&&t.l.style!='vitre'&&!t.own?'':card(i,t.l,t.n,i==k)).join('')}</div>`},
knob:()=>`${row('Changer de soundboard',se('mode',MODES),MODET[S.mode])}
  ${S.mode=='hold'?row('Touche à tenir',`<button class="btn" data-hold="hold">${cap&&cap.hold=='hold'?capText:esc(S.hold)}</button>`):''}
  ${row('Sensibilité',rg('crans'),'Nombre de crans pour passer à la soundboard suivante.')}
  ${row('Une seule par geste',ck('burst'),'Même en faisant plusieurs tours d’affilée.')}
  ${row('Temps mini entre deux',rg('gap'))}
  ${['press','hold'].includes(S.mode)?row('Choisir au relâchement',ck('rel')):''}
  ${row('Choisir après une pause de',rg('dwell'))}
  ${['hold','always'].includes(S.mode)?row('Clic pendant le choix',se('click',[['valide','Valider'],['annule','Annuler'],['muet','Couper le son']])):''}
  ${S.mode!='click'?row('Appui court sur le knob',se('tap',[['rien','Ne fait rien'],['muet','Coupe le son du PC'],['stop','Arrête les sons']]),'Un appui juste après un changement de soundboard est toujours ignoré.'):''}
  ${row('Double appui sur le knob',se('dbl',[['pin','Affiche la soundboard'],['rien','Ne fait rien']]),'La soundboard en cours reste à l’écran, avec ses touches. Refais-le pour la ranger. Une touche peut aussi le faire : onglet Touches.')}
  ${row('Volume des sons',`<span class="btns"><button class="btn" data-hold="vol">${cap&&cap.hold=='vol'?capText:S.volC?esc(S.vol):'Choisir une touche'}</button>${S.volC?'<button class="btn" data-do="novol">Retirer</button>':''}</span>`,'Tiens cette touche et tourne le knob. Règle ce que tu entends dans ton casque, pas ce que tes amis entendent.')}
  ${row('Oublier un geste incomplet après',rg('forget'))}
  ${row('Revenir au début après la dernière',ck('loop'))}${row('Inverser le sens',ck('inv'))}`,
ecran:()=>`${row('Mode discret',ck('quiet'),'Une seule petite ligne à l’écran. Tes autres réglages sont gardés pour plus tard.')}
  ${S.quiet?`${row('Position',ps('qpos'))}${row('Taille',rg('qsize'))}`:`
  ${row('Format',se('layout',FORMATS))}
  ${row('Style',se('style',[['vitre','Vitre'],['rythme','Rythme'],['oblique','Oblique'],['machine','Machine'],['gommettes','Gommettes']]))}
  ${row('Position',ps('pos'))}${row('Taille',rg('size'))}
  ${row('Assombrir le jeu',rg('dim'))}`}
  ${LINK.screens>1?row('Écran',se('where',[['jeu','Celui du jeu'],['second','L’autre écran'],['deux','Les deux']]),'L’autre écran reste visible quand un jeu est en plein écran exclusif.'):''}
  <h3>Apparence</h3>
  ${row('Couleur',colors())}
  ${row('Couleur de la soundboard',`<input type="checkbox" data-pc ${S.accent=='profil'?'checked':''}>`,'La couleur change avec la soundboard.')}
  ${row('Image',se('visual',[['image','Image'],['icone','Icône simple']]))}${row('Nom',ck('nm'))}${row('Nombre de sons',ck('ct'))}
  ${row('Opacité',rg('op'))}${row('Arrondi',rg('r'))}
  ${S.style=='vitre'||S.quiet?row('Contour',rg('ring')):''}
  ${row('Police',se('font',FONTS))}
  ${row('Image de fond',`<span class="btns"><button class="btn" data-do="bg">${S.bgi?'Changer':'Choisir une image'}</button>${S.bgi?'<button class="btn" data-do="nobg">Retirer</button>':''}</span>`,'Tu peux aussi déposer une image ici.')}
  ${S.bgi?row('Assombrir l’image',rg('veil')):''}
  <details ${cssOpen?'open':''}><summary>CSS personnalisé</summary>
  <div class="btns"><button class="btn" data-do="guide">Guide</button><button class="btn" data-do="nocss">Effacer</button><button class="btn" data-do="tkeep">Enregistrer comme thème</button></div>
  <textarea data-css spellcheck="false" rows="8" aria-label="CSS personnalisé" placeholder="Écris ici, ou pars d’un thème.">${esc(S.css||'')}</textarea></details>
  <h3>Animation</h3>
  ${row('Mouvement',se('ease',[['glisse','Souple'],['ressort','Ressort'],['impact','Net'],['fondu','Aucun']]))}${row('Durée',rg('t'))}
  ${row('Suivre chaque cran',ck('lean'),'Le sélecteur commence à bouger avant d’atteindre la soundboard suivante.')}${row('Disparaître après le choix',ck('hide'))}`,
touches:()=>`<p class="mut">Les touches des sons se règlent dans l’onglet Sons.</p>
  ${Object.entries(ACT).map(([f,t])=>row(t,`<span class="key">${cap&&cap.act==f?`<em>${capText}</em>`:keyBtns(actKeys(f),`data-f="${f}"`,t)}</span>`)).join('')}
  ${row('Réappuyer arrête le son',ck('re'),'Appuie une deuxième fois sur la touche d’un son pour le couper. Sinon il recommence.')}
  <h3>Pavé numérique</h3>
  ${row('Le pavé joue les sons',se('padOn',PADON),'Seulement pour les touches du pavé auxquelles tu as donné un son.')}
  <h3>Rappel à l’écran</h3>
  ${row('Montrer le son joué',ck('say'),'Son nom s’affiche une seconde.')}
  ${row('Montrer les touches',se('padMode',[['hold','En gardant le knob appuyé'],['flash','Après chaque changement'],['always','Toujours'],['never','Jamais']]),'La liste des touches et de leurs sons. Garde le knob appuyé sans tourner pour la voir.')}
  ${S.padMode=='never'?'':`${S.padMode=='flash'?row('Pendant',rg('padTime')):''}${row('Position',ps('padPos'))}${row('Taille',rg('padSize'))}`}`,
jeux:()=>{const f=gf.toLowerCase(),l=(GAMES||[]).filter(g=>g.n.toLowerCase().includes(f)),of=g=>P.find(q=>(q.g||[]).some(x=>x.toLowerCase()==g.k.toLowerCase())),
    a=l.filter(g=>of(g)||g.m),b=l.filter(g=>!of(g)&&!g.m),max=f||gAll?80:8,part=(x,n)=>x.slice(0,n).map(line).join(''),on=P.filter(q=>!q.off&&q.id>=0);
  const line=g=>{const q=of(g);return`<div class="row game"><span class="lb">${g.i?`<img alt="" src="${g.i}">`:`<i>${esc(g.n[0]||'?')}</i>`}<span class="n">${esc(g.n)}</span></span><select data-gk="${esc(g.k)}" aria-label="Soundboard pour ${esc(g.n)}"><option value="">Aucune</option>${P.filter(x=>x.id>=0&&(!x.off||x==q)).map(x=>`<option value="${x.id}" ${x==q?'selected':''}>${esc(x.n)}${x.off?' (pas sur le knob)':''}</option>`).join('')}</select>${g.m?`<button class="ib" data-gforget="${esc(g.k)}" data-tip="Retirer de la liste" aria-label="Retirer ${esc(g.n)}">×</button>`:''}</div>`};
  return`<p class="mut">La soundboard se met toute seule quand le jeu s’ouvre.</p>
  <div class="addg"><button class="btn" data-do="pickgame">Ajouter un programme</button>${tip('N’importe quel programme ou raccourci. Tu peux aussi le glisser ici. Pour un jeu, prends le jeu lui-même et pas son lanceur.')}</div>
  ${on.length?'':'<div class="note" style="margin:10px 0"><span>Mets d’abord des soundboards sur le knob, dans l’onglet Sons.</span></div>'}
  ${a.map(line).join('')}
  <h3 class="gh"><span>${b.some(g=>g.s)?'Jeux Steam':'Derniers programmes'}</span><span class="btns"><input type="search" id="gfind" placeholder="Rechercher" aria-label="Rechercher un jeu" value="${esc(gf)}"></span></h3>
  ${!GAMES?'<div class="empty">Recherche…</div>':b.length?part(b.filter(g=>g.s),max)+(b.some(g=>g.s)&&b.some(g=>!g.s)?'<h3>Derniers programmes</h3>':'')+part(b.filter(g=>!g.s),max):'<div class="empty">Aucun programme trouvé.</div>'}
  ${b.filter(g=>g.s).length>max||b.filter(g=>!g.s).length>max?'<button class="btn" data-do="gall" style="margin-top:12px">Tout afficher</button>':''}
  <h3>En quittant</h3>${row('Revenir à la soundboard d’avant',ck('back'))}`},
sons:()=>`${row('Soundpad',se('src',[['pad','Synchronisé avec Soundpad'],['solo','SoundKnob seul']]),'Seul : SoundKnob garde ses sons et n’envoie rien à Soundpad. Tu peux revenir quand tu veux, ce que tu as ajouté entre-temps est alors envoyé à Soundpad.')}
  ${row('Jouer les sons dans',se('out',[['both','Casque et micro'],['speakers','Casque seulement'],['mic','Micro seulement']]),'Avec le micro, tes amis entendent les sons.')}
  <h3>Quand SoundKnob joue lui-même</h3>
  ${row('Volume dans le casque',rg('myVol'))}
  ${row('Envoyer à mes amis par',cables(),'Sans Soundpad, tes amis n’entendent les sons qu’avec un câble audio virtuel, comme Voicemeeter ou VB-CABLE. Choisis-le ici, puis prends-le comme micro dans Discord.')}
  ${S.src=='solo'?'':`<h3>Synchronisation avec Soundpad</h3>
  ${row('Emplacement de Soundpad',`<span class="btns">${S.padExe&&!LINK.linked?'<button class="btn" data-do="openpad">Ouvrir</button>':''}<button class="btn" data-do="pickpad">${S.padExe?'Changer':'Choisir'}</button>${S.padExe?'<button class="btn" data-do="nopad">Retirer</button>':''}</span>`,S.padExe||'Choisis Soundpad.exe pour pouvoir l’ouvrir d’ici.')}
  ${row('Reprendre les touches du pavé',ck('keys'),'Une touche du pavé réglée dans Soundpad est reprise ici.')}
  ${row('Remplir les touches vides',ck('fill'),'Les nouveaux sons prennent les touches 1 à 9 encore libres.')}
  ${row('Nouvelles catégories sur le knob',ck('autoKnob'))}
  ${row('Suivre la soundboard dans Soundpad',ck('follow'))}`}`,
app:()=>`${LINK.admin?row('Jeu en administrateur',`<button class="btn" data-do="admin">Relancer SoundKnob en administrateur</button>`,`« ${esc(LINK.admin)} » a plus de droits que SoundKnob : Windows peut lui réserver le knob et les touches. SoundKnob doit avoir les mêmes droits.`):''}
  ${row('Lancer avec Windows',`<input type="checkbox" data-startup ${LINK.startup?'checked':''}>`)}
  ${row('Logiciel MSI',`<span class="mut">${LINK.msi?'Ouvert':'Non détecté'}</span>`,'SoundKnob ne touche pas à l’éclairage. Si tu changes le rôle du knob dans le logiciel MSI, il ne marchera plus ici.')}
  ${row('Clavier',`<button class="btn" data-do="check">Vérifier</button>`)}
  ${row('Réglages',`<span class="btns"><button class="btn" data-do="export">Exporter</button><button class="btn" data-do="import">Importer</button></span>`,'Tout est gardé, sauf les fichiers audio.')}
  ${row('Accueil',`<button class="btn" data-do="hello">Revoir</button>`)}
  ${row('Tout remettre à zéro',`<button class="btn" data-do="reset">Réinitialiser</button>`)}`,
info:()=>`${row('SoundKnob',`<span class="mut">Version ${esc(LINK.version||'')}</span>`)}
  ${row('Mise à jour',UPD?`<button class="btn main" data-do="getupdate">Télécharger la ${esc(UPD.v)}</button>`:'<button class="btn" data-do="update">Vérifier</button>','Remplace l’ancien SoundKnob par le nouveau, en gardant le dossier « donnees » et le fichier mot.txt.')}
  ${row('Sons joués',`<span class="mut">${(LINK.plays||0).toLocaleString('fr')}</span>`)}
  ${LINK.best?row('Le plus joué',`<span class="mut">${esc(LINK.best.l)} (${LINK.best.n} fois)</span>`):''}
  ${LINK.word?row('Message',`<button class="btn" data-do="word">Relire</button>`):''}`};
let OUTS=null;const cables=()=>{const o=[...new Set([...(S.cable?[S.cable]:[]),...(OUTS||[])])];return`<select data-s="cable"><option value="">Personne</option>${o.map(x=>`<option value="${esc(x)}" ${S.cable==x?'selected':''}>${esc(x)}</option>`).join('')}</select>`};
const FONTS=[['','Windows'],['Bahnschrift','Bahnschrift'],['Impact','Impact'],['Georgia','Georgia'],['Consolas','Consolas'],['Comic Sans MS','Comic Sans'],['Segoe Script','Manuscrite']];
/* thèmes : l'apparence en cours est comparée à chacun, et la sienne est gardée de côté */
const LOOK={style:'vitre',accent:'#dc2638',r:50,op:86,ring:2,font:'',css:'',bgi:'',veil:45};
const look=()=>Object.fromEntries(Object.keys(LOOK).map(k=>[k,S[k]??LOOK[k]])),same=(a,b)=>Object.keys(LOOK).every(k=>a[k]==b[k]);
const themeLook=t=>({...LOOK,accent:t.a,style:t.style||'vitre',r:t.r??50,ring:t.ring??2,font:t.font||'',css:t.css||''});
/* les siens d'abord, puis ceux d'origine */
let naming=false;
const allThemes=()=>[...(S.themes||[]).map(t=>({n:t.n,l:{...LOOK,...t.l},own:true})),...THEMES.map((t,i)=>({n:t.n,l:themeLook(t),i}))];
function card(i,l,n,on){const a=l.accent=='profil'?p().c:l.accent,t=allThemes()[i],cl=i<0?'tm':t.own?'to'+i:'t'+(t.i+1);
  return`<button class="tc" data-th="${i}" aria-pressed="${on}"><span class="tv ${l.style=='vitre'?'':'tx x-'+l.style+(l.css?' xd':'')} ${cl}" style="--a:${a};--ar:${a};--r:${l.r/100};--ring:${l.ring}px;${l.font?`font-family:'${esc(l.font)}'`:''}">${l.style=='vitre'?`<i class="pane"></i><i class="ni on"><i class="im"></i></i><span class="nn"><b>${esc(n)}</b></span>`:`<i class="xs"></i><i class="xs"></i><i class="xs"></i><b>${esc(n)}</b>`}</span></button>`}
/* les vignettes utilisent le vrai CSS du thème, enfermé dans sa vignette même s'il est mal écrit */
function boxed(css,cl){const s=new CSSStyleSheet();try{s.replaceSync(css)}catch{}const k=[...s.cssRules].filter(x=>x instanceof CSSKeyframesRule).map(x=>x.cssText).join('\n');
  try{s.replaceSync(`.${cl}{${css}}`)}catch{}const f=s.cssRules[0];return k+'\n'+(f&&f.selectorText=='.'+cl?f.cssText:'')}
const sheetOf=id=>{let e=document.getElementById(id);if(!e){e=document.createElement('style');e.id=id;document.head.append(e)}return e};
sheetOf('tcss').textContent=THEMES.map((t,i)=>t.css&&!t.style?boxed(t.css,'t'+(i+1)):'').join('\n');
function mineCss(){const L=look(),m=allThemes().some(t=>same(L,t.l))?S.mine:L;sheetOf('mcss').textContent=[...(S.themes||[]).map((t,i)=>boxed(t.l.css||'','to'+i)),m?boxed(m.css||'','tm'):''].join('\n')}
const suggest=()=>{const n=(S.from||'Mon thème').slice(0,24);return(S.themes||[]).some(t=>t.n==n)||n=='Mon thème'?n:n+' à moi'};
function theme(i){const now=look(),all=allThemes();if(all.every(t=>!same(now,t.l)))S.mine=now;Object.assign(S,i<0?S.mine:all[i].l);if(i>=0)S.from=all[i].n;demo='sel';save();regl();
  const e=$(`[data-th="${i}"]`);e&&e.focus()}
function saveTheme(n,l){n=n.trim().slice(0,30)||'Mon thème';const ts=[...(S.themes||[])],k=ts.findIndex(t=>t.n==n);if(k>=0)ts[k]={n,l};else ts.unshift({n,l});S.themes=ts;S.from=n;save();return n}
/** Un thème reçu d'un ami : on ne garde que des valeurs attendues. */
function readTheme(text){let j;try{j=JSON.parse(text)}catch{return null}const l=j&&j.soundknob=='theme'&&j.l;if(!l||typeof l!='object')return null;
  const num=(k,a,b)=>Number.isFinite(l[k])?Math.max(a,Math.min(b,l[k])):LOOK[k],str=(k,re)=>typeof l[k]=='string'&&re.test(l[k])?l[k]:LOOK[k];
  return{n:String(j.n||'Thème reçu').slice(0,30),l:{style:STYLES[l.style]?l.style:'vitre',accent:str('accent',/^(#[0-9a-f]{6}|profil)$/i),r:num('r',0,100),op:num('op',40,100),ring:num('ring',0,8),veil:num('veil',0,90),font:str('font',/^[\w ]{0,40}$/),css:typeof l.css=='string'?l.css.slice(0,60000):'',bgi:str('bgi',/^data:image\/[\w+.-]+;base64,[\w+\/=]+$/)}}}
async function loadTheme(f){const t=f.size<12e6&&readTheme(await f.text());if(!t)return toast('Ce fichier n’est pas un thème SoundKnob.');
  let n=t.n;for(let k=2;(S.themes||[]).some(x=>x.n==n);k++)n=t.n.slice(0,26)+' '+k;const now=look();if(allThemes().every(x=>!same(now,x.l)))S.mine=now;saveTheme(n,t.l);Object.assign(S,t.l);save();pg='themes';show('regl');toast(`Thème « ${n} » ajouté.`)}
/* guide : [sélecteur, rôle]. L'essai « g » vérifie que chacun existe. */
const GUIDE={
vitre:[['.pane','Le fond du sélecteur'],['.ni','Chaque soundboard'],['.ni.on','La soundboard choisie'],['.ni[data-n="Memes"]','Une soundboard précise, par son nom'],['.ni .im','Les images'],['.ni.on .im','L’image choisie'],['.nn b','Le nom (Bandeau, Grande image, Cadran)'],['.nn small','Le nombre de sons (mêmes formats)'],['.ni span','Le nom (Liste, Une ligne)'],['.ni small','Le nombre de sons (Liste, Une ligne)'],['.hl','La ligne choisie (Liste)'],['.gauge','La petite barre sous le nom'],['.gauge i','La partie remplie de la barre'],['.ticks path','Les graduations (Cadran)']],
rythme:[['.trk','La piste (Bandeau, Liste)'],['.beat','Les traits de la piste (Bandeau)'],['.dsk','Le disque (Cadran)'],['.it','Chaque soundboard'],['.it.on','La soundboard choisie'],['.nt','Le rond autour de l’image'],['.it .im','Les images'],['.jr','L’anneau du milieu'],['.jg','Le mot « Calé ! »'],['.cap b','Le nom'],['.cap span','Le nombre de sons'],['.ccap','Le nom (Grande image)'],['.mn','Tout le bandeau (Une ligne)']],
oblique:[['.plate','La plaque de la soundboard choisie'],['.plate b','Le nom choisi'],['.plate span','Le nombre de sons'],['.it','Chaque soundboard'],['.it .bg','Le fond des autres soundboards'],['.it .nm','Le nom des autres'],['.it .im','Les images'],['.wd path','Les parts (Cadran)'],['.ccap','Le nom (Grande image)'],['.mn','Tout le bandeau (Une ligne)']],
machine:[['.case','Le boîtier'],['.lcd','L’écran'],['.lcd svg','Le texte de l’écran'],['.it','Chaque soundboard'],['.it.on','La soundboard choisie'],['.knob','La molette'],['.knob i','Le repère de la molette'],['.led','Le voyant'],['.mn','Tout le bandeau (Une ligne)']],
gommettes:[['.it','Chaque soundboard'],['.it.on','La soundboard choisie'],['.it .im','Les images'],['.stk','L’autocollant (Liste)'],['.cap b','Le nom'],['.tag','La pastille du nombre de sons'],['.ccap','Le nom (Grande image)'],['.mn','Tout le bandeau (Une ligne)']],
touches:[['.touches .pin','Le fond de la liste des touches'],['.touches .tt','Le titre'],['.touches .tk','Chaque ligne'],['.touches kbd','La touche'],['.touches .tk span','Le nom du son'],['.touches .tb .on','La soundboard en cours, dans la rangée d’images'],['.touches .vb','La barre du volume'],['.touches .vb i','La partie remplie du volume']],
moments:[['#sel.ok .pane','Quand le choix est validé (Vitre)'],['#sel.band','Seulement le Bandeau'],['#sel.caro','Seulement Grande image'],['#sel.wheel','Seulement le Cadran'],['#sel.list','Seulement la Liste'],['#sel.mini','Seulement Une ligne'],['.dim','L’assombrissement du jeu']]};
const GVARS=[['var(--a)','La couleur choisie'],['var(--ar)','La même, plus lisible sur fond sombre'],['var(--oa)','Noir ou blanc, lisible sur ta couleur'],['var(--c)','La couleur de la soundboard'],['var(--r)','L’arrondi, de 0 à 1'],['var(--op)','L’opacité, de 0 à 1'],['var(--ring)','L’épaisseur du contour'],['var(--t)','La durée des animations']];
const STYLES={vitre:'Vitre',rythme:'Rythme',oblique:'Oblique',machine:'Machine',gommettes:'Gommettes'};
function guide(){const st=S.quiet?'vitre':S.style,e=$('#sheet'),sec=(t,l,v)=>`<h3>${t}</h3>${l.map(([c,d])=>`<button class="gl" data-ins="${esc(c)}" ${v?'data-var':''}><code>${esc(c)}</code><span>${d}</span></button>`).join('')}`;e.hidden=false;
  e.innerHTML=`<div class="box guide" role="dialog" aria-label="Guide CSS"><h2>Guide CSS</h2><p class="mut">Clique sur une ligne pour l’ajouter à ton CSS.</p><div class="scroll">${sec('Style '+STYLES[st],GUIDE[st])}${sec('Touches et volume',GUIDE.touches)}${sec('Moments et formats',GUIDE.moments)}${sec('Tes réglages',GVARS,1)}
  <h3>À savoir</h3><ul><li>Les noms changent avec le style : ce guide montre ceux du style choisi.</li><li>SoundKnob place et agrandit lui-même les soundboards. Pour les tourner ou les agrandir, vise l’image.</li><li>Si une règle n’a pas d’effet, ajoute !important à la fin.</li><li>Les animations @keyframes marchent.</li><li>Les images et polices d’internet sont bloquées. Utilise « Image de fond » et les polices installées sur le PC.</li><li>« Effacer » remet l’apparence d’origine.</li></ul></div><div class="end"><span></span><button class="btn" data-do="close">Fermer</button></div></div>`}
/** Ajoute une règle vide à la fin, ou une variable là où était le curseur. */
let cssAt=null;
function insertCss(c,isVar){closeSheet();cssOpen=true;let at;const old=S.css||'';
  if(isVar){const k=cssAt==null?old.length:Math.min(cssAt,old.length);S.css=old.slice(0,k)+c+old.slice(k);at=k+c.length}
  else{const head=old.trimEnd();S.css=(head?head+'\n':'')+c+' {\n  ';at=S.css.length;S.css+='\n}'}
  save();regl();const t=$('[data-css]');t.focus();t.setSelectionRange(at,at);t.scrollIntoView({block:'center'})}
const colors=()=>{const free=S.accent!='profil'&&!COL.includes(S.accent);return`<span class="sw">${COL.map(c=>`<button data-acc="${c}" style="--k:${c}" aria-pressed="${S.accent==c}" aria-label="${c}"></button>`).join('')}<label class="${free?'on':''}" data-tip="Autre couleur"><input type="color" data-free value="${free?S.accent:'#dc2638'}" aria-label="Autre couleur"></label></span>`};
function regl(){
  const y=$('#form').scrollTop,see=pg=='ecran'||pg=='themes'||pg=='touches'&&S.padMode!='never';
  $('#menu').innerHTML=PAGES.map(([k,t])=>`<button data-pg="${k}" aria-current="${k==pg}">${t}</button>`).join('');
  $('#form').innerHTML=`<h2>${PAGES.find(x=>x[0]==pg)[1]}</h2>${PG[pg]()}`;$('#form').scrollTop=y;
  $('#regl').classList.toggle('solo',!see);$('#regl aside').hidden=!see}
const REDO=['mode','padMode','quiet','style','src'];
function set(k,v){S[k]=v;demo=pg=='touches'&&S.padMode!='never'?'pad':'sel';save();if(REDO.includes(k)||k=='accent')regl()}

/* ── accueil ── */
const GESTE=[['press','Appuyer et tourner','Tourner sans appuyer garde le volume.'],['always','Tourner simplement','Le volume se règle avec d’autres touches.'],['hold','Tenir une touche et tourner','Sans la touche, le knob garde le volume.'],['click','Cliquer pour basculer','Un clic passe du volume aux soundboards.']];
let hf='';const hRows=()=>P.filter(q=>q.n.toLowerCase().includes(hf.toLowerCase())).map(q=>`<label><input type="checkbox" data-h="${q.id}" ${q.off?'':'checked'}>${thumb(q)}<span class="n">${esc(q.n)}${inside(q)}</span><span class="mut">${q.t}</span></label>`).join('')||'<div class="empty">Rien trouvé.</div>';
/* mot d'accueil facultatif, lu dans mot.txt */
let UPD=null;function wordBox(){if(!LINK.word)return;const[a,...b]=LINK.word.split(/\r?\n/),e=$('#sheet');e.hidden=false;
  e.innerHTML=`<div class="box word" role="dialog" aria-label="Message"><h2>${esc(a)}</h2><p>${esc(b.join('\n').trim())}</p><div class="end"><span></span><button class="btn main" data-do="wordok">OK</button></div></div>`;$('#sheet [data-do=wordok]').focus()}
const wordShut=()=>{const w=$('#sheet .word');if(w)closeSheet();return!!w};
function hello(){
  const h=$('#hello');h.hidden=step<0;if(step<0)return;
  const a=P[active]||p(),n=P.length,snd=P.reduce((t,q)=>t+q.t,0),hk=P.reduce((t,q)=>t+Object.keys(q.hk||{}).length,0)+Object.values(HOT).reduce((t,o)=>t+Object.keys(o).length,0),s=(k,w)=>`${k} ${w}${k>1?'s':''}`;
  const box=(ok,c)=>`<div class="res ${ok?'ok':''}">${c}${ok?'<span class="tick" aria-label="Fait">✓</span>':''}</div>`;
  const how=esc(HOW());
  const keysOf_=q=>[...PAD,...S.extra.map(x=>x.id)].filter(k=>!S.fn[k]&&sound(q,k)).sort();
  const solo=S.src=='solo',ok=[(LINK.linked||solo)&&real(),knob().length>0,live.ok,live.play][step];
  const body=[
    ()=>`<h2>Ouvre Soundpad</h2><p>Tes sons, tes catégories et tes raccourcis restent dans Soundpad.</p>${box(ok,ok?`${solo?'SoundKnob seul':'Soundpad est relié'} : ${s(n,'catégorie')}, ${s(snd,'son')}${hk?`, ${s(hk,'raccourci')}`:''}`:'<span class="mut">En attente de Soundpad…</span><button class="btn" style="margin-left:auto" data-do="alone">Continuer sans Soundpad</button>')}`,
    ()=>`<h2>Choisis tes soundboards</h2><p>Seules celles-ci défileront avec le knob.</p>${P.length>SIDE?`<input type="search" id="hfind" placeholder="Rechercher" aria-label="Rechercher une catégorie" value="${esc(hf)}">`:''}<div class="pick">${hRows()}</div><span class="mut" id="hn">${knob().length} sur ${P.length}</span>`,
    ()=>`<h2>Change de soundboard</h2><p>${how}</p>${box(ok,LINK.knob?thumb(a)+`<b>${esc(a.n)}</b>`:'<span class="mut">Clavier MSI FORGE GK320 non détecté. Branche-le pour continuer.</span>')}<div class="rad" role="radiogroup" aria-label="Geste">${GESTE.map(([v,t,d])=>`<label><input type="radio" name="geste" data-s="mode" value="${v}" ${S.mode==v?'checked':''}><span><b>${t}</b><span class="mut">${d}</span></span></label>`).join('')}</div>`,
    ()=>`<h2>Joue un son</h2><p>${a.all.length?keysOf_(a).length?`Appuie sur une de ces touches${{off:', Verr Num éteint',on:', Verr Num allumé'}[S.padOn]||''}.`:'Donne d’abord une touche à un son.':`« ${esc(a.n)} » est vide. Change de soundboard avec le knob.`}</p>${box(ok,ok?`<b>${esc(live.play)}</b>`:'<span class="mut">En attente d’une touche…</span>')}<div class="kl">${keysOf_(a).slice(0,6).map(k=>`<span><kbd>${esc(keyName(k))}</kbd>${esc(sound(a,k))}</span>`).join('')}</div><label class="opt">Le pavé joue les sons ${se('padOn',PADON.slice(0,3))}</label><label class="opt"><span class="lb">Mes amis entendent les sons ${tip('Les sons passent aussi dans ton micro. Pendant l’accueil, toi seul les entends.')}</span><input type="checkbox" data-mic ${S.out!='speakers'?'checked':''}></label>`][step]();
  h.innerHTML=`<div class="dots" aria-label="Étape ${step+1} sur 4">${[0,1,2,3].map(i=>`<i class="${i<=step?'ok':''}"></i>`).join('')}</div><div class="step">${body}</div><div class="end"><button class="btn" data-do="skip">Passer l’accueil</button><div>${step?'<button class="btn" data-do="back">Retour</button>':''}<button class="btn main" data-do="next" ${step<2&&!ok?'disabled':''}>${step==3?'Terminer':'Continuer'}</button></div></div>`}
function go(n){step=n;live={};post({t:'done',on:n<0});hello();if(n<0)show(view)}

/* ── vérification du clavier ── */
let ck_=null;
const CHECKS=[
  {n:'Volume',t:()=>S.mode=='hold'?'Tourne le knob seul, sans autre touche.':'Tourne le knob sans appuyer.',skip:()=>S.mode=='always'||S.mode=='click',why:'Le volume de Windows doit bouger.'},
  {n:'Soundboards',t:()=>'Change de soundboard : '+HOW()[0].toLowerCase()+HOW().slice(1),why:'La soundboard change et le volume ne bouge pas.'},
  {n:'Rotation rapide',t:()=>'Même geste, mais tourne très vite plusieurs fois.',why:'Au moins 15 crans, sans que le volume bouge.'},
  {n:'Muet',t:()=>'Appuie brièvement sur le knob, deux fois.',skip:()=>S.mode!='press'||S.tap!='muet',why:'Le son du PC se coupe, puis revient.'},
  {n:'Sons',t:()=>'Appuie sur la touche d’un son.',why:'Le son se joue dans ton casque.'},
  {n:'Chiffres',t:()=>({off:'Allume',on:'Éteins'}[S.padOn])+' Verr Num, puis appuie sur une touche 1 à 9 du pavé.',skip:()=>!['on','off'].includes(S.padOn),why:'Le pavé retrouve son usage normal.'}];
const HOW=()=>({press:'Garde le knob enfoncé, tourne, puis relâche.',always:'Tourne le knob, puis arrête-toi.',hold:`Tiens ${S.hold}, tourne le knob, puis relâche.`,click:'Clique sur le knob, tourne, puis arrête-toi.'}[S.mode]);
function checkStart(){ck_={i:-1,res:[],vol:null,mute:null};post({t:'checking',on:true});checkNext()}
function checkStop(){if(!ck_)return;ck_=null;post({t:'checking',on:false});$('#sheet').hidden=true;$('#sheet').innerHTML=''}
function checkNext(){do ck_.i++;while(CHECKS[ck_.i]&&CHECKS[ck_.i].skip&&CHECKS[ck_.i].skip());Object.assign(ck_,{n:0,m:0,v0:ck_.vol,m0:ck_.mute,bad:'',end:0});checkDraw()}
function checkEnd(ok,info){const c=CHECKS[ck_.i];if(!c||ck_.end)return;ck_.end=1;ck_.res[ck_.i]=ok;post({t:'result',text:`${c.n} : ${ok?'OK':'ÉCHEC'}${info?' ('+info+')':''}`});checkDraw();setTimeout(()=>ck_&&checkNext(),900)}
function checkDraw(){const e=$('#sheet'),c=CHECKS[ck_.i],list=CHECKS.map((x,i)=>x.skip&&x.skip()?'':`<div class="ckl ${i==ck_.i?'now':''}"><span>${x.n}</span><b class="${ck_.res[i]===false?'no':''}">${ck_.res[i]===undefined?'':ck_.res[i]?'✓':'À revoir'}</b></div>`).join(''),bad=ck_.res.includes(false);e.hidden=false;
  e.innerHTML=`<div class="box check" role="dialog" aria-label="Vérifier le clavier"><h2>Vérifier le clavier</h2>${c?`<p class="do">${esc(c.t())}</p><p class="mut">${c.why}</p>`:`<p class="do">${bad?'Il reste un point à corriger.':'Tout fonctionne.'}</p><p class="mut">${bad?'Enregistre le diagnostic et envoie-le.':'Tu peux fermer cette fenêtre.'}</p>`}<div class="ckls">${list}</div>
  <div class="end">${c?'<button class="btn" data-do="ckno">Ça ne marche pas</button>':'<button class="btn" data-do="report">Enregistrer le diagnostic</button>'}<div>${c?'':'<button class="btn" data-do="check">Recommencer</button>'}<button class="btn ${c?'':'main'}" data-do="ckclose">Fermer</button></div></div></div>`}
/* le volume est lu toutes les 80 ms : on attend un peu après chaque geste avant de conclure */
const later=(ms,f)=>{const k=ck_,i=ck_.i;setTimeout(()=>ck_==k&&k.i==i&&!k.end&&f(),ms)};
const CK={
  knob(m){const turn=m.u==0xE9||m.u==0xEA;if(turn)ck_.n++;if(m.u==0xE2)ck_.m++;
    if(ck_.i==0&&turn&&ck_.n==1)ck_.v0=ck_.vol;
    if(ck_.i==0&&ck_.n>=3)later(400,()=>ck_.vol!=ck_.v0?checkEnd(true,`${ck_.v0} -> ${ck_.vol} %`):ck_.n>=10&&checkEnd(false,'volume immobile'))},
  vol(m){ck_.vol=m.v;ck_.mute=m.mute;if(ck_.v0==null){ck_.v0=m.v;ck_.m0=m.mute}
    if(ck_.i==3&&m.mute!=ck_.m0){ck_.m0=m.mute;ck_.flip=(ck_.flip||0)+1;if(ck_.flip>=2)checkEnd(true)}},
  ok(){if(ck_.i==1||ck_.i==2){const fast=ck_.i==2,n=ck_.n;later(400,()=>{
      if(fast&&n<15)return toast(`${n} crans. Tourne plus longtemps avant de relâcher.`),ck_.n=0;
      const clean=ck_.vol==ck_.v0&&ck_.mute==ck_.m0;checkEnd(clean,`${n} crans, volume ${ck_.v0} -> ${ck_.vol} %${ck_.mute!=ck_.m0?', muet changé':''}`)})}},
  play(m){if(ck_.i==4)later(500,()=>checkEnd(true,m.label))}};
addEventListener('keydown',e=>{if(ck_&&ck_.i==5&&/^Numpad[1-9]$/.test(e.code)&&(S.padOn=='on'||/^[1-9]$/.test(e.key)))checkEnd(true,e.key)});

/* ── menus, infobulles, messages ── */
const pop=$('#pop');
function openPop(at,html,cls=''){pop.className=cls;pop.innerHTML=html;pop.hidden=false;const r=at.getBoundingClientRect(),b=pop.getBoundingClientRect();pop.style.left=Math.max(8,Math.min(innerWidth-b.width-8,r.left))+'px';pop.style.top=(r.bottom+b.height+8>innerHeight?Math.max(8,r.top-b.height-4):r.bottom+4)+'px';const f=$('select,button,input',pop);f&&f.focus()}
const closePop=()=>{pop.hidden=true;pop.dataset.k=''};
function keyMenu(at,k){
  openPop(at,`<h3>${esc(keyName(k))}</h3><label class="c"><input type="checkbox" data-block ${S.block[k]?'checked':''}>Cacher au jeu ${tip('Le jeu ne reçoit plus cette touche, elle ne sert qu’à SoundKnob.')}</label><div class="btns"><button class="btn" data-rekey>Changer</button><button class="btn" data-rmkey>Retirer</button></div>`);
  pop.dataset.k=k;pop.dataset.i=at.dataset.i||'';pop.dataset.f=at.dataset.f||''}
function boardMenu(at){const q=p();openPop(at,`${q.own?`<input type="text" data-bname maxlength="40" value="${esc(q.n)}" aria-label="Nom" style="margin:4px 4px 6px">`:''}<button class="it" data-b="img">Choisir une image</button>${q.img?`<button class="it" data-b="noimg">Retirer l’image</button>${[['z','Zoom',100,300],['x','Gauche / droite',0,100],['y','Haut / bas',0,100]].map(([k,n,a,b])=>`<label class="it">${n}<input type="range" data-crop="${k}" min="${a}" max="${b}" value="${q[k]}"></label>`).join('')}`:''}<label class="it">Couleur<input type="color" data-bcol value="${q.c}" style="margin-left:auto;width:34px;height:24px;border:0;background:none;padding:0"></label>${q.off?'':`<div class="it"><span class="lb">Touche pour y aller ${tip('Passe tout de suite à cette soundboard, sans tourner le knob.')}</span><span class="key" style="margin-left:auto">${keyBtns(actKeys('p'+q.id),`data-f="p${q.id}"`,'Aller à '+q.n)}</span></div>`}${games(q)}<button class="it" data-b="off">${q.off?'Mettre sur le knob':'Retirer du knob'}</button>${q.own?`${TRIAL||q.top?'':'<button class="it" data-b="mirror">Copier dans Soundpad</button>'}<button class="it" data-b="delete">Supprimer</button>`:''}`,'menu')}
const games=q=>q.off?'':`<button class="it" data-b="game"><span>Avec un jeu</span><span class="mut" style="margin-left:auto">${(q.g||[]).length||'Choisir'}</span></button>`;
/* ── choisir des sons dans toute la bibliothèque ── */
let sheet=null;
const inCats=()=>{const m=new Map();for(const q of P)if(!q.own)for(const u of Object.values(q.urls||{}))m.set(u,[...(m.get(u)||[]),q.n]);return m};
function sheetRows(){const f=sheet.f.toLowerCase(),r=LIB.filter(([u,l])=>(l+' '+(sheet.cats.get(u)||[]).join(' ')).toLowerCase().includes(f)),max=300;
  return r.slice(0,max).map(([u,l])=>`<label><input type="checkbox" data-u="${esc(u)}" ${sheet.pick.has(u)?'checked':''}><span class="n">${esc(l)}</span><span class="mut">${esc((sheet.cats.get(u)||[]).join(', '))}</span></label>`).join('')+(r.length>max?`<div class="empty">${r.length-max} autres sons. Précise la recherche.</div>`:'')||'<div class="empty">Aucun son trouvé.</div>'}
function openSheet(id){sheet={id,f:'',pick:new Set(),cats:inCats()};const q=P.find(x=>x.id==id),e=$('#sheet');e.hidden=false;
  e.innerHTML=`<div class="box" role="dialog" aria-label="Choisir des sons"><h2>${q?`Ajouter à ${esc(q.n)}`:'Nouvelle soundboard'}</h2><div class="two">${q?'':'<input type="text" id="sname" maxlength="40" placeholder="Nom" aria-label="Nom de la soundboard">'}<input type="search" id="sfind" placeholder="Rechercher un son ou une catégorie" aria-label="Rechercher"></div><div class="pick">${sheetRows()}</div>
  <div class="end"><div><button class="btn" data-do="files">Depuis le PC</button>${q||LINK.hasTop?'':'<button class="btn" data-do="top" data-tip="Tes 9 sons les plus joués, sur les touches 1 à 9. Mise à jour à chaque lancement.">Les plus joués</button>'}${q||TRIAL?'':`<label class="mut"><input type="checkbox" id="smirror">Aussi dans Soundpad ${tip('Une catégorie du même nom y est ajoutée, puis les deux restent synchronisées.')}</label>`}</div><div><button class="btn" data-do="close">Annuler</button><button class="btn main" data-do="ok">${q?'Ajouter':'Créer'}</button></div></div></div>`;
  $(q?'#sfind':'#sname').focus();count()}
const count=()=>{const n=sheet.pick.size,b=$('#sheet [data-do=ok]');b.textContent=(sheet.id==null?'Créer':'Ajouter')+(n?` (${n})`:'');b.disabled=!n};
const closeSheet=()=>{sheet=null;$('#sheet').hidden=true;$('#sheet').innerHTML=''};
function add(q,urls){if(q.own){q.own=[...new Set([...q.own,...urls])];save()}else post({t:'add',id:q.id,urls})}
const tipBox=$('#tip');
function showTip(e){const t=e.target.closest&&e.target.closest('[data-tip]');if(!t){tipBox.hidden=true;return}tipBox.textContent=t.dataset.tip;tipBox.hidden=false;const r=t.getBoundingClientRect(),b=tipBox.getBoundingClientRect();tipBox.style.left=Math.max(8,Math.min(innerWidth-b.width-8,r.left+r.width/2-b.width/2))+'px';tipBox.style.top=(r.bottom+b.height+12>innerHeight?r.top-b.height-6:r.bottom+6)+'px'}
document.addEventListener('mouseover',showTip);document.addEventListener('focusin',showTip);
let toastT=0;function toast(t){const e=$('#toast');e.textContent=t;e.classList.add('on');clearTimeout(toastT);toastT=setTimeout(()=>e.classList.remove('on'),3500)}
function link(){const e=$('#link'),solo=S&&S.src=='solo';e.className=LINK.linked||solo?'':'ko';e.textContent=LINK.linked?'Soundpad relié':solo?'SoundKnob seul':'Soundpad fermé';
  e.dataset.tip=LINK.linked?'Les deux restent synchronisés.':solo?'SoundKnob joue les sons lui-même. Ça se change dans Réglages, Sons.':'SoundKnob joue les sons lui-même. Tout se resynchronise quand Soundpad s’ouvre.'}
function show(v){view=v;$('#sons').hidden=v!='sons';$('#regl').hidden=v!='regl';$$('[data-view]').forEach(b=>b.setAttribute('aria-selected',b.dataset.view==v));if(!S)return;if(v=='sons')sons();else{regl();preview()}}

/* ── capture d'une touche ── */
const PC={NumpadDecimal:'.',NumpadAdd:'+',NumpadEnter:'e',NumpadDivide:'/',NumpadMultiply:'*',NumpadSubtract:'-'};
const KN={Space:'Espace',Insert:'Inser',Delete:'Suppr',Home:'Début',End:'Fin',PageUp:'Page haut',PageDown:'Page bas',CapsLock:'Verr Maj',ScrollLock:'Arrêt défil',Backspace:'Retour',Enter:'Entrée',ArrowLeft:'←',ArrowRight:'→',ArrowUp:'↑',ArrowDown:'↓',ControlRight:'Ctrl droit',ControlLeft:'Ctrl gauche',ShiftLeft:'Maj gauche',ShiftRight:'Maj droite',AltLeft:'Alt gauche',AltRight:'Alt Gr'};
const label=e=>KN[e.code]||(e.key.length==1?e.key.toUpperCase():e.key=='Dead'?e.code.replace(/^Key/,''):e.key);
const askIn=()=>{pop.className='menu';pop.innerHTML=`<div class="it"><em>${capText}</em></div>`};
function capture(c){cap=c;picked=null;if(!c&&!pop.hidden)closePop();post({t:'capture',on:!!c});view=='sons'?sons():regl()}
addEventListener('keydown',e=>{
  if(!cap){if(e.key=='Enter'&&e.target.id=='tname')return $('[data-do=tsave]').click();
    if(e.key=='Escape'){if(naming)naming=false,regl();else if(wordShut()||$('#sheet .guide')&&(closeSheet(),1));else if(!pop.hidden)closePop();else if(sheet)closeSheet();else if(picked!=null)pickRow(null);else checkStop();return}
    if(picked==null||view!='sons'||sheet||step>=0||!pop.hidden||e.target.matches&&e.target.matches('input,select'))return;
    const rs=$$('#rows .snd'),l=picked;
    if(e.code=='ArrowUp'||e.code=='ArrowDown'){e.preventDefault();const r=rs[Math.max(0,Math.min(rs.length-1,rs.findIndex(r=>r.classList.contains('sel'))+(e.code=='ArrowUp'?-1:1)))];if(r){pickRow(p().all[r.dataset.l]);r.scrollIntoView({block:'nearest'})}return}
    if(e.code=='Delete'||e.code=='Backspace'){e.preventDefault();for(const k of keysOf(p(),l))put(p(),k,'');prune();save();return sons()}
    if(e.code=='Enter'){e.preventDefault();return post({t:'listen',id:p().id,label:l})}
    if(e.code=='Tab'||e.repeat||e.code=='NumLock'||/^(Control|Shift|Alt|Meta)/.test(e.code))return;
    cap={l}}
  e.preventDefault();e.stopImmediatePropagation();if(e.repeat)return;
  if(e.key=='Escape')return capture(null);
  if(cap.hold){const v=cap.hold=='vol';if(e.code==(v?S.mode=='hold'&&S.holdC:S.volC)){capture(null);return toast(v?'Cette touche sert déjà à changer de soundboard.':'Cette touche sert déjà au volume des sons.')}
    if(v){S.vol=label(e);S.volC=e.code}else{S.hold=label(e);S.holdC=e.code}save();return capture(null)}
  if(/^(Control|Shift|Alt|Meta)/.test(e.code)||e.code=='NumLock')return;
  const mods=(e.ctrlKey?'Ctrl+':'')+(e.altKey?'Alt+':'')+(e.shiftKey?'Maj+':''),m=/^Numpad(\d)$/.exec(e.code),pk=!mods&&(m?m[1]:PC[e.code]),id=pk||mods+e.code,c=cap;
  if(!pk&&!S.extra.some(x=>x.id==id))S.extra=[...S.extra,{id,l:mods+(m?'Pavé '+m[1]:label(e))}];
  if(!pk)S.block={...S.block}; /* hors du pavé, le jeu continue de recevoir la touche */
  capture(null);if(c.l)assign(id,c.l);else assignAct(id,c.act);
  if(!pk&&!mods&&/^(Key|Digit|Space|Tab)/.test(e.code))toast($('#toast').textContent+' Attention, elle sert peut-être déjà dans ton jeu.')},true);

/* ── actions ── */
document.addEventListener('click',e=>{
  const b=e.target.closest('button,summary');
  if(!pop.hidden&&!pop.contains(e.target)){const same=b&&b.dataset.k&&b.dataset.k==pop.dataset.k;closePop();if(same)return}
  const sr=e.target.closest('.snd');if(!b&&sr&&!cap)return pickRow(p().all[sr.dataset.l]);
  if(picked!=null&&!sr)pickRow(null);
  if(!b){if(cap)capture(null);return}
  const d=b.dataset,q=p();
  if(d.pg){pg=d.pg;naming=false;if(pg=='sons')post({t:'outs'});if(pg=='jeux'){gf='';gAll=false;post({t:'games'})}if(pg=='info'){clearTimeout(saveT);if(saveT){saveT=0;push()}post({t:'refresh'})}demo=pg=='touches'&&S.padMode!='never'?'pad':'sel';$('#form').scrollTop=0;if(cap)capture(null);else regl();return preview()}
  if(d.step)return spin(+d.step);
  if(d.view){if(cap)capture(null);show(d.view)}
  else if(d.side){const q=P[d.side];move(q,!q.off)}
  else if(d.out){const l=q.all[d.out],u=q.urls[l];if(q.own)q.own=q.own.filter(x=>x!=u);q.add=(q.add||[]).filter(x=>x!=u);save()}
  else if(d.cat){cur=+d.cat;find='';picked=null;if(cap)capture(null);else sons()}
  else if(d.listen)post({t:'listen',id:q.id,label:q.all[d.listen]});
  else if('cap'in d){if(/^p\d/.test(d.f||''))askIn();else closePop();capture(d.f?{act:d.f}:{l:q.all[d.i]})}
  else if('rekey'in d){const x={...pop.dataset};if(/^p\d/.test(x.f))askIn();else closePop();capture(x.f?{act:x.f}:{l:q.all[x.i]})}
  else if('hold'in d)capture(cap?null:{hold:d.hold});
  else if(d.k)keyMenu(b,d.k);
  else if('rmkey'in d){const k=pop.dataset.k;closePop();clearKey(k)}
  else if('menu'in d)boardMenu(b);
  else if(d.b){closePop();
    if(d.b=='img'){imgFor=q;return $('#file').click()}
    if(d.b=='noimg'){q.img='';q.as=1;q.z=100;q.x=q.y=50}
    if(d.b=='off')return move(q,!q.off);
    if(d.b=='game'){pg='jeux';gf='';post({t:'games'});return show('regl')}
    if(d.b=='mirror'||d.b=='delete'){clearTimeout(saveT);saveT=0;push();return post({t:d.b,id:q.id})}
    save();sons()}
  else if(d.pos)set(d.pos,d.v),regl();
  else if(d.acc)set('accent',d.acc);
  else if(d.do=='use'){if(saveT){clearTimeout(saveT);saveT=0;push()}post({t:'use',id:q.id})}
  else if(d.do=='new')openSheet(null);
  else if(d.do=='addto')openSheet(q.id);
  else if(d.do=='close')closeSheet();
  else if(d.do=='files'){const id=sheet.id,name=id==null?$('#sname').value:'';closeSheet();post(id==null?{t:'newfiles',name}:{t:'files',id})}
  else if(d.do=='ok'){const urls=[...sheet.pick],t=P.find(x=>x.id==sheet.id);if(t)add(t,urls);else post({t:'new',name:$('#sname').value,urls,mirror:!!($('#smirror')||{}).checked});closeSheet()}
  else if(d.do=='check')checkStart();
  else if(d.do=='ckno')checkEnd(false,'signalé');
  else if(d.do=='ckclose')checkStop();
  else if(d.do=='report')post({t:'report'});
  else if(d.do=='export'||d.do=='import'){if(saveT){clearTimeout(saveT);saveT=0;push()}post({t:d.do})}
  else if(d.do=='show')post({t:'show'});
  else if(d.do=='hello')go(0);
  else if(d.do=='word')wordBox();
  else if(d.th){naming=false;theme(+d.th)}
  else if(d.do=='tedit'){naming=false;cssOpen=true;pg='ecran';regl();$('#form details').scrollIntoView({block:'start'});toast('Change ce que tu veux ici, puis « Enregistrer comme thème ».')}
  else if(d.do=='tkeep'){naming=true;pg='themes';demo='sel';regl();$('#form').scrollTop=0;$('#tname').focus();$('#tname').select()}
  else if(d.do=='tsave'){const n=saveTheme($('#tname').value,look());naming=false;regl();toast(`Thème « ${n} » enregistré.`)}
  else if(d.do=='tno'){naming=false;regl()}
  else if(d.do=='tshare'){const t=allThemes().find(t=>t.own&&same(look(),t.l));t&&post({t:'theme',n:t.n,text:JSON.stringify({soundknob:'theme',n:t.n,l:t.l})})}
  else if(d.do=='tload')$('#tfile').click();
  else if(d.do=='tdel'){if(!d.sure){d.sure=1;b.textContent='Confirmer';return}const t=allThemes().find(t=>t.own&&same(look(),t.l));S.themes=S.themes.filter(x=>x.n!=t.n);save();regl()}
  else if(d.gforget)b.blur(),post({t:'forgetgame',k:d.gforget});
  else if(d.do=='pickgame')post({t:'pickgame'});
  else if(d.do=='pickpad'||d.do=='openpad'){if(saveT){clearTimeout(saveT);saveT=0;push()}post({t:d.do})}
  else if(d.do=='nopad'){S.padExe='';save();regl()}
  else if(d.do=='gall'){gAll=true;regl()}
  else if(d.do=='update'){b.disabled=true;post({t:'update'})}
  else if(d.do=='getupdate')post({t:'getupdate'});
  else if(d.do=='allon'){P.forEach(q=>{if(q.t)q.off=false});P.sort((a,b)=>a.off-b.off);cur=0;save();sons()}
  else if(d.do=='top')closeSheet(),post({t:'top'});
  else if(d.do=='guide'){const t=$('[data-css]');cssAt=t.value&&t.selectionStart?t.selectionStart:null;guide()}
  else if('ins'in d)insertCss(d.ins,'var'in d);
  else if(d.do=='alone'){S.src='solo';clearTimeout(saveT);saveT=0;push();real()?go(P.length<2?2:1):post({t:'newfiles',name:''})}
  else if(d.do=='wordok')wordShut();
  else if(d.do=='admin'){if(saveT){clearTimeout(saveT);saveT=0;push()}post({t:'admin'})}
  else if(d.do=='bg'){imgFor='bg';$('#file').click()}
  else if(d.do=='nobg'){S.bgi='';save();regl()}
  else if(d.do=='nocss'){S.css='';save();regl()}
  else if(d.do=='novol'){S.vol=S.volC='';save();regl()}
  else if(d.do=='skip')go(-1);
  else if(d.do=='back')go(step-(step==2&&P.length<2?2:1));
  else if(d.do=='next')go(step<3?step+(step==0&&P.length<2?2:1):-1);
  else if(d.do=='reset'){if(d.sure){clearTimeout(saveT);saveT=0;post({t:'reset'})}else{d.sure=1;b.textContent='Confirmer la réinitialisation'}}});
/* l'aperçu tourne comme le vrai : flèches ou molette */
let pt=0,ps_=0;const say2=m=>$('#screen iframe').contentWindow.postMessage(m,location.origin);
function spin(d){const k=knob(),n=k.length;if(!n)return;if(demo!='sel'){demo='sel';preview()}pt+=d;ps_=((Math.max(0,k.indexOf(p()))+pt)%n+n)%n;say2({t:'turn',sel:ps_,dir:d,turn:Math.max(0,k.indexOf(p()))+pt,acc:0,held:true})}
$('#screen').addEventListener('wheel',e=>{e.preventDefault();spin(Math.sign(e.deltaY||e.deltaX))},{passive:false});
document.addEventListener('contextmenu',e=>{const c=e.target.closest('[data-cat]'),r=e.target.closest('.snd');e.preventDefault();if(c){cur=+c.dataset.cat;sons();boardMenu($(`[data-cat="${cur}"]`))}else if(r)capture({l:p().all[r.dataset.l]})});
document.addEventListener('dblclick',e=>{const r=e.target.closest('.snd');if(r&&!e.target.closest('button'))post({t:'listen',id:p().id,label:p().all[r.dataset.l]})});
document.addEventListener('input',e=>{const t=e.target,d=t.dataset;
  if(t.id=='catfind'){catFind=t.value;return cats()}
  if(t.id=='sfind'){sheet.f=t.value;$('#sheet .pick').innerHTML=sheetRows();return}
  if(t.id=='hfind'){hf=t.value;$('#hello .pick').innerHTML=hRows();return}
  if('bname'in d){p().n=t.value.trim()||p().n;save();cats();return}
  if(t.id=='gfind'){gf=t.value;regl();const e=$('#gfind');e.focus();e.setSelectionRange(99,99);return}
  if(t.id=='find'){find=t.value;$('#rows').innerHTML=rows();return}
  if(t.type=='range'){t.nextElementSibling.textContent=RG[d.s][3](+t.value);return set(d.s,+t.value)}
  if('free'in d){S.accent=t.value;save()}
  if('css'in d){S.css=t.value;return save()}
  if(d.crop){p()[d.crop]=+t.value;save();cats();return}
  if('bcol'in d){p().c=t.value;p().cc=true;save();cats()}});
document.addEventListener('toggle',e=>{if(e.target.matches('#form details'))cssOpen=e.target.open},true);
document.addEventListener('change',e=>{const t=e.target,d=t.dataset,k=pop.dataset.k;
  if('startup'in d){LINK.startup=t.checked;return post({t:'startup',on:t.checked})}
  if(d.u){t.checked?sheet.pick.add(d.u):sheet.pick.delete(d.u);return count()}
  if(d.h){const q=P.find(x=>x.id==d.h);q.off=!t.checked;save();const n=knob().length;$('#hn').textContent=n+' sur '+P.length;$('#hello [data-do=next]').disabled=!n;return}
  if('gk'in d){const x=d.gk.toLowerCase();for(const o of P)o.g=(o.g||[]).filter(y=>y.toLowerCase()!=x);const q=P.find(q=>q.id==t.value);if(t.value&&q)q.g=[...q.g,d.gk];save();return regl()}
  if(d.s&&t.type!='range'){set(d.s,t.type=='checkbox'?t.checked:t.value);if(step>=0){live={};hello()}}
  else if('mic'in d)set('out',t.checked?'both':'speakers');
  else if('pc'in d)set('accent',t.checked?'profil':'#dc2638');
  else if('free'in d)regl();
  else if('block'in d){S.block={...S.block};if(t.checked)S.block[k]=true;else delete S.block[k];save()}
  else if(t.id=='tfile'&&t.files[0]){loadTheme(t.files[0]);t.value=''}
  else if(t.id=='file'&&t.files[0]){setImage(t.files[0],imgFor);t.value=''}});
/* une image choisie ou déposée, pour une soundboard ou pour le fond ; les GIF légers gardent leur animation */
let imgFor=null;
async function setImage(f,to){
  const done=(url,as)=>{if(to=='bg'){S.bgi=url;save();return view=='regl'&&regl()}
    const q=P.find(x=>x.id==to.id);if(!q)return;Object.assign(q,{img:url,as:as||1,x:50,y:50,z:100});save();sons();toast(`Image de « ${q.n} » changée. Recadre-la dans le menu ⋯.`)};
  const u=URL.createObjectURL(f),g=new Image();
  try{g.src=u;await g.decode();const as=g.width/g.height;
    if(f.type=='image/gif'){if(f.size<=3e6){const d=new FileReader();d.onload=()=>done(d.result,as);return d.readAsDataURL(f)}toast('Ce GIF dépasse 3 Mo : il restera fixe.')}
    const s=Math.min(1,(to=='bg'?1280:640)/Math.max(g.width,g.height)),c=document.createElement('canvas');c.width=Math.max(1,g.width*s);c.height=Math.max(1,g.height*s);c.getContext('2d').drawImage(g,0,0,c.width,c.height);done(c.toDataURL('image/webp',.88),as)}
  catch{toast('Cette image ne s’ouvre pas. Essaie un PNG, un JPG ou un GIF.')}
  finally{setTimeout(()=>URL.revokeObjectURL(u),1000)}}
/* glisser une soundboard, ou un son vers une autre soundboard (Ctrl : le copier) */
let drag=null,dragCat=null;
const clean=()=>$$('.drop,.above').forEach(x=>x.classList.remove('drop','above'));
document.addEventListener('dragstart',e=>{const c=e.target.closest&&e.target.closest('.cat');if(c){dragCat=P[c.dataset.row];e.dataTransfer.setData('text/plain',dragCat.n);e.dataTransfer.effectAllowed='move';return}
  const r=e.target.closest&&e.target.closest('.snd');if(!r)return;drag=p().all[r.dataset.l];e.dataTransfer.setData('text/plain',drag);e.dataTransfer.effectAllowed='copyMove'});
/* fichiers venus de Windows : sons vers une soundboard, image sur une soundboard ou en fond */
const outside=e=>!drag&&!dragCat&&[...e.dataTransfer.types].includes('Files');
const dropBoard=e=>{const c=e.target.closest('.cat');return c?P[c.dataset.row]:e.target.closest('#cats')?null:real()?p():null};
document.addEventListener('dragover',e=>{const c=e.target.closest;if(!c)return;clean();
  if(outside(e)){e.preventDefault();const shut=!$('#sheet').hidden;e.dataTransfer.dropEffect=shut?'none':'copy';if(!shut&&view=='sons'){const r=e.target.closest('.cat')||e.target.closest('#cats .new')||e.target.closest('#cats')&&$('#cats .new')||$('#list');r&&r.classList.add('drop')}return}
  if(dragCat){const r=e.target.closest('.cat'),z=e.target.closest('[data-zone]');if(z){e.preventDefault();r&&P[r.dataset.row]!=dragCat?r.classList.add('above'):0}return}
  const k=drag&&e.target.closest('.cat');if(k&&P[k.dataset.row]!=p()){e.preventDefault();const q=P[k.dataset.row];e.dataTransfer.dropEffect=e.ctrlKey||q.own&&!p().own?'copy':'move';k.classList.add('drop')}});
document.addEventListener('dragleave',e=>{if(!e.relatedTarget)clean()});
document.addEventListener('drop',e=>{e.preventDefault();clean();
  if(outside(e)){const fs=[...e.dataTransfer.files],pic=fs.find(f=>f.type.startsWith('image/')),to=view=='sons'?dropBoard(e):null;if(!fs.length||step>0||!$('#sheet').hidden)return;
    const th=fs.find(f=>/\.soundtheme$/i.test(f.name));if(th)return loadTheme(th);
    if(pic){if(view=='regl')return setImage(pic,'bg');return to?setImage(pic,to):toast('Dépose l’image sur une soundboard.')}
    if(view=='regl'&&pg=='jeux'||fs.every(f=>/\.(exe|lnk)$/i.test(f.name))){if(saveT){clearTimeout(saveT);saveT=0;push()}if(pg!='jeux'||view!='regl'){pg='jeux';show('regl')}return host&&host.postMessageWithAdditionalObjects({t:'drop',game:1},fs)}
    if(view!='sons')return toast('Dépose tes sons dans l’onglet Sons.');
    if(saveT){clearTimeout(saveT);saveT=0;push()}
    if(step==0){S.src='solo';push()}
    return host&&host.postMessageWithAdditionalObjects({t:'drop',id:to?to.id:-1},fs)}
  if(dragCat){const r=e.target.closest('.cat'),z=e.target.closest('[data-zone]'),b=r&&P[r.dataset.row];if(z&&b!=dragCat)move(dragCat,z.dataset.zone=='off',b);dragCat=null;return}
  const c=drag&&e.target.closest('.cat');
  if(c&&P[c.dataset.row]!=p())moveSnd(drag,P[c.dataset.row],e.ctrlKey);drag=null});
function moveSnd(l,to,copy){
  if(saveT){clearTimeout(saveT);saveT=0;push()}post({t:'move',from:p().id,to:to.id,label:l,copy:!!copy})}
document.addEventListener('dragend',()=>{drag=dragCat=null;clean()});

/* ── messages ── */
addEventListener('message',e=>{if(e.source==$('#screen iframe').contentWindow&&e.data&&e.data.t=='ready')preview()});
const IN={
  state(m){LINK={linked:m.linked,screens:m.screens,knob:m.knob,startup:m.startup,msi:m.msi,version:m.version,plays:m.plays,best:m.best,hasTop:m.hasTop,admin:m.admin,word:m.word};HOT=m.hot||{};LIB=m.lib||[];TRIAL=m.trial;
    if(saveT){clearTimeout(saveT);saveT=0;push();return post({t:'refresh'})}
    const first=!S,id=P[cur]&&P[cur].id,had=new Set(P.map(q=>q.id));S=m.S;P=m.P;link();active=m.act<0?0:m.act;actId=(P[active]||{}).off?-1:(P[active]||{id:-1}).id;
    if(!first&&step<0&&m.done){const nw=P.filter(q=>q.id>=0&&!q.own&&q.off&&!had.has(q.id));if(nw.length&&!had.has(-1))toast(nw.length>1?`${nw.length} nouvelles catégories. Clique sur + pour les mettre sur le knob.`:`Nouvelle catégorie « ${nw[0].n} ». Clique sur + pour la mettre sur le knob.`)}const i=P.findIndex(q=>q.id==id);cur=i<0?active:i;
    if(first&&!m.done){step=0;wordBox()}
    if(cap)return;const typing=!pop.hidden;if(!typing)show(view);if(!(step==1&&document.activeElement&&document.activeElement.id=='hfind'))hello();preview()},
  say(m){toast(m.text);if(ck_&&ck_.i==4)checkEnd(false,m.text)},
  games(m){GAMES=m.list;if(pg!='jeux'||view!='regl')return;if(m.fresh){gf='';regl();const e=$(`[data-gk="${CSS.escape(m.fresh)}"]`);if(e){e.scrollIntoView({block:'center'});e.focus()}}else if(!(document.activeElement&&document.activeElement.matches('[data-gk]')))regl()},
  update(m){UPD=m.newer?{v:m.found}:null;toast(m.newer?`La version ${m.found} est disponible.`:m.found?'Tu as la dernière version.':'Impossible de vérifier. Regarde ta connexion.');if(pg=='info')regl()},
  open(m){const i=P.findIndex(q=>q.id==m.id);if(i<0)return;cur=i;show('sons');if(step==0)return go(P.length<2?2:1);if(m.fresh&&step<0){boardMenu($('#list [data-menu]'));const e=$('#pop [data-bname]');e&&e.select()}},
  myvol(m){S.myVol=m.v;if(view=='regl'&&pg=='sons')regl()},
  outs(m){OUTS=m.list;const e=$('[data-s=cable]');if(e&&document.activeElement!=e)e.outerHTML=cables()},
  check(m){if(ck_)CK[m.k](m)},
  live(m){
    if(ck_&&CK[m.k])CK[m.k](m);
    if(m.k=='ok'){const i=P.findIndex(q=>q.id==m.id);if(i>=0){active=i;actId=m.id;live.ok=true;if(step<0&&view=='sons'&&!cap&&pop.hidden){cur=i;sons()}}}
    if(m.k=='act'&&m.id!=actId){actId=m.id;if(view=='sons'&&!cap&&pop.hidden&&step<0)sons()}
    if(m.k=='play'){live.play=m.label;if(step<0&&view=='sons')$$('.snd').forEach(r=>{if(p().all[r.dataset.l]==m.label){r.classList.add('hit');setTimeout(()=>r.classList.remove('hit'),350)}})}
    if(step>=0&&m.k!='turn')hello()}};
if(host)host.addEventListener('message',e=>IN[e.data.t]&&IN[e.data.t](e.data));
show('sons');post({t:'ready'});
