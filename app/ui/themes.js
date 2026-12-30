/* Thèmes prêts à l'emploi. Un thème ne change que l'apparence : jamais le format, la position ni les touches.
   a : couleur, r : arrondi, ring : contour, font : police, css : le reste, modifiable ensuite dans « CSS personnalisé ». */
'use strict';
const paint=(bg,name,small,more='')=>`.pane, .touches .pin { background: ${bg}; }
.nn b, .ni span, .touches .pin { color: ${name}; }
.nn small, .ni small, .touches .tn { color: ${small}; }
.ni.on small { color: ${name}; }${more?'\n'+more:''}`;
/* bord et ombre : remplace le contour d'origine */
const edge=s=>`.pane, .touches .pin { box-shadow: ${s}; }`;
/* cadre de l'image choisie */
const frame=c=>`.ni.on .im { outline-color: ${c}; }`;
/* fond clair : barre, graduations et touches en sombre */
const light=c=>`.gauge { background: ${c}40; }
.gauge i { background: ${c}; }
.ticks path { stroke: ${c}80; }
.touches kbd { background: ${c}1a; box-shadow: inset 0 0 0 1px ${c}80; }
.touches .vb { background: ${c}30; }
.touches .vb i { background: ${c}; }`;
/* deux aplats : l'image sur celui du haut, le nom sur celui du bas ; celui du bas seul pour les formats fins */
const split=(top,bottom,name,small,more='',over=()=>'')=>paint(bottom,name,small,`.pane { background: ${over(56)}${top} top / 100% 56% no-repeat, ${bottom}; }
.caro .pane { background: ${over(68)}${top} top / 100% 68% no-repeat, ${bottom}; }
.list .pane, .mini .pane { background: ${bottom}; }${more?'\n'+more:''}`);
/* même bande en haut et en bas */
const bands=(img,h,bg,name,small,more='',w='100%')=>paint(bg,name,small,`.pane, .touches .pin { background: ${img} top / ${w} ${h}px repeat-x, ${img} bottom / ${w} ${h}px repeat-x, ${bg}; }
.touches .pin { padding-block: ${h+14}px; }
.mini .pane { background: ${bg}; }${more?'\n'+more:''}`);
const flat=c=>`linear-gradient(${c}, ${c})`;
const caps='.nn b, .touches .tt { text-transform: uppercase; }';
const THEMES=[
{n:'D’origine',a:'#dc2638'},
// ── sobres
{n:'Clair',a:'#c8283a',css:paint('#f7f7f7','#1a1a1a','#5a5a5a',edge('0 3px 12px #0006, inset 0 0 0 1px #0003')+'\n'+light('#1a1a1a')+'\n'+frame('#c8283a'))},
{n:'Encre',a:'#ffffff',r:0,css:paint('#0b0b0c','#ffffff','#b0b0b4',edge('none'))},
{n:'Minuit',a:'#7ea6ff',r:30,css:paint('#141c30','#eef3ff','#a9b8dc',edge('0 3px 12px #0007'))},
{n:'Ardoise',a:'#f0b429',r:20,css:paint('#36424b','#ffffff','#c5d0d8',edge('0 3px 12px #0006'))},
{n:'Aplat',a:'#dc2638',r:20,css:paint('var(--a)','var(--oa)','var(--oa)',edge('0 3px 12px #0006')+`
${frame('var(--oa)')}
.gauge i, .touches .vb i { background: var(--oa); }
.list .hl { background: #0003; box-shadow: inset 0 2px var(--oa), inset 0 -2px var(--oa); }
.ticks path { stroke: var(--oa); }
.touches kbd { box-shadow: inset 0 0 0 1px var(--oa); }
.touches .tb .on { box-shadow: 0 0 0 2px var(--oa); }`)},
{n:'Verre',a:'#ffffff',r:70,css:paint('#0f1013a6','#ffffff','#ffffffe0',edge('inset 0 0 0 1px #ffffff80')+'\n.nn b, .nn small, .ni span, .touches .pin { text-shadow: 0 1px 3px #000; }')},
{n:'Sans fond',a:'#ffffff',css:`.pane { background: none; box-shadow: none; }
.nn b, .nn small, .ni span, .ni small { color: #fff; text-shadow: 0 0 5px #000, 0 0 3px #000, 0 2px 4px #000; }`},
// ── papier et imprimé
{n:'Papier',a:'#a8432f',r:0,font:'Georgia',css:paint('#f4f0e6','#26221c','#5f584c',edge('0 3px 12px #0005')+'\n'+light('#26221c')+'\n'+frame('#a8432f'))},
{n:'Journal',a:'#1a1a1a',r:0,font:'Times New Roman',css:paint('#e9e5da','#151515','#48443b',edge('0 3px 12px #0005, inset 0 5px #e9e5da, inset 0 -5px #e9e5da, inset 0 8px #151515, inset 0 -8px #151515, inset 0 10px #e9e5da, inset 0 -10px #e9e5da, inset 0 11px #151515, inset 0 -11px #151515')+'\n.mini .pane { box-shadow: 0 3px 12px #0005, inset 0 2px #151515, inset 0 -2px #151515; }'+'\n'+light('#151515')+'\n'+frame('#151515'))},
{n:'Cahier',a:'#2446a8',r:20,font:'Segoe Print',css:paint('repeating-linear-gradient(#0000 0 23px, #d3e0f1 23px 24px), #fdfdfa','#1c2c5b','#3f5080',edge('0 3px 12px #0005')+'\n'+light('#1c2c5b')+'\n.mini .pane { background: #fdfdfa; }\n'+frame('#2446a8'))},
{n:'Carton',a:'#2b1a0d',r:8,font:'Impact',css:paint('#c79c6b','#2b1a0d','#432b17',edge('0 3px 12px #0006, inset 0 0 0 5px #c79c6b, inset 0 0 0 7px #2b1a0d')+'\n.mini .pane { box-shadow: 0 3px 12px #0006, inset 0 0 0 2px #2b1a0d; }'+'\n'+light('#2b1a0d')+'\n'+frame('#2b1a0d')+'\n.nn b { font-weight: 400; }')},
{n:'Affiche',a:'#d02a1e',r:0,font:'Bahnschrift',css:split(flat('#c9271b'),'#efe6d2','#1b1714','#5a4a3c',edge('0 3px 12px #0006')+'\n'+light('#1b1714')+'\n'+frame('#efe6d2')+'\n'+caps)},
{n:'Bande dessinée',a:'#e6262c',r:0,font:'Comic Sans MS',css:split('linear-gradient(#ffe352 calc(100% - 4px), #141414 0)','#ffffff','#141414','#3c3c3c',edge('inset 0 0 0 5px #141414')+'\n'+light('#141414')+'\n'+frame('#141414'))},
{n:'Ticket',a:'#8e1f16',r:0,font:'Bahnschrift',css:paint('#f1b8a4','#3a1210','#5e2620',edge('inset 0 0 0 7px #f1b8a4, inset 0 0 0 8px #8e1f16')+`
.pane { -webkit-mask: radial-gradient(circle at 0 50%, #0000 13px, #000 13.5px) left / 51% 100% no-repeat, radial-gradient(circle at 100% 50%, #0000 13px, #000 13.5px) right / 51% 100% no-repeat; }
.mini .pane { -webkit-mask: none; box-shadow: inset 0 0 0 2px #8e1f16; }
${light('#3a1210')}
${frame('#8e1f16')}
${caps}`)},
// ── panneaux
{n:'Métro',a:'#ffffff',r:24,font:'Bahnschrift',css:paint('#0b3d91','#ffffff','#d3e0f7',edge('0 3px 12px #0006, inset 0 0 0 5px #0b3d91, inset 0 0 0 8px #ffffff')+'\n.mini .pane { box-shadow: 0 3px 12px #0006, inset 0 0 0 3px #ffffff; }')},
{n:'Panneau',a:'#1a1a1a',r:60,font:'Bahnschrift',css:paint('#f7c600','#151515','#3a3000',edge('0 3px 12px #0006, inset 0 0 0 5px #f7c600, inset 0 0 0 9px #151515')+'\n.mini .pane { box-shadow: 0 3px 12px #0006, inset 0 0 0 3px #151515; }'+'\n'+light('#151515')+'\n'+frame('#151515')+'\n'+caps)},
{n:'Autoroute',a:'#ffffff',r:30,font:'Bahnschrift',css:paint('#005f3f','#ffffff','#dff2ea',edge('0 3px 12px #0006, inset 0 0 0 4px #ffffff'))},
{n:'Chantier',a:'#f7c600',r:0,font:'Bahnschrift',css:bands('repeating-linear-gradient(135deg, #f7c600 0 14px, #161616 14px 28px)',10,'#1c1c1c','#ffffff','#c9c9c9',edge('0 3px 12px #0007')+'\n'+caps)},
{n:'Damier',a:'#d8121f',r:0,font:'Bahnschrift',css:bands('repeating-conic-gradient(#111 0 25%, #fff 0 50%)',10,'#f4f4f4','#111111','#4a4a4a',edge('0 3px 12px #0006')+'\n'+light('#111111')+'\n'+frame('#d8121f')+'\n'+caps,'10px')},
{n:'Cyber',a:'#0d0d10',r:0,font:'Bahnschrift',css:paint('#f7e018','#0d0d10','#3d3800',edge('none')+`
.pane { clip-path: polygon(0 0, 100% 0, 100% calc(100% - 20px), calc(100% - 20px) 100%, 20px 100%, 0 calc(100% - 20px)); }
.mini .pane { clip-path: polygon(0 0, 100% 0, 100% calc(100% - 10px), calc(100% - 10px) 100%, 10px 100%, 0 calc(100% - 10px)); }
${light('#0d0d10')}
${frame('#0d0d10')}
${caps}`)},
// ── matières
{n:'Forêt',a:'#d5dc86',r:20,font:'Georgia',css:paint('#1f3a2a','#f3eeda','#c0ccae',edge('0 3px 12px #0007'))},
{n:'Café',a:'#d9a05b',r:20,font:'Georgia',css:paint('#33241b','#f7e9d7','#cdb298',edge('0 3px 12px #0007'))},
{n:'Denim',a:'#e0a458',r:20,css:paint('#2f4a6d','#ffffff','#c7d5e8',edge('0 3px 12px #0007')+'\n.pane, .touches .pin { outline: 2px dashed #e0a458; outline-offset: -8px; }\n.mini .pane { outline-width: 1px; outline-offset: -4px; }')},
{n:'Cuir',a:'#e8c79a',r:40,font:'Georgia',css:paint('#5a3221','#fbeedd','#e2c4a6',edge('0 3px 12px #0007, inset 0 0 0 5px #4a2718')+'\n.pane, .touches .pin { outline: 2px dashed #e8c79a; outline-offset: -11px; }\n.mini .pane { outline-width: 1px; outline-offset: -5px; }')},
{n:'Laiton',a:'#c99a45',r:8,font:'Georgia',css:paint('#15130f','#f1d79a','#c4ad78',edge('0 3px 12px #0007, inset 0 0 0 5px #15130f, inset 0 0 0 6px #c99a45, inset 0 0 0 9px #15130f, inset 0 0 0 11px #c99a45')+'\n.mini .pane { box-shadow: 0 3px 12px #0007, inset 0 0 0 2px #c99a45; }')},
{n:'Tapis de jeu',a:'#f0d48a',r:80,font:'Georgia',css:paint('#165c3a','#ffffff','#cfe6d8',edge('0 3px 12px #0007, inset 0 0 0 7px #165c3a, inset 0 0 0 9px #f0d48a')+'\n.mini .pane { box-shadow: 0 3px 12px #0007, inset 0 0 0 2px #f0d48a; }')},
{n:'Tableau noir',a:'#ffe27a',r:0,font:'Segoe Script',css:paint('#24463a','#f4f4ec','#cfdcd2',edge('0 0 0 8px #8a5a33, 0 0 0 9px #5c3a1e, 0 5px 14px 6px #0006'))},
{n:'Plan d’architecte',a:'#ffffff',r:0,font:'Consolas',css:paint('linear-gradient(#ffffff1c 1px, #0000 1px) 0 0 / 100% 20px, linear-gradient(90deg, #ffffff1c 1px, #0000 1px) 50% 0 / 20px 100%, #1f4e8c','#ffffff','#d5e3f5',edge('inset 0 0 0 2px #ffffff'))},
// ── couleurs
{n:'Glace',a:'#1f7fb0',r:60,css:paint('#dff0f8','#0f3a52','#335f77',edge('0 3px 12px #0005')+'\n'+light('#0f3a52')+'\n'+frame('#1f7fb0'))},
{n:'Bonbon',a:'#b81f6b',r:100,css:split('repeating-linear-gradient(90deg, #f590bd 0 20px, #ffffff 20px 40px)','#ffe3ef','#7a1249','#8f3465',edge('0 3px 12px #0005')+'\n'+light('#7a1249')+'\n'+frame('#7a1249'))},
{n:'Océan',a:'#ffd9a0',r:40,css:split(flat('#17637d'),'#0a2f40','#ffffff','#b9dbe6',edge('0 3px 12px #0007'),p=>`radial-gradient(circle at 50% 0, #17637d 14px, #0000 14.5px) 50% calc(${p}% + ${Math.round(.16*p)}px) / 34px 16px repeat-x, `)},
{n:'Coucher de soleil',a:'#ffe2a6',r:20,css:split('linear-gradient(#f3b049 0 34%, #ea7f3c 34% 67%, #cf4f38 67%)','#3a1c2a','#fff1e0','#e6c3b8',edge('0 3px 12px #0007'))},
{n:'Arc-en-ciel',a:'#ffffff',r:20,css:bands('linear-gradient(#e03c31 0 2px, #f28c28 2px 4px, #f6d32d 4px 6px, #3a9d4a 6px 8px, #2f74c0 8px)',10,'#171717','#ffffff','#c6c6c6',edge('0 3px 12px #0007'))},
// ── rétro
{n:'Terminal',a:'#7fdc7f',r:0,font:'Consolas',css:paint('#0c0c0c','#7fdc7f','#5fb35f',edge('inset 0 0 0 1px #7fdc7f')+'\n.nn b::before { content: "[ "; }\n.nn b::after { content: " ]"; }')},
{n:'Console portable',a:'#0f380f',r:0,font:'Consolas',css:paint('#9bbc0f','#0f380f','#1d4a1d',edge('0 0 0 8px #3b3f3a, 0 4px 14px 6px #0006')+'\n'+light('#0f380f')+'\n'+frame('#0f380f')+'\n.ni .im { filter: grayscale(1) sepia(1) hue-rotate(40deg) saturate(2.4) contrast(1.2); }')},
{n:'Arcade',a:'#ffe600',r:14,font:'Consolas',css:paint('#000000','#ffe600','#ffffff',edge('inset 0 0 0 3px #3a3aff, inset 0 0 0 7px #000, inset 0 0 0 9px #3a3aff')+'\n.mini .pane { box-shadow: inset 0 0 0 3px #3a3aff; }'+'\n'+caps)},
// ── fêtes
{n:'Noël',a:'#ffffff',r:20,css:bands('repeating-linear-gradient(135deg, #c8202c 0 12px, #ffffff 12px 24px)',9,'#14532d','#ffffff','#d5eadb',edge('0 3px 12px #0007'))},
{n:'Nouvel An',a:'#ffd35c',r:20,css:bands('repeating-linear-gradient(90deg, #e0362c 0 18px, #f4c430 18px 36px, #2f7fd0 36px 54px, #f2f2f2 54px 72px)',9,'#19191c','#ffffff','#cfcfd2',edge('0 3px 12px #0007'))},
{n:'Halloween',a:'#1a1208',r:20,css:paint('#ee7a17','#1a1208','#3b2308',edge('0 3px 12px #0007')+'\n'+light('#1a1208')+'\n'+frame('#1a1208'))},
// ── autres styles
{n:'Note parfaite',a:'#e8467f',style:'rythme'},
{n:'Vinyle',a:'#ffb52e',style:'rythme',r:100,css:`.trk, .cap, .ccap { background: #16120e; }
.cap b, .ccap b { color: #ffe0a6; }`},
{n:'Grand Prix',a:'#ffd400',style:'oblique',r:50},
{n:'Voiture de sport',a:'#c4121e',style:'oblique',r:70,css:`.plate { box-shadow: inset 0 6px #fff, inset 0 -6px #fff; }`},
{n:'Boîte à rythmes',a:'#ff7a1a',style:'machine',r:50},
{n:'Synthé noir',a:'#25e0c8',style:'machine',r:20,css:`.case, .touches .pin { background: #232427; box-shadow: inset 0 1px #ffffff40, 0 0 0 1px #000; }`},
{n:'Autocollants',a:'#ffd23f',style:'gommettes',r:50},
{n:'Bulles',a:'#6cc7ff',style:'gommettes',r:100}
];
