const $ = id => document.getElementById(id);
const status = msg => $('status').textContent = msg;
let photo = null;
(async()=>{try{const [tab]=await chrome.tabs.query({active:true,currentWindow:true});$('url').value=tab.url||'';$('title').value=(tab.title||'').replace(/\s*\|\s*Eorzea Collection.*$/i,'').slice(0,160);}catch(e){status(e.message);}})();
$('photo').addEventListener('change',async()=>{photo=null;$('preview').hidden=true;$('save').disabled=true;try{const f=$('photo').files[0];if(!f)return;if(f.size>20*1024*1024)throw Error('Choose an image under 20 MB');const b=await createImageBitmap(f);const scale=Math.min(1,640/Math.max(b.width,b.height));const c=document.createElement('canvas');c.width=Math.max(1,Math.round(b.width*scale));c.height=Math.max(1,Math.round(b.height*scale));const ctx=c.getContext('2d');ctx.fillStyle='#202020';ctx.fillRect(0,0,c.width,c.height);ctx.drawImage(b,0,0,c.width,c.height);b.close();const d=c.toDataURL('image/jpeg',.9);photo=d.split(',')[1];$('preview').src=d;$('preview').hidden=false;status('Photo ready.');}catch(e){status(e.message);}finally{$('save').disabled=false;}});
$('save').addEventListener('click',async()=>{try{const u=new URL($('url').value.trim());const m=u.pathname.match(/^\/glamour\/(\d+)(?:\/[a-zA-Z0-9_-]+)?\/?$/);if(u.origin!=='https://ffxiv.eorzeacollection.com'||!m||u.username||u.password)throw Error('Open a valid Eorzea Collection glamour submission.');if(photo&&!$('permission').checked)throw Error('Confirm permission to use the photo.');const bundle={Url:'https://ffxiv.eorzeacollection.com/glamour/'+m[1],Title:$('title').value.trim(),Author:$('author').value.trim(),Photo:photo};const blob=new Blob([JSON.stringify(bundle)],{type:'application/json'});const link=URL.createObjectURL(blob);try{await chrome.downloads.download({url:link,filename:`AetherWardrobe-${m[1]}.json`,conflictAction:'uniquify',saveAs:false});status('Export requested. Aether Brew Boutique will import automatically if enabled.');}finally{setTimeout(()=>URL.revokeObjectURL(link),60000);}}catch(e){status(e.message);}});

$('capture').addEventListener('click',async()=>{try{
 if(!$('permission').checked)throw Error('Confirm permission to copy the visible photograph first.');
 const [tab]=await chrome.tabs.query({active:true,currentWindow:true});
 const u=new URL(tab.url);if(u.origin!=='https://ffxiv.eorzeacollection.com'||!/^\/glamour\/\d+/.test(u.pathname))throw Error('Open an individual glamour page first.');
 let suggested=null;
 try {
  const [{result}]=await chrome.scripting.executeScript({target:{tabId:tab.id},func:()=>{
   const candidates=[...document.images].map(i=>{const r=i.getBoundingClientRect();const x=Math.max(0,r.left),y=Math.max(0,r.top),w=Math.min(innerWidth,r.right)-x,h=Math.min(innerHeight,r.bottom)-y;return {x,y,w,h,score:w*h,full:w>=r.width-2&&h>=r.height-2};}).filter(r=>r.w>=120&&r.h>=160&&r.full).sort((a,b)=>b.score-a.score);
   const r=candidates[0];return r?{x:r.x/innerWidth,y:r.y/innerHeight,w:r.w/innerWidth,h:r.h/innerHeight}:null;
  }});suggested=result;
 }catch(e){ /* manual crop remains available */ }
 const shot=await chrome.tabs.captureVisibleTab(tab.windowId,{format:'jpeg',quality:90});
 await chrome.storage.session.set({capture:{shot,suggested,url:tab.url,title:$('title').value,author:$('author').value}});
 await chrome.tabs.create({url:chrome.runtime.getURL('crop.html')});
}catch(e){status(e.message);}});
