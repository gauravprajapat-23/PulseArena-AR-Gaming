'use strict';
const titles = ['Launch','Welcome','Guest profile','Camera access','AR readiness','Before you play','Home','Solo modes','Mission brief','Scan a table','Guided defense','Target Lab','Drone Defense','Core Guardian','Private rooms','Create room','Join room','Lobby','Shared marker','Team setup','Arena Circuit','Team Reactor','Paused','Rejoin','Results','Progress','Equipment','Shop','Settings','Help & privacy'];
const $ = selector => document.querySelector(selector);
const picker = $('#picker'), screenRoot = $('#screen'), modal = $('#modal');
const code = n => 'UI-' + String(n).padStart(2,'0');
picker.innerHTML = titles.map((t,i)=>`<option value="${i+1}">${code(i+1)} · ${t}</option>`).join('');
const defaults = () => ({
  name:'Vega',badge:'Summit',mode:12,online:'Arena Circuit',team:'Sun',host:true,aligned:false,ready:false,
  stable:false,step:0,hits:0,score:0,active:12,practice:false,joined:false,launcher:false,
  options:{'High contrast':false,'Reduced motion':true,'Low flash':true,'Haptics':false,'Sound':true},
  gear:'Tide',trail:'Ribbon',room:'Orbit Lab',slot:0,
  sampleOrders:new Map(),played:new Set(),claims:new Set(),milestones:false,xp:0,credits:0,receipt:0
});
let state=defaults(), page, timer, actions=[], backTo=7, privacyFrom=2, equipFrom=7, pausedFrom=12;
const esc = s => String(s).replaceAll('&','&amp;').replaceAll('<','&lt;').replaceAll('>','&gt;').replaceAll('"','&quot;');
function button(label,action,style='',more='') {
  const index=actions.push(action)-1;
  return `<button class="${style}" data-action="${index}" ${more}>${label}</button>`;
}
const primary=(text,action,enabled=true)=>button(text,action,enabled?'primary':'',enabled?'':'disabled');
const row=(...items)=>'<div class="row">'+items.join('')+'</div>';
const card=(title,detail,action)=>button(`<b>${title} &nbsp; ›</b><span class="muted">${detail}</span>`,action,'card');
const p=text=>'<p>'+text+'</p>';
const notice=text=>'<div class="notice" role="status">'+text+'</div>';
const input=(title,id,value)=>`<label>${title}<input id="${id}" value="${esc(value)}" maxlength="20"></label>`;
const choice=(label,selected,action)=>button(label,action,'',`aria-pressed="${selected}"`);
function ask(title,body,...buttons) {
  modal.innerHTML=`<div class="stack"><h2 id="modalTitle">${title}</h2>${p(body)}${buttons.join('')}${button('Cancel',()=>{},'quiet')}</div>`;
  modal.showModal();
}
function warn(text){ask('Check this first',text)}
modal.addEventListener('close',()=>{
  if(page===1&&!modal.open)go(1);
});
function dispatch(action) {
  if(modal.open) modal.close();
  if(typeof action==='number') go(action);
  else action();
}
document.addEventListener('click',e=>{
  const el=e.target.closest('button[data-action]');
  if(el&&!el.disabled) dispatch(actions[el.dataset.action]);
});
function set(key,value,n=page){return ()=>{state[key]=value; go(n)}}
function options(keys){
  return keys.map(key=>{
    if(key==='Haptics'&&state.options['Reduced motion'])
      return button('Haptics · Muted',null,'','disabled');
    const enabled=state.options[key];
    return button(`${key} · ${enabled?'On':'Off'}`,()=>{
      const safe=$('#safe')?.checked;
      state.options[key]=!enabled;
      go(page);
      if(safe&&$('#safe'))$('#safe').checked=true;
      document.querySelector(`[data-option="${key}"]`).focus();
    },'',`aria-pressed="${enabled}" data-option="${key}"`);
  }).join('');
}

// The art is generated locally from facets, orbit lines and a perspective floor.
function gem(hue=0){
  return `<g style="filter:hue-rotate(${hue}deg)" stroke="#b3fff7" stroke-width="1">
    <path d="M0 -94 65 -12 41 46 0 90 -58 19 -60 -22Z" fill="#0c9fb2"/>
    <path d="M0 -94 65 -12 12 2Z" fill="#56f2dc"/><path d="M0 -94 -60 -22 -21 -9Z" fill="#e1fff5"/>
    <path d="M0 -94 -21 -9 12 2Z" fill="#86fff4"/><path d="M12 2 65 -12 41 46Z" fill="#079bb2"/>
    <path d="M12 2 41 46 0 90Z" fill="#6542dd"/><path d="M-21 -9 12 2 0 90 -58 19Z" fill="#3054bf"/>
    <path d="M-21 -9 -58 19 0 90Z" fill="#4937ab"/><path d="M-21 -9 12 2 -6 55Z" fill="#93caff"/>
  </g>`;
}
const repeat=(n,f)=>Array.from({length:n},(_,i)=>f(i)).join('');
function art(){
  const hue=state.gear==='Solar'?-124:state.gear==='Lilac'?72:state.gear==='Vesper'?35:0;
  return `<div class="bay"><svg role="img" aria-label="A cyan crystal over a violet mountain basin" viewBox="0 0 520 430" preserveAspectRatio="xMidYMid slice">
  <defs>
    <linearGradient id="sky" x2="0" y2="1"><stop stop-color="#11182d"/><stop offset=".45" stop-color="#353579"/><stop offset=".66" stop-color="#b884ac"/><stop offset="1" stop-color="#171d45"/></linearGradient>
    <radialGradient id="light"><stop stop-color="#a4fff6" stop-opacity=".7"/><stop offset="1" stop-color="#725bff" stop-opacity="0"/></radialGradient>
  </defs>
  <path fill="url(#sky)" d="M0 0H520V430H0Z"/>
  ${repeat(82,i=>`<circle cx="${19+i*279%484}" cy="${46+i*39%179}" r="${i%4===0?1.4:.6}" fill="#bffaff" opacity=".7"/>`)}
  <path fill="#ffdbad" d="M365 87a23 23 0 1 1 -1 0"/>
  <path d="M310 128 423 80M330 127 417 90" fill="none" stroke="#f8cad9"/>
  <path fill="#574583" d="M0 239 60 207 84 222 111 197 198 256 284 243 354 222 374 226 455 187 520 239V390H0Z"/>
  <path fill="#2d2e63" d="M0 190 81 238 140 221 232 286 330 275 361 240 403 250 478 215 520 194V390H0Z"/>
  <path fill="#171d42" d="M0 230 50 243 76 268 124 274 198 300 304 292 382 280 428 246 520 225V390H0Z"/>
  <path fill="#121a35" d="M0 303H520V430H0Z"/>
  <g stroke="#495f98" opacity=".65">${repeat(17,i=>`<path d="M${(i-8)*68+260} 430 260 260"/>`)}${repeat(8,i=>`<path d="M0 ${303+i*i*2.6}h520"/>`)}</g>
  <circle cx="260" cy="188" r="202" fill="url(#light)"/>
  <g fill="none" stroke="#a5f6ff" opacity=".75">
    <ellipse cx="260" cy="194" rx="188" ry="49" transform="rotate(-24 260 194)"/>
    <ellipse cx="260" cy="194" rx="155" ry="41" transform="rotate(29 260 194)"/>
    <circle cx="260" cy="184" r="122" stroke-dasharray="3 9"/></g>
  <path d="M104 333 150 309H370L416 333V350L355 382H165L104 350Z" fill="#171a40" stroke="#645a99" stroke-width="3"/>
  <path d="M104 333 165 365H355L416 333 355 300H165Z" fill="#312c61" stroke="#8bd4ef" stroke-width="2"/>
  <ellipse cx="260" cy="332" rx="119" ry="23" fill="#141942" stroke="#76efff" stroke-width="3"/>
  <ellipse cx="260" cy="332" rx="78" ry="14" fill="url(#light)" stroke="#b89dff"/>
  <path d="M177 333 211 178H309L343 333Z" fill="#5deee9" opacity=".12"/>
  ${repeat(9,i=>`<path stroke="#62f9df" stroke-width="4" d="M${180+i*19} 373h9"/>`)}
  <g transform="translate(260 177)">${gem(hue)}</g>
  <g transform="translate(134 155) scale(.22)">${gem(-134)}</g>
  <g transform="translate(391 223) scale(.29)">${gem(-134)}</g>
  </svg><div class="stamp">PA / 01 &nbsp; ORBIT BASIN</div><div class="mark"></div></div>`;
}
function panel(title,lead,body,back,section='Pulse Arena AR',hero=false){
  backTo=back;
  return `<section class="shell ${hero?'hero':''}">${art()}<div class="content">
    <div class="top"><span class="eyebrow">${section}</span>${back?button('‹ Back',back,'quiet'):''}</div>
    <h1 ${hero?'class="welcome"':''}>${title}</h1>${lead?p(lead):''}<div class="stack">${body}</div>
  </div></section>`;
}
const missions = {
  11:'Tap three Mites, then use Phase Guard.',
  12:'Tag as many virtual prisms as you can in 60 seconds.',
  13:'Protect the reactor through five waves in 120 seconds.',
  14:'Break three shield phases before 90 seconds run out.'
};
function start(mode){
  state.mode=mode;state.score=state.hits=0;state.stable=false;go(9);
}
function pause(reason='Safety pause'){
  pausedFrom=page;
  state.reason=reason;
  go(23);
}
function lockTarget(){
  if(page===11 && state.hits===3) return warn('Select Phase Guard to protect the reactor.');
  state.hits++;
  state.score+=100;
  if(page!==11 && state.hits===3){
    if(demoAwards[page] && !(page===12 && state.practice)){
      const [xp,credits]=demoAwards[page];
      state.played.add(page);
      state.xp+=xp;state.credits+=credits;state.receipt++;
    }
    return go(25);
  }
  go(page);
}
function battle(n){
  const setup=n===10||n===19, shared=n===19||n===21||n===22;
  if(!setup) state.active=n;
  backTo=setup?(shared?18:9):()=>pause();
  const marks=['O','F','R','O again'];
  const practice=n===12&&state.practice;
  let title=practice?'Screen practice':n===21?state.online:titles[n-1];
  let hint={
    10:state.stable?'Table stable · Place now':'Hold steady above a clear table',
    11:state.hits===3?'Now tap Phase Guard':`Tap the Mite · ${state.hits}/3`,
    12:'Locked · Pulse or tap the prism',
    13:'Wave 2 of 5 · Incoming attack',
    14:'Phase 2 · Shield open',
    19:'Centre on '+marks[state.step]+' · Hold steady',
    21:'Round 1 · Locked',
    22:'Wave 3 · Core 80% · P2 active'
  }[n];
  const stat=setup?'Scan':n===14?'Boss 40%':n===21?'P2 · 100':n===22?'P2 · 200':'Energy 90';
  const target=setup?'<ellipse cx="0" cy="0" rx="100" ry="50" fill="#46e0d044" stroke="#caffff" stroke-width="5" stroke-dasharray="32 8"/>':
    n===12?gem():n===21?'<circle r="68" fill="none" stroke="#46e0d0" stroke-width="20"/>':
    '<path d="M-89-50 -57-15 0-40 57-15 89-50 72 27 0 70 -72 27Z" fill="#4844bb" stroke="#a99dff" stroke-width="4"/><path d="M-89-50 -48-21 -27 26 -72 27ZM89-50 48-21 27 26 72 27Z" fill="#76ffe6"/><circle r="26" fill="#191e38"/><circle r="15" fill="#ffb85e"/>';
  const mark=()=>{if(++state.step===4){state.step=0;state.aligned=true;state.ready=false;return go(18)}go(19)};
  const fire=setup?(n===19?mark:state.stable?state.mode:set('stable',true)):lockTarget;
  const support=()=>n===11?state.hits===3?start(13):warn('Tag three Mites first.'):ask('Phase Guard','Your reactor is shielded for four seconds in this sample.',primary('Continue',page));
  return `<section class="arena">
    <div class="hud"><span class="chip">${title}</span><span class="chip">${setup?'Demo':(n===11?'Guide':'0:42')+' · '+state.score}</span>${button(setup?'Cancel':'Pause',backTo)}</div>
    <div class="focus">${button(`<svg viewBox="-115 -115 230 230" aria-hidden="true">${target}<path fill="none" stroke="#fff" stroke-width="5" d="M-97-60v-27h27M97-60v-27h-27M-97 60v27h27M97 60v27h-27"/></svg>`,fire,'target','aria-label="Interact with virtual object"')}
    <span class="chip" role="status">${hint}</span></div>
    <div class="controls">
    ${setup?button('Retry',()=>{state.step=0;state.stable=false;go(n)}):n===11?button('Skip',()=>start(13)):`<span class="chip">${stat}</span>`}
    ${n===10?primary('Stabilize',set('stable',true))+primary('Place',state.mode,state.stable):
      n===19?primary('Mark '+marks[state.step],mark):
      (shared?button('Disconnect',24):n!==11&&!practice?button('Lose tracking',()=>pause('Tracking lost')):'')+
      ([11,13,14,22].includes(n)?button('Phase Guard',support):'')+primary('Pulse',fire)}
    </div></section>`;
}
// This tab simulates completed sessions for the design walkthrough. The Unity
// client derives the same goals from saved rounds, including actual wave counts.
const demoAwards={12:[130,13],13:[260,20],14:[280,19]};
function demoLevel(){
  let xp=state.xp,level=1,goal=250;
  while(level<20&&xp>=goal){xp-=goal;level++;goal+=100}
  return {level,xp,goal};
}
function demoProgress(){
  const s=state,{level,xp,goal}=demoLevel();
  const tasks=s.milestones?
    [[12,'First Target Lab',15],[13,'Defense veteran',20],[14,'Defeat the Guardian',30]]:
    [[12,'Finish Target Lab',20],[13,'Clear two defense waves',25]];
  const goals=tasks.map(([mode,title,reward])=>{
    const id=(s.milestones?'once':'day')+mode;
    const claimed=s.claims.has(id);
    const ready=s.played.has(mode);
    const label=claimed?'Claimed +'+reward:'Claim +'+reward;
    return '<div class="line"><b>'+title+'</b>'+(ready?primary(label,()=>{
      if(!s.claims.has(id)){s.claims.add(id);s.credits+=reward}
      go(26);
    },!claimed):button('Play '+titles[mode-1],()=>s.practice?go(4):start(mode)))+'</div>';
  });
  return panel('Progress',s.credits+' local credits · Demo resets on reload',
    '<div class="line"><div class="ring">Lv '+level+'</div><div>'+(level===20?'Level cap reached':
    xp+' / '+goal+' XP<progress aria-label="Level progress" value="'+xp+'" max="'+goal+'"></progress>')+'</div></div>'+
    row(choice('Daily missions',!s.milestones,set('milestones',false)),choice('Milestones',s.milestones,set('milestones',true)))+
    goals.join('')+button('Equipment',()=>{equipFrom=26;go(27)}),7,'Local guest');
}
function demoShop(){
  const orders=state.sampleOrders;
  function offer(name,price,detail){
    if(orders.get(name)==='owned')return notice(name+' · Demo owned');
    if(orders.get(name)==='pending')return notice(name+' · Pending approval');
    return card(name+' · ₹'+price+' sample',detail,()=>ask('Sample checkout',
      name+' · ₹'+price+' · No real payment. This sample resets on reload.',
      primary('Simulate approval',()=>{orders.set(name,'owned');go(28)}),
      button('Simulate pending',()=>{orders.set(name,'pending');go(28)}),
      button('Cancel purchase',()=>ask('Purchase cancelled','No credits deducted. Your equipment is unchanged.',primary('Done',27)))));
  }
  function restore(){
    const pending=[...orders.keys()].filter(name=>orders.get(name)==='pending');
    if(pending.length)return ask('Pending orders',pending.join(', ')+' · Choose a simulated store response.',
      primary('Approve pending',()=>{pending.forEach(name=>orders.set(name,'owned'));go(28)}),
      button('Decline pending',()=>{pending.forEach(name=>orders.delete(name));go(28)}));
    ask('Sample restore',orders.size?'Restored in this tab · '+[...orders.keys()].join(', '):'No sample purchases yet.',primary('Done',28));
  }
  return panel('Shop','India · Design preview only. No real payments or ads.',
    offer('Aurora',99,'Cosmetic sight accents only')+offer('Ad-free',149,'Turns off both optional ad formats')+
    button('Restore purchases',restore)+button('Home',7),27);
}
function view(n){
  const s=state, title=titles[n-1], name=esc(s.name), group='Private LAN';
  const info=(lead,body,back=7,section)=>panel(title,lead,body,back,section);
  const practice=()=>{s.practice=true;go(6)};
  const deny=()=>ask('Camera blocked','Enable the camera in system settings or use screen practice.',primary('Open settings',4),button('Practice',practice));
  const retry=()=>ask('AR unavailable','The AR service needs an update. Restart the check or use screen practice.',primary('Retry',5),button('Practice',practice));
  const reset=()=>ask('Erase demo data?','Your sample alias, equipment, settings and progress will reset in this tab.',button('Erase and exit',()=>{state=defaults();go(2)},'alert'));
  const join=(host)=>{
    s.host=host;s.ready=s.aligned=false;s.hits=s.score=s.step=0;go(18);
  };
  const resume=()=>{if(s.practice&&pausedFrom===12)return go(12);s.mode=pausedFrom;s.stable=false;s.step=0;go(pausedFrom>=21?19:10)};
  const privacy=()=>{privacyFrom=n;go(30)};
  const equip=()=>{equipFrom=n;go(27)};
  switch(n){
    case 1:
      timer=setTimeout(()=>{if(!modal.open)go(2)},1400);
      return info('Loading the tabletop simulator…','<progress aria-label="Preparing arena" value="76" max="100"></progress>'+
        button('Test startup error',()=>ask('Launch interrupted','Resources were unavailable.',primary('Retry',1))),null);
    case 2:return panel('PULSE<br><em>ARENA</em>','Your table. A floating reactor. One pulse to start.',
      primary('Play as guest  →',3)+button('Help & privacy',privacy,'quiet')+p('Interactive demo · Fictional data, simulated camera and matches.'),null,'Tabletop AR  /  Offline',true);
    case 3:return info('Keep your identity local. Choose a callsign and emblem.',
      input('Callsign','name',s.name)+row(...['Summit','Frost','Kite'].map((a,i)=>choice(['◉ ','◢ ','◇ '][i]+a,s.badge===a,()=>{s.name=$('#name').value;s.badge=a;go(3)})))+
      '<label class="check"><input id="adult" type="checkbox">I am at least 18 years old</label>'+
      primary('Save and continue',()=>{
        let alias=$('#name').value.trim();
        if(!/^[a-z0-9 _-]{2,16}$/i.test(alias)||!/[a-z0-9]/i.test(alias))return warn('Use 2–16 letters, digits, spaces, underscores or hyphens.');
        if(!$('#adult').checked)return warn('This game is for adults only.');
        s.name=alias;go(4);
      }),2);
    case 4:return info('AR uses the rear camera and motion tracking to place objects. This demo never accesses your sensors.',
      primary('Allow in demo',5)+row(button('Deny',deny),button('Practice',practice)),3);
    case 5:return info('AR services ready · Standard graphics tier',
      notice('Simulated compatibility check')+primary('Continue',set('practice',false,6))+row(button('Test unavailable',retry),button('Practice',practice)),4);
    case 6:return info('Use a clear private space. Stay seated or standing in one spot. Only aim at virtual objects.',
      '<label class="check"><input type="checkbox" id="safe">My space is clear and I have permission</label>'+
      row(options(['Reduced motion']),options(['Low flash']))+primary('Enter arena',()=>$('#safe').checked?go(7):warn('Confirm your play area is safe first.')),2);
    case 7:return panel('Welcome, '+name,s.badge+' · Level '+demoLevel().level+' · '+(s.practice?'Screen practice':'Offline guest'),
      (s.practice?primary('Screen practice',()=>{s.score=s.hits=0;go(12)})+button('Set up AR',4):
      primary('Play solo',8)+button('Play together',15))+row(button('Progress',26),button('Equipment',equip),button('Settings',29)),null,'Home  /  Local profile');
    case 8:return info('One player · Offline',[12,13,14,11].map(k=>card(titles[k-1],missions[k],()=>start(k))).join(''));
    case 9:return panel(titles[s.mode-1],missions[s.mode],
      notice('Prism  /  '+s.gear+' · Aim and tap the hologram. This demo ends after three hits.')+
      primary('Scan table',10)+button('Edit equipment',equip),8,'Mission brief');
    case 15:return info('Use trusted private Wi-Fi. Share codes in person. This demo makes no network connections.',
      primary('Create room',16)+button('Join room',17)+button('Test network error',()=>ask('Wi-Fi unavailable','Check local access and retry.',primary('Retry',15))),7,group);
    case 16:return info('Nearby players can discover this room.',
      input('Room name','room',s.room)+row(...['Pulse Duel','Arena Circuit','Team Reactor'].map(m=>choice(m,s.online===m,()=>{s.room=$('#room').value;s.online=m;go(16)})))+
      p((s.online==='Pulse Duel'?'2':'2–4')+' players · Private code 204816')+
      primary('Open private room',()=>{s.room=$('#room').value.trim();s.room?join(true):warn('Enter a room name.')}),15,group);
    case 17:return info('Nearby · Orbit Lab · Code 204816',
      input('Host address','address','192.168.1.8')+input('Six-digit code','pin','204816')+
      primary('Connect',()=>{
        if($('#address').value!=='192.168.1.8'||$('#pin').value!=='204816')return warn('Room unavailable. Check the demo host and code.');
        s.online='Arena Circuit';s.room='Orbit Lab';join(false);
      })+button('Test timeout',()=>ask('Room timed out','Check that all players have the same game version.',primary('Refresh',17))),15,group);
    case 18:return panel(esc(s.room),s.online+' · Invite code 204816',
      '<div class="card"><b>'+name+' · '+(s.host?'Host':'Guest')+'</b>'+p((s.aligned?'Fit 94%':'Unaligned')+' · '+(s.ready?'Ready':'Waiting')+' · '+s.team)+'<b>Nova · '+(s.host?'Guest':'Host')+'</b>'+p('Fit 97% · Ready · 32 ms')+'</div>'+
      row(button('Team setup',20),button('Disconnect',24))+
      (!s.aligned?primary('Align marker',19):!s.ready?primary('Ready',set('ready',true)):primary(s.host?'Start match':'Simulate host start',s.online==='Team Reactor'?22:21)),15,'Lobby  /  Reference 01');
    case 20:return info('Two players · '+(s.online==='Team Reactor'?'Defend together. Pick your emblem.':'Choose a side. Nova takes the opposite one.'),
      row(...['Sun','Tide'].map((t,i)=>choice((i?'◉ ':'△ ')+t,s.team===t,set('team',t))))+
      p(name+' · '+s.team+'  /  Nova · '+(s.team==='Sun'?'Tide':'Sun'))+primary('Confirm teams',18),18,group);
    case 23:return info(s.reason||'Safety pause',
      p('Check the space around you before placing again. Scoring is paused in this simulation.')+
      primary(s.practice&&pausedFrom===12?'Resume':'Recalibrate',resume)+options(['Reduced motion'])+button('Leave match',7),7);
    case 24:return info(esc(s.room)+' · Score held · 15 s rejoin window',
      primary('Retry and realign',()=>{s.step=0;s.aligned=s.ready=false;go(19)})+
      button('Test host exit',()=>ask('Room ended','The host exited. Start another private room.',primary('New room',15)))+
      button('Leave room',7),15,group);
    case 25:
      if(s.practice&&s.active===12)return info('Practice complete · No rewards',
        row(primary('Replay',()=>{s.score=s.hits=0;go(12)}),button('Home',7)));
      const [gain,bonus]=demoAwards[s.active]||[0,0];
      return info((s.active>=21?'Team contribution · Nova 200':'Training complete · 100% accuracy'),
      '<div class="line"><b class="metric">'+(s.score||300)+' pts</b><span>'+(s.active>=21?'Room scores only':'+'+gain+' XP · +'+bonus+' credits')+'</span></div>'+
      p(s.active>=21?'No solo rewards':s.receipt?'Demo round '+s.receipt+' · Counted once':'Sample result · Play to earn credits')+row(primary('Replay',()=>{s.score=s.hits=0;s.stable=false;if(s.active>=21)join(s.host);else go(10)}),button('Home',7))+button('Progress',26));
    case 26:return demoProgress();
    case 27:return info('Cosmetic only · Pick a style to equip.',
      row(...['Tide','Solar','Lilac'].map(g=>choice(g,s.gear===g,set('gear',g))))+
      notice('Equipped · '+s.gear+' / '+s.trail+' / '+s.badge)+
      [[12,'Vesper','gear','Finish Target Lab'],[13,'Orbit','trail','Clear two defense waves'],[14,'Nova','badge','Defeat the Guardian']]
        .map(([mode,item,key,goal])=>s.played.has(mode)?choice(item+' · Earned',s[key]===item,set(key,item)):
          button(item+' · Locked · '+goal,()=>s.practice?go(4):start(mode))).join('')+button('Shop',28),equipFrom);
    case 28:return demoShop();
    case 29:return info('Player preferences · Standard graphics',
      row(...Object.keys(s.options).map(k=>options([k])))+(s.practice?button('Set up AR',4):button('Replay tutorial',()=>start(11)))+button('Help & privacy',privacy)+
      row(button('Defaults',set('options',defaults().options)),button('Reset data',reset,'alert')));
    case 30:return info('Stay still in a clear private space. If tracking drops, improve lighting and scan a textured table again.',
      p('This tab keeps sample settings in memory. No camera capture, account, cloud sync or analytics. Reload to start over.')+
      button('View local data',()=>ask('Local sample',name+' · '+s.gear+' · '+s.badge))+button('Report a problem',()=>ask('Feedback guide','Include your game version and steps to reproduce. Omit room photos, codes and personal details.'))+button('Reset data',reset,'alert'),privacyFrom);
    default:return battle(n);
  }
}
function go(n){
  if(modal.open)modal.close();
  clearTimeout(timer);
  page=n;actions=[];picker.value=String(n);
  document.body.classList.toggle('contrast',state.options['High contrast']);
  document.body.classList.toggle('still',state.options['Reduced motion']);
  document.body.classList.toggle('low-flash',state.options['Low flash']);
  screenRoot.innerHTML=view(n);
  document.title=code(n)+' · '+titles[n-1]+' · Pulse Arena AR';
  screenRoot.focus({preventScroll:true});
  window.scrollTo(0,0);
}
picker.onchange=()=>{
  const n=Number(picker.value);
  state.hits=state.step=state.score=0;
  if(n===21)state.online='Arena Circuit';
  if(n===10)state.mode=12;
  if(n===22)state.online='Team Reactor';
  if(n===12||n===25)state.practice=false;
  if(n===25)state.active=12;
  go(n);
};
document.addEventListener('keydown',e=>{
  if(e.key==='Escape'&&!modal.open&&backTo)dispatch(backTo);
});
document.addEventListener('visibilitychange',()=>{
  if(document.hidden&&[11,12,13,14,21,22].includes(page))pause('App in background');
});
go(1);
