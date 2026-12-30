/* Thèmes prêts à l'emploi. Un thème ne change que l'apparence : jamais le format, la position ni les touches.
   a : couleur, r : arrondi, ring : contour, font : police, css : le reste, modifiable ensuite dans « CSS personnalisé ». */
'use strict';
const paint=(bg,name,small,more='')=>`.pane, .touches .pin { background: ${bg}; }
.nn b, .ni span, .touches .pin { color: ${name}; }
.nn small, .ni small, .touches .tn { color: ${small}; }${more?'\n'+more:''}`;
/* bord et ombre : remplace le contour d'origine */
const edge=s=>`.pane, .touches .pin { box-shadow: ${s}; }`;
const THEMES=[
{n:'D’origine',a:'#dc2638'},
// ── sobres
{n:'Minuit',a:'#4a7dff',css:paint('linear-gradient(160deg, #17233f, #0b1020)','#eef3ff','#9fb0d8')},
{n:'Encre',a:'#e8e8e8',r:20,ring:0,css:paint('#0b0b0c','#ffffff','#9a9a9e')},
{n:'Verre',a:'#ffffff',r:70,ring:1,css:paint('#ffffff2e','#ffffff','#ffffffd9','.nn b, .nn small, .ni span, .touches .pin { text-shadow: 0 1px 4px #000c; }')},
{n:'Sans fond',a:'#ffffff',ring:0,css:`.pane { background: none; box-shadow: none; }
.nn b, .nn small, .ni span, .ni small { color: #fff; text-shadow: 0 0 5px #000, 0 0 3px #000, 0 2px 4px #000; }`},
{n:'Papier',a:'#a8432f',r:12,ring:0,font:'Georgia',css:paint('#f6f1e6','#26221c','#6d6558','.gauge { background: #0002; }\n.ticks path { stroke: #0005; }\n.touches kbd { background: #0001; }')},
{n:'Glace',a:'#1f8fc4',r:60,css:paint('linear-gradient(170deg, #f4fbff, #c9e8f7)','#0f3a52','#3e6c84','.gauge { background: #0002; }\n.ticks path { stroke: #0f3a5266; }\n.touches kbd { background: #0f3a521f; }')},
{n:'Forêt',a:'#8fc46b',r:40,font:'Georgia',css:paint('linear-gradient(160deg, #22402c, #101f16)','#f3eeda','#b9c7a4')},
{n:'Café',a:'#d9a05b',r:30,font:'Georgia',css:paint('linear-gradient(170deg, #3d2a20, #1f140f)','#f7e9d7','#c7a98b')},
// ── lumineux
{n:'Néon rose',a:'#ff3fa4',css:paint('#0a0710f2','#ffffff','#ff9fd2',edge('0 0 26px #ff3fa4b0, inset 0 0 18px #ff3fa44d, inset 0 0 0 2px #ff3fa4')+'\n.nn b, .ni span { text-shadow: 0 0 10px #ff3fa4; }')},
{n:'Néon bleu',a:'#22d3ff',css:paint('#050b12f2','#ffffff','#9be9ff',edge('0 0 26px #22d3ffb0, inset 0 0 18px #22d3ff4d, inset 0 0 0 2px #22d3ff')+'\n.nn b, .ni span { text-shadow: 0 0 10px #22d3ff; }')},
{n:'Cyber',a:'#f7e018',r:0,font:'Bahnschrift',css:paint('repeating-linear-gradient(135deg, #ffffff08 0 2px, #0000 2px 9px), #0d0d10','#f7e018','#25e0e6',edge('inset 0 0 0 2px #f7e018, inset 8px 0 0 #f7e018')+'\n.pane { clip-path: polygon(0 0, 100% 0, 100% calc(100% - 26px), calc(100% - 26px) 100%, 0 100%); }\n.nn b { text-transform: uppercase; }')},
{n:'Vaporwave',a:'#ff71ce',r:10,css:paint('linear-gradient(#0000 60%, #ff71ce66), repeating-linear-gradient(90deg, #01cdfe30 0 1px, #0000 1px 34px), repeating-linear-gradient(#01cdfe30 0 1px, #0000 1px 34px), linear-gradient(#2b1055, #5a2a8f)','#8ff7ff','#ffc2ec','.nn b { font-style: italic; text-shadow: 3px 3px 0 #ff2fa8; }')},
{n:'Coucher de soleil',a:'#ffb347',r:60,ring:0,css:paint('linear-gradient(170deg, #3b1c5a, #b8336a 58%, #f07c3e)','#ffffff','#ffe3cf','.nn b, .nn small, .ni span { text-shadow: 0 1px 4px #3b1c5acc; }')},
{n:'Bonbon',a:'#e0368c',r:100,ring:4,css:paint('repeating-linear-gradient(45deg, #ffd9ec 0 16px, #ffe9f4 16px 32px)','#8a1853','#a33e74','.gauge { background: #0002; }\n.ticks path { stroke: #8a185366; }\n.touches kbd { background: #8a18531f; }')},
{n:'Or',a:'#e2b64a',r:16,ring:0,font:'Georgia',css:paint('radial-gradient(120% 140% at 50% 0, #2a2418, #0c0a07)','#f6dd9a','#bda46a',edge('0 12px 30px #0008, inset 0 0 0 1px #7a5f22, inset 0 0 0 5px #0c0a07, inset 0 0 0 7px #e2b64a'))},
// ── rétro
{n:'Terminal',a:'#33ff77',r:0,ring:1,font:'Consolas',css:paint('repeating-linear-gradient(#33ff7714 0 1px, #0000 1px 4px), #020a05f5','#33ff77','#22b455','.nn b::before { content: "> "; }\n.nn b, .ni span { text-shadow: 0 0 8px #33ff7799; }\n.ni .im { filter: grayscale(1) sepia(1) hue-rotate(75deg) saturate(3); }')},
{n:'Console portable',a:'#306230',r:0,ring:0,font:'Consolas',css:paint('repeating-linear-gradient(#0f380f12 0 2px, #0000 2px 4px), repeating-linear-gradient(90deg, #0f380f12 0 2px, #0000 2px 4px), #9bbc0f','#0f380f','#306230',edge('0 0 0 8px #3b3f3a, 0 12px 26px #0008')+'\n.ni .im { filter: grayscale(1) sepia(1) hue-rotate(40deg) saturate(2.4) contrast(1.2); }\n.gauge { background: #0f380f33; }\n.ticks path { stroke: #0f380f88; }\n.touches kbd { background: #0f380f26; }')},
{n:'Arcade',a:'#ffe600',r:14,ring:0,font:'Consolas',css:paint('radial-gradient(circle, #ffb8ae 0 2px, #0000 2.5px) 0 12px / 24px 24px, linear-gradient(#000, #000)','#ffe600','#ffffff',edge('inset 0 0 0 3px #2121ff, inset 0 0 0 7px #000, inset 0 0 0 9px #2121ff')+'\n.nn b, .nn small { background: #000; padding: 0 6px; }\n.touches .pin { background: #000; }')},
{n:'Tableau noir',a:'#ffe27a',r:8,ring:0,font:'Segoe Script',css:paint('radial-gradient(90% 60% at 30% 40%, #ffffff12, #0000), #24463a','#f4f4ec','#cfdcd2',edge('0 0 0 8px #8a5a33, 0 0 0 9px #5c3a1e, 0 14px 26px #0008'))},
{n:'Bande dessinée',a:'#e6262c',r:0,ring:0,font:'Comic Sans MS',css:paint('radial-gradient(circle, #ffb80088 0 3px, #0000 3.5px) 0 0 / 12px 12px, #ffe352','#141414','#141414',edge('inset 0 0 0 5px #141414, 9px 9px 0 #141414')+'\n.nn b { font-size: 27px; -webkit-text-stroke: 5px #fff; paint-order: stroke fill; }\n.ni .im { outline: 4px solid #141414; }\n.gauge { background: #0003; }\n.ticks path { stroke: #0007; }\n.touches kbd { background: #fff; }')},
{n:'Carbone',a:'#ff3b30',r:24,font:'Bahnschrift',css:paint('repeating-linear-gradient(45deg, #ffffff0a 0 4px, #0000 4px 8px), repeating-linear-gradient(-45deg, #0007 0 4px, #0000 4px 8px), #1d1e21','#ffffff','#a9adb5')},
// ── animés
{n:'Océan',a:'#5fe3d6',r:60,css:`@keyframes houle { to { background-position: 160px 100%, -120px 100%, 0 0; } }
`+paint('radial-gradient(60px 26px at 50% 100%, #ffffff2e 98%, #0000) 0 100% / 160px 60px repeat-x, radial-gradient(50px 34px at 50% 100%, #5fe3d633 98%, #0000) 0 100% / 120px 70px repeat-x, linear-gradient(#0e4a6b, #06253d)','#ffffff','#b5e6ee','.pane { animation: houle 9s linear infinite; }')},
{n:'Lave',a:'#ff6a1f',r:35,ring:0,css:`@keyframes braise { 50% { box-shadow: 0 0 40px #ff4a10, inset 0 -34px 50px -10px #ff5a1fcc; } }
`+paint('radial-gradient(120% 90% at 50% 120%, #c4300a, #3a0d05 60%, #160504)','#fff1e0','#ffb98c',edge('0 0 18px #ff4a1088, inset 0 -20px 40px -14px #ff5a1f88')+'\n.pane { animation: braise 3s ease-in-out infinite; }')},
{n:'Galaxie',a:'#b18cff',r:50,css:`@keyframes derive { to { background-position: 180px 90px, -140px 70px, 0 0; } }
`+paint('radial-gradient(circle, #fff 0 1.5px, #0000 2px) 0 0 / 90px 90px, radial-gradient(circle, #cdb6ff 0 1px, #0000 1.5px) 30px 20px / 70px 70px, radial-gradient(90% 120% at 25% 20%, #52308f, #150c2e 65%, #07050f)','#ffffff','#cdbdf0','.touches .pin { background: linear-gradient(160deg, #38216a, #0c0719); }\n.pane { animation: derive 26s linear infinite; }')},
{n:'Arc-en-ciel',a:'#ffffff',r:60,ring:0,css:`@keyframes teintes { to { filter: hue-rotate(360deg); } }
`+paint('#141417','#ffffff','#c9c9cf','.pane { border: 4px solid #0000; background: linear-gradient(#141417, #141417) padding-box, linear-gradient(90deg, #ff4b4b, #ffc53d, #4be36a, #3dc8ff, #b06bff, #ff4b4b) border-box; animation: teintes 6s linear infinite; }')},
{n:'Noël',a:'#e8323c',r:45,css:`@keyframes neige { to { background-position: 20px 140px, -20px 100px, 0 0; } }
`+paint('radial-gradient(circle, #fff 0 2.5px, #0000 3px) 0 0 / 70px 70px, radial-gradient(circle, #ffffffb0 0 1.5px, #0000 2px) 15px 25px / 50px 50px, linear-gradient(#14532d, #0a2b18)','#ffffff','#cfe8d6','.touches .pin { background: linear-gradient(#14532d, #0a2b18); }\n.pane { animation: neige 7s linear infinite; }')},
{n:'Nouvel An',a:'#ffd35c',r:40,css:`@keyframes confettis { to { background-position: 30px 120px, -20px 90px, 10px 160px, 0 0; } }
`+paint('radial-gradient(circle, #ffd35c 0 2.5px, #0000 3px) 0 0 / 60px 60px, radial-gradient(circle, #ff5f8f 0 2px, #0000 2.5px) 20px 10px / 45px 45px, radial-gradient(circle, #62d0ff 0 2px, #0000 2.5px) 35px 40px / 80px 80px, linear-gradient(#1b1a3d, #0b0a1e)','#ffffff','#ffe6a3','.nn b, .nn small, .ni span { text-shadow: 0 0 6px #0b0a1e, 0 0 4px #0b0a1e; }\n.touches .pin { background: linear-gradient(#1b1a3d, #0b0a1e); }\n.pane { animation: confettis 8s linear infinite; }')},
{n:'Halloween',a:'#ff8a1f',r:30,css:`@keyframes bougie { 0%, 100% { box-shadow: 0 0 22px #ff8a1f88, inset 0 0 0 2px #ff8a1f; } 40% { box-shadow: 0 0 34px #ff8a1fcc, inset 0 0 0 2px #ffb05c; } 60% { box-shadow: 0 0 16px #ff8a1f66, inset 0 0 0 2px #e06f0a; } }
`+paint('radial-gradient(90% 130% at 50% 0, #3b1d57, #120a1a 70%)','#ffb866','#c3a5dd','.pane { animation: bougie 1.8s ease-in-out infinite; }')},
// ── autres styles
{n:'Note parfaite',a:'#ff5fa2',style:'rythme'},
{n:'Vinyle',a:'#ffb52e',style:'rythme',r:100,css:`.trk, .cap, .ccap { background: #16120e; }
.cap b, .ccap b { color: #ffe0a6; }`},
{n:'Grand Prix',a:'#ffd400',style:'oblique',r:50},
{n:'Voiture de sport',a:'#e01b24',style:'oblique',r:70,css:`.plate { background: linear-gradient(90deg, #7d0a10, #e01b24); color: #fff; }`},
{n:'Boîte à rythmes',a:'#ff7a1a',style:'machine',r:50},
{n:'Synthé noir',a:'#25e0c8',style:'machine',r:20,css:`.case, .touches .pin { background: linear-gradient(#3a3b40, #17181b); }`},
{n:'Autocollants',a:'#ffd23f',style:'gommettes',r:50},
{n:'Bulles',a:'#6cc7ff',style:'gommettes',r:100}
];
