(() => {
 const stage=document.querySelector('#stage'), viewport=document.querySelector('#viewport');
 const params=new URLSearchParams(location.search);
 if(params.has('capture'))document.body.classList.add('capture');
 let screen='title', guideOrigin='pause', confirmOrigin='pause';
 const known=['title','combat','pause','controls','confirm','world','kit','settings','victory','defeat','quit','end'];
 const key=text=>{const k=document.createElement('kbd');k.textContent=text;return k};
 function hints(pairs){const row=document.createElement('div');row.className='hint-row';for(const [binding,label] of pairs){const pair=document.createElement('span');pair.className='key-hint';pair.append(key(binding),Object.assign(document.createElement('span'),{textContent:label}));row.append(pair)}return row}
 function footer(id,label,pairs){let f=document.querySelector('#'+id+' footer');if(!f){f=document.createElement('footer');document.querySelector('#'+id).append(f)}f.replaceChildren(Object.assign(document.createElement('span'),{textContent:label}),hints(pairs))}
 // One presentation component for all input hints, mirrored by WuxiaGameUi.Key/HintRow.
 footer('title','开始游戏 · 从关卡入口启程',[['↑ ↓','选择'],['Enter','确认']]);
 footer('pause','已暂停',[['↑ ↓','选择'],['Enter','确认'],['Esc','返回游戏']]);
 for(const id of ['victory','defeat'])footer(id,id==='victory'?'此行已毕':'于歇脚处再起',[['R','重新挑战'],['↑ ↓','选择'],['Enter','确认'],['Esc','返回标题']]);
 document.querySelector('.pause-hint').replaceChildren(hints([['Esc','暂停']]));
 for(const id of ['confirm','quit'])document.querySelector('#'+id+' .confirm-card>small').replaceChildren(hints([['← →','选择'],['Enter','确认'],['Esc','取消']]));
 const guideBindings=['W / A / S / D','空格','R','J / 左键','K / 右键','L / 左 Shift'];
 document.querySelectorAll('.control-row').forEach((row,i)=>{const k=key(guideBindings[i]);k.className='control-binding';row.firstElementChild.replaceWith(k)});
 const movementRow=document.querySelector('.control-row');movementRow.classList.add('movement-row');movementRow.lastElementChild.append(hints([['Ctrl','按住并移动，即可跑步。']]));
 const runHint=hints([['Ctrl','按住并移动跑步']]);runHint.classList.add('run-hud-hint');document.querySelector('#combat').append(runHint);
 document.querySelectorAll('kbd').forEach(k=>{if(k.textContent==='Space')k.textContent='空格'});
 for(const [id,label]of[['controls','返回暂停菜单'],['world','返回标题'],['settings','返回']]){
  const content=document.querySelector('#'+id+' .back-button').parentElement;
  const row=hints(id==='settings'?[['↑ ↓','选择'],['← →','调整'],['Esc',label]]:[['Esc',label]]);row.classList.add('page-hints');content.append(row);
 }
 document.querySelectorAll('.back-button>kbd').forEach(k=>k.remove());
 document.querySelectorAll('#stage button[data-action]').forEach(b=>{const k=key('Enter');k.className='confirm-key';k.setAttribute('aria-hidden','true');b.append(k)});
 function fit(){const scale=Math.min(innerWidth/1920,(innerHeight-(document.body.classList.contains('capture')?0:64))/1080);document.documentElement.style.setProperty('--scale',scale);viewport.style.width=1920*scale+'px';viewport.style.height=1080*scale+'px'}
 function options(){return [...document.querySelectorAll('#'+screen+(screen==='settings'?' input[type=range],#settings button[data-action]':' button[data-action]'))]}
 function select(button){options().forEach(x=>{x.classList.remove('selected');x.closest('.volume-row')?.classList.remove('selected')});button?.classList.add('selected');button?.closest('.volume-row')?.classList.add('selected')}
 function show(next){if(!known.includes(next))return;if(document.activeElement.closest('#stage'))document.activeElement.blur();screen=next;stage.dataset.screen=next;document.querySelectorAll('.screen').forEach(x=>{x.classList.toggle('active',x.id===next);x.classList.toggle('underlay',next==='confirm'&&x.id===confirmOrigin);x.inert=x.id!==next});document.querySelectorAll('#review-bar button').forEach(x=>x.classList.toggle('active',x.dataset.screen===next));select(options()[0]);const back=guideOrigin==='title'?'返回标题':'返回暂停菜单';document.querySelector('#guide-back-label').textContent=back;document.querySelector('#controls .page-hints .key-hint>span').textContent=back;window.previewState={screen,guideOrigin,confirmOrigin};}
 document.addEventListener('click',e=>{const b=e.target.closest('button');if(!b)return;if(b.dataset.screen){if(b.dataset.screen==='controls')guideOrigin='pause';show(b.dataset.screen);return;}switch(b.dataset.action){case 'start':case 'resume':show('combat');break;case 'guide':guideOrigin=screen==='title'?'title':'pause';show('controls');break;case 'back':show(guideOrigin);break;case 'world':show('world');break;case 'world-back':case 'title':show('title');break;case 'settings':show('settings');break;case 'settings-back':show('pause');break;case 'quit':show('quit');break;case 'quit-cancel':case 'quit-end':show(b.dataset.action==='quit-end'?'end':'title');break;case 'confirm':confirmOrigin=screen;show('confirm');break;case 'cancel':show(confirmOrigin);break;}});
 document.addEventListener('pointerover',e=>{const b=e.target.closest('#stage button[data-action],#settings input');if(b)select(b)});
 document.addEventListener('focusin',e=>{if(e.target.matches('#stage button[data-action],#settings input'))select(e.target)});
 document.addEventListener('keydown',e=>{
  if(e.key==='Escape'){
   e.preventDefault();if(screen==='combat')show('pause');else if(screen==='pause')show('combat');else if(screen==='controls')show(guideOrigin);else if(screen==='confirm')show(confirmOrigin);else if(screen==='settings')show('pause');else if(screen==='quit')show('title');else if(screen==='world'||screen==='kit')show('title');else if(screen==='victory'||screen==='defeat'){confirmOrigin=screen;show('confirm')}
  }else if(e.key.toLowerCase()==='r'&&['combat','victory','defeat'].includes(screen)){e.preventDefault();show('combat')}
  else if(['ArrowUp','ArrowDown','ArrowLeft','ArrowRight'].includes(e.key)){
   const buttons=options();if(!buttons.length)return;const current=buttons.find(x=>x.classList.contains('selected'));e.preventDefault();
   if(['ArrowLeft','ArrowRight'].includes(e.key)&&screen==='settings'&&current?.matches('input')){current.value=Math.min(100,Math.max(0,+current.value+(e.key==='ArrowRight'?5:-5)));current.dispatchEvent(new Event('input',{bubbles:true}));return}
   if(['ArrowLeft','ArrowRight'].includes(e.key)&&!['confirm','quit'].includes(screen))return;
   let index=buttons.indexOf(current);index=(index+(['ArrowUp','ArrowLeft'].includes(e.key)?-1:1)+buttons.length)%buttons.length;select(buttons[index]);buttons[index].focus({preventScroll:true});
  }else if(e.key==='Enter'){e.preventDefault();options().find(x=>x.classList.contains('selected')&&x.matches('button'))?.click()}
 });
 document.addEventListener('input',e=>{if(e.target.matches('input[type=range]'))e.target.nextElementSibling.textContent=e.target.value+'%'});window.setScreen=show;window.addEventListener('resize',fit);fit();show(params.get('screen')||'title');
})();
