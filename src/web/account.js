'use strict';
let identity=null,authAttempt=0,ws,timeout;
function stopAuth(){
  authAttempt++;clearTimeout(timeout);
  if(ws){ws.onclose=null;ws.close();ws=null}
  $('key').value='';
  $('login').disabled=$('sso').disabled=false;
}
function showAccount(){
  $('accountSigned').hidden=!identity;
  $('accountGuest').hidden=!!identity;
  $('sso').hidden=!state?.slug;
  $('keyLabel').textContent=identity?.name||'登录 N 网';
  $('username').textContent=identity?.name||'';
  $('tier').textContent=identity?.premium?'Premium':'普通账号';
  $('avatar').textContent=Array.from(identity?.name||'')[0]?.toUpperCase()||'';
}
$('keyBtn').onclick=()=>{
  note('loginMsg','');showAccount();$('account').showModal();
  if(!identity)$('key').focus();
};
$('settingsAccount').onclick=()=>{$('settings').close();$('keyBtn').click()};
$('account').onclose=stopAuth;
$('logout').onclick=()=>{
  stopAuth();key='';identity=null;nx.value='';found.replaceChildren();found.hidden=true;
  showAccount();$('account').close();tell('已退出 N 网账号');
};
async function login(secret){
  stopAuth();
  const id=authAttempt;
  $('login').disabled=$('sso').disabled=true;
  note('loginMsg','正在验证账号…');
  try{
    const user=await api('login',{key:secret});
    if(id!==authAttempt)return;
    identity=user;key=secret;
    const retry=!!nx.value.trim()&&!found.hidden;
    showAccount();$('account').close();tell('登录成功');
    if(retry)$('lookup').click();
  }catch(e){if(id===authAttempt)note('loginMsg',e.message,true)}
  finally{if(id===authAttempt)stopAuth()}
}
$('login').onclick=()=>login($('key').value.trim());
$('key').onkeydown=e=>{if(e.key==='Enter'&&!$('login').disabled)$('login').click()};
$('sso').onclick=()=>{
  if(!state?.slug)return;
  stopAuth();
  const id=crypto.randomUUID(), attempt=authAttempt;
  const target=window.open('about:blank','_blank');
  if(!target){note('loginMsg','请允许打开登录窗口。',true);return}
  target.opener=null;
  $('login').disabled=$('sso').disabled=true;
  note('loginMsg','请在 N 网官网完成授权…');
  function fail(){
    if(attempt!==authAttempt)return;
    stopAuth();note('loginMsg','授权失败或已超时，请重试。',true);
  }
  timeout=setTimeout(fail,120000);
  ws=new WebSocket('wss://sso.nexusmods.com');
  ws.onopen=()=>{if(attempt===authAttempt)ws.send(JSON.stringify({id,token:null,protocol:2}))};
  ws.onerror=ws.onclose=fail;
  ws.onmessage=event=>{
    if(attempt!==authAttempt)return;
    try{
      const m=JSON.parse(event.data);
      if(!m.success)return fail();
      if(m.data?.connection_token)target.location.href='https://www.nexusmods.com/sso?id='+id+'&application='+encodeURIComponent(state.slug);
      else if(m.data?.api_key)login(m.data.api_key);
      else fail();
    }catch{fail()}
  };
};
