"""Windows URL activation and a short-lived, in-memory queue for Nexus callbacks."""
import ctypes, os, re, secrets, sys, time, threading
from pathlib import Path
from urllib.parse import urlsplit, parse_qs
import requests
import nexus,desktop
from mods import Problem

ROOT=r'Software\Classes\nxm'
OWNER='XLGIOS'
def command(port):
    exe=str(Path(sys.executable).resolve())
    entry='' if getattr(sys,'frozen',False) else ' "'+str(Path(__file__).resolve().with_name('server.py'))+'"'
    if not getattr(sys,'frozen',False) and Path(exe).with_name('pythonw.exe').is_file():
        exe=str(Path(exe).with_name('pythonw.exe'))
    return f'"{exe}"{entry} --port {int(port)} --nxm "%1"'

def registration(port,action=None):
    if os.name!='nt':
        try:
            if sys.platform=='darwin':return desktop.mac_registration()
            if sys.platform.startswith('linux'):return desktop.linux_registration(port,action)
        except (OSError,AttributeError,desktop.subprocess.SubprocessError):pass
        return 'unavailable'
    import winreg as reg
    def read(hive,k,name=''):
        try:
            with reg.OpenKey(hive,k) as h:return reg.QueryValueEx(h,name)[0]
        except FileNotFoundError:return ''
    user=reg.HKEY_CURRENT_USER
    owner=read(user,ROOT,OWNER)
    registered=read(reg.HKEY_CLASSES_ROOT,r'nxm\shell\open\command')
    choice=read(user,r'Software\Microsoft\Windows\Shell\Associations\UrlAssociations\nxm\UserChoice','ProgId')
    cmd=command(port)
    if choice and choice.lower()!='nxm':return 'other'
    if registered and (not owner or owner!=registered):return 'other'
    if action=='enable':
        def write(path,name,value):
            with reg.CreateKey(user,path) as h:reg.SetValueEx(h,name,0,reg.REG_SZ,value)
        write(ROOT,'','URL:XLGIOS Nexus Mods')
        write(ROOT,'URL Protocol','')
        write(ROOT,OWNER,cmd)
        write(ROOT+r'\shell\open\command','',cmd)
    elif action=='disable' and owner and registered==owner:
        for path in [ROOT+r'\shell\open\command',ROOT+r'\shell\open',ROOT+r'\shell',ROOT]:
            with reg.OpenKey(user,path) as h:
                if reg.QueryInfoKey(h)[0]:raise Problem('协议设置已更改，请检查系统默认应用。')
            reg.DeleteKey(user,path)
    else:
        return 'enabled' if registered==cmd else 'off'
    ctypes.windll.shell32.SHChangeNotify(0x08000000,0,None,None)
    return registration(port)

def decode(url):
    if not isinstance(url,str) or not url.lower().startswith('nxm://stardewvalley/') or any(
        c in url for c in ('"', '\\','\r','\n','\t',' ','#','\0')):
        raise Problem('仅支持星露谷的 nxm 下载链接。')
    mid,fid,auth=nexus.parse(url)
    qs=parse_qs(urlsplit(url).query,keep_blank_values=True)
    if not fid or any(len(vals)!=1 for vals in qs.values()) or ('key' in qs or 'expires' in qs) and not auth:
        raise Problem('nxm 链接不完整或已过期，请从 N 网重新获取。')
    uid=qs.get('user_id',[''])[0]
    if uid and not re.fullmatch('[0-9]{1,20}',uid):raise Problem('无效的 N 网用户编号。')
    return mid,fid,auth,uid

class Inbox:
    def __init__(self):
        self.pending={}
        self.seen={}
        self.lock=threading.RLock()
        self.polled=0
    def prune(self):
        now=time.time()
        self.pending={k:r for k,r in self.pending.items() if r['until']>now}
        self.seen={k:v for k,v in self.seen.items() if v>now}
    def receive(self,link):
        mid,fid,auth,uid=decode(link)
        with self.lock:
            self.prune()
            if len(self.pending)>=12:raise Problem('接收队列已满，请先处理待安装文件。')
            if link not in self.seen and not any(x['link']==link for x in self.pending.values()):
                until=min(time.time()+600,int(auth.get('expires',time.time()+600)))
                self.pending[secrets.token_hex(12)]=dict(link=link,mid=mid,fid=fid,authorized=bool(auth),until=until,uid=uid)
            return {'open':not self.polled or time.monotonic()-self.polled>12}
    def poll(self):
        with self.lock:
            self.prune()
            self.polled=time.monotonic()
            return {'items':[dict(id=i,mid=r['mid'],fid=r['fid'],authorized=r['authorized']) for i,r in self.pending.items()]}
    def get(self,item):
        with self.lock:
            self.prune()
            if item not in self.pending:raise Problem('该授权已过期或已处理，请重新从 N 网获取。')
            return self.pending[item]
    def discard(self,item):
        with self.lock:
            record=self.pending.pop(item,None)
            if record:self.seen[record['link']]=min(record['until'],time.time()+60)

def deliver(port,url):
    """Forward only to our local WebUI. Keep credentials out of GET paths and proxies."""
    endpoint=f'http://127.0.0.1:{port}'
    with requests.Session() as session:
        session.trust_env=False
        try:
            reply=session.get(endpoint+'/',timeout=(.6,4),allow_redirects=False)
        except requests.ConnectionError:return None
        token=re.search(r'name="valley-ipa" content="([a-zA-Z0-9_-]+)"',reply.text)
        if reply.status_code!=200 or not token or '/nxm.js' not in reply.text:
            raise Problem('本机端口被占用，请先关闭旧版工坊。')
        if not url:return True
        resp=session.post(endpoint+'/api/receive',headers={'X-Valley':token[1]},
            json={'link':url},timeout=6,allow_redirects=False)
        if resp.status_code!=200:raise Problem('接收失败，请在工坊内粘贴链接。')
        return bool(resp.json()['open'])
