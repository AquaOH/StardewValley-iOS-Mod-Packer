'use strict';
const $=id=>document.getElementById(id);
const icons={
 help:'M22 12A10 10 0 1 1 2 12a10 10 0 1 1 20 0 M9 9a3 3 0 1 1 5 2c-1 1-2 1-2 3m0 3h.01',
 settings:'M3 6h5m5 0h8M3 18h10m5 0h3M13 6a2.5 2.5 0 1 1-5 0 2.5 2.5 0 1 1 5 0M18 18a2.5 2.5 0 1 1-5 0 2.5 2.5 0 1 1 5 0',
 power:'M12 2v10M6 5a9 9 0 1 0 12 0',right:'m9 6 6 6-6 6',key:'M14 10a5 5 0 1 0 0-2v2L3 18v3h4v-3h3v-3l5-4',
 link:'M10 13a5 5 0 0 0 7.1 0l3-3A5 5 0 0 0 13 3l-2 2m3 6a5 5 0 0 0-7.1 0l-3 3A5 5 0 0 0 11 21l2-2',
 upload:'M3 15v4q0 2 2 2h14q2 0 2-2v-4M12 16V3M6 9l6-6 6 6',
 folder:'M3 20V5a1 1 0 0 1 1-1h6l3 3h7a1 1 0 0 1 1 1v12H3zm0-10h18',
 refresh:'M3 11a9 9 0 0 1 16-5l2 3m0-6v6h-6M21 13a9 9 0 0 1-16 5l-2-3m0 6v-6h6',
 search:'M18 10A8 8 0 1 1 2 10a8 8 0 1 1 16 0m-2 6 6 6',
 box:'M12 2 3 7v10l9 5 9-5V7zm0 20V12l9-5M3 7l9 5m-5-7.5 9 5',
 phone:'M7 2h10a2 2 0 0 1 2 2v16a2 2 0 0 1-2 2H7a2 2 0 0 1-2-2V4a2 2 0 0 1 2-2zM10 18h4',
 check:'M4 12l5 5L20 6',x:'M6 6l12 12M6 18 18 6',
 package:'M3 7h18V3H3zM5 7v14h14V7M12 10v7m-3-3 3 3 3-3',
 code:'M8 7l-5 5 5 5m8-10 5 5-5 5M14 4l-4 16',
 pack:'M12 3 2 8l10 5 10-5zM2 12l10 5 10-5M2 16l10 5 10-5'};
function icon(id){return '<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="'+icons[id]+'"/></svg>'}
document.querySelectorAll('i[data-i]').forEach(i=>i.innerHTML=icon(i.dataset.i));
const token=document.querySelector('meta[name="valley-ipa"]').content;
let state,byKey,selected=new Set(),resolved=[],errors=[],tab='all',key='',generation=0,busy=false,running=false,timer;
const esc=s=>String(s??'').replace(/[&<>"']/g,c=>({'&':'&amp;','<':'&lt;','>':'&gt;','"':'&quot;',"'":'&#39;'}[c]));
const size=n=>n>1024**3?(n/1024**3).toFixed(2)+' GiB':(n/1024**2).toFixed(1)+' MiB';
function tell(msg){$('toast').textContent=msg;$('toast').hidden=false;clearTimeout(timer);timer=setTimeout(()=>$('toast').hidden=true,5000)}
function note(id,msg,bad=false){const b=$(id);b.hidden=!msg;b.textContent=msg;b.classList.toggle('bad',bad)}
async function api(action,data={}){
  const form=data instanceof FormData;
  const r=await fetch('/api/'+action,{method:'POST',headers:{'X-Valley':token,...(form?{}:{'Content-Type':'application/json'})},body:form?data:JSON.stringify(data)});
  if(r.status===413)throw Error('文件过大，请分批导入。');
  const response=await r.json();
  if(!r.ok)throw Error(response.error||'操作失败');
  return response;
}
function load(data,first=false){
  state=data;byKey=new Map(data.mods.map(m=>[m.key,m]));
  window.setProtocol?.(data.protocol);
  selected=new Set([...(first?data.initial:selected)].filter(k=>byKey.has(k)));
  for(const k of data.added){choose(k,true)}
  $('gameVer').textContent='PC 版 '+(data.version||'未找到');
  $('release').textContent='v'+data.versionTag;
  if(first)$('includeManager').checked=!data.distributed||data.hasManager||data.canCompile;
  $('localSetup').hidden=!data.distributed;
  $('apiVer').textContent='SMAPI '+(data.api||'未找到');
  $('iosVer').textContent='iOS '+(data.ios||'14.0')+'+';
  $('detected').textContent=data.error?'请检查游戏目录':'已连接本机游戏';
  $('detected').title=data.game;
  $('total').textContent=data.mods.length;
  $('openOut').title=data.out;
  note('issues',data.issues.length?'以下内容未导入 · '+data.issues.join(' / '):'');
  if(data.added.length){tab='all';$('search').value=''}
  if(first&&data.job.phase!=='idle')job(data.job);
  return replan();
}
function choose(k,enable){
  if(!enable){selected.delete(k);return}
  const uid=byKey.get(k).uid.toLowerCase();
  for(const prev of selected)if(byKey.get(prev).uid.toLowerCase()===uid)selected.delete(prev);
  selected.add(k);
}
function lock(){
  $('includeManager').disabled=busy||running;
  $('phoneLinks').disabled=busy||running||!$('includeManager').checked;
  for(const id of ['compatCheck','browse','browseFolder','lookup','reload','clear','config','save','quit'])
    $(id).disabled=running||busy;
  $('build').disabled=running||busy||errors.length>0||!state;
  $('modsZip').disabled=$('build').disabled;
  document.querySelectorAll('#selected button,#found button').forEach(b=>b.disabled=busy||running);
  document.querySelectorAll('.row input').forEach(b=>b.disabled=busy||running||b.dataset.auto==='1');
}
async function replan(){
  const seq=++generation;
  if(seq>1&&!running)$('result').hidden=true;
  errors=['等待检查'];lock();
  const p=await api('plan',{keys:[...selected]});
  if(seq!==generation)return;
  resolved=p.keys;errors=p.errors;
  renderList();
  const picked=resolved.map(k=>byKey.get(k));
  const extra=resolved.filter(k=>!selected.has(k)).length;
  $('chosen').textContent='已选 '+picked.length+' 个 Mod'+(extra?' · 含 '+extra+' 个前置':'');
  $('selected').innerHTML=picked.map(m=>'<div class="line picked"><span title="'+esc(m.uid)+'">'+esc(m.name)+'</span>'+
    (selected.has(m.key)?'<button class="flat" aria-label="移除 '+esc(m.name)+'" data-rm="'+m.key+'">'+icon('x')+'</button>':'<small>自动前置</small>')+'</div>').join('')||'<small>仅打包游戏、SMAPI 和触控组件</small>';
  note('problems',errors.join(' '));
  $('size').textContent=state.size?size(picked.reduce((s,m)=>s+m.size,state.size)):'—';
  lock();
}
function renderList(){
  document.querySelectorAll('[data-tab]').forEach(el=>el.classList.toggle('active',el.dataset.tab===tab));
  const q=$('search').value.trim().toLowerCase();
  const mods=state.mods.filter(m=>(tab==='all'||(tab==='import'?m.source==='导入':resolved.includes(m.key)))&&
    [m.name,m.author,m.uid,...m.nexus].join(' ').toLowerCase().includes(q));
  $('list').innerHTML=mods.map(m=>{
    const active=resolved.includes(m.key), auto=active&&!selected.has(m.key),kind=m.entry?'code':'pack';
    return '<label class="row" title="'+esc(m.uid)+'"><input type="checkbox" data-k="'+m.key+'" data-auto="'+(auto?'1':'0')+'" '+(active?'checked':'')+'>'+
      '<div class="badge '+kind+'">'+icon(kind)+'</div><div class="text"><strong>'+esc(m.name)+'</strong><small><span class="author">'+esc(m.author)+'</span> · <span>'+(m.entry?'代码 Mod':'内容包')+'</span></small></div>'+
      '<span class="ver">v'+esc(m.ver)+'</span><span class="origin '+(auto||m.source==='导入'?'extra':'')+'">'+(auto?'前置':esc(m.source))+'</span></label>';
  }).join('')||'<div class="empty">此处没有匹配的 Mod</div>';
  lock();
}
$('list').onchange=e=>{const el=e.target;if(el.dataset.k){choose(el.dataset.k,el.checked);replan()}};
$('selected').onclick=e=>{const b=e.target.closest('[data-rm]');if(b){selected.delete(b.dataset.rm);replan()}};
$('clear').onclick=()=>{selected.clear();replan()};
$('search').oninput=()=>state&&renderList();
document.querySelectorAll('[data-tab]').forEach(el=>el.onclick=()=>{if(state){tab=el.dataset.tab;renderList()}});
async function task(fn){
  if(busy||running)return;
  busy=true;lock();
  try{await fn()}catch(e){note('importStatus',e.message,true);tell(e.message)}
  finally{busy=false;lock()}
}
$('reload').onclick=()=>task(async()=>{await load(await api('refresh'));tell('已重新扫描 Mod 库')});
$('browse').onclick=()=>$('file').click();
$('browseFolder').onclick=()=>$('folder').click();
function upload(files,folder=false){
  const list=Array.from(files);
  if(!list.length)return;
  return task(async()=>{
    const fails=[];let count=0;
    const groups=folder?[list]:list.map(f=>[f]);
    for(const [index,group] of groups.entries()){
      note('importStatus','正在导入 '+(index+1)+' / '+groups.length+' …');
      try{
        if(group.reduce((n,f)=>n+f.size,0)>1024**3)throw Error('超过 1 GiB 限制。');
        const fd=new FormData();
        group.forEach(f=>fd.append(folder?'files':'file',f,folder?f.webkitRelativePath:f.name));
        const data=await api(folder?'folder':'upload',fd);
        count+=data.added.length;
        await load(data);
      }catch(e){fails.push(group[0].name+' · '+e.message)}
    }
    note('importStatus','已添加 '+count+' 个 Mod。'+fails.join(' / '),fails.length>0);
  });
}
for(const id of ['file','folder'])$(id).onchange=e=>{upload(e.target.files,id==='folder');e.target.value=''};
for(const evt of ['dragenter','dragover','dragleave','drop'])document.addEventListener(evt,e=>{
  e.preventDefault();$('drop').classList.toggle('over',evt==='dragover'||evt==='dragenter');
  if(evt==='drop')upload(e.dataTransfer.files);
});
function settings(focus){
  $('gamePath').value=state?.game||'';
  note('settingMsg','');$('settings').showModal();$(focus).focus();
}
$('openSettings').onclick=$('changeGame').onclick=()=>settings('gamePath');
$('openHelp').onclick=$('more').onclick=()=>$('help').showModal();
document.querySelectorAll('.close').forEach(b=>b.onclick=()=>b.closest('dialog').close());
$('save').onclick=async()=>{
  $('save').disabled=true;
  try{
    const game=$('gamePath').value.trim();
    if(game!==state.game)await load(await api('refresh',{game}));
    $('found').hidden=true;$('settings').close();tell('设置已应用');
  }catch(e){note('settingMsg',e.message,true)}
  finally{$('save').disabled=false}
};
const nx=$('nexus'),found=$('found');
nx.oninput=()=>found.hidden=true;
nx.onkeydown=e=>{if(e.key==='Enter')$('lookup').click()};
$('lookup').onclick=()=>task(async()=>{
  const link=nx.value.trim();
  if(!link){nx.focus();tell('请先粘贴 N 网 Mod 链接');return}
  note('importStatus','');note('found','正在解析链接…');
  let r,warning='';
  try{r=await api('lookup',{link,key})}
  catch(e){
    if(!key){found.hidden=true;throw e}
    try{r=await api('lookup',{link,key:''});warning=e.message}catch{found.hidden=true;throw e}
  }
  if(nx.value.trim()!==link)return;
  found.innerHTML='<div class="line"><strong>Nexus Mods #'+r.mid+'</strong><a target="_blank" rel="noopener noreferrer" href="'+esc(r.url)+'">在 N 网手动下载 ↗</a></div>';
  if(warning)found.insertAdjacentHTML('beforeend','<div>'+esc(warning)+'</div>');
  for(const k of r.matches){
    const m=byKey.get(k);if(!m)continue;
    const row=document.createElement('div');row.className='line';row.textContent=m.name+' · v'+m.ver;
    const add=document.createElement('button');add.textContent='使用本机版本';
    add.onclick=()=>{choose(k,true);replan();found.hidden=true;nx.value='';tell('已加入打包清单')};
    row.appendChild(add);found.appendChild(row);
  }
  if(r.files.length){
    found.insertAdjacentHTML('beforeend','<div class="line"><select aria-label="选择 Mod 文件" id="nxFiles">'+r.files.map(f=>'<option value="'+Number(f.id)+'">'+esc(f.name)+' · '+esc(f.version)+' · '+esc(f.group)+'</option>').join('')+'</select><button id="fetchMod">下载并添加</button></div>');
    useNexusLink(r,link,()=>task(async()=>{
      note('importStatus','正在从 N 网下载并检查文件…');
      const data=await api('download',{link,key,fid:Number($('nxFiles').value)});
      await load(data);found.hidden=true;nx.value='';note('importStatus','已从 N 网添加 '+data.added.length+' 个 Mod。');
      showPcInstall(data.added);
    }));
  }else if(!key){
    found.insertAdjacentHTML('beforeend','<div class="line"><button id="enterKey">填写个人 API Key</button>也可以手动下载后拖入下方区域。</div>');
    $('enterKey').onclick=()=>$('keyBtn').click();
  }else if(!warning)found.insertAdjacentHTML('beforeend','此链接没有可选文件。');
});
function openDir(library=false){api('open',{library}).catch(e=>tell(e.message))}
$('openOut').onclick=()=>openDir();
$('showLibrary').onclick=()=>openDir(true);
function job(j){
  running=j.phase==='running';lock();
  $('progress').hidden=!running;$('result').hidden=running;
  if(running){
    $('phase').textContent=j.message+' · '+j.percent+'%';
    $('progress').querySelector('progress').value=j.percent;
    setTimeout(async()=>{try{job(await api('status'))}catch{job({phase:'error',message:'无法连接本地服务。请重新打开程序并检查输出目录。'})}},550);
  }else if(j.phase==='error')note('result',j.message,true);
  else if(j.phase==='done'){
    const a=j.result;note('result','完成');
    $('result').innerHTML='<strong>'+(a.kind==='mods'?'Mods.zip 已导出':'IPA 已生成，待签名')+'</strong><br>'+esc(a.file)+'<br>'+size(a.bytes)+' · '+a.mods.length+' 个 Mod · 文件校验通过<br><button id="view">打开输出目录</button>';
    $('view').onclick=()=>openDir();
  }
}
function build(only){
  if(running||busy||errors.length)return;
  running=true;lock();
  api('build',{keys:[...selected],only,manager:$('includeManager').checked,phoneLinks:$('phoneLinks').checked,config:$('config').checked}).then(job).catch(e=>job({phase:'error',message:e.message}));
}
$('includeManager').onchange=()=>{if(!$('includeManager').checked)$('phoneLinks').checked=false;lock()};
$('build').onclick=()=>build(false);
$('modsZip').onclick=()=>build(true);
$('quit').onclick=async()=>{
  if(confirm(uiText('关闭本地服务？下次双击程序即可重新打开。'))){
    clearInterval(window.inboxTimer);await api('shutdown');
    document.body.innerHTML='<div class="empty">服务已关闭，可以关闭此标签页。</div>';
  }
};
const heart=setInterval(()=>api('ping').catch(()=>clearInterval(heart)),60000);
window.addEventListener('unhandledrejection',e=>tell(e.reason.message||'操作失败，请刷新页面。'));
api('state').then(data=>load(data,true)).catch(e=>note('problems',e.message,true));

$('compatCheck').onclick=()=>task(async()=>{
  const rows=$('compatRows');
  rows.textContent='正在分析本地程序集…';
  $('compat').showModal();
  try {
    const report=await api('compatibility');
    const items=state.mods.slice().sort((a,b)=>(report[b.key]?.refs||0)-(report[a.key]?.refs||0));
    rows.innerHTML=items.map(m=>{
      const r=report[m.key];
      const issue=!r||r.errors||r.reverse||r.transpilers||r.dynamic||r.excluded;
      const label=!m.entry?'内容包，需核对前置':!r||r.errors?'无法完整分析':!r.refs?'未发现直接引用':
        issue?'存在未支持项':!r.candidates?'未定位游戏方法':'待真机验证';
      const head='<div class="compatTitle"><b>'+esc(m.name)+'</b><span class="'+(issue?'warn':'')+'">'+label+'</span></div>';
      if(!r?.refs)return '<section>'+head+'</section>';
      const counts=[['候选方法',r.candidates],['手动注册点',r.manual],['特性类',r.classes],['Transpiler',r.transpilers],
        ['ReversePatch',r.reverse],['动态选择',r.dynamic],['排除方法',r.excluded]];
      return '<section>'+head+'<div class="compatCounts">'+counts.filter(([,v],i)=>v||!i)
        .map(([k,v])=>'<span><span>'+k+'</span> '+Number(v)+'</span>').join('')+'</div>'+
        (r.targets.length?'<details><summary>候选方法</summary><code>'+r.targets.map(esc).join('<br>')+'</code></details>':'')+'</section>';
    }).join('')||'<p>未找到 Mod</p>';
  }catch(e){rows.textContent=e.message}
});
