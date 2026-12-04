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
const linear=Array.from({length:256},(_,x)=>x/255<=.04045?x/3294.6:Math.pow((x/255+.055)/1.055,2.4));
const encode=x=>Math.round(255*(x<=.0031308?12.92*x:1.055*Math.pow(x,1/2.4)-.055));
// Predict the GPU's sRGB decode -> bilinear sampling -> sRGB framebuffer encode.
// Compare identical screenshot pixel footprints, not 5x5 patches at different resolutions.
function filteredPixel(source,x,y){
 const x0=Math.floor(x),y0=Math.floor(y),dx=x-x0,dy=y-y0;
 return [0,1,2].map(c=>{let value=0;for(let j=0;j<2;j++)for(let i=0;i<2;i++)value+=linear[pixel(source,x0+i,y0+j)[c]]*(i?dx:1-dx)*(j?dy:1-dy);return encode(value)});
}
function filteredMedian(expected,x,y){const values=[[],[],[]];x=Math.round(x);y=Math.round(y);for(let j=-2;j<=2;j++)for(let i=-2;i<=2;i++)expected(x+i,y+j).forEach((v,c)=>values[c].push(v));return values.map(a=>a.sort((a,b)=>a-b)[12])}
(async()=>{
 const title=await read(path.join(captureDir,'Title.png')),game=await read(path.join(captureDir,'Gameplay.png')),source=await read(path.join(root,'art/title-background.png'));
 const t=layout(title),g=layout(game),expectedRed=[152,47,49];
 const observedRed=medianPatch(game,g.x+960*g.scale,g.y+171*g.scale);
 const cover=Math.max(1920/source.width,1080/source.height),cropX=(source.width*cover-1920)/2,cropY=(source.height*cover-1080)/2;
 // DrawTexture snaps the physical destination boundaries to screen pixels. At
 // 1920x929 the canvas rect is x=134.222,width=1651.556 but rasterizes at x=134,width=1652.
 // Retain the unsnapped values in the report; matching pixel footprints is not a tolerance change.
 const rasterRect={x:Math.round(t.x),y:Math.round(t.y),width:Math.round(t.x+1920*t.scale)-Math.round(t.x),height:Math.round(t.y+1080*t.scale)-Math.round(t.y)};
 const expected=(x,y)=>filteredPixel(source,((x+.5-rasterRect.x)/rasterRect.width*1920+cropX)/cover-.5,((y+.5-rasterRect.y)/rasterRect.height*1080+cropY)/cover-.5);
 const samples=[[850,120],[920,300],[1480,650],[1200,100],[1720,850]].map(([x,y])=>{
   const original=medianPatch(source,(x+cropX)/cover,(y+cropY)/cover),captured=medianPatch(title,t.x+x*t.scale,t.y+y*t.scale);
   const expectedFiltered=filteredMedian(expected,t.x+x*t.scale,t.y+y*t.scale);
   return{designPoint:[x,y],originalUnfilteredPatch:original,expectedFiltered,captured,maxChannelError:delta(expectedFiltered,captured)};
 });
 let maxError=0,totalError=0,pixelCount=0,channelsOverTolerance=0;
 // Right-hand background contains no UI overlays above design y=900 (title footer ink wash begins at 935).
 for(let y=Math.ceil(t.y);y<t.y+900*t.scale;y+=2)for(let x=Math.ceil(t.x+768*t.scale);x<t.x+1920*t.scale;x+=2){
   const want=expected(x,y),got=pixel(title,x,y);pixelCount++;
   want.forEach((v,c)=>{const error=Math.abs(v-got[c]);maxError=Math.max(maxError,error);totalError+=error;if(error>5)channelsOverTolerance++});
 }
 const sourceStats={title:fs.statSync(path.join(captureDir,'Title.png')).mtime.toISOString(),gameplay:fs.statSync(path.join(captureDir,'Gameplay.png')).mtime.toISOString()};
 const region={designRect:[768,0,1152,900],physicalPixelStride:2,pixelCount,maxChannelError:maxError,meanChannelError:totalError/(pixelCount*3),channelsOverTolerance,pass:maxError<=5};
 const report={checkedAt:new Date().toISOString(),captureModifiedAt:sourceStats,canvasRect:{x:t.x,y:t.y,width:1920*t.scale,height:1080*t.scale},rasterRect,samplingMethod:'Source PNG sampled at screenshot pixel centers with pixel-snapped destination boundaries, centered ScaleAndCrop, sRGB decode + bilinear filtering + sRGB encode; original unfiltered patch retained for comparison. Tolerances unchanged: image 5, solid fill 3.',titleResolution:[title.width,title.height],gameplayResolution:[game.width,game.height],bossRed:{expected:expectedRed,observed:observedRed,maxChannelError:delta(expectedRed,observedRed),pass:delta(expectedRed,observedRed)<=3},titleSamples:samples,titleBackgroundRegion:region,titleBackgroundPass:samples.every(x=>x.maxChannelError<=5)&&region.pass};
 if(t.x>4){report.pillarbox={expected:[20,22,24],observed:pixel(title,t.x/2,title.height/2)};report.pillarbox.pass=delta(report.pillarbox.expected,report.pillarbox.observed)<=3}
 fs.writeFileSync(process.argv[3]||path.join(root,'source/standalone-color-check.json'),JSON.stringify(report,null,2)+'\n');console.log(JSON.stringify(report,null,2));
})();
