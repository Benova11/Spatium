(function(){
var NS='http://www.w3.org/2000/svg';
var ACC='#5BC2CF', RIV='#A98BC4', AMB='#E3A63B', OK='#7DBB94', T1='#E6EAEE', T2='#9AA5B1', T3='#5F6B78';
function el(h){var d=document.createElement('div');d.innerHTML=h;return d.firstElementChild;}

/* ---------- swatches / marks on screen 1 ---------- */
var sw=['#5BC2CF','#E6EAEE','#7DBB94','#C9714F','#6F8FD6','#D6B65A'];
document.getElementById('swatches').innerHTML=sw.map(function(c,i){return '<span style="width:30px;height:30px;border-radius:2px;background:'+c+';display:inline-block;'+(i===0?'outline:2px solid #E6EAEE;outline-offset:3px':'opacity:.8')+'"></span>';}).join('');
var mk=['<path d="M6 22 L16 8 L26 22" fill="none" stroke="currentColor" stroke-width="2.5"/><path d="M4 26 Q10 22 16 26 T28 26" fill="none" stroke="currentColor" stroke-width="2"/>',
 '<circle cx="16" cy="16" r="9" fill="none" stroke="currentColor" stroke-width="2.5"/><circle cx="16" cy="16" r="2.5" fill="currentColor"/>',
 '<path d="M16 5 L26 26 L6 26 Z" fill="none" stroke="currentColor" stroke-width="2.5"/>',
 '<path d="M5 20 Q16 2 27 20" fill="none" stroke="currentColor" stroke-width="2.5"/><circle cx="27" cy="20" r="2.5" fill="currentColor"/>'];
document.getElementById('marks').innerHTML=mk.map(function(p,i){return '<span style="width:34px;height:34px;border:1px solid '+(i===0?ACC:'#2A333D')+';display:inline-flex;align-items:center;justify-content:center;color:'+(i===0?ACC:T2)+';background:'+(i===0?'rgba(91,194,207,.15)':'transparent')+'"><svg width="32" height="32" viewBox="0 0 32 32">'+p+'</svg></span>';}).join('');
var MARK='<svg width="24" height="24" viewBox="0 0 32 32" style="color:'+ACC+'">'+mk[0]+'</svg>';

/* ---------- chapter bars ---------- */
function chapHTML(ch,now){return ch.map(function(c,i){return '<div class="'+(i<now?'done':i===now?'now':'')+'">'+c+'</div>';}).join('');}
document.querySelectorAll('[data-chap]').forEach(function(e){var d=JSON.parse(e.dataset.chap);e.innerHTML=chapHTML(d[0],d[1]);});

/* ---------- webcast strips ---------- */
document.querySelectorAll('[data-wc]').forEach(function(e){
  var d=JSON.parse(e.dataset.wc), r=d.res;
  var h='<div class="chap">'+chapHTML(d.ch,d.now)+'</div><div class="wrow">';
  h+='<div class="live"><span class="tag"><i></i>LIVE</span><span class="name">'+d.name+'</span></div>';
  d.figs.forEach(function(f){h+='<div class="fig"><div class="lab">'+f[0]+'</div><div><span class="val">'+f[1]+'</span>'+(f[2]?'<span class="unit">'+f[2]+'</span>':'')+'</div></div>';});
  var col=r.cls==='amb'?AMB:ACC;
  h+='<div class="res"><div class="lab">'+r.lab+'</div><div style="display:flex;align-items:baseline;gap:12px"><div class="resbar"><div class="fill" style="width:'+r.pct+'%;background:'+col+'"></div><div class="zero"></div>'+(r.ghost?'<div class="ghost" style="left:'+r.ghost+'%"></div>':'')+'</div><span class="val" style="font-size:24px;color:'+col+'" '+(r.live?'data-live="1"':'')+'>'+r.v+'</span><span class="unit">%</span></div><div class="hint" style="font-size:13px">'+r.sub+' · zero means short of the goal</div></div>';
  h+='<div class="fd"><span class="who">FLIGHT DIRECTOR</span>'+d.fd+'</div>';
  h+='<div class="wbtns">'+d.btns.map(function(b){return '<div class="btn small go" data-go="'+b[1]+'">'+b[0]+'</div>';}).join('')+'</div></div>';
  e.innerHTML=h;
});

/* ---------- top bars ---------- */
document.querySelectorAll('[data-topbar]').forEach(function(e){
  var d=JSON.parse(e.dataset.topbar);
  e.innerHTML='<div class="co">'+MARK+'SALTMARSH LAUNCH</div>'+
   '<div class="item"><span class="lab">Cash</span><span class="v">'+d.cash+'</span></div>'+
   '<div class="item"><span class="lab">Net</span><span class="v '+d.netc+'">'+d.net+'</span><span class="dim" style="font-size:13px">a month</span></div>'+
   '<div class="item"><span class="lab">Rockets</span><span style="font-size:15px">'+d.ready+'</span></div>'+
   '<div class="tabs"><span class="tab'+(d.layer?'':' sel')+'">Earth</span><span class="tab'+(d.layer?' sel':'')+'">Network</span><span class="tab">Jobs</span><span class="tab">Design</span><span class="tab">Record</span></div>'+
   '<div class="item" style="margin-left:18px"><span class="v">'+d.date+'</span></div>';
});

/* ---------- calendar strips ---------- */
function calendar(id,o){
  var c=document.getElementById(id), x0=300, x1=1880;
  var s='<svg width="1920" height="92" style="position:absolute;left:0;top:0">';
  s+='<line x1="'+x0+'" y1="46" x2="'+x1+'" y2="46" stroke="#2A333D"/>';
  o.days.forEach(function(d,i){var x=x0+(x1-x0)*d/o.span; s+='<line x1="'+x+'" y1="42" x2="'+x+'" y2="50" stroke="#3a4450"/>'; s+='<text x="'+(x+4)+'" y="62" fill="'+T3+'" font-size="11" font-family="ui-monospace,Menlo,monospace">'+o.dayLabels[i]+'</text>';});
  s+='<line x1="'+x0+'" y1="26" x2="'+x0+'" y2="66" stroke="'+ACC+'" stroke-width="2"/><text x="'+(x0-6)+'" y="30" fill="'+ACC+'" font-size="11" text-anchor="end">NOW</text>';
  o.ev.forEach(function(e){var x=x0+(x1-x0)*e[0]/o.span, col=e[2]==='riv'?RIV:e[2]==='amb'?AMB:ACC, top=e[3]==='t';
    s+='<rect x="'+(x-3)+'" y="'+(top?32:42)+'" width="6" height="'+(top?14:14)+'" fill="'+col+'" opacity="'+(e[2]==='riv'?.8:1)+'"/>';
    s+='<line x1="'+x+'" y1="'+(top?22:56)+'" x2="'+x+'" y2="'+(top?32:70)+'" stroke="'+col+'" stroke-opacity=".5"/>';
    s+='<text x="'+(x+6)+'" y="'+(top?24:82)+'" fill="'+(e[2]==='riv'?RIV:e[2]==='amb'?AMB:T1)+'" font-size="13">'+e[1]+'</text>';});
  s+='</svg>';
  s+='<div style="position:absolute;left:28px;top:14px;width:250px"><div class="lab" style="font-size:12px;color:var(--acc)">Next</div><div style="font-size:15px;margin-top:3px">'+o.next+'</div><div style="font-size:13px;color:var(--t2);margin-top:3px">in <span class="mono" style="color:var(--t1)">'+o.inn+'</span> · <span class="mono" style="border:1px solid #5A6775;padding:0 4px;font-size:11px">Enter</span> to run</div></div>';
  c.innerHTML=s;
}
calendar('cal4',{span:60,days:[0,10,20,30,40,50],dayLabels:['11 Jun','21 Jun','1 Jul','11 Jul','21 Jul','31 Jul'],
  next:'Pad 1 ready for Wren 3',inn:'2 d 4 h',
  ev:[[0.1,'Kestrel · Talon 2 first flight','riv','t'],[2.2,'Pad 1 ready','acc','b'],[9,'Meridian: Kestrel bids','amb','t'],[12,'Factory: Wren core','acc','b'],[21,'Lattice: Kestrel bids','riv','t'],[24,'Relay-1 pays +0.6 M','acc','b'],[30,'Halo-7: Kestrel bids','riv','t'],[38,'Relay-3 launch window','acc','b'],[52,'Kestrel flight','riv','t']]});
calendar('cal8',{span:30,days:[0,5,10,15,20,25],dayLabels:['2 Apr','7 Apr','12 Apr','17 Apr','22 Apr','27 Apr'],
  next:'Lunar window opens',inn:'1 d 9 h',
  ev:[[1.4,'Lunar window opens','acc','t'],[4,'Tanker 7 → Depot-1','acc','b'],[6.5,'Kestrel lander K-4','riv','t'],[11,'Ferry-1 leaves low orbit','acc','b'],[14,'Lunar window closes','acc','t'],[19,'Relay band: 2 retire','amb','b'],[23,'Kestrel tanker','riv','t'],[28,'Lunar window','acc','b']]});

/* ---------- SVG helpers ---------- */
function S(tag,attrs,parent){var e=document.createElementNS(NS,tag);for(var k in attrs)e.setAttribute(k,attrs[k]);if(parent)parent.appendChild(e);return e;}
function T(parent,x,y,txt,o){o=o||{};var t=S('text',{x:x,y:y,fill:o.fill||T1,'font-size':o.size||14,'text-anchor':o.anchor||'start','font-family':o.mono?'ui-monospace,Menlo,monospace':'-apple-system,Helvetica Neue,sans-serif','font-weight':o.weight||400,'letter-spacing':o.ls||0},parent);if(o.op)t.setAttribute('opacity',o.op);t.textContent=txt;if(o.shadow)t.setAttribute('style','paint-order:stroke;stroke:#05080b;stroke-width:4px;stroke-linejoin:round');return t;}
/* orbit drawn as ellipse halves: back half hidden behind the body */
function orbit(g,cx,cy,rx,ry,rot,o,maskId){
  var back=S('g',{mask:'url(#'+maskId+')'},g);
  var gb=S('g',{transform:'translate('+cx+','+cy+') rotate('+rot+')'},back);
  var gf=S('g',{transform:'translate('+cx+','+cy+') rotate('+rot+')'},g);
  var a={fill:'none',stroke:o.col,'stroke-width':o.w||1.5};
  if(o.dash)a['stroke-dasharray']=o.dash;
  var ab=Object.assign({},a,{opacity:(o.op||1)*0.45});
  S('path',Object.assign({d:'M '+(-rx)+' 0 A '+rx+' '+ry+' 0 0 1 '+rx+' 0'},ab),gb);
  S('path',Object.assign({d:'M '+(-rx)+' 0 A '+rx+' '+ry+' 0 0 0 '+rx+' 0',opacity:o.op||1},a),gf);
  return {pt:function(th){var r=rot*Math.PI/180,x=rx*Math.cos(th),y=ry*Math.sin(th);return [cx+x*Math.cos(r)-y*Math.sin(r),cy+x*Math.sin(r)+y*Math.cos(r)];}};
}
function occMask(svg,id,cx,cy,R){var d=S('defs',{},svg);var m=S('mask',{id:id,maskUnits:'userSpaceOnUse',x:0,y:0,width:1920,height:1080},d);S('rect',{x:0,y:0,width:1920,height:1080,fill:'#fff'},m);S('circle',{cx:cx,cy:cy,r:R+1,fill:'#000'},m);return d;}

/* ---------- 4. BOARD ---------- */
(function(){
  var svg=document.getElementById('board-svg'), cx=860, cy=560, R=230;
  var defs=occMask(svg,'occE',cx,cy,R);
  var lg=S('linearGradient',{id:'bandg',x1:0,y1:0,x2:1,y2:0},defs);
  S('stop',{offset:0,'stop-color':ACC,'stop-opacity':.05},lg);S('stop',{offset:.5,'stop-color':ACC,'stop-opacity':.38},lg);S('stop',{offset:1,'stop-color':ACC,'stop-opacity':.08},lg);
  var g=S('g',{},svg);
  // Moon hairline orbit (not to scale) + label
  (function(){var mx=1290,my=200,dx=mx-cx,dy=my-cy,rr=Math.sqrt(dx*dx+dy*dy),a0=Math.atan2(dy,dx),a1=a0-0.22,a2=a0+0.22;
    S('path',{d:'M '+(cx+rr*Math.cos(a1))+' '+(cy+rr*Math.sin(a1))+' A '+rr+' '+rr+' 0 0 1 '+(cx+rr*Math.cos(a2))+' '+(cy+rr*Math.sin(a2)),fill:'none',stroke:T2,'stroke-width':1,opacity:.4},g);
    T(g,mx+40,my-4,'Moon',{fill:T2,size:13});T(g,mx+40,my+12,'384 400 km · not to scale',{fill:T3,size:11});})();
  // Kestrel polar band (rival, muted)
  var kp=orbit(g,cx,cy,96,256,14,{col:RIV,w:1.5,op:.8},'occE');
  // Kestrel station orbit
  var ks=orbit(g,cx,cy,250,92,-24,{col:RIV,w:1.2,op:.65,dash:'2 4'},'occE');
  // Relay band (yours): glinting band
  var bandG=S('g',{},g);
  var rb=orbit(bandG,cx,cy,272,118,-14,{col:'url(#bandg)',w:12},'occE');
  var rl=orbit(bandG,cx,cy,272,118,-14,{col:ACC,w:1.5},'occE');
  // glint
  var gl=S('g',{transform:'translate('+cx+','+cy+') rotate(-14)'},g);
  S('path',{d:'M -272 0 A 272 118 0 0 0 272 0',fill:'none',stroke:'#dff9ff','stroke-width':3,'stroke-dasharray':'40 1600',opacity:.8,style:'animation:glint 7s linear infinite'},gl);
  // Relay satellites
  (function(){var p=rl.pt(0.95);
    S('rect',{x:p[0]-6,y:p[1]-6,width:12,height:12,fill:'#0b0f14',stroke:ACC,'stroke-width':2,transform:'rotate(45 '+p[0]+' '+p[1]+')'},g);
    S('circle',{cx:p[0],cy:p[1],r:16,fill:'none',stroke:ACC,'stroke-width':1.5,opacity:.9},g);T(g,p[0]+22,p[1]+5,'Relay-1',{size:15,shadow:1});})();
  // band badge
  var bp=rl.pt(1.9);
  var bb=S('g',{transform:'translate('+(bp[0]-170)+','+(bp[1]+22)+')'},g);
  S('line',{x1:bp[0],y1:bp[1]+4,x2:bp[0]-20,y2:bp[1]+22,stroke:ACC,'stroke-opacity':.6},g);
  S('rect',{x:0,y:0,width:150,height:40,rx:2,fill:'rgba(11,15,20,.78)',stroke:ACC,'stroke-opacity':.6},bb);
  T(bb,12,17,'RELAY BAND',{size:11,fill:T2,ls:'.1em'});T(bb,12,33,'2 of 6 · 550 km',{size:14,mono:1});
  // Kestrel station icon
  var sp=ks.pt(0.55);
  var st=S('g',{transform:'translate('+sp[0]+','+sp[1]+')'},g);
  S('rect',{x:-4,y:-9,width:8,height:18,fill:RIV},st);S('rect',{x:-18,y:-3,width:12,height:6,fill:'none',stroke:RIV,'stroke-width':1.5},st);S('rect',{x:6,y:-3,width:12,height:6,fill:'none',stroke:RIV,'stroke-width':1.5},st);
  T(g,sp[0]+24,sp[1]+4,'Kestrel Outpost',{fill:RIV,size:14,shadow:1});T(g,sp[0]+24,sp[1]+20,'uncrewed station · 410 km',{fill:T3,size:12,shadow:1});
  // Kestrel polar band label
  var kpp=kp.pt(-1.2);
  T(g,kpp[0]+14,kpp[1]-6,'Kestrel imaging · 5 satellites · polar',{fill:RIV,size:13,shadow:1});
  // launch site + rocket in transit
  var ls=[730,522];
  S('circle',{cx:ls[0],cy:ls[1],r:4,fill:'none',stroke:T1,'stroke-width':1.5},g);
  T(g,ls[0]-12,ls[1]+4,'Sable Point',{size:12,fill:T1,anchor:'end',shadow:1});
  var ins=rl.pt(2.95), ctl=[ls[0]-150,ls[1]-30];
  function qb(t){var u=1-t;return [u*u*ls[0]+2*u*t*ctl[0]+t*t*ins[0],u*u*ls[1]+2*u*t*ctl[1]+t*t*ins[1]];}
  var mid=qb(0.62), solid='M '+ls[0]+' '+ls[1], dashed='M '+mid[0]+' '+mid[1];
  for(var i=1;i<=20;i++){var t=i/20*0.62,q=qb(t);solid+=' L '+q[0]+' '+q[1];}
  for(i=1;i<=12;i++){t=0.62+i/12*0.38;q=qb(t);dashed+=' L '+q[0]+' '+q[1];}
  S('path',{d:solid,fill:'none',stroke:ACC,'stroke-width':2},g);
  S('path',{d:dashed,fill:'none',stroke:ACC,'stroke-width':1.5,'stroke-dasharray':'6 5'},g);
  S('circle',{cx:mid[0],cy:mid[1],r:5,fill:ACC},g);S('circle',{cx:mid[0],cy:mid[1],r:11,fill:'none',stroke:ACC,opacity:.5},g);
  T(g,mid[0]-18,mid[1]-6,'Wren 2 · carrying Relay-2',{size:14,anchor:'end',shadow:1});
  T(g,mid[0]-18,mid[1]+12,'in orbit in 18 min',{size:12,fill:T2,anchor:'end',mono:1,shadow:1});
  // legend
  var lg2=S('g',{transform:'translate(40,862)'},g);
  S('rect',{x:0,y:0,width:12,height:3,fill:ACC},lg2);T(lg2,20,6,'Yours',{size:13,fill:T2});
  S('rect',{x:80,y:0,width:12,height:3,fill:RIV},lg2);T(lg2,100,6,'Kestrel Orbital',{size:13,fill:T2});
  T(lg2,0,28,'Orbits at true size around a true-size Earth.',{size:12,fill:T3});
})();

/* ---------- 8. NETWORK ---------- */
(function(){
  var svg=document.getElementById('net-svg'), ex=330, ey=600, ER=92, mx=1560, my=430, MR=40;
  var defs=occMask(svg,'occN',ex,ey,ER);
  var mm=S('mask',{id:'occM',maskUnits:'userSpaceOnUse',x:0,y:0,width:1920,height:1080},defs);S('rect',{x:0,y:0,width:1920,height:1080,fill:'#fff'},mm);S('circle',{cx:mx,cy:my,r:MR+1,fill:'#000'},mm);
  var g=S('g',{},svg);
  T(g,40,962,'Distances true · Earth and Moon drawn 4× larger so they can be seen',{size:12,fill:T3});
  // destination rings
  var leo=orbit(g,ex,ey,110,38,-8,{col:ACC,w:2},'occN');
  var pol=orbit(g,ex,ey,34,118,10,{col:ACC,w:1.5,op:.75},'occN');
  var geo=orbit(g,ex,ey,239,72,-8,{col:ACC,w:1.5,op:.75},'occN');
  var lo=orbit(g,mx,my,62,22,6,{col:ACC,w:1.5},'occM');
  var pLEO=leo.pt(0.5), pPOL=pol.pt(-1.5), pGEO=geo.pt(2.75), pLO=lo.pt(2.95), pSURF=[mx+2,my+MR-4];
  function link(a,b,c,o){var p=S('path',{d:'M '+a[0]+' '+a[1]+' Q '+c[0]+' '+c[1]+' '+b[0]+' '+b[1],fill:'none',stroke:o.col,'stroke-width':o.w||2,opacity:o.op||1},g);if(o.dash)p.setAttribute('stroke-dasharray',o.dash);return function(t){var u=1-t;return [u*u*a[0]+2*u*t*c[0]+t*t*b[0],u*u*a[1]+2*u*t*c[1]+t*t*b[1]];};}
  // rival route (muted)
  link([ex+30,ey-80],[mx-40,my-12],[920,250],{col:RIV,w:1.5,op:.6,dash:'3 5'});
  T(g,940,318,'Kestrel · Earth to Moon',{fill:RIV,size:12,shadow:1});
  var L1=link(pLEO,pLO,[1000,780],{col:ACC,w:2.5});
  var L2=link(pLEO,pGEO,[250,790],{col:ACC,w:2});
  var L3=link(pLO,pSURF,[1500,520],{col:AMB,w:3});
  function meter(x,y,used,cap,col){for(var i=0;i<cap;i++)S('rect',{x:x+i*18,y:y,width:14,height:6,fill:i<used?col:'none',stroke:col,'stroke-width':1,opacity:i<used?1:.6},g);}
  function tag(x,y,title,price,used,cap,col,w){S('rect',{x:x,y:y,width:w||250,height:68,rx:2,fill:'rgba(11,15,20,.84)',stroke:col,'stroke-opacity':.6},g);
    T(g,x+12,y+20,title,{size:13,fill:T2});T(g,x+12,y+42,price,{size:16,mono:1});meter(x+12,y+52,used,cap,col);T(g,x+18+cap*18,y+59,used+' of '+cap+' flights a month',{size:12,fill:col===AMB?AMB:T2});}
  var m1=L1(.5); tag(m1[0]-125,m1[1]+22,'Low orbit → lunar orbit · tug','11 400 /kg',2,3,ACC);
  var tp=L1(.3); S('circle',{cx:tp[0],cy:tp[1],r:6,fill:ACC},g);S('circle',{cx:tp[0],cy:tp[1],r:12,fill:'none',stroke:ACC,opacity:.5},g);T(g,tp[0],tp[1]-20,'Ferry-1 · tug · 3 d 6 h to go',{size:13,shadow:1,anchor:'middle'});
  tag(40,800,'Low orbit → high orbit','6 800 /kg',1,2,ACC);
  tag(1650,300,'Lunar orbit → surface · lander','24 900 /kg',3,3,AMB,240);
  T(g,1650,388,'Full: one lander cannot keep up',{fill:AMB,size:12,shadow:1});
  function node(p,label,sub,dx,dy,anchor){S('circle',{cx:p[0],cy:p[1],r:7,fill:'#0b0f14',stroke:ACC,'stroke-width':2},g);
    if(label)T(g,p[0]+dx,p[1]+dy,label,{size:15,anchor:anchor||'start',shadow:1,weight:600});
    if(sub)T(g,p[0]+dx,p[1]+dy+17,sub,{size:12,fill:T2,anchor:anchor||'start',shadow:1,mono:1});}
  node(pPOL,'Polar orbit','600 km',-16,-2,'end');
  node(pGEO,'High orbit','35 786 km',-16,-14,'end');
  node(pLO,'Lunar orbit','100 km',-16,-14,'end');
  node(pSURF,'','',0,0);
  T(g,pSURF[0]+16,pSURF[1]+18,'Surface · south pole',{size:14,shadow:1,weight:600});
  // LEO node with the player's depot
  S('rect',{x:pLEO[0]-11,y:pLEO[1]-8,width:22,height:16,rx:3,fill:ACC,stroke:'#0b0f14','stroke-width':1.5},g);
  T(g,pLEO[0]+20,pLEO[1]+40,'Low orbit · 550 km',{size:15,weight:600,shadow:1});
  T(g,pLEO[0]+20,pLEO[1]+57,'2 100 /kg from the pad',{size:12,fill:T2,mono:1,shadow:1});
  T(g,pLEO[0]+20,pLEO[1]+76,'Depot-1 (yours) · 84 of 120 t fuel',{size:13,fill:ACC,shadow:1});
  // placement cursor at lunar orbit
  var gx=pLO[0], gy=pLO[1]-54;
  S('rect',{x:gx-12,y:gy-9,width:24,height:18,rx:3,fill:'rgba(91,194,207,.25)',stroke:ACC,'stroke-width':2,'stroke-dasharray':'4 3'},g);
  S('line',{x1:gx,y1:gy+9,x2:pLO[0],y2:pLO[1]-8,stroke:ACC,'stroke-width':1,'stroke-dasharray':'3 3'},g);
  var cb=S('g',{transform:'translate('+(gx-330)+','+(gy-96)+')'},g);
  S('rect',{x:0,y:0,width:300,height:72,rx:2,fill:'rgba(11,15,20,.9)',stroke:ACC},cb);
  T(cb,14,27,'Place depot here — 180 M',{size:17,weight:600});
  T(cb,14,52,'Lunar landings: 24 900 → 15 600 /kg',{size:13,fill:OK,mono:1});
  S('path',{d:'M '+(gx+8)+' '+(gy+2)+' l 0 22 l 6 -6 l 8 12 l 4 -2 l -8 -12 l 8 0 z',fill:T1,stroke:'#000','stroke-width':1},g);
  // leader to the pole inset
  S('path',{d:'M '+(pSURF[0])+' '+(pSURF[1]+26)+' L 1560 600',stroke:T2,'stroke-width':1,fill:'none',opacity:.5},g);
  // pole inset: image 648 px, offset (-114,-144); pole at (324,324) of the image -> (210,180)
  var ps=document.getElementById('pole-svg'), k=0.9, ox=-114, oy=-144;
  function P(x,y){return [x*k+ox,y*k+oy];}
  var sh=P(368,322), dg=P(372,448), mp=P(470,250);
  S('circle',{cx:sh[0],cy:sh[1],r:12,fill:'none',stroke:ACC,'stroke-width':2,class:'pulse'},ps);S('circle',{cx:sh[0],cy:sh[1],r:3,fill:ACC},ps);
  S('line',{x1:sh[0]-8,y1:sh[1]+9,x2:180,y2:170,stroke:ACC,'stroke-width':1},ps);
  S('rect',{x:12,y:170,width:236,height:46,rx:2,fill:'rgba(11,15,20,.86)',stroke:ACC,'stroke-opacity':.7},ps);
  T(ps,22,189,'Shackleton rim · unclaimed',{size:14,weight:600});T(ps,22,207,'sunlight 82 % · ice est. high',{size:12,mono:1,fill:T1});
  S('path',{d:'M '+dg[0]+' '+(dg[1]-10)+' l 9 16 l -18 0 z',fill:RIV,stroke:'#000','stroke-width':.8},ps);
  T(ps,dg[0]-16,dg[1]+0,'Kestrel base',{size:14,weight:600,fill:RIV,shadow:1,anchor:'end'});T(ps,dg[0]-16,dg[1]+16,'de Gerlache rim',{size:12,fill:T1,shadow:1,anchor:'end'});
  S('circle',{cx:mp[0],cy:mp[1],r:9,fill:'none',stroke:T2,'stroke-width':1.5},ps);
  T(ps,mp[0]-14,mp[1]-2,'Malapert · unclaimed',{size:13,weight:600,anchor:'end',shadow:1});T(ps,mp[0]-14,mp[1]+14,'sunlight 64 % · ice low',{size:12,fill:T1,anchor:'end',shadow:1,mono:1});
  var sb=S('g',{transform:'translate(12,288)'},ps);
  S('rect',{x:0,y:0,width:214,height:38,rx:2,fill:ACC},sb);T(sb,14,24,'Send the landing flight →',{size:14,fill:'#061016',weight:600});
  var hot=document.createElement('div');hot.className='go';hot.dataset.go='9';hot.style.cssText='position:absolute;left:12px;top:288px;width:214px;height:38px';ps.parentNode.appendChild(hot);
})();

/* ---------- picture-in-picture maps (the Board, zoomed in on the climb) ---------- */
document.querySelectorAll('[data-pipmap]').forEach(function(p){
  var w=parseInt(p.style.width,10),h=parseInt(p.style.height,10),kind=p.dataset.pipmap,k=0.75;
  var bcx=860,bcy=560,site=[730,522];                       // board coordinates
  var sx=kind==='ascent'?100:70, sy=kind==='ascent'?160:150; // where the launch site sits in the PiP
  var cx=sx-(site[0]-bcx)*k, cy=sy-(site[1]-bcy)*k;          // Earth centre in PiP
  var s='<img src="img/board.jpg" style="position:absolute;left:'+(cx-bcx*k)+'px;top:'+(cy-bcy*k)+'px;width:'+(1920*k)+'px;height:'+(1080*k)+'px" alt="">';
  var polar=kind!=='ascent', rx=(polar?96:272)*k, ry=(polar?256:118)*k, rot=(polar?14:-14)*Math.PI/180;
  function ep(th){var x=rx*Math.cos(th),y=ry*Math.sin(th);return [cx+x*Math.cos(rot)-y*Math.sin(rot),cy+x*Math.sin(rot)+y*Math.cos(rot)];}
  var ins=polar?ep(-1.75):ep(-0.25), ctl=polar?[sx+10,sy-60]:[sx+60,sy-70], f=kind==='ascent'?0.12:0.8;
  function qb(t){var u=1-t;return [u*u*sx+2*u*t*ctl[0]+t*t*ins[0],u*u*sy+2*u*t*ctl[1]+t*t*ins[1]];}
  var orbit='M';for(var i=0;i<=60;i++){var q=ep(i/60*Math.PI*2);orbit+=(i?' L ':' ')+q[0].toFixed(1)+' '+q[1].toFixed(1);}
  var sol='M '+sx+' '+sy, das='';
  for(i=1;i<=24;i++){var t=i/24*f;q=qb(t);sol+=' L '+q[0]+' '+q[1];}
  var cur=qb(f);das='M '+cur[0]+' '+cur[1];for(i=1;i<=16;i++){t=f+i/16*(1-f);q=qb(t);das+=' L '+q[0]+' '+q[1];}
  s+='<svg width="'+w+'" height="'+h+'" style="position:absolute;left:0;top:0"><rect width="'+w+'" height="'+h+'" fill="rgba(5,8,11,.25)"/>';
  s+='<path d="'+orbit+'" fill="none" stroke="'+ACC+'" stroke-width="1" opacity=".45" stroke-dasharray="3 4"/>';
  s+='<path d="'+das+'" fill="none" stroke="'+ACC+'" stroke-width="1.5" stroke-dasharray="5 4"/><path d="'+sol+'" fill="none" stroke="'+ACC+'" stroke-width="2.5"/>';
  s+='<circle cx="'+sx+'" cy="'+sy+'" r="3" fill="none" stroke="#E6EAEE"/>';
  s+='<circle cx="'+cur[0]+'" cy="'+cur[1]+'" r="4.5" fill="'+ACC+'"/><text x="'+(cur[0]+9)+'" y="'+(cur[1]-6)+'" fill="#E6EAEE" font-size="13" style="paint-order:stroke;stroke:#05080b;stroke-width:3px">'+(kind==='ascent'?'Wren 1':'Wren B2')+'</text>';
  if(kind!=='ascent'){var bd=qb(0.18);s+='<path d="M '+bd[0]+' '+bd[1]+' Q '+(bd[0]+30)+' '+(bd[1]+10)+' '+(bd[0]+42)+' '+(bd[1]+30)+'" fill="none" stroke="#9AA5B1" stroke-width="1.5" stroke-dasharray="3 3"/><circle cx="'+(bd[0]+42)+'" cy="'+(bd[1]+30)+'" r="3" fill="#9AA5B1"/><text x="'+(bd[0]+50)+'" y="'+(bd[1]+34)+'" fill="#E6EAEE" font-size="12" style="paint-order:stroke;stroke:#05080b;stroke-width:3px">booster</text>';}
  s+='<text x="'+(w-10)+'" y="'+(h-10)+'" fill="#9AA5B1" font-size="11" text-anchor="end" style="paint-order:stroke;stroke:#05080b;stroke-width:3px">dashed: the planned '+(polar?'600 km polar':'550 km')+' orbit</text>';
  s+='</svg><span class="pl">MAP</span>';
  p.innerHTML=s;
});

/* ---------- mission patches ---------- */
var pid=0;
function patch(o){
  pid++; var id='pp'+pid, r=o.r||100, k=r/100;
  var bodyCol=o.body==='moon'?['#d9d6cf','#6d6a66']:['#6aa7e0','#1d3d6b'];
  var s='<svg width="'+(2*r)+'" height="'+(2*r)+'" viewBox="0 0 200 200">';
  s+='<defs><radialGradient id="'+id+'b" cx="35%" cy="35%" r="75%"><stop offset="0" stop-color="'+bodyCol[0]+'"/><stop offset="1" stop-color="'+bodyCol[1]+'"/></radialGradient>';
  s+='<radialGradient id="'+id+'s" cx="50%" cy="40%" r="70%"><stop offset="0" stop-color="#14243a"/><stop offset="1" stop-color="#070b12"/></radialGradient>';
  s+='<clipPath id="'+id+'c"><circle cx="100" cy="100" r="70"/></clipPath>';
  s+='<path id="'+id+'t" d="M 22 100 A 78 78 0 0 1 178 100"/><path id="'+id+'u" d="M 16 100 A 84 84 0 0 0 184 100"/></defs>';
  s+='<circle cx="100" cy="100" r="98" fill="#0b0f14" stroke="'+(o.ring||'#c9d3dc')+'" stroke-width="3"/>';
  s+='<circle cx="100" cy="100" r="71" fill="url(#'+id+'s)" stroke="'+(o.ring||'#c9d3dc')+'" stroke-width="1.5"/>';
  s+='<g clip-path="url(#'+id+'c)">';
  for(var i=0;i<14;i++){var a=(i*137)%360*Math.PI/180, rr=20+((i*53)%45);s+='<circle cx="'+(100+rr*Math.cos(a))+'" cy="'+(70+rr*Math.sin(a)*.6)+'" r="'+(i%4?0.9:1.4)+'" fill="#fff" opacity=".7"/>';}
  if(o.body==='moon'){s+='<circle cx="100" cy="182" r="70" fill="url(#'+id+'b)"/><circle cx="78" cy="132" r="5" fill="#8b8780" opacity=".7"/><circle cx="120" cy="140" r="3.5" fill="#8b8780" opacity=".7"/>';
    s+='<path d="M 36 70 Q 70 26 118 52 Q 140 66 104 116" fill="none" stroke="'+(o.arc||'#5BC2CF')+'" stroke-width="3"/><circle cx="104" cy="116" r="4" fill="#fff"/>';}
  else{s+='<circle cx="100" cy="190" r="78" fill="url(#'+id+'b)"/><path d="M 60 118 Q 100 40 150 88" fill="none" stroke="'+(o.arc||'#5BC2CF')+'" stroke-width="3"/><circle cx="150" cy="88" r="4" fill="#fff"/>';}
  s+='</g>';
  s+='<text font-size="13" fill="#E6EAEE" letter-spacing="2.5" font-family="-apple-system,Helvetica Neue,sans-serif" font-weight="600"><textPath href="#'+id+'t" startOffset="50%" text-anchor="middle">'+o.top+'</textPath></text>';
  s+='<text font-size="12" fill="#9AA5B1" letter-spacing="2" font-family="ui-monospace,Menlo,monospace"><textPath href="#'+id+'u" startOffset="50%" text-anchor="middle" dominant-baseline="hanging">'+o.bottom+'</textPath></text>';
  s+='<text x="100" y="104" text-anchor="middle" font-size="20" fill="#E6EAEE" font-family="ui-monospace,Menlo,monospace" font-weight="600">'+o.num+'</text>';
  s+='</svg>';return s;
}
document.getElementById('patch-main').innerHTML=patch({r:150,body:'moon',top:'SALTMARSH LAUNCH',bottom:'SHACKLETON RIM · 2037',num:'41'});

/* ---------- 11. RECORD ---------- */
(function(){
  var svg=document.getElementById('rec-svg'), g=S('g',{},svg);
  var x0=150,x1=1800, y0=2031, y1=2038;
  function X(y,m){return x0+(x1-x0)*((y+(m-1)/12)-y0)/(y1-y0);}
  T(g,150,78,'THE RECORD',{size:14,fill:T2,ls:'.14em'});
  T(g,150,112,'Saltmarsh Launch · 2031–2037',{size:30,weight:600});
  
  var ax=420;
  // year grid
  for(var y=y0;y<=y1;y++){var x=X(y,1);S('line',{x1:x,y1:150,x2:x,y2:1030,stroke:'#1a222b'},g);T(g,x+6,ax+22,String(y),{size:13,fill:T3,mono:1});}
  S('line',{x1:x0,y1:ax,x2:x1,y2:ax,stroke:'#5A6775','stroke-width':1.5},g);
  T(g,x0-14,ax-8,'Yours',{size:12,fill:ACC,anchor:'end'});T(g,x0-14,ax+20,'Kestrel',{size:12,fill:RIV,anchor:'end'});
  // routine flights as small patches on the line
  var fl=[[2031,3],[2031,6],[2031,8],[2031,10],[2031,12],[2032,2],[2032,4],[2032,5],[2032,7],[2032,8],[2032,10],[2032,11],[2033,1],[2033,2],[2033,4],[2033,5],[2033,6],[2033,8],[2033,9],[2033,10],[2033,12],[2034,1],[2034,2],[2034,3],[2034,5],[2034,6],[2034,7],[2034,8],[2034,9],[2034,10],[2034,11],[2034,12],[2035,1],[2035,2],[2035,3],[2035,4],[2035,5],[2035,6],[2035,7],[2035,8],[2035,9],[2035,10],[2035,11],[2035,12],[2036,1],[2036,2],[2036,3],[2036,4],[2036,5],[2036,6],[2036,7],[2036,8],[2036,9],[2036,10],[2036,11],[2036,12],[2037,1],[2037,2]];
  var lost={'2032,4':1,'2034,7':1,'2036,3':1};
  fl.forEach(function(f,i){var x=X(f[0],f[1])+((i*7)%9)-4, L=lost[f.join(',')];
    S('circle',{cx:x,cy:ax-14,r:5.5,fill:'#0b0f14',stroke:L?'#E5554D':ACC,'stroke-width':1.5,opacity:L?1:.85},g);
    if(!L)S('path',{d:'M '+(x-3)+' '+(ax-12)+' q 3 -6 6 -3',stroke:ACC,fill:'none','stroke-width':1},g);
    else S('path',{d:'M '+(x-3)+' '+(ax-17)+' l 6 6 m 0 -6 l -6 6',stroke:'#E5554D','stroke-width':1.3},g);});
  T(g,X(2032,4)-6,ax+40,'lost: Torch turbopump',{size:11,fill:'#E5554D',anchor:'end'});
  T(g,1800,112,fl.length+' flights · 3 lost · 6 firsts',{size:18,anchor:'end',mono:1,fill:T2});
  // firsts
  var mine=[[2031,3,'First orbit','Relay-1',230,'earth'],[2031,10,'First polar orbit · booster recovered','Meridian · Block 2',180,'earth'],[2032,8,'First booster flown twice','Block 2',300,'earth'],[2034,5,'First docking','Harbor station',210,'earth'],[2035,9,'First refuelling in orbit','Depot-1',260,'earth'],[2037,2,'First landing','Shackleton rim',190,'moon']];
  mine.forEach(function(m,i){var x=X(m[0],m[1]);S('line',{x1:x,y1:ax-26,x2:x,y2:m[4]+38,stroke:ACC,'stroke-width':2},g);
    var pg=S('g',{transform:'translate('+(x-24)+','+(m[4]-12)+')'},g);pg.innerHTML=patch({r:24,body:m[5],top:'',bottom:'',num:''}).replace(/^<svg[^>]*>/,'<svg width="48" height="48" viewBox="0 0 200 200">');
    T(g,x+32,m[4]+6,m[2],{size:15,weight:600});T(g,x+32,m[4]+24,m[3]+' · '+m[0],{size:12,fill:T2,mono:1});});
  var theirs=[[2032,3,'First high orbit','Halo-7 (you were 410 m/s short)',520],[2033,6,'First station','Kestrel Outpost',590],[2036,7,'First lunar landing','de Gerlache rim · 7 months ahead of you',520]];
  theirs.forEach(function(m){var x=X(m[0],m[1]);S('line',{x1:x,y1:ax+30,x2:x,y2:m[4]-16,stroke:RIV,'stroke-width':2},g);
    S('circle',{cx:x,cy:m[4]-8,r:7,fill:'none',stroke:RIV,'stroke-width':2},g);
    T(g,x+14,m[4]-4,m[2],{size:15,weight:600,fill:RIV});T(g,x+14,m[4]+14,m[3]+' · '+m[0],{size:12,fill:T2,mono:1});});
  // cost per kg chart
  var cy0=690, cy1=860;
  T(g,x0,cy0-24,'Price per kg to low orbit',{size:14,fill:T2});
  function CY(v){return cy1-(v-1000)/(5500-1000)*(cy1-cy0);}
  [2000,4000].forEach(function(v){S('line',{x1:x0,y1:CY(v),x2:x1,y2:CY(v),stroke:'#1a222b'},g);T(g,x1+8,CY(v)+4,(v/1000)+' 000',{size:12,fill:T3,mono:1});});
  var me=[[2031,3,4900],[2031,10,4200],[2032,8,3500],[2033,6,3200],[2034,4,2600],[2035,4,2100],[2036,6,1800],[2037,2,1450]];
  var kc=[[2031,1,4500],[2032,3,4300],[2033,6,3600],[2034,6,3100],[2035,6,2800],[2036,7,2300],[2037,2,2100]];
  function line(d,col,dash){var p='M';d.forEach(function(q,i){p+=(i?' L ':' ')+X(q[0],q[1])+' '+CY(q[2]);});var e=S('path',{d:p,fill:'none',stroke:col,'stroke-width':2.5},g);if(dash)e.setAttribute('stroke-dasharray',dash);}
  line(kc,RIV,'6 5');line(me,ACC);
  T(g,X(2037,2)+10,CY(1450)+5,'1 450',{size:15,mono:1,fill:ACC});T(g,X(2037,2)+10,CY(2100)+5,'2 100 Kestrel',{size:13,mono:1,fill:RIV});
  T(g,X(2031,3)+8,CY(4900)-10,'4 900',{size:13,mono:1,fill:ACC});
  // lineage
  var ly=920;
  T(g,x0,ly-10,'The Wren family',{size:14,fill:T2});
  var bl=[[2031,3,2033,2,'Block 1','14 flights · 1 lost'],[2031,10,2036,4,'Block 2','31 flights · 1 lost'],[2035,4,2038,1,'Block 3',(fl.length-14-31-3)+' flights · 1 lost']];
  bl.forEach(function(b,i){var xa=X(b[0],b[1]),xb=X(b[2],b[3]),yy=ly+i*34;
    S('rect',{x:xa,y:yy,width:xb-xa,height:22,fill:'rgba(91,194,207,'+(0.12+i*0.08)+')',stroke:ACC,'stroke-opacity':.5},g);
    T(g,xa+10,yy+16,b[4],{size:14,weight:600});T(g,xa+90,yy+16,b[5],{size:12,fill:T2,mono:1});
    if(i){var xp=X(bl[i-1][0],bl[i-1][1])+40;S('path',{d:'M '+(xp)+' '+(yy-12)+' L '+(xp)+' '+(yy+11)+' L '+(xa-2)+' '+(yy+11),fill:'none',stroke:T3,'stroke-width':1},g);}
  });
  var ld=S('g',{},g);var xa=X(2036,10),xb=X(2038,1);S('rect',{x:xa,y:ly+102,width:xb-xa,height:22,fill:'rgba(230,234,238,.08)',stroke:T2,'stroke-opacity':.5},ld);T(ld,xa+10,ly+118,'Lander L1',{size:14,weight:600});T(ld,xa+96,ly+118,'3 flights',{size:12,fill:T2,mono:1});
})();

/* ---------- navigation ---------- */
var screens=[].slice.call(document.querySelectorAll('.screen')), cur=0;
var dots=document.getElementById('dots');
screens.forEach(function(s,i){var d=document.createElement('span');d.textContent=i+1;d.title=s.dataset.title;d.onclick=function(){show(i);};dots.appendChild(d);});
var liveTimer=null;
function show(i){
  cur=Math.max(0,Math.min(screens.length-1,i));
  screens.forEach(function(s,j){s.classList.toggle('on',j===cur);});
  [].forEach.call(dots.children,function(d,j){d.classList.toggle('on',j===cur);});
  var s=screens[cur];
  document.getElementById('caption').innerHTML='<p><b>What you’re looking at</b>'+s.dataset.look+'</p><p><b>What you do here</b>'+s.dataset.do+'</p>';
  document.getElementById('title').textContent=(cur+1)+' / '+screens.length+' · '+s.dataset.title;
  if(location.hash!=='#'+(cur+1))history.replaceState(null,'','#'+(cur+1));
  // restart entrance animations
  s.querySelectorAll('.later').forEach(function(e){e.style.animation='none';e.offsetHeight;e.style.animation='';});
  if(liveTimer){clearInterval(liveTimer);liveTimer=null;}
  var lv=s.querySelector('[data-live]');
  if(lv){var v=1.62,fill=lv.parentNode.querySelector('.fill');if(document.body.classList.contains('static')){v=1.4;lv.textContent='1.4';fill.style.width='28%';}else liveTimer=setInterval(function(){v=Math.max(1.40,v-0.01);lv.textContent=v.toFixed(1);fill.style.width=(v/5*100)+'%';},280);}
  fit();
}
document.getElementById('prev').onclick=function(){show(cur-1);};
document.getElementById('next').onclick=function(){show(cur+1);};
document.addEventListener('keydown',function(e){if(e.key==='ArrowRight')show(cur+1);else if(e.key==='ArrowLeft')show(cur-1);});
document.addEventListener('click',function(e){var t=e.target.closest('[data-go]');if(t)show(parseInt(t.dataset.go,10)-1);});
window.addEventListener('hashchange',function(){var n=parseInt(location.hash.slice(1),10);if(n&&n-1!==cur)show(n-1);});

/* ---------- scale the 1920x1080 stage to fit ---------- */
function fit(){
  var wrap=document.getElementById('stage-wrap'), stage=document.getElementById('stage');
  var below=document.getElementById('below').offsetHeight, top=document.getElementById('top').offsetHeight;
  var availW=window.innerWidth-24, availH=window.innerHeight-top-below-8;
  var k=Math.min(availW/1920,availH/1080);
  wrap.style.width=Math.round(1920*k)+'px';wrap.style.height=Math.round(1080*k)+'px';
  stage.style.transform='scale('+k+')';
}
window.addEventListener('resize',fit);
if(/static/.test(location.search))document.body.classList.add('static');
var n=parseInt((location.hash||'#1').slice(1),10)||1;
show(n-1);
})();
