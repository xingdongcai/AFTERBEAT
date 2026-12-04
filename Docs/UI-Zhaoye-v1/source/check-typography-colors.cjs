// Read-only screenshot analysis. Bright glyph interiors test color transfer, not antialias edges.
const fs=require('node:fs'),path=require('node:path'),crypto=require('node:crypto');
const sharp=require('/Users/nova/.cache/codex-runtimes/codex-primary-runtime/dependencies/node/node_modules/sharp');
const captureDir=process.argv[2], output=process.argv[3];
if(!captureDir||!output)throw Error('Usage: node check-typography-colors.cjs capture-directory report.json');
const toLinear=x=>x/255<=.04045?x/3294.6:Math.pow((x/255+.055)/1.055,2.4);
const target=[238,230,216], wronglyLinearized=target.map(x=>Math.round(toLinear(x)*255));
const maxDelta=(a,b)=>Math.max(...a.map((x,i)=>Math.abs(x-b[i])));
// Reference ROIs authored at1600x900, transformed using the runtime centered1920x1080 design canvas.
const regions=[['Title','wordmark',[140,200,310,160]],['Title','selected menu',[160,495,150,55]],['Pause','heading',[120,180,200,100]],['Defeat','heading',[625,200,340,100]],['Victory','heading',[625,200,340,100]]];
(async()=>{const results=[];const sources={};let resolution;for(const [screen,label,referenceBox] of regions){
 const file=path.join(captureDir,screen+'.png'),meta=await sharp(file).metadata();
 if(resolution && (meta.width!==resolution[0]||meta.height!==resolution[1]))throw Error('Mixed capture sizes: '+file);
 resolution=[meta.width,meta.height];
 const scale=Math.min(meta.width/1920,meta.height/1080),ratio=scale/(5/6);
 const offsetX=(meta.width-1920*scale)/2,offsetY=(meta.height-1080*scale)/2;
 const box=[Math.round(offsetX+referenceBox[0]*ratio),Math.round(offsetY+referenceBox[1]*ratio),Math.round(referenceBox[2]*ratio),Math.round(referenceBox[3]*ratio)];
 sources[screen]={sha256:crypto.createHash('sha256').update(fs.readFileSync(file)).digest('hex'),modifiedUtc:fs.statSync(file).mtime.toISOString()};
 const {data,info}=await sharp(file).extract({left:box[0],top:box[1],width:box[2],height:box[3]}).removeAlpha().raw().toBuffer({resolveWithObject:true});
 const colors=[],counts=new Map();for(let i=0;i<data.length;i+=info.channels){const rgb=[data[i],data[i+1],data[i+2]];
 if(rgb[0]>170&&rgb[1]>150&&rgb[2]>120&&rgb[0]>=rgb[1]&&rgb[1]>=rgb[2]){colors.push(rgb);const key=rgb.join(',');counts.set(key,(counts.get(key)||0)+1)}}
 colors.sort((a,b)=>(b[0]+b[1]+b[2])-(a[0]+a[1]+a[2]));const count=Math.max(1,Math.ceil(colors.length*.1)),core=colors.slice(0,count);
 const mean=[0,1,2].map(c=>Number((core.reduce((sum,rgb)=>sum+rgb[c],0)/core.length).toFixed(2)));
 const paperError=maxDelta(mean,target),wrongError=maxDelta(mean,wronglyLinearized);
 results.push({screen,label,physicalRect:box,candidatePixels:colors.length,brightestTenPercentPixels:core.length,coreMean:mean,topColors:[...counts].sort((a,b)=>b[1]-a[1]).slice(0,6),maxChannelErrorToNominalPaper:paperError,maxChannelErrorToWrongLinearDisplay:wrongError,pass:colors.length>100&&paperError<=10&&paperError<wrongError});
 }
 const report={version:'1.4',checkedUtc:new Date().toISOString(),resolution,sources,expectedPaperSrgb:target,wrongLinearAsDisplay:wronglyLinearized,method:'Brightest 10% of warm neutral lettering pixels within glyph-only ROIs mapped through the runtime canvas transform; nominal-paper tolerance 10 allows grain and dry-brush coverage. No claim of per-fragment equality or alpha-edge verification.',regions:results,passed:results.every(r=>r.pass)};
 fs.writeFileSync(output,JSON.stringify(report,null,2)+'\n');console.log(JSON.stringify({passed:report.passed,regions:results.map(({screen,label,coreMean,pass})=>({screen,label,coreMean,pass}))},null,2));
})();
