let pdfjs,viewerWorker,viewerPromise,editorPromise;
function ensureViewer(){return viewerPromise??=(async()=>{pdfjs=await import('./vendor/build/pdf.mjs');pdfjs.GlobalWorkerOptions.workerSrc='./vendor/build/pdf.worker.mjs';viewerWorker=new pdfjs.PDFWorker();await viewerWorker.promise;})();}
function ensureEditor(){return editorPromise??=new Promise((resolve,reject)=>{const script=document.createElement('script');script.src='vendor/pdf-lib.min.js';script.onload=()=>{({PDFDocument,pushGraphicsState,popGraphicsState,concatTransformationMatrix,drawObject}=window.PDFLib);resolve();};script.onerror=()=>{editorPromise=null;reject(Error('Could not load the PDF writer.'));};document.head.append(script);});}
const $ = id => document.getElementById(id);
let PDFDocument,pushGraphicsState,popGraphicsState,concatTransformationMatrix,drawObject;
let saveHandle=null, downloadName='', signatureDb;
const state = { pdf:null, readOnly:false, canPrint:false, bytes:null, pages:[], sources:new Map(), page:1, viewport:null, scale:1, items:[], selected:null, editingText:null, tool:'select', history:[], cursor:0, saved:'', busy:false, rendering:false, path:'', name:'', signatures:[], clipboard:null, pendingSplit:null, mergeAt:null, defaults:{size:16,color:'#183b4e',bold:false,dir:'ltr',align:'left',lineWidth:2,outline:'#183b4e',fill:'#dcefe7',transparent:true} };
let renderTask, renderGeneration=0, historyTimer, toastTimer, drag, uid=0;
const overlay=$('overlayCanvas'), overlayContext=overlay.getContext('2d');
const clone = x => JSON.parse(JSON.stringify(x));
const selected = () => state.items.find(item => item.id === state.selected);
const currentItems = () => state.items.filter(item => item.page === state.page);
const isInput = el => el?.matches('input,textarea,select,[contenteditable]');
const imageCache = new Map();
const inlineText=document.createElement('textarea');inlineText.className='inline-text';inlineText.id='inlineText';inlineText.setAttribute('aria-label','Edit text on the page');inlineText.spellcheck=false;inlineText.hidden=true;$('pageWrap').append(inlineText);
const textLayer=document.createElement('div');textLayer.className='textLayer';$('pageWrap').append(textLayer);let textTask,zoomAnchor=null,selectingPdf=false;
let pinch=null,pendingTap=null,suppressTouchEdits=false;
const snapshot=()=>JSON.stringify({items:state.items,pages:state.pages});
const pageCount=()=>state.pages.length;
async function pageInfo(number=state.page){const entry=state.pages[number-1];if(!entry)throw Error('Page not found.');const proxy=await state.sources.get(entry.source).pdf.getPage(entry.index+1);return {entry,proxy,rotation:(proxy.rotate+entry.rotation+360)%360};}
const pdfOptions=bytes=>({worker:viewerWorker,data:bytes.slice(),cMapUrl:'./vendor/cmaps/',cMapPacked:true,standardFontDataUrl:'./vendor/standard_fonts/',wasmUrl:'./vendor/wasm/',isEvalSupported:false,enableXfa:false});

function toast(message,error=false) { clearTimeout(toastTimer); $('toast').textContent=message; $('toast').classList.toggle('error',error); $('toast').hidden=false; toastTimer=setTimeout(()=>$('toast').hidden=true,error?9000:4200); }
function busy(value,message='Working…') { state.busy=value; $('busy').hidden=!value; $('busyText').textContent=message; }
const hasEdits=()=>!!state.pdf&&!state.readOnly&&snapshot()!==state.saved;
function dirty() { $('saveStatus').textContent=state.readOnly?'READ ONLY':hasEdits()?'Unsaved changes':''; }
function commit() { clearTimeout(historyTimer); const current=snapshot(); if(state.history[state.cursor]!==current) { state.history.splice(state.cursor+1); state.history.push(current); if(state.history.length>45)state.history.shift(); state.cursor=state.history.length-1; } dirty(); updateHistory(); }
function updateHistory() { $('undo').disabled=state.cursor<=0; $('redo').disabled=state.cursor>=state.history.length-1; }
async function undo(delta) { if(!state.pdf||state.busy)return; commit(); const next=state.cursor+delta; if(next<0||next>=state.history.length)return;const previousPages=JSON.stringify(state.pages),wasEditing=state.editingText;state.cursor=next;const saved=JSON.parse(state.history[next]);state.items=saved.items;state.pages=saved.pages;state.page=Math.min(state.page,pageCount());if(!selected())state.selected=null;if(!selected()||selected().type!=='text')endText();dirty();updateHistory();syncPanel();if(JSON.stringify(state.pages)!==previousPages){endText();await renderPage();}else{redraw();if(wasEditing&&selected()?.type==='text')startText(selected(),false);} }
function edit(mutator,continuous=false) { const item=selected(); if(!item)return; mutator(item); redraw(); dirty(); if(continuous){clearTimeout(historyTimer);historyTimer=setTimeout(commit,400);}else commit(); }
function setTool(tool) { if(state.busy||(state.readOnly&&tool!=='select'))return;endText();state.tool=tool; document.querySelectorAll('[data-tool]').forEach(b=>b.classList.toggle('active',b.dataset.tool===tool)); textLayer.classList.toggle('inactive',tool!=='select'||state.readOnly);overlay.style.cursor=tool==='select'?'default':tool==='text'?'text':'crosshair'; const hints={select:'Select an element to move, copy or resize it.',text:'Click and type. The text box grows with your text.',check:'Click the page to place a checkmark.',line:'Drag to draw a line. Hold Shift for a horizontal line.',rect:'Drag a rectangle. Hold Shift for a square.',ellipse:'Drag an ellipse. Hold Shift for a circle.'}; $('hint').textContent=state.pdf?hints[tool]:'Open a PDF to get started.';syncPanel();showImageHandles(selected()); }
function choose(id,focusText=false) {endText();state.selected=id;syncPanel();redraw();if(focusText&&selected()?.type==='text')startText(selected());}
function syncPanel() {
  const item=selected(), type=item?.type;
  const defaults=!item&&!state.readOnly;
  $('canvasArea').classList.toggle('reader-mode',state.tool==='select'&&!item);
  $('mobileEdit').disabled=!state.pdf||state.readOnly;
  $('mobileProperties').disabled=!state.pdf||state.readOnly;
  const activeTool=document.querySelector(`[data-tool="${state.tool}"]`);
  $('mobileEdit').setAttribute('aria-label',state.tool==='select'?'Editing tools':'Editing tools: '+activeTool?.textContent.trim());
  $('panelTitle').textContent=({text:'Text properties',check:'Checkmark properties',line:'Line properties',image:'Image properties',signature:'Signature properties',rect:'Rectangle properties',ellipse:'Ellipse properties'})[type||state.tool] || 'Document tools';
  $('panelHint').textContent=isImage(item)?'Drag a corner to resize proportionally, an edge to stretch, or the dot to rotate.':canRotate(item)?'Drag the top dot to rotate or the corner to resize.':item?(type==='text'?'Double-click to type directly on the page. The box grows as you type.':'Drag to move. Use the corner handle to resize.'):(state.pdf?'Choose a tool, or select an existing element to adjust it.':'Open a PDF, choose a tool, and click on the page to add your mark.');
  $('textProperties').hidden=!defaults&&type!=='text'; $('textContentFields').hidden=type!=='text'; $('markProperties').hidden=!defaults&&!['text','check','line'].includes(type); $('lineProperties').hidden=type!=='line'; $('imageProperties').hidden=!['image','signature'].includes(type); $('selectionActions').hidden=!item;
  const pageItems=item?currentItems():[];
  const layer=pageItems.indexOf(item);
  $('bringToFront').disabled=layer<0||layer===pageItems.length-1;
  $('moveToBack').disabled=layer<=0;
  const shape=defaults||['rect','ellipse'].includes(type)||['rect','ellipse'].includes(state.tool);$('shapeProperties').hidden=!shape;
  if(shape){const settings=['rect','ellipse'].includes(type)?item:state.defaults;$('shapeOutline').value=settings.outline;$('shapeFill').value=settings.fill;$('transparentFill').checked=settings.transparent;$('shapeFill').disabled=settings.transparent;$('shapeWidth').value=settings.lineWidth;}
  if(type==='text') {
    $('textValue').value=item.text;$('textValue').dir=item.dir;$('textValue').style.textAlign=item.align;
  }
  if(defaults||type==='text') {
    const text=item||state.defaults;
    $('fontSize').value=text.size;$('direction').value=text.dir;
    $('bold').classList.toggle('active',text.bold);
    $('bold').setAttribute('aria-pressed',String(text.bold));
    for(const button of document.querySelectorAll('[data-align]'))
      button.classList.toggle('active',button.dataset.align===text.align);
  }
  const ink=(item||state.defaults).color;
  if(ink){$('color').value=ink;$('colorValue').textContent=ink;}
  if(type==='line')$('lineWidth').value=item.lineWidth;
}
async function openDocument(message) {
  busy(true,'Opening PDF…'); let nextPdf;
  try {
    const bytes=message.bytes;
    await ensureViewer();
    const loading=pdfjs.getDocument(pdfOptions(bytes));let protectedFile=false;loading.onPassword=()=>{protectedFile=true;loading.destroy();};
    try{nextPdf=await loading.promise;}catch(error){if(protectedFile)throw Error('Password-protected PDF');throw error;}
    const permissions=await nextPdf.getPermissions();
    if(nextPdf.isPureXfa)throw Error('XFA PDFs are not supported.');
    await nextPdf.getPage(1);
    if(renderTask){renderTask.cancel();try{await renderTask.promise;}catch{}}
    const previous=[...state.sources.values()];endText();
    const pages=Array.from({length:nextPdf.numPages},(_,index)=>({source:'primary',index,rotation:0}));
    Object.assign(state,{pdf:nextPdf,readOnly:permissions!==null,canPrint:permissions===null||permissions.has(pdfjs.PermissionFlag.PRINT),printScale:permissions===null||permissions.has(pdfjs.PermissionFlag.PRINT_HIGH_QUALITY)?2:1.5,bytes,sources:new Map([['primary',{pdf:nextPdf,bytes}]]),pages,page:1,items:[],selected:null,history:[],cursor:0,path:message.path,name:message.name});
    const initial=snapshot();
    state.saved=message.isNew?null:initial;state.history=[initial];
    document.body.classList.add('has-pdf');
    saveHandle=message.handle??null;
    downloadName=message.isNew||saveHandle?message.name:outputName(message.name,'edited');
    placeMobilePanels();
    for(const button of document.querySelectorAll('button[data-tool]'))button.disabled=state.readOnly&&button.dataset.tool!=='select';
    for(const id of ['signature','image','mergePDF','deletePages','extractPages'])$(id).disabled=state.readOnly;
    textLayer.classList.toggle('restricted',state.readOnly);
    imageCache.clear(); clearTimeout(historyTimer);
    for(const source of previous)await source.pdf.loadingTask.destroy();
    $('filename').textContent=message.name; $('filename').title=message.path; $('welcome').hidden=true; $('pageWrap').hidden=false; $('documentBar').hidden=false; $('save').disabled=state.readOnly; $('saveAs').disabled=state.readOnly; $('print').disabled=!state.canPrint;
    for(const id of ['pageNumber','zoom','zoomIn','zoomOut','fit','rotateQuick','rotateQuickLeft'])$(id).disabled=false; $('pageTotal').textContent=state.pdf.numPages; $('pageNumber').max=state.pdf.numPages;
    state.tool='select';await renderPage(); syncPanel(); updateHistory(); dirty();
  } catch(error) {
    const encrypted=/encrypt|password/i.test(error.message);
    toast(encrypted?'Password-protected PDFs are not supported. Open an unlocked copy.':'Could not open this PDF. '+error.message,true);
    if(nextPdf&&nextPdf!==state.pdf)await nextPdf.loadingTask.destroy();
  } finally { busy(false);setTool('select'); }
}
async function renderPage() {
  if(!state.pdf)return;
  const generation=++renderGeneration; state.rendering=true;
  try {
    if(renderTask){renderTask.cancel();try{await renderTask.promise;}catch{}}
    textTask?.cancel();textLayer.replaceChildren();imageHandles.hidden=true;
    const {proxy:page,rotation}=await pageInfo(); if(generation!==renderGeneration)return;
    const base=page.getViewport({scale:1,rotation}); const area=$('canvasArea'), zoom=$('zoom').value;
    const inset=getComputedStyle(area);
    const width=area.clientWidth-parseFloat(inset.paddingLeft)-parseFloat(inset.paddingRight)-2;
    const height=area.clientHeight-parseFloat(inset.paddingTop)-parseFloat(inset.paddingBottom)-2;
    let scale=zoom==='fit'?Math.min(width/base.width,height/base.height):zoom==='width'?width/base.width:Number(zoom);
    scale=Math.max(.1,Math.min(3,scale)); state.viewport=base; state.scale=scale;
    const viewport=page.getViewport({scale,rotation}); const ratio=Math.min(devicePixelRatio||1,2,8192/Math.max(viewport.width,viewport.height));
    const wrap=$('pageWrap');wrap.style.transform='';wrap.style.setProperty('--scale-factor',scale);wrap.style.setProperty('--total-scale-factor',scale*page.userUnit);wrap.style.setProperty('--user-unit',page.userUnit); wrap.style.width=viewport.width+'px'; wrap.style.height=viewport.height+'px';
    if(zoomAnchor||zoom==='fit'||zoom==='width')wrap.style.marginTop=wrap.style.marginBottom='';
    for(const canvas of [$('pdfCanvas'),overlay]) {canvas.width=Math.ceil(viewport.width*ratio);canvas.height=Math.ceil(viewport.height*ratio);canvas.style.width=viewport.width+'px';canvas.style.height=viewport.height+'px';}
    if(zoomAnchor) {
      const anchor=zoomAnchor;
      zoomAnchor=null;
      const rect=wrap.getBoundingClientRect();
      area.scrollLeft+=rect.left+anchor.x*scale-anchor.clientX;
      const top=area.scrollTop+rect.top+anchor.y*scale-anchor.clientY;
      // The taller viewer can run out of scroll room before reaching the zoom anchor.
      if(top<0)wrap.style.marginTop=Math.ceil(-top)+'px';
      if(top>area.scrollHeight-area.clientHeight) {
        const pageBottom=wrap.offsetTop+wrap.offsetHeight+parseFloat(inset.paddingBottom);
        wrap.style.marginBottom=Math.max(0,Math.ceil(area.clientHeight+top-pageBottom))+'px';
      }
      area.scrollTop=Math.max(0,top);
    }
    let textPromise;
    if(!state.readOnly) {
      textTask=new pdfjs.TextLayer({textContentSource:page.streamTextContent(),container:textLayer,viewport});
      textPromise=textTask.render();
    }
    renderTask=page.render({canvasContext:$('pdfCanvas').getContext('2d'),viewport,transform:[ratio,0,0,ratio,0,0],background:'#ffffff'});
    await Promise.all([renderTask.promise,textPromise]); if(generation!==renderGeneration)return;
    $('pageNumber').value=state.page; $('prev').disabled=state.page<=1; $('next').disabled=state.page>=pageCount();$('pageTotal').textContent=pageCount();$('pageNumber').max=pageCount();
    $('dimensions').textContent=Math.round(scale*100)+'% · '+pageCount()+' page'+(pageCount()===1?'':'s');updatePageSummary();
    redraw();
  } catch(error){if(error.name!=='RenderingCancelledException')toast('Could not render this page: '+error.message,true);} finally {if(generation===renderGeneration)state.rendering=false;}
}
async function navigate(page) { if(!state.pdf||state.busy||state.rendering)return; const next=Math.max(1,Math.min(pageCount(),Math.floor(page)||1)); if(next===state.page){$('pageNumber').value=next;return;}endText();commit(); state.page=next; state.selected=null; syncPanel(); $('canvasArea').scrollTo(0,0); await renderPage(); }

function wrapText(ctx,text,width) {
  const lines=[];
  for(const paragraph of text.replace(/\r/g,'').split('\n')) {
    if(!paragraph){lines.push('');continue;}
    const words=paragraph.match(/\S+\s*|\s+/gu)||['']; let line='';
    for(let word of words) {
      if(line&&ctx.measureText(line+word.trimEnd()).width>width){lines.push(line.trimEnd());line='';}
      if(ctx.measureText(word.trimEnd()).width<=width){line+=word;continue;}
      // Break exceptionally long words without dropping any characters.
      for(const char of [...word]) {if(line&&ctx.measureText(line+char).width>width){lines.push(line);line='';}line+=char;}
    }
    lines.push(line.trimEnd());
  }
  return lines;
}
function drawItem(ctx,item) {
  ctx.save();
  if(item.angle){ctx.translate(item.x+item.w/2,item.y+item.h/2);ctx.rotate(item.angle*Math.PI/180);item={...item,x:-item.w/2,y:-item.h/2};}
  ctx.save(); ctx.strokeStyle=item.color||'#183b4e'; ctx.fillStyle=item.color||'#183b4e'; ctx.lineCap='round'; ctx.lineJoin='round';
  if(item.type==='text') {
    ctx.beginPath();ctx.rect(item.x,item.y,item.w,item.h);ctx.clip();
    ctx.font=(item.bold?'600 ':'400 ')+item.size+'px Arial';ctx.direction=item.dir;ctx.textAlign=item.align;ctx.textBaseline='alphabetic';
    const lines=wrapText(ctx,item.text,Math.max(1,item.w));const x=item.align==='right'?item.x+item.w:item.align==='center'?item.x+item.w/2:item.x;
    const lineHeight=item.size*1.35;
    const m=ctx.measureText('Mg'),ascent=m.fontBoundingBoxAscent??item.size*.9,descent=m.fontBoundingBoxDescent??item.size*.2,baseline=ascent+(lineHeight-ascent-descent)/2;
    for(let i=0;i<lines.length;i++){const y=item.y+baseline+i*lineHeight;ctx.fillText(lines[i],x,y);}
  } else if(item.type==='check') {
    ctx.lineWidth=Math.max(1.4,item.w*.09);ctx.beginPath();ctx.moveTo(item.x+item.w*.16,item.y+item.h*.53);ctx.lineTo(item.x+item.w*.40,item.y+item.h*.76);ctx.lineTo(item.x+item.w*.86,item.y+item.h*.18);ctx.stroke();
  } else if(item.type==='line') {
    ctx.lineWidth=item.lineWidth;ctx.beginPath();ctx.moveTo(item.x,item.y+(item.flip?item.h:0));ctx.lineTo(item.x+item.w,item.y+(item.flip?0:item.h));ctx.stroke();
  } else if(['rect','ellipse'].includes(item.type)) {
    const inset=item.lineWidth/2;ctx.lineWidth=item.lineWidth;ctx.strokeStyle=item.outline;ctx.fillStyle=item.fill;ctx.beginPath();
    if(item.type==='ellipse')ctx.ellipse(item.x+item.w/2,item.y+item.h/2,Math.max(.1,item.w/2-inset),Math.max(.1,item.h/2-inset),0,0,Math.PI*2);
    else ctx.rect(item.x+inset,item.y+inset,Math.max(0,item.w-item.lineWidth),Math.max(0,item.h-item.lineWidth));
    if(!item.transparent)ctx.fill();ctx.stroke();
  } else { const image=imageCache.get(item.src);if(image)ctx.drawImage(image,item.x,item.y,item.w,item.h); }
  ctx.restore();
  ctx.restore();
}
function itemPoint(item,x,y){const r=(item.angle||0)*Math.PI/180,c=Math.cos(r),s=Math.sin(r);return {x:item.x+item.w/2+(x-item.w/2)*c-(y-item.h/2)*s,y:item.y+item.h/2+(x-item.w/2)*s+(y-item.h/2)*c};}
function localPoint(item,p){const r=-(item.angle||0)*Math.PI/180,c=Math.cos(r),s=Math.sin(r),dx=p.x-item.x-item.w/2,dy=p.y-item.y-item.h/2;return{x:dx*c-dy*s+item.w/2,y:dx*s+dy*c+item.h/2};}
function bounds(item){const ps=[itemPoint(item,0,0),itemPoint(item,item.w,0),itemPoint(item,0,item.h),itemPoint(item,item.w,item.h)];return{x:Math.min(...ps.map(p=>p.x)),y:Math.min(...ps.map(p=>p.y)),right:Math.max(...ps.map(p=>p.x)),bottom:Math.max(...ps.map(p=>p.y))};}
function isImage(item) {
  return item?.type==='image'||item?.type==='signature';
}

function canRotate(item) {
  return isImage(item)||['line','rect','ellipse'].includes(item?.type);
}

const imageHandles=document.createElement('div');
imageHandles.className='image-handles';
imageHandles.setAttribute('aria-hidden','true');
imageHandles.hidden=true;
$('pageWrap').append(imageHandles);

const handleDirections={n:0,ne:45,e:90,se:135,s:180,sw:225,w:270,nw:315};
const resizeCursors=['ns-resize','nesw-resize','ew-resize','nwse-resize'];
for(const edge of Object.keys(handleDirections)) {
  const handle=document.createElement('div');
  handle.className='image-resize image-resize-'+edge;
  handle.dataset.edge=edge;
  imageHandles.append(handle);
}
const rotationHandle=document.createElement('div');
rotationHandle.className='image-rotate';
rotationHandle.title='Drag to rotate';
imageHandles.append(rotationHandle);

function showImageHandles(item) {
  imageHandles.hidden=state.tool!=='select'||!canRotate(item)||item.page!==state.page;
  if(imageHandles.hidden)return;
  const zoom=state.scale,angle=item.angle||0;
  imageHandles.classList.toggle('rotation-only',!isImage(item));
  imageHandles.style.left=item.x*zoom+'px';
  imageHandles.style.top=item.y*zoom+'px';
  imageHandles.style.width=item.w*zoom+'px';
  imageHandles.style.height=item.h*zoom+'px';
  imageHandles.style.transform=`rotate(${angle}deg)`;
  const dot=itemPoint(item,item.w/2,-25/zoom),margin=8/zoom;
  const inside=dot.x<margin||dot.y<margin||dot.x>state.viewport.width-margin||dot.y>state.viewport.height-margin;
  imageHandles.classList.toggle('rotation-inset',inside);
  for(const element of imageHandles.querySelectorAll('[data-edge]')) {
    const direction=Math.round((handleDirections[element.dataset.edge]+angle)/45);
    element.style.cursor=resizeCursors[((direction%4)+4)%4];
  }
}

imageHandles.addEventListener('pointerdown',event=>{
  if(!state.pdf||state.busy||state.rendering||pinch||event.button!==0||
    (event.pointerType==='touch'&&(!event.isPrimary||suppressTouchEdits)))return;
  const edge=event.target.closest('[data-edge]')?.dataset.edge;
  const rotate=event.target===rotationHandle;
  const item=selected();
  if(rotate?!canRotate(item):!(edge&&isImage(item)))return;
  event.preventDefault();
  commit();
  if(event.isTrusted)overlay.setPointerCapture(event.pointerId);
  drag={mode:rotate?'rotate':'image-resize',edge,p:point(event),original:clone(item),id:item.id};
});

function withinPage(item) {
  const rect=bounds(item),page=state.viewport;
  return rect.x>=-.01&&rect.y>=-.01&&rect.right<=page.width+.01&&rect.bottom<=page.height+.01;
}

function stretchImage(item,original,edge,start,pointer) {
  const from=localPoint(original,start),to=localPoint(original,pointer);
  let dx=to.x-from.x,dy=to.y-from.y;
  const minW=Math.min(8,original.w),minH=Math.min(8,original.h);
  if(edge.length===2) {
    // Project the pointer movement onto the diagonal from the fixed corner.
    const diagonalX=edge.includes('w')?-original.w:original.w;
    const diagonalY=edge.includes('n')?-original.h:original.h;
    const minimumScale=Math.max(minW/original.w,minH/original.h);
    const change=(dx*diagonalX+dy*diagonalY)/(diagonalX**2+diagonalY**2);
    const scale=Math.max(minimumScale,1+change);
    dx=diagonalX*(scale-1);
    dy=diagonalY*(scale-1);
  }
  const left=edge.includes('w')?Math.min(original.w-minW,dx):0;
  const right=edge.includes('e')?Math.max(minW,original.w+dx):original.w;
  const top=edge.includes('n')?Math.min(original.h-minH,dy):0;
  const bottom=edge.includes('s')?Math.max(minH,original.h+dy):original.h;
  function sizeAt(fraction) {
    const x0=left*fraction,y0=top*fraction;
    const x1=original.w+(right-original.w)*fraction,y1=original.h+(bottom-original.h)*fraction;
    const center=itemPoint(original,(x0+x1)/2,(y0+y1)/2);
    item.w=x1-x0;item.h=y1-y0;
    item.x=center.x-item.w/2;item.y=center.y-item.h/2;
  }
  sizeAt(1);
  if(withinPage(item))return;
  // Stop the resize at the page boundary while preserving its direction.
  let low=0,high=1;
  for(let iteration=0;iteration<15;iteration++) {
    const middle=(low+high)/2;
    sizeAt(middle);
    if(withinPage(item))low=middle;else high=middle;
  }
  sizeAt(low);
}

function rotateItem(item,original,start,pointer,snap) {
  const cx=original.x+original.w/2,cy=original.y+original.h/2;
  if(Math.hypot(pointer.x-cx,pointer.y-cy)<2)return;
  const change=(Math.atan2(pointer.y-cy,pointer.x-cx)-Math.atan2(start.y-cy,start.x-cx))*180/Math.PI;
  let angle=(original.angle||0)+change;
  if(snap)angle=Math.round(angle/15)*15;
  Object.assign(item,{x:original.x,y:original.y,w:original.w,h:original.h,angle:(angle+720)%360});
  clampRect(item);
}

function redraw() {
  if(!state.viewport)return;
  overlayContext.setTransform(1,0,0,1,0,0);overlayContext.clearRect(0,0,overlay.width,overlay.height);
  const scale=overlay.width/state.viewport.width;overlayContext.scale(scale,scale);
  for(const item of currentItems())if(item.id!==state.editingText)drawItem(overlayContext,item);
  const item=selected(); if(item&&item.page===state.page){
    overlayContext.save();overlayContext.translate(item.x+item.w/2,item.y+item.h/2);overlayContext.rotate((item.angle||0)*Math.PI/180);overlayContext.lineWidth=1/state.scale;overlayContext.strokeStyle='#0c9b8f';overlayContext.setLineDash([4/state.scale,3/state.scale]);overlayContext.strokeRect(-item.w/2-2/state.scale,-item.h/2-2/state.scale,item.w+4/state.scale,item.h+4/state.scale);overlayContext.setLineDash([]);
    if(!isImage(item)) {
      const s=8/state.scale;overlayContext.fillStyle='#fff';overlayContext.fillRect(item.w/2-s/2,item.h/2-s/2,s,s);overlayContext.strokeRect(item.w/2-s/2,item.h/2-s/2,s,s);
    }
    overlayContext.restore();
  }
  showImageHandles(item);
  syncInline();
}
function point(event) { const rect=overlay.getBoundingClientRect();return {x:(event.clientX-rect.left)/state.scale,y:(event.clientY-rect.top)/state.scale}; }
function clampRect(item) {const v=state.viewport;if(!v)return;item.w=Math.max(1,item.w);item.h=Math.max(0,item.h);let b=bounds(item);const ratio=Math.min(1,v.width/Math.max(1,b.right-b.x),v.height/Math.max(1,b.bottom-b.y));item.w*=ratio;item.h*=ratio;b=bounds(item);item.x+=b.x<0?-b.x:b.right>v.width?v.width-b.right:0;item.y+=b.y<0?-b.y:b.bottom>v.height?v.height-b.bottom:0;if(item.type==='text')setTextAnchor(item);}
function newItem(type,p) {const item={id:++uid,page:state.page,type,x:p.x,y:p.y,w:28,h:28,angle:0,...state.defaults};if(type==='text'){Object.assign(item,{text:'',autoSize:true,anchorX:p.x,anchorY:p.y});fitText(item);}return item;}
function add(item,focusText=false) {uid=Math.max(uid,Number(item.id)||0);clampRect(item);state.items.push(item);state.selected=item.id;commit();setTool('select');syncPanel();redraw();if(focusText)startText(item);}
function hit(p,item) {p=localPoint(item,p);const padding=6/state.scale;if(item.type!=='line')return p.x>=-padding&&p.x<=item.w+padding&&p.y>=-padding&&p.y<=item.h+padding;const ay=item.flip?item.h:0,dx=item.w,dy=item.flip?-item.h:item.h,t=Math.max(0,Math.min(1,(p.x*dx+(p.y-ay)*dy)/(dx*dx+dy*dy||1)));return Math.hypot(p.x-t*dx,p.y-(ay+t*dy))<padding+item.lineWidth/2;}
overlay.addEventListener('pointerdown',event=>{
  if(!state.pdf||state.busy||state.rendering||event.button!==0||pinch||
    (event.pointerType==='touch'&&(!event.isPrimary||suppressTouchEdits)))return;
  if(event.pointerType==='touch'&&['text','check'].includes(state.tool)){
    pendingTap={pointer:event.pointerId,tool:state.tool,x:event.clientX,y:event.clientY};
    overlay.setPointerCapture(event.pointerId);
    return;
  }
  event.preventDefault();endText();commit();overlay.focus();if(event.isTrusted)overlay.setPointerCapture(event.pointerId);const p=point(event); const item=selected();
  if(state.tool==='select'){
    const handle=item&&!isImage(item)?itemPoint(item,item.w,item.h):null;if(handle&&Math.hypot(p.x-handle.x,p.y-handle.y)<10/state.scale){drag={mode:'resize',p,original:clone(item),id:item.id};return;}
    const found=currentItems().reverse().find(i=>hit(p,i));choose(found?.id??null);if(found)drag={mode:'move',p,original:clone(found),id:found.id};
  } else if(['line','rect','ellipse'].includes(state.tool)) {const line=newItem(state.tool,p);line.w=0;line.h=0;line.flip=false;state.items.push(line);state.selected=line.id;drag={mode:'draw',p,id:line.id};syncPanel();}
  else {const tool=state.tool;add(newItem(tool,p),tool==='text');}
});
overlay.addEventListener('pointermove',event=>{
  if(pinch||(event.pointerType==='touch'&&!event.isPrimary))return;
  if(pendingTap?.pointer===event.pointerId&&Math.hypot(event.clientX-pendingTap.x,event.clientY-pendingTap.y)>10)
    pendingTap=null;
  if(!drag)return;const item=state.items.find(i=>i.id===drag.id);if(!item)return;const p=point(event),dx=p.x-drag.p.x,dy=p.y-drag.p.y;
  if(drag.mode==='image-resize')stretchImage(item,drag.original,drag.edge,drag.p,p);
  if(drag.mode==='rotate')rotateItem(item,drag.original,drag.p,p,event.shiftKey);
  if(drag.mode==='move'){item.x=drag.original.x+dx;item.y=drag.original.y+dy;clampRect(item);}
  if(drag.mode==='resize'){
    const original=drag.original,r=-(original.angle||0)*Math.PI/180,localDx=dx*Math.cos(r)-dy*Math.sin(r),localDy=dx*Math.sin(r)+dy*Math.cos(r);item.w=Math.max(8,original.w+localDx);
    item.h=item.type==='check'?item.w*original.h/original.w:Math.max(item.type==='text'?item.size*1.35:0,original.h+localDy);
    const anchor=itemPoint(original,0,0),a=-r,c=Math.cos(a),s=Math.sin(a);item.x=anchor.x+item.w/2*c-item.h/2*s-item.w/2;item.y=anchor.y+item.w/2*s+item.h/2*c-item.h/2;
    if(item.type==='text')item.autoSize=false;clampRect(item);
  }
  if(drag.mode==='draw') {const end={x:Math.max(0,Math.min(p.x,state.viewport.width)),y:Math.max(0,Math.min(p.y,state.viewport.height))};if(event.shiftKey){if(item.type==='line')end.y=drag.p.y;else{const size=Math.min(Math.abs(end.x-drag.p.x),Math.abs(end.y-drag.p.y));end.x=drag.p.x+Math.sign(end.x-drag.p.x)*size;end.y=drag.p.y+Math.sign(end.y-drag.p.y)*size;}}item.x=Math.min(drag.p.x,end.x);item.y=Math.min(drag.p.y,end.y);item.w=Math.abs(end.x-drag.p.x);item.h=Math.abs(end.y-drag.p.y);item.flip=(end.x-drag.p.x)*(end.y-drag.p.y)<0;}
  redraw();
});
function finishDrag(){if(!drag)return;const mode=drag.mode,item=state.items.find(i=>i.id===drag.id);if(mode==='draw'&&item&&Math.hypot(item.w,item.h)<3){state.items=state.items.filter(i=>i.id!==item.id);state.selected=null;}drag=null;commit();if(mode==='draw')setTool('select');syncPanel();redraw();}
overlay.addEventListener('pointerup',event=>{
  if(event.pointerType==='touch'&&(suppressTouchEdits||!event.isPrimary))return;
  if(pendingTap?.pointer===event.pointerId){
    const {tool}=pendingTap;
    pendingTap=null;
    if(tool===state.tool)add(newItem(tool,point(event)),tool==='text');
    return;
  }
  finishDrag();
});
for(const type of ['pointercancel','lostpointercapture'])overlay.addEventListener(type,event=>{
  if(pendingTap?.pointer===event.pointerId)pendingTap=null;
  if(!suppressTouchEdits&&event.isPrimary)finishDrag();
});
overlay.addEventListener('dblclick',event=>{if(state.tool==='select'&&selected()?.type==='text')choose(state.selected,true);});

function setTextAnchor(item){const p=itemPoint(item,item.align==='right'?item.w:item.align==='center'?item.w/2:0,0);item.anchorX=p.x;item.anchorY=p.y;}
function rayLength(x,y,dx,dy){const v=state.viewport,candidates=[];if(Math.abs(dx)>1e-6)candidates.push(dx>0?(v.width-x)/dx:-x/dx);if(Math.abs(dy)>1e-6)candidates.push(dy>0?(v.height-y)/dy:-y/dy);return Math.max(1,Math.min(...candidates));}
function fitText(item){
  if(!state.viewport||item.type!=='text')return;
  const ctx=overlayContext;ctx.save();ctx.font=(item.bold?'600 ':'400 ')+item.size+'px Arial';
  const a=(item.angle||0)*Math.PI/180,c=Math.cos(a),s=Math.sin(a);if(item.anchorX===undefined)setTextAnchor(item);
  if(item.autoSize!==false){const left=rayLength(item.anchorX,item.anchorY,-c,-s),right=rayLength(item.anchorX,item.anchorY,c,s),max=item.align==='right'?left:item.align==='center'?2*Math.min(left,right):right;
    item.w=Math.max(1,Math.min(max,Math.max(ctx.measureText('M').width,...item.text.split('\n').map(line=>ctx.measureText(line).width))+1));
  }
  const lines=wrapText(ctx,item.text,Math.max(1,item.w));const required=Math.max(1,lines.length)*item.size*1.35;
  item.h=required;
  const offset=item.align==='right'?-item.w/2:item.align==='center'?0:item.w/2;
  item.x=item.anchorX+offset*c-item.h/2*s-item.w/2;item.y=item.anchorY+offset*s+item.h/2*c-item.h/2;
  ctx.restore();clampRect(item);item.overflow=required>item.h+.5;
}
function textFit(){const item=selected();if(item?.type==='text')fitText(item);}
function syncInline(){const item=state.items.find(i=>i.id===state.editingText);if(!item||item.page!==state.page){inlineText.hidden=true;return;}const scale=state.scale;inlineText.hidden=false;inlineText.dir=item.dir;Object.assign(inlineText.style,{left:item.x*scale+'px',top:item.y*scale+'px',width:item.w*scale+'px',height:item.h*scale+'px',fontSize:item.size*scale+'px',fontWeight:item.bold?'600':'400',lineHeight:item.size*1.35*scale+'px',textAlign:item.align,color:item.color,transform:`rotate(${item.angle||0}deg)`});}
function startText(item,selectAll=false){if(item?.type!=='text')return;state.editingText=item.id;inlineText.value=item.text;syncInline();redraw();inlineText.focus();inlineText.setSelectionRange(selectAll?0:item.text.length,item.text.length);}
function endText(){const active=state.editingText;state.editingText=null;inlineText.hidden=true;if(active)redraw();}
function updateText(value,origin){edit(item=>{if(item.type!=='text')return;const wasEmpty=!item.text;item.text=value;if(wasEmpty&&/[\u0590-\u05ff]/u.test(item.text)){item.dir='rtl';item.align='right';state.defaults.dir='rtl';state.defaults.align='right';}
  fitText(item);$('textValue').value=item.text;$('textValue').dir=item.dir;$('textValue').style.textAlign=item.align;$('direction').value=item.dir;if(origin!==inlineText)inlineText.value=item.text;document.querySelectorAll('[data-align]').forEach(b=>b.classList.toggle('active',b.dataset.align===item.align));},true);}
inlineText.addEventListener('input',()=>updateText(inlineText.value,inlineText));inlineText.addEventListener('blur',()=>{if(state.pdf)commit();});
inlineText.addEventListener('keydown',event=>{if(event.key==='Escape'){event.preventDefault();endText();overlay.focus();redraw();}});
$('textValue').addEventListener('input',()=>updateText($('textValue').value,$('textValue')));
$('fontSize').addEventListener('change',()=>{let size=Math.min(144,Math.max(6,Number($('fontSize').value)||16));$('fontSize').value=size;state.defaults.size=size;edit(item=>{item.size=size;textFit();});});
$('bold').onclick=()=>{state.defaults.bold=!(selected()||state.defaults).bold;edit(item=>{item.bold=state.defaults.bold;textFit();});syncPanel();};
$('direction').onchange=()=>{
  state.defaults.dir=$('direction').value;
  state.defaults.align=state.defaults.dir==='rtl'?'right':'left';
  edit(item=>{item.dir=state.defaults.dir;item.align=state.defaults.align;fitText(item);});syncPanel();
};
document.querySelectorAll('[data-align]').forEach(button=>button.onclick=()=>{state.defaults.align=button.dataset.align;edit(item=>{item.align=state.defaults.align;fitText(item);});syncPanel();});
$('color').oninput=()=>{state.defaults.color=$('color').value;$('colorValue').textContent=$('color').value;edit(item=>item.color=$('color').value,true);};
$('lineWidth').oninput=()=>{state.defaults.lineWidth=Number($('lineWidth').value);edit(item=>item.lineWidth=state.defaults.lineWidth,true);};
function removeSelected() {if(!selected())return;endText();commit();state.items=state.items.filter(item=>item.id!==state.selected);state.selected=null;commit();syncPanel();redraw();}
function duplicateSelected() {const item=selected();if(!item)return;const copy=clone(item);copy.id=++uid;copy.x+=15;copy.y+=15;add(copy);}
$('delete').onclick=removeSelected;$('duplicate').onclick=duplicateSelected;
function moveSelectedLayer(step) {
  const item=selected();
  if(!item||state.readOnly||state.busy)return;
  const pageItems=currentItems(),layer=pageItems.indexOf(item);
  const neighbor=pageItems[layer+step];
  if(layer<0||!neighbor)return;
  endText();
  commit();
  const items=state.items,from=items.indexOf(item),to=items.indexOf(neighbor);
  [items[from],items[to]]=[items[to],items[from]];
  commit();
  syncPanel();
  redraw();
}
$('bringToFront').onclick=()=>moveSelectedLayer(1);
$('moveToBack').onclick=()=>moveSelectedLayer(-1);
for(const [id,key,convert] of [['shapeOutline','outline',x=>x.value],['shapeFill','fill',x=>x.value],['transparentFill','transparent',x=>x.checked],['shapeWidth','lineWidth',x=>Number(x.value)]])$(id).addEventListener('input',()=>{const value=convert($(id));state.defaults[key]=value;if(['rect','ellipse'].includes(selected()?.type))edit(item=>item[key]=value,true);$('shapeFill').disabled=$('transparentFill').checked;});
function copySelected(){const item=selected();if(!item)return;state.clipboard=clone(item);toast('Element copied. Ctrl+V pastes it on the current page.');}
function pasteElement(data){if(!state.pdf)return;try{const item=typeof data==='string'?JSON.parse(data):clone(data);if(!item||!['text','check','line','rect','ellipse','image','signature'].includes(item.type))return;for(const key of ['x','y','w','h'])if(!Number.isFinite(item[key]))throw Error('Invalid element.');if(item.src&&!item.src.startsWith('data:image/png;base64,'))throw Error('Invalid image.');item.id=++uid;item.page=state.page;item.x+=15;item.y+=15;endText();if(item.src)getImage(item.src).then(redraw);add(item);}catch(error){toast('Could not paste this element.',true);}}

async function getImage(src) {if(imageCache.has(src))return imageCache.get(src);const image=new Image();image.src=src;await image.decode();imageCache.set(src,image);return image;}
function trimCanvas(canvas) {
  const ctx=canvas.getContext('2d'),{data,width,height}=ctx.getImageData(0,0,canvas.width,canvas.height);let x0=width,y0=height,x1=0,y1=0;
  for(let y=0;y<height;y++)for(let x=0;x<width;x++)if(data[(y*width+x)*4+3]>12){x0=Math.min(x0,x);y0=Math.min(y0,y);x1=Math.max(x1,x);y1=Math.max(y1,y);}
  if(x0>x1)return null;const result=document.createElement('canvas');result.width=x1-x0+9;result.height=y1-y0+9;result.getContext('2d').drawImage(canvas,x0,y0,x1-x0+1,y1-y0+1,4,4,x1-x0+1,y1-y0+1);return result;
}
function persistSignatures(){
  renderSignatures();
  if(!signatureDb)return;
  const transaction=signatureDb.transaction('library','readwrite');
  transaction.objectStore('library').put(clone(state.signatures),'signatures');
  transaction.onerror=()=>toast('The browser could not store your signatures.',true);
}
function rememberSignature(src,name){let existing=state.signatures.find(s=>s.src===src);if(existing)return existing.id;const record={id:crypto.randomUUID(),src,name:(name||'Signature '+(state.signatures.length+1)).replace(/\.[^.]+$/,'').slice(0,80)};state.signatures.push(record);persistSignatures();return record.id;}
function deleteSignature(id){state.signatures=state.signatures.filter(s=>s.id!==id);persistSignatures();}
function renderSignatures(){const library=$('signatureLibrary');library.replaceChildren();$('noSignatures').hidden=state.signatures.length>0;for(const signature of state.signatures){const card=document.createElement('div');card.className='signature-card';const button=document.createElement('button');button.className='signature-use';button.title='Use '+signature.name;const img=document.createElement('img');img.src=signature.src;img.alt='';const label=document.createElement('span');label.textContent=signature.name;button.append(img,label);button.onclick=async()=>{await importImage(signature.src,'signature',{signatureId:signature.id});$('signatureDialog').close();};const remove=document.createElement('button');remove.className='signature-remove';remove.textContent='×';remove.title='Delete saved signature';remove.setAttribute('aria-label','Delete saved signature '+signature.name);remove.onclick=()=>deleteSignature(signature.id);card.append(button,remove);library.append(card);}}
async function importImage(data,kind='image',options={}) {
  if(!state.pdf)return toast('Open a PDF first.');
  try{const original=await getImage(data),canvas=document.createElement('canvas'),ratio=Math.min(1,2048/Math.max(original.width,original.height));canvas.width=Math.round(original.width*ratio);canvas.height=Math.round(original.height*ratio);canvas.getContext('2d').drawImage(original,0,0,canvas.width,canvas.height);const src=canvas.toDataURL('image/png');if(data!==src)imageCache.delete(data);const image=await getImage(src);const w=Math.min(kind==='signature'?180:220,state.viewport.width*.65,state.viewport.height*.65*image.width/image.height),h=w*image.height/image.width;const signatureId=kind==='signature'?(options.signatureId||rememberSignature(src,options.name)):undefined;add({id:++uid,page:state.page,type:kind,x:(state.viewport.width-w)/2,y:(state.viewport.height-h)/2,w,h,src,signatureId,angle:0});}
  catch(error){toast('Could not import the image: '+error.message,true);}
}
$('removeWhite').onclick=async()=>{
  const item=selected();
  if(!isImage(item))return;
  try {
    const source=await getImage(item.src);
    if(selected()?.id!==item.id)return;
    showBackgroundPreview(source,{title:'Remove white background',applyLabel:'Apply',remove:true,
      async apply(canvas) {
        const src=canvas.toDataURL('image/png');
        await getImage(src);
        if(selected()?.id!==item.id)return;
        edit(current=>{current.src=src;});
        const saved=state.signatures.find(signature=>signature.id===item.signatureId);
        if(saved){saved.src=src;persistSignatures();}
      }
    });
  } catch(error) { toast('Could not open the image. '+error.message,true); }
};

let signing=false,signatureHasInk=false;
const sig=$('signatureCanvas'),sigCtx=sig.getContext('2d');
function signaturePoint(e){const r=sig.getBoundingClientRect();return {x:(e.clientX-r.left)*sig.width/r.width,y:(e.clientY-r.top)*sig.height/r.height};}
sig.onpointerdown=e=>{if(e.button!==0)return;signing=true;sig.setPointerCapture(e.pointerId);const p=signaturePoint(e);sigCtx.beginPath();sigCtx.moveTo(p.x,p.y);sigCtx.lineWidth=4;sigCtx.lineCap='round';sigCtx.lineJoin='round';sigCtx.strokeStyle='#163c52';};
sig.onpointermove=e=>{if(!signing)return;const p=signaturePoint(e);sigCtx.lineTo(p.x,p.y);sigCtx.stroke();signatureHasInk=true;};
sig.onpointerup=()=>signing=false;sig.onpointercancel=()=>signing=false;
$('clearSignature').onclick=()=>{sigCtx.clearRect(0,0,sig.width,sig.height);signatureHasInk=false;};
$('useSignature').onclick=async()=>{if(!signatureHasInk)return toast('Draw a signature first.');const trimmed=trimCanvas(sig);if(!trimmed)return;await importImage(trimmed.toDataURL('image/png'),'signature');sigCtx.clearRect(0,0,sig.width,sig.height);signatureHasInk=false;$('signatureDialog').close();};
$('importSignature').onclick=()=>{$('signatureDialog').close();$('signatureFile').click();};
$('closeSignature').onclick=()=>$('signatureDialog').close();

function updatePageSummary() {
  if(!state.pdf) {
    $('pagesSummary').textContent='Open a PDF to add, rotate, merge, split, or delete pages.';
    return;
  }
  const page=`Page ${state.page} of ${pageCount()}.`;
  $('pagesSummary').textContent=state.readOnly?page+' This PDF is read-only. Rotation is for viewing.':
    page+' Page changes are included when you save.';
}
function parsePageRange(value){const result=new Set();const parts=value.trim().split(',');if(!value.trim())throw Error('Enter at least one page number.');for(const part of parts){const match=/^(\d+)\s*(?:-\s*(\d+))?$/.exec(part.trim());if(!match)throw Error('Use page numbers or ranges, for example 1, 3-5.');const start=Number(match[1]),end=Number(match[2]||match[1]);if(start<1||end>pageCount()||start>end)throw Error(`Choose pages between 1 and ${pageCount()}, with ranges in ascending order.`);for(let p=start;p<=end;p++)result.add(p);}return [...result].sort((a,b)=>a-b);}
async function rotatePage(delta=90){if(!state.pdf||state.busy)return;endText();commit();busy(true,'Rotating page…');try{const {proxy,rotation}=await pageInfo();const v=proxy.getViewport({scale:1,rotation});let width=v.width,height=v.height;const turns=((delta/90)%4+4)%4;for(let turn=0;turn<turns;turn++){for(const item of currentItems()){const cx=item.x+item.w/2,cy=item.y+item.h/2;item.x=height-cy-item.w/2;item.y=cx-item.h/2;item.angle=((item.angle||0)+90)%360;if(item.type==='text')setTextAnchor(item);}[width,height]=[height,width];}state.pages[state.page-1].rotation=(state.pages[state.page-1].rotation+delta+360)%360;commit();await renderPage();}catch(error){toast(error.message,true);}finally{busy(false);}}
async function deletePageNumbers(numbers){if(!state.pdf||state.busy)return;const remove=new Set(numbers);if([...remove].some(p=>!Number.isInteger(p)||p<1||p>pageCount()))throw Error('Invalid page selection.');if(remove.size>=pageCount())throw Error('Keep at least one page in this document.');endText();commit();const map=new Map();state.pages=state.pages.filter((entry,index)=>{if(remove.has(index+1))return false;map.set(index+1,map.size+1);return true;});state.items=state.items.filter(item=>!remove.has(item.page));for(const item of state.items)item.page=map.get(item.page);state.page=map.get(state.page)||Math.min(state.page,pageCount());state.selected=null;commit();syncPanel();await renderPage();}
async function insertPdfPages(bytes,position) {
  const loading=pdfjs.getDocument(pdfOptions(bytes));
  let proxy;
  try {
    proxy=await loading.promise;
    await proxy.getPage(1);
  } catch(error) {
    await loading.destroy().catch(()=>{});
    throw error;
  }
  const source=crypto.randomUUID();
  const at=Math.max(0,Math.min(pageCount(),position));
  const inserted=Array.from({length:proxy.numPages},(_,index)=>({source,index,rotation:0}));
  state.sources.set(source,{bytes,pdf:proxy});
  state.pages.splice(at,0,...inserted);
  for(const item of state.items)if(item.page>at)item.page+=inserted.length;
  state.page=at+1;
  state.selected=null;
  commit();
  syncPanel();
  await renderPage();
  return inserted.length;
}
async function mergeDocument(message,position=state.mergeAt??pageCount()){
  if(!state.pdf)return;endText();commit();busy(true,'Merging PDF…');
  try {
    await ensureEditor();
    const check=await PDFDocument.load(message.bytes,{updateMetadata:false});
    if(!check.getPageCount())throw Error('The selected PDF has no pages.');
    const count=await insertPdfPages(message.bytes,position);
    toast(`Merged ${count} page${count===1?'':'s'} from ${message.name}.`);
  } catch(error) {
    toast('Could not merge this PDF. '+error.message,true);
  } finally {state.mergeAt=null;busy(false);}
}
async function insertBlankPage(offset) {
  if(!state.pdf||state.busy||state.readOnly)return;
  $('pagesDialog').close();
  endText();
  commit();
  busy(true,'Adding blank page…');
  try {
    const position=state.page-1+offset;
    const {proxy,rotation}=await pageInfo();
    const {width,height}=proxy.getViewport({scale:1,rotation});
    await insertPdfPages(await blankPdfBytes([width,height]),position);
    $('canvasArea').scrollTo(0,0);
  } catch(error) {
    toast('Could not add a blank page. '+error.message,true);
  } finally {busy(false);}
}
function pageAction(callback){$('rangeError').hidden=true;try{const result=callback();if(result?.catch)result.catch(error=>{$('rangeError').textContent=error.message;$('rangeError').hidden=false;});}catch(error){$('rangeError').textContent=error.message;$('rangeError').hidden=false;}}
$('pages').onclick=()=>{
  if(state.busy)return;
  const hasPdf=!!state.pdf;
  $('openPagesPdf').hidden=hasPdf;
  $('pageOptions').hidden=!hasPdf;
  $('insertPageSection').hidden=state.readOnly;
  $('mergeSection').hidden=state.readOnly;
  $('pageRangeSection').hidden=state.readOnly;
  if(hasPdf) {
    endText();redraw();
    $('pageRange').value=String(state.page);
    $('rangeError').hidden=true;
  }
  updatePageSummary();
  $('pagesDialog').showModal();
};
$('openPagesPdf').onclick=()=>{
  $('pagesDialog').close();
  openPdfPicker();
};
$('closePages').onclick=()=>$('pagesDialog').close();$('rotateQuick').onclick=()=>rotatePage(90);$('rotateQuickLeft').onclick=()=>rotatePage(-90);$('rotateLeft').onclick=()=>rotatePage(-90);$('rotateRight').onclick=()=>rotatePage(90);
$('insertPageBefore').onclick=()=>insertBlankPage(0);
$('insertPageAfter').onclick=()=>insertBlankPage(1);
$('mergePDF').onclick=()=>{state.mergeAt=$('mergePosition').value==='end'?pageCount():state.page;$('pagesDialog').close();$('mergeFile').click();};
$('deletePages').onclick=()=>pageAction(async()=>{const numbers=parsePageRange($('pageRange').value);await deletePageNumbers(numbers);$('pageRange').value=String(state.page);toast(`Deleted ${numbers.length} page${numbers.length===1?'':'s'}. Ctrl+Z restores them.`);});
$('extractPages').onclick=()=>pageAction(()=>{const numbers=parsePageRange($('pageRange').value),remove=$('removeExtracted').checked;if(remove&&numbers.length===pageCount())throw Error('To export all pages, uncheck “Remove extracted pages”. Splitting must leave at least one page.');state.pendingSplit={numbers,remove};$('pagesDialog').close();savePdf(true);});

// Remove form widgets from deleted primary pages before changing the page tree.
// Imported forms are flattened with their existing appearance before copying,
// so merging cannot produce orphaned form fields or lose their visible values.
function pruneForms(doc,keep){const pages=doc.getPages(),form=doc.getForm();for(const field of form.getFields()){const widgets=field.acroField.getWidgets();const retained=widgets.map(widget=>{let index=pages.findIndex(p=>p.ref===widget.P());if(index<0){const ref=doc.context.getObjectRef(widget.dict);index=pages.findIndex(p=>p.node.Annots()?.asArray().includes(ref));}return index<0||keep.has(index);});if(retained.every(x=>!x)){form.removeField(field);}else for(let i=retained.length-1;i>=0;i--)if(!retained[i])field.acroField.removeWidget(i);}}
// Use the inverse PDF.js page transform: crop offsets, page rotation and
// non-default PDF UserUnit values all map to the same coordinates on export.
async function exportPDF(numbers=null) {
  await ensureEditor();commit();const requested=numbers||state.pages.map((_,index)=>index+1);if(!requested.length)throw Error('There are no pages to export.');
  const descriptors=requested.map(number=>state.pages[number-1]);if(descriptors.some(x=>!x))throw Error('Invalid export page.');
  const doc=await PDFDocument.load(state.bytes,{updateMetadata:false});const keep=new Set(descriptors.filter(p=>p.source==='primary').map(p=>p.index));
  if(keep.size!==doc.getPageCount())pruneForms(doc,keep);
  for(let i=doc.getPageCount()-1;i>=0;i--)if(!keep.has(i))doc.removePage(i);
  const imported=new Map();
  for(let index=0;index<descriptors.length;index++){const descriptor=descriptors[index];if(descriptor.source!=='primary'){if(!imported.has(descriptor.source)){const source=await PDFDocument.load(state.sources.get(descriptor.source).bytes,{updateMetadata:false});if(source.getForm().getFields().length)source.getForm().flatten({updateFieldAppearances:false});imported.set(descriptor.source,source);}const [copy]=await doc.copyPages(imported.get(descriptor.source),[descriptor.index]);doc.insertPage(index,copy);}const {rotation}=await pageInfo(requested[index]);doc.getPage(index).setRotation(PDFLib.degrees(rotation));}
  for(let outputIndex=0;outputIndex<requested.length;outputIndex++){
    const pageNumber=requested[outputIndex];
    const items=state.items.filter(item=>item.page===pageNumber);if(!items.length)continue;
    const {proxy:pageProxy,rotation}=await pageInfo(pageNumber),v=pageProxy.getViewport({scale:1,rotation});
    if(items.some(item=>item.overflow))throw Error(`Text on page ${pageNumber} does not fit. Move it away from the page edge or reduce its font size.`);
    const factor=Math.min(3,6000/Math.max(v.width,v.height));
    const canvas=document.createElement('canvas');canvas.width=Math.ceil(v.width*factor);canvas.height=Math.ceil(v.height*factor);const ctx=canvas.getContext('2d');ctx.scale(canvas.width/v.width,canvas.height/v.height);
    for(const item of items){if(item.src)await getImage(item.src);drawItem(ctx,item);}
    const blob=await new Promise(resolve=>canvas.toBlob(resolve,'image/png'));if(!blob)throw new Error('The page could not be exported.');
    const png=await doc.embedPng(new Uint8Array(await blob.arrayBuffer()));const page=doc.getPage(outputIndex);const name=page.node.newXObject('Paperlight',png.ref);
    const origin=v.convertToPdfPoint(0,v.height),right=v.convertToPdfPoint(v.width,v.height),top=v.convertToPdfPoint(0,0);
    page.pushOperators(pushGraphicsState(),concatTransformationMatrix(right[0]-origin[0],right[1]-origin[1],top[0]-origin[0],top[1]-origin[1],origin[0],origin[1]),drawObject(name),popGraphicsState());
    canvas.width=canvas.height=1;
    await new Promise(resolve=>setTimeout(resolve,0));
  }
  return await doc.save({updateFieldAppearances:false});
}
function outputName(name,suffix) {
  return name.replace(/\.pdf$/i,'')+'_'+suffix+'.pdf';
}

function offerPdfSave(pdf,name,saveAs) {
  const dialog=$('savePdfDialog'),filename=$('savePdfName');
  const download=$('downloadPdf'),share=$('sharePdf'),message=$('savePdfMessage');
  const shareable=typeof navigator.share==='function'&&
    navigator.canShare?.({files:[new File([pdf],name,{type:pdf.type})]});
  // A generic download type keeps this URL out of inline PDF viewers.
  const url=URL.createObjectURL(pdf.slice(0,pdf.size,'application/octet-stream'));
  const suggestedName=()=>{
    const stem=filename.value.trim().replace(/[\\/]/g,'_')||name;
    return /\.pdf$/i.test(stem)?stem:stem+'.pdf';
  };
  $('savePdfTitle').textContent=saveAs?'Save PDF as…':'Save a copy';
  $('savePdfNameField').hidden=!saveAs;
  filename.value=name;
  $('saveCopyName').hidden=saveAs;
  $('saveCopyName').textContent=name;
  download.href=url;
  download.download=name;
  share.hidden=!shareable;
  download.classList.toggle('primary',!shareable);
  message.textContent=saveAs?'':'Choose how to save a copy of this PDF.';
  $('busy').hidden=true;
  return new Promise(resolve=>{
    let result=null;
    let downloadRequested=false;
    download.onclick=event=>{
      if(share.disabled||result){event.preventDefault();return;}
      const selectedName=suggestedName();
      download.download=selectedName;
      downloadRequested=true;
      result={name:selectedName,status:'Download started: '};
      // Let the browser process the download before closing the dialog.
      setTimeout(()=>dialog.close(),0);
    };
    share.onclick=async()=>{
      const selectedName=suggestedName();
      share.disabled=true;
      try {
        await navigator.share({files:[new File([pdf],selectedName,{type:pdf.type})]});
        if(dialog.open) {
          result={name:selectedName,status:'Opened the device save menu for '};
          dialog.close();
        }
      } catch(error) {
        if(error.name!=='AbortError')message.textContent='Could not open the device save menu. Try Download PDF.';
      } finally { share.disabled=false; }
    };
    filename.onkeydown=event=>{
      if(event.key==='Enter') {
        event.preventDefault();
        (shareable?share:download).click();
      }
    };
    dialog.onclose=()=>{
      download.removeAttribute('href');
      download.onclick=share.onclick=filename.onkeydown=null;
      dialog.onclose=null;
      if(downloadRequested)setTimeout(()=>URL.revokeObjectURL(url),60000);
      else URL.revokeObjectURL(url);
      resolve(result);
    };
    dialog.showModal();
  });
}

$('cancelSavePdf').onclick=()=>$('savePdfDialog').close();

async function savePdf(saveAs=false) {
  if(!state.pdf||state.busy||state.readOnly)return;
  const part=state.pendingSplit;
  let name=part?outputName(state.name,'extracted'):downloadName;
  let target=part||saveAs?null:saveHandle;
  let status='Saved ';
  commit();
  busy(true,'Saving PDF…');
  try {
    if((saveAs||part)&&typeof window.showSaveFilePicker==='function') {
      try {
        target=await window.showSaveFilePicker({
          suggestedName:name,types:[{description:'PDF document',accept:{'application/pdf':['.pdf']}}]
        });
      } catch(error) {
        if(error.name==='AbortError')return;
        if(error.name!=='SecurityError'&&error.name!=='NotSupportedError')throw error;
      }
    }
    if(target&&!saveAs&&target.requestPermission&&await target.requestPermission({mode:'readwrite'})!=='granted') {
      toast('Write access was denied. Use Save as to save a copy.',true);
      return;
    }
    const pdf=new Blob([await exportPDF(part?.numbers)],{type:'application/pdf'});
    if(target) {
      try {
        const writable=await target.createWritable();
        try { await writable.write(pdf);await writable.close(); }
        catch(error){ await writable.abort().catch(()=>{});throw error; }
        name=target.name;
      } catch(error) {
        if(!['NotAllowedError','NotFoundError','NoModificationAllowedError'].includes(error.name))throw error;
        toast('Could not write to this file. Use Save as to save a copy.',true);
        return;
      }
    }
    if(!target) {
      const result=await offerPdfSave(pdf,name,saveAs);
      if(!result)return;
      ({name,status}=result);
    }
    if(!part) {
      saveHandle=target;downloadName=name;state.saved=snapshot();dirty();
      $('filename').textContent=name;
    } else if(part.remove) {
      busy(false);
      await deletePageNumbers(part.numbers);
    }
    toast(status+name);
  } catch(error) {
    toast('Could not save this PDF. '+error.message,true);
  } finally { state.pendingSplit=null;busy(false); }
}

function shortcut(action) {
  if(state.busy||document.querySelector('dialog[open]'))return;
  if(action==='undo'||action==='redo') {
    undo(action==='undo'?-1:1);return;
  }
  if(action==='open')openPdfPicker();
  else savePdf(action==='saveAs');
}

async function blankPdfBytes(size) {
  await ensureEditor();
  const blank=await PDFDocument.create();
  blank.addPage(size);
  return await blank.save();
}

async function newDocument() {
  if(state.busy)return;
  if(hasEdits()&&!window.confirm('Start a new PDF and discard unsaved changes?'))return;
  busy(true,'Creating a blank PDF…');
  try {
    const name='Untitled.pdf';
    const bytes=await blankPdfBytes([595.28,841.89]); // A4 portrait, in PDF points.
    await openDocument({name,path:name,bytes,isNew:true});
  } catch(error) {
    toast('Could not create a blank PDF. '+error.message,true);
  } finally { busy(false); }
}

async function openLocalFile(file,handle=null) {
  if(!file||state.busy)return;
  if(hasEdits()&&!window.confirm('Open another PDF and discard unsaved changes?'))return;
  try { await openDocument({name:file.name,path:file.name,bytes:new Uint8Array(await file.arrayBuffer()),handle}); }
  catch(error) { toast('Could not read the file. '+error.message,true); }
}

async function openPdfPicker() {
  if(typeof window.showOpenFilePicker==='function') {
    let handle;
    try {
      [handle]=await window.showOpenFilePicker({
        types:[{description:'PDF document',accept:{'application/pdf':['.pdf']}}]
      });
    } catch(error) {
      if(error.name==='AbortError')return;
      if(error.name!=='SecurityError'&&error.name!=='NotSupportedError') {
        toast('Could not open a PDF. '+error.message,true);
        return;
      }
    }
    if(handle) {
      try { await openLocalFile(await handle.getFile(),handle); }
      catch(error) { toast('Could not read the file. '+error.message,true); }
      return;
    }
  }
  $('pdfFile').click();
}

function onFile(id,handler) {
  $(id).onchange=async event=>{
    const input=event.currentTarget,file=input.files[0];
    input.value='';
    if(!file||state.busy)return;
    try { await handler(file); }
    catch(error){toast(error.message,true);}
  };
}

onFile('pdfFile',openLocalFile);
onFile('mergeFile',async file=>{
  if(!state.readOnly)await mergeDocument({name:file.name,bytes:new Uint8Array(await file.arrayBuffer())});
});
onFile('imageFile',async file=>{
  await importImage(await fileDataUrl(file),'image',{name:file.name});
});
onFile('signatureFile',async file=>{ await previewSignature(file); });
for(const id of ['open','openWelcome'])$(id).onclick=()=>shortcut('open');
for(const id of ['newPdf','newWelcome'])$(id).onclick=newDocument;
$('save').onclick=()=>savePdf();
$('saveAs').onclick=()=>savePdf(true);
document.querySelectorAll('[data-tool]').forEach(button=>button.onclick=()=>{
  if(!state.pdf)return toast('Open a PDF first.');
  setTool(button.dataset.tool);
});
$('image').onclick=()=>state.pdf&&!state.readOnly?$('imageFile').click():toast('Open an editable PDF first.');
$('signature').onclick=()=>{if(!state.pdf)return toast('Open a PDF first.');endText();redraw();renderSignatures();$('signatureDialog').showModal();};
$('about').onclick=()=>$('aboutDialog').showModal();
for(const id of ['closeAbout','closeAboutTop'])$(id).onclick=()=>$('aboutDialog').close();
$('help').onclick=()=>$('helpDialog').showModal();$('closeHelp').onclick=()=>$('helpDialog').close();
$('prev').onclick=()=>navigate(state.page-1);$('next').onclick=()=>navigate(state.page+1);$('pageNumber').onchange=()=>navigate(Number($('pageNumber').value));$('zoom').onchange=renderPage;
const clampZoom=scale=>Math.min(3,Math.max(.1,scale));
function setZoom(scale) {
  const next=clampZoom(scale);
  let option=$('customZoom');
  if(!option) {
    option=document.createElement('option');
    option.id='customZoom';
    $('zoom').append(option);
  }
  option.value=String(next);
  option.textContent=Math.round(next*100)+'%';
  $('zoom').value=String(next);
  return renderPage();
}
function adjustZoom(factor) {
  if(state.pdf&&!state.busy&&!pinch)return setZoom(state.scale*factor);
}
$('zoomOut').onclick=()=>adjustZoom(1/1.2);
$('zoomIn').onclick=()=>adjustZoom(1.2);
$('fit').onclick=()=>{
  if(!state.pdf||state.busy)return;
  $('zoom').value='fit';
  renderPage();
};
$('undo').onclick=()=>undo(-1);$('redo').onclick=()=>undo(1);
document.addEventListener('keydown',event=>{
  if(state.busy)return;
  const key=event.key.toLowerCase(),ctrl=event.ctrlKey||event.metaKey;
  if(ctrl&&['z','y'].includes(key)){event.preventDefault();shortcut(key==='y'||event.shiftKey?'redo':'undo');return;}
  if(document.querySelector('dialog[open]'))return;
  if(ctrl&&key==='s'){event.preventDefault();savePdf(event.shiftKey);return;}
  if(ctrl&&key==='o'){event.preventDefault();shortcut('open');return;}
  if(ctrl&&key==='p'&&state.pdf){event.preventDefault();printPdf();return;}
  if(isInput(event.target))return;
  if(ctrl&&key==='c'){if(window.getSelection()?.toString())return;if(selected()){event.preventDefault();copySelected();}return;}
  if(ctrl&&key==='v'){event.preventDefault();if(state.pdf&&!state.readOnly&&state.clipboard)pasteElement(JSON.stringify(state.clipboard));return;}

  if(ctrl&&key==='d'){event.preventDefault();duplicateSelected();return;}
  if(key==='delete'||key==='backspace'){event.preventDefault();removeSelected();return;}
  if(key==='escape'){choose(null);setTool('select');return;}
  if(state.pdf&&['v','t','c','l','r','e'].includes(key)&&!ctrl&&!event.altKey){setTool({v:'select',t:'text',c:'check',l:'line',r:'rect',e:'ellipse'}[key]);return;}
  if(selected()&&['arrowleft','arrowright','arrowup','arrowdown'].includes(key)){event.preventDefault();edit(item=>{const n=event.shiftKey?10:1;item.x+=key==='arrowleft'?-n:key==='arrowright'?n:0;item.y+=key==='arrowup'?-n:key==='arrowdown'?n:0;clampRect(item);});}
});
let resizeTimer;new ResizeObserver(()=>{clearTimeout(resizeTimer);resizeTimer=setTimeout(()=>{if(state.pdf&&!state.busy&&!pinch)renderPage();},120);}).observe($('canvasArea'));
// Export a test surface only on the local development origin.
if(location.hostname==='127.0.0.1'||location.hostname==='localhost')window.paperlight={state,openDocument,exportPDF,importImage,renderPage,drawItem,add,choose,undo,commit,navigate,getImage,rotatePage,deletePageNumbers,mergeDocument,parsePageRange,pageInfo,snapshot,newItem,fitText,itemPoint,bounds,copySelected,pasteElement,deleteSignature,renderSignatures,shortcut};
$('pageWrap').addEventListener('pointermove',event=>{if(selectingPdf)return;const p=point(event);textLayer.classList.toggle('over-element',state.tool==='select'&&currentItems().some(item=>hit(p,item)));},true);
textLayer.addEventListener('pointerdown',()=>{selectingPdf=true;endText();state.selected=null;syncPanel();redraw();});
document.addEventListener('pointerup',()=>{selectingPdf=false;});
$('canvasArea').addEventListener('wheel',event=>{if(!event.ctrlKey||!state.pdf||state.busy)return;event.preventDefault();const rect=$('pageWrap').getBoundingClientRect();zoomAnchor={x:(event.clientX-rect.left)/state.scale,y:(event.clientY-rect.top)/state.scale,clientX:event.clientX,clientY:event.clientY};adjustZoom(Math.exp(-event.deltaY*(event.deltaMode===1?.035:.002)));},{passive:false});
const viewer=$('canvasArea');
const pageSurface=$('pageWrap');
function viewerTouches(event) {
  return Array.from(event.touches).filter(touch=>viewer.contains(touch.target));
}
function touchPair(first,second) {
  return {
    x:(first.clientX+second.clientX)/2,
    y:(first.clientY+second.clientY)/2,
    distance:Math.hypot(first.clientX-second.clientX,first.clientY-second.clientY)
  };
}
function cancelTouchEdit() {
  pendingTap=null;
  if(!drag)return;
  const item=state.items.find(item=>item.id===drag.id);
  if(drag.original&&item)Object.assign(item,drag.original);
  else if(drag.mode==='draw') {
    state.items=state.items.filter(item=>item.id!==drag.id);
    state.selected=null;
  }
  drag=null;
  syncPanel();
  redraw();
}
viewer.addEventListener('touchstart',event=>{
  const touches=viewerTouches(event);
  if(touches.length<2||!state.pdf)return;
  event.preventDefault();
  suppressTouchEdits=true;
  cancelTouchEdit();
  if(pinch||state.busy||state.rendering)return;
  const [first,second]=touches;
  const center=touchPair(first,second),rect=pageSurface.getBoundingClientRect();
  if(center.distance<1)return;
  window.getSelection()?.removeAllRanges();
  endText();
  pinch={
    first:first.identifier,second:second.identifier,startDistance:center.distance,base:state.scale,
    left:rect.left,top:rect.top,x:(center.x-rect.left)/state.scale,y:(center.y-rect.top)/state.scale,
    center,scale:state.scale
  };
  pageSurface.classList.add('pinching');
},{passive:false});
viewer.addEventListener('touchmove',event=>{
  const touches=viewerTouches(event);
  if(touches.length<2||!state.pdf)return;
  event.preventDefault();
  if(!pinch)return;
  const first=touches.find(touch=>touch.identifier===pinch.first);
  const second=touches.find(touch=>touch.identifier===pinch.second);
  if(!first||!second)return;
  const center=touchPair(first,second);
  pinch.center=center;
  pinch.scale=clampZoom(pinch.base*center.distance/pinch.startDistance);
  const x=center.x-pinch.left-pinch.x*pinch.scale;
  const y=center.y-pinch.top-pinch.y*pinch.scale;
  pageSurface.style.transform=`translate(${x}px,${y}px) scale(${pinch.scale/pinch.base})`;
},{passive:false});
function endPinch(event) {
  const touches=viewerTouches(event);
  if(pinch&&(!touches.some(t=>t.identifier===pinch.first)||!touches.some(t=>t.identifier===pinch.second))) {
    const {x,y,center,scale}=pinch;
    pinch=null;
    zoomAnchor={x,y,clientX:center.x,clientY:center.y};
    setZoom(scale).finally(()=>{
      pageSurface.style.transform='';
      pageSurface.classList.remove('pinching');
    });
  }
  if(!touches.length)suppressTouchEdits=false;
}
viewer.addEventListener('touchend',endPinch);
viewer.addEventListener('touchcancel',endPinch);
// Safari can emit a native gesture event in addition to the touch sequence.
for(const type of ['gesturestart','gesturechange'])viewer.addEventListener(type,event=>{
  if(state.pdf)event.preventDefault();
},{passive:false});



function fileDataUrl(file) {
  return new Promise((resolve,reject)=>{
    const reader=new FileReader();
    reader.onload=()=>resolve(reader.result);
    reader.onerror=()=>reject(new Error('Could not read the selected image.'));
    reader.readAsDataURL(file);
  });
}

function signatureLibrary() {
  if(!window.indexedDB)return;
  const request=indexedDB.open('PaperlightWeb',1);
  request.onupgradeneeded=()=>request.result.createObjectStore('library');
  request.onerror=()=>toast('The browser could not open the saved signature library.',true);
  request.onsuccess=()=>{
    signatureDb=request.result;
    const load=signatureDb.transaction('library').objectStore('library').get('signatures');
    load.onsuccess=()=>{
      if(Array.isArray(load.result))state.signatures=load.result;
      renderSignatures();
    };
  };
}

// Keep the white-only behavior at zero. Higher values lower the luminance
// cutoff while leaving darker and strongly colored ink alone.
function attenuatePaper(pixels,strength) {
  const white=255-.9*strength,ink=white-35;
  let visible=false;
  for(let i=0;i<pixels.length;i+=4) {
    const light=Math.min(pixels[i],pixels[i+1],pixels[i+2]);
    if(light>ink)pixels[i+3]=Math.round(pixels[i+3]*Math.max(0,(white-light)/35));
    if(pixels[i+3]>12)visible=true;
  }
  return visible;
}

function showBackgroundPreview(original,options) {
  const dialog=$('signatureImportDialog'),canvas=$('signaturePreview');
  const remove=$('removeSignatureWhite'),strength=$('backgroundStrength');
  const strengthValue=$('backgroundStrengthValue'),confirm=$('importSignatureConfirm');
  const message=$('signatureImportStatus');
  const ratio=Math.min(1,2048/Math.max(original.width,original.height));
  canvas.width=Math.max(1,Math.round(original.width*ratio));
  canvas.height=Math.max(1,Math.round(original.height*ratio));
  const ctx=canvas.getContext('2d',{willReadFrequently:true});
  ctx.drawImage(original,0,0,canvas.width,canvas.height);
  const source=ctx.getImageData(0,0,canvas.width,canvas.height);
  const preview=ctx.createImageData(canvas.width,canvas.height);
  remove.checked=options.remove;
  strength.value='0';
  $('backgroundDialogTitle').textContent=options.title;
  confirm.textContent=options.applyLabel;
  let frame=0;
  function redrawPreview() {
    cancelAnimationFrame(frame);
    frame=0;
    $('backgroundStrengthControl').hidden=!remove.checked;
    strengthValue.value=strength.value+'%';
    if(remove.checked) {
      preview.data.set(source.data);
      confirm.disabled=!attenuatePaper(preview.data,Number(strength.value));
      ctx.putImageData(preview,0,0);
    } else {
      confirm.disabled=false;
      ctx.putImageData(source,0,0);
    }
    message.textContent=confirm.disabled?'No visible ink remains. Lower the slider or turn removal off.':
      remove.checked?'The checkerboard shows transparent areas.':'';
  }
  remove.onchange=redrawPreview;
  strength.oninput=()=>{
    strengthValue.value=strength.value+'%';
    if(!frame)frame=requestAnimationFrame(redrawPreview);
  };
  dialog.onclose=()=>cancelAnimationFrame(frame);
  confirm.onclick=async()=>{
    if(frame)redrawPreview();
    if(confirm.disabled)return;
    const cleaned=options.trim&&remove.checked?trimCanvas(canvas):canvas;
    if(!cleaned)return;
    dialog.close();
    try { await options.apply(cleaned); }
    catch(error) { toast('Could not apply the background change. '+error.message,true); }
  };
  redrawPreview();
  dialog.showModal();
}

async function previewSignature(file) {
  if(!state.pdf||state.readOnly)return;
  const original=await getImage(await fileDataUrl(file));
  showBackgroundPreview(original,{title:'Import signature',applyLabel:'Save & use',remove:false,trim:true,
    apply:canvas=>importImage(canvas.toDataURL('image/png'),'signature',{name:file.name.replace(/\.[^.]+$/,'')})
  });
}

function clearPrint() {
  const area=$('printPages');
  for(const image of area.querySelectorAll('img'))URL.revokeObjectURL(image.src);
  area.replaceChildren();
  document.body.classList.remove('printing-pdf');
}
async function printPdf() {
  if(!state.pdf||state.busy||!state.canPrint)return;
  endText();
  busy(true,'Preparing pages for print…');
  const target=$('printPages');
  clearPrint();
  try{
    for(let number=1;number<=pageCount();number++){
      const {proxy,rotation}=await pageInfo(number);
      const basic=proxy.getViewport({scale:1,rotation});
      const viewport=proxy.getViewport({scale:Math.min(state.printScale,3600/Math.max(basic.width,basic.height)),rotation});
      const canvas=document.createElement('canvas');
      canvas.width=Math.ceil(viewport.width);canvas.height=Math.ceil(viewport.height);
      const ctx=canvas.getContext('2d');
      await proxy.render({canvasContext:ctx,viewport,intent:'print',background:'#fff'}).promise;
      ctx.scale(viewport.width/basic.width,viewport.height/basic.height);
      for(const item of state.items.filter(mark=>mark.page===number)){
        if(item.src)await getImage(item.src);
        drawItem(ctx,item);
      }
      const blob=await new Promise(resolve=>canvas.toBlob(resolve,'image/png'));
      if(!blob)throw Error('A page could not be prepared.');
      const image=document.createElement('img');
      image.src=URL.createObjectURL(blob);image.alt='Page '+number;
      target.append(image);
      await image.decode();
      canvas.width=canvas.height=1;
    }
    document.body.classList.add('printing-pdf');
    window.print();
  }catch(error){
    clearPrint();toast('Could not print. '+error.message,true);
  }finally {busy(false);}
}

$('print').onclick=printPdf;
$('closeSignatureImport').onclick=()=>$('signatureImportDialog').close();
window.addEventListener('afterprint',clearPrint);
window.addEventListener('beforeunload',event=>{
  if(hasEdits()){event.preventDefault();event.returnValue='';}
});
$('canvasArea').addEventListener('dragover',event=>{if(event.dataTransfer.types.includes('Files'))event.preventDefault();});
$('canvasArea').addEventListener('drop',async event=>{
  const file=event.dataTransfer.files[0];
  if(!file)return;
  event.preventDefault();
  if(file.type==='application/pdf'||/\.pdf$/i.test(file.name)) {
    const handle=await event.dataTransfer.items[0]?.getAsFileSystemHandle?.().catch(()=>null);
    openLocalFile(file,handle?.kind==='file'?handle:null);
  }
  else toast('Drop a PDF file here.',true);
});
const phoneLayout=matchMedia('(max-width: 760px), (max-height: 560px) and (pointer: coarse)');
function placeMobilePanels() {
  const mobile=phoneLayout.matches;
  const tools=$('editingTools'),inspector=$('documentInspector'),workspace=document.querySelector('.workspace');
  const header=$('documentHeader'),sidebar=$('documentSidebar'),pageControls=$('documentBar');
  const history=$('historyControls'),footer=$('documentStatus');
  const opened=!!state.pdf;
  if(mobile) {
    $('mobileToolList').append(tools);
    $('mobilePropertyList').append(inspector);
    document.body.prepend(header);
    $('viewerSide').prepend(pageControls);
    $('mobileHistory').append(history);
    document.querySelector('.main').append(footer);
  } else {
    for(const id of ['fileMenu','editMenu','propertiesMenu'])if($(id).open)$(id).close();
    workspace.prepend(tools);
    pageControls.querySelector('.page-commands').prepend(history);
    if(opened) {
      sidebar.append(header,pageControls,inspector,footer);
    } else {
      sidebar.append(inspector);
      document.body.prepend(header);
      $('viewerSide').prepend(pageControls);
      document.querySelector('.main').append(footer);
    }
  }
}
phoneLayout.addEventListener('change',placeMobilePanels);
placeMobilePanels();
$('mobileMore').onclick=()=>{
  for(const button of $('fileMenu').querySelectorAll('[data-command]'))
    button.disabled=$(button.dataset.command).disabled;
  $('fileMenu').showModal();
};
$('mobileEdit').onclick=()=>$('editMenu').showModal();
$('mobileProperties').onclick=()=>$('propertiesMenu').showModal();
for(const button of document.querySelectorAll('[data-close-sheet]'))
  button.onclick=()=>button.closest('dialog').close();
for(const button of $('fileMenu').querySelectorAll('[data-command]'))
  button.onclick=()=>{
    $('fileMenu').close();
    $(button.dataset.command).click();
  };
$('editingTools').addEventListener('click',event=>{
  if($('editMenu').open&&event.target.closest('button:not(:disabled)'))$('editMenu').close();
},true);

const webVersion=document.querySelector('meta[name="paperlight-web-version"]').content;
for(const label of document.querySelectorAll('[data-web-version]'))
  label.textContent='Web version '+webVersion;

signatureLibrary();
syncPanel();
