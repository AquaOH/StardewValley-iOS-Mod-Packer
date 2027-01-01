'use strict';
const lang=(cn,en)=>document.documentElement.lang==='en'?en:cn;
let waiting=null,polling=false,stamp='';
function setProtocol(value){
  const ok=value==='enabled',other=value==='other';
  $('protocolState').textContent=ok?'已接收 N 网链接':other?'由其他程序接收':'未开启';
  $('protocolToggle').hidden=other||value==='unavailable'||state?.platform==='darwin';
  $('protocolToggle').textContent=ok?'关闭接收':'开启接收';
  $('protocolInfo').textContent=other?'请在系统默认应用中检查 nxm 关联。工坊不会覆盖其他管理器。':
    '只接收本机星露谷链接。官网确认后，工坊会自动下载刚刚选择的文件并加入打包清单。';
}
async function protocol(action){
  const r=await api('protocol',{action});
  state.protocol=r.protocol;setProtocol(r.protocol);
  return r.protocol==='enabled';
}
$('protocolToggle').onclick=async()=>{
  try{await protocol(state.protocol==='enabled'?'disable':'enable')}
  catch(e){note('settingMsg',e.message,true)}
};
$('openSettings').addEventListener('click',()=>protocol('status'));
function useNexusLink(r,raw,direct){
  const button=$('fetchMod');
  const official=document.createElement('button');
  official.id='websiteAuth';
  official.className='dark';
  official.textContent='官网授权并安装 ↗';
  button.after(official);
  button.hidden=!r.authorized&&!identity?.premium;
  button.onclick=direct;
  official.hidden=r.authorized;
  if(!r.authorized){
    const guide=document.createElement('small');
    guide.textContent='普通账号请在 N 网选择 Slow Download，允许浏览器打开工坊，然后返回此页。';
    found.append(guide);
  }
  official.onclick=async()=>{
    const fid=Number($('nxFiles').value);
    const popup=window.open('about:blank','_blank');
    if(!popup)return note('nxmHint','请允许弹出 N 网授权页。',true);
    popup.opener=null;
    try{
      if(!await protocol('status')){popup.close();settings('gamePath');return}
      waiting={mid:r.mid,fid,until:Date.now()+600000};
      note('nxmHint','请在官网完成下载授权。无需手动复制 nxm 链接。');
      popup.location.href=r.url+'&file_id='+fid+'&nmm=1';
    }catch(e){popup.close();note('nxmHint',e.message,true)}
  };
}
function acceptNxm(item){
  if(!key){$('keyBtn').click();return}
  task(async()=>{
    note('importStatus','正在从 N 网下载并检查文件…');
    const data=await api('accept',{id:item.id,key});
    await load(data);stamp='';found.hidden=true;nx.value='';
    note('nxmHint','');note('importStatus','已从 N 网添加 '+data.added.length+' 个 Mod。');
    showPcInstall(data.added);
  });
}
function showPcInstall(ids){
  const b=document.createElement('button');
  b.textContent='另装到电脑版游戏';
  $('importStatus').append(' ',b);
  b.onclick=()=>task(async()=>{
    const result=await api('pc-install',{ids});
    note('importStatus',lang('已安装到电脑版 Mods 目录，共 ','Installed to the PC Mods folder: ')+result.count);
  });
}
async function pollNxm(){
  if(!state||busy||running||polling||$('account')?.open||$('settings')?.open)return;
  polling=true;
  try{
    const data=await api('inbox');
    if(waiting&&Date.now()>waiting.until){waiting=null;note('nxmHint','该授权已过期或已处理，请重新从 N 网获取。',true)}
    const box=$('nxmQueue');
    const id=data.items.map(i=>i.id).join(',')+'-'+!!key+'-'+document.documentElement.lang;
    if(id===stamp)return;
    stamp=id;
    box.replaceChildren();box.hidden=!data.items.length;
    if(data.items.length)note('nxmHint','');
    for(const item of data.items){
      const row=document.createElement('div');row.className='line note';
      const page=document.createElement('a');page.target='_blank';page.rel='noreferrer noopener';
      page.href='https://www.nexusmods.com/stardewvalley/mods/'+item.mid+'?tab=files&file_id='+item.fid;
      page.textContent='Nexus #'+item.mid+' · '+lang('文件 ','File ')+item.fid+' ↗';
      const install=document.createElement('button'),cancel=document.createElement('button');
      install.className='dark';
      install.textContent=key?'下载并安装':'登录 N 网';
      install.onclick=()=>acceptNxm(item);
      cancel.textContent='忽略';
      cancel.onclick=async()=>{await api('dismiss',{id:item.id});stamp='';pollNxm()};
      row.append(page,install,cancel);box.append(row);
      if(waiting&&item.mid===waiting.mid&&item.fid===waiting.fid&&item.authorized&&key){
        waiting=null;acceptNxm(item);break;
      }
    }
  }catch(e){
    if(e.message.includes('403')||e.message.includes('失效'))clearInterval(window.inboxTimer);
  }finally{polling=false}
}
$('logout').addEventListener('click',()=>{waiting=null;stamp='';note('nxmHint','')});
window.addEventListener('focus',pollNxm);
window.inboxTimer=setInterval(pollNxm,1800);
setTimeout(pollNxm,500);
