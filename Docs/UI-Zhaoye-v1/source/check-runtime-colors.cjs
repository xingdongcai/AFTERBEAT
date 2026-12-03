// Read-only screenshot/source comparison. No Unity process or image files are modified.
const fs=require('node:fs'),path=require('node:path');
const sharp=require('/Users/nova/.cache/codex-runtimes/codex-primary-runtime/dependencies/node/node_modules/sharp');
const root=path.resolve(__dirname,'..');
const captureDir=process.argv[2];
if(!captureDir)throw new Error('Pass the folder containing Title.png and Gameplay.png');
async function read(file){const r=await sharp(file).removeAlpha().raw().toBuffer({resolveWithObject:true});return {data:r.data,width:r.info.width,height:r.info.height,channels:r.info.channels}}
function pixel(image,x,y){x=Math.min(image.width-1,Math.max(0,Math.round(x)));y=Math.min(image.height-1,Math.max(0,Math.round(y)));return [...image.data.subarray((y*image.width+x)*image.channels,(y*image.width+x)*image.channels+3)]}
function medianPatch(image,x,y){const channels=[[],[],[]];for(let j=-2;j<=2;j++)for(let i=-2;i<=2;i++)pixel(image,x+i,y+j).forEach((v,c)=>channels[c].push(v));return channels.map(a=>a.sort((x,y)=>x-y)[12])}
function layout(image){const scale=Math.min(image.width/1920,image.height/1080);return{scale,x:(image.width-1920*scale)/2,y:(image.height-1080*scale)/2}}
const delta=(a,b)=>Math.max(...a.map((v,i)=>Math.abs(v-b[i])));
(async()=>{
 const title=await read(path.join(captureDir,'Title.png')),game=await read(path.join(captureDir,'Gameplay.png')),source=await read(path.join(root,'art/title-background.png'));
 const t=layout(title),g=layout(game),expectedRed=[152,47,49];
 const observedRed=medianPatch(game,g.x+960*g.scale,g.y+171*g.scale);
 const cover=Math.max(1920/source.width,1080/source.height),cropX=(source.width*cover-1920)/2,cropY=(source.height*cover-1080)/2;
 const samples=[[850,120],[920,300],[1480,650],[1200,100],[1720,850]].map(([x,y])=>{
   const original=medianPatch(source,(x+cropX)/cover,(y+cropY)/cover),captured=medianPatch(title,t.x+x*t.scale,t.y+y*t.scale);
   return{designPoint:[x,y],original,captured,maxChannelError:delta(original,captured)};
 });
 const report={capturedAt:new Date().toISOString(),titleResolution:[title.width,title.height],gameplayResolution:[game.width,game.height],bossRed:{expected:expectedRed,observed:observedRed,maxChannelError:delta(expectedRed,observedRed),pass:delta(expectedRed,observedRed)<=3},titleSamples:samples,titleBackgroundPass:samples.every(x=>x.maxChannelError<=5)};
 if(t.x>4){report.pillarbox={expected:[37,40,45],observed:pixel(title,t.x/2,title.height/2)};report.pillarbox.pass=delta(report.pillarbox.expected,report.pillarbox.observed)<=3}
 fs.writeFileSync(path.join(root,'source/standalone-color-check.json'),JSON.stringify(report,null,2)+'\n');console.log(JSON.stringify(report,null,2));
})();
