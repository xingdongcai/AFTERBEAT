const fs=require('node:fs');
const path=require('node:path');
const root=path.resolve(__dirname,'..');
const bundled='/Users/nova/.cache/codex-runtimes/codex-primary-runtime/dependencies/node/node_modules';
const sharp=require(path.join(bundled,'sharp'));
const {chromium}=require(path.join(bundled,'playwright'));
(async()=>{
  if(!process.argv.includes('--screens-only'))for(const f of fs.readdirSync(path.join(root,'assets')).filter(x=>x.endsWith('.svg'))){await sharp(path.join(root,'assets',f)).png().toFile(path.join(root,'assets',f.replace('.svg','.png')))}
  const browser=await chromium.launch({headless:true,channel:'chrome'});
  const page=await browser.newPage({viewport:{width:1920,height:1080},deviceScaleFactor:1});
  const errors=[];page.on('pageerror',e=>errors.push(e.message));
  await page.goto('file://'+path.join(root,'index.html')+'?capture=1');
  await page.evaluate(()=>document.fonts.ready);
  const screens=['title','combat','pause','controls','confirm','world','kit','settings','quit','victory','defeat'];
  const hintAudit=[];
  for(let i=0;i<screens.length;i++){
    await page.evaluate(screen=>window.setScreen(screen),screens[i]);
    hintAudit.push(await page.evaluate(()=>({screen:window.previewState.screen,keys:[...document.querySelectorAll('.screen.active kbd')].filter(k=>k.getBoundingClientRect().width>0).map(k=>{const r=k.getBoundingClientRect();return{text:k.textContent,font:getComputedStyle(k).fontFamily,height:r.height,inBounds:r.left>=0&&r.right<=1920&&r.top>=0&&r.bottom<=1080}})})));
    await page.screenshot({path:path.join(root,'screens',String(i+1).padStart(2,'0')+'-'+screens[i]+'.png')});
  }
  const check=async(expected)=>{const state=await page.evaluate(()=>window.previewState.screen);if(state!==expected)throw new Error(`Expected ${expected}; got ${state}`)};
  await page.evaluate(()=>window.setScreen('title'));
  await page.click('#title [data-action=start]');await check('combat');
  await page.keyboard.press('Escape');await check('pause');
  await page.click('#pause [data-action=guide]');await check('controls');
  await page.keyboard.press('Escape');await check('pause');
  await page.click('#pause [data-action=confirm]');await check('confirm');
  await page.keyboard.press('Escape');await check('pause');
  await page.click('#pause [data-action=confirm]');await page.click('#confirm [data-action=title]');await check('title');
  await page.click('#title [data-action=guide]');await page.keyboard.press('Escape');await check('title');
  await page.click('#title [data-action=world]');await check('world');await page.keyboard.press('Escape');await check('title');
  await page.evaluate(()=>document.activeElement.blur());await page.keyboard.press('Enter');await check('combat');
  await page.keyboard.press('Escape');await page.click('#pause [data-action=settings]');await check('settings');await page.keyboard.press('Escape');await check('pause');
  await page.evaluate(()=>window.setScreen('title'));await page.click('#title [data-action=quit]');await check('quit');await page.keyboard.press('Escape');await check('title');
  for(const result of ['victory','defeat']){
    await page.evaluate(s=>window.setScreen(s),result);await page.keyboard.press('Escape');await check('confirm');await page.keyboard.press('Escape');await check(result);
    await page.keyboard.press('r');await check('combat');
    await page.evaluate(s=>window.setScreen(s),result);await page.keyboard.press('Enter');await check('combat');
    await page.evaluate(s=>window.setScreen(s),result);await page.keyboard.press('ArrowDown');await page.keyboard.press('Enter');await check('confirm');
    await page.keyboard.press('r');await check('confirm');
    await page.keyboard.press('Enter');await check(result);
    await page.keyboard.press('Escape');await page.keyboard.press('ArrowRight');await page.keyboard.press('Enter');await check('title');
  }
  await page.evaluate(()=>window.setScreen('settings'));await page.keyboard.press('ArrowLeft');
  if(await page.inputValue('#settings input')!=='95')throw new Error('Volume left arrow must adjust by 5');
  if(hintAudit.some(s=>s.keys.some(k=>!k.inBounds||!k.font.includes('NotoUI')||![40,52].includes(k.height))))throw new Error('Input hint visual contract failed: '+JSON.stringify(hintAudit));
  if(errors.length)throw new Error(errors.join('\n'));
  const tiles=[];for(let i=0;i<6;i++){tiles.push({input:await sharp(path.join(root,'screens',String(i+1).padStart(2,'0')+'-'+screens[i]+'.png')).resize(768,432).toBuffer(),left:(i%2)*784+16,top:Math.floor(i/2)*448+16})}
  await sharp({create:{width:1584,height:1360,channels:3,background:'#151719'}}).composite(tiles).png().toFile(path.join(root,'screens','00-overview.png'));
  fs.writeFileSync(path.join(root,'source','preview-verification.json'),JSON.stringify({version:'1.4',resolution:[1920,1080],screens,checks:['title start → combat','Esc combat → pause','guide → Esc returns origin','confirm default cancel','Esc confirmation → pause','return title → title','title guide returns title','story Esc returns title','Enter activates selected button','settings Esc returns pause','quit Esc returns title','both result screens: R and Enter restart','both result screens: Esc opens confirmation; cancel returns result','both result screens: arrows + Enter return via confirmation','R does not bypass confirmation','settings left arrow adjusts by 5','all visible keycaps use NotoUI, 40/52 height, within screen bounds'],hintAudit,pageErrors:errors},null,2)+'\n');
  await page.goto('file://'+path.join(root,'按键提示规范.html'));await page.evaluate(()=>document.fonts.ready);
  await page.screenshot({path:path.join(root,'screens','12-input-hint-spec.png')});
  await browser.close();console.log('Exported 11 screens, overview and input-hint specification; navigation and keycap checks passed.');
})();
