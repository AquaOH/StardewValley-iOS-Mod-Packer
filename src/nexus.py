"""Personal-use Nexus Mods v1 client. No browser cookies, saved credentials or arbitrary URLs."""
import re, time
from urllib.parse import parse_qs, urlsplit, urljoin
import requests
from mods import MAX_UPLOAD, MIB, Problem

BASE = 'https://api.nexusmods.com/v1/games/stardewvalley/mods/'
from product import VERSION
HEADERS={'User-Agent':f'XLGIOS/{VERSION} (desktop; personal tool)',
         'Application-Name':'XLGIOS','Application-Version':VERSION}
def parse(link):
    link=link.strip()
    if len(link)>4096: raise Problem('链接过长。')
    if link.lower().startswith(('www.nexusmods.com/','nexusmods.com/')): link='https://'+link
    u=urlsplit(link)
    q=parse_qs(u.query)
    auth={}
    if u.scheme=='https' and u.netloc.lower() in ('nexusmods.com','www.nexusmods.com'):
        match=re.fullmatch(r'/stardewvalley/mods/([1-9]\d{0,9})(?:/files)?/?',u.path,re.I)
        fid=q.get('file_id',[''])[0]
    elif u.scheme=='nxm' and u.netloc.lower()=='stardewvalley':
        match=re.fullmatch(r'/mods/([1-9]\d{0,9})/files/([1-9]\d{0,9})/?',u.path,re.I)
        fid=match[2] if match else ''
        if 'key' in q or 'expires' in q:
            stamp=q.get('expires',[''])[0]
            if not re.fullmatch(r'\d{1,12}',stamp) or int(stamp)<=time.time() or 'key' not in q:
                raise Problem('nxm 链接不完整或已过期，请从 N 网重新获取。')
            if len(q['key'])!=1 or len(q['expires'])!=1 or not re.fullmatch(r'[a-zA-Z0-9_~+/=.-]{1,1024}',q['key'][0]):
                raise Problem('无效的 N 网临时授权。')
            auth=dict(key=q['key'][0],expires=stamp)
    else: match=None
    if not match or (fid and not re.fullmatch(r'[1-9]\d{0,9}',fid)):
        raise Problem('请粘贴星露谷的 N 网链接，例如 https://www.nexusmods.com/stardewvalley/mods/1915')
    return int(match[1]),int(fid or 0),auth

def api(path,key,params=None):
    if not re.fullmatch(r'[!-~]{6,1024}',key): raise Problem('请在设置中输入个人 API Key。')
    try:
        url='https://api.nexusmods.com/v1/users/validate.json' if path=='validate' else BASE+path
        with requests.get(url,params=params,headers={**HEADERS,'apikey':key,'Accept':'application/json'},
                          timeout=(7,25),allow_redirects=False) as r:
            if r.status_code!=200:
                if r.status_code==403 and 'download_link' in path:
                    raise Problem('授权未通过，请在官网用同一账号重新选择管理器下载。')
                raise Problem({401:'个人 API Key 无效，请检查设置。',403:'N 网拒绝访问，请检查账号或文件权限。',
                    404:'找不到该 Mod 或文件。',410:'下载授权已过期，请重新获取。',429:'N 网请求次数已达限制，请稍后重试。'
                    }.get(r.status_code,f'N 网返回 HTTP {r.status_code}，可改用本地导入。'))
            return r.json()
    except (requests.RequestException,ValueError):
        raise Problem('连接 N 网 API 失败，请检查网络或改用本地导入。') from None

def validate(key):
    info=api('validate',key)
    if not isinstance(info,dict) or not isinstance(info.get('name'),str) or not info['name'].strip():
        raise Problem('账号验证失败，请检查 API Key。')
    result={'name':info['name'][:96],'premium':info.get('is_premium') is True}
    if str(info.get('user_id','')).isdigit():result['uid']=str(info['user_id'])
    return result

def lookup(link,key,mods):
    mid,fid,auth=parse(link)
    result={'mid':mid,'fid':fid,'authorized':bool(auth),'matches':[m.key for m in mods if mid in m.nexus],
            'url':f'https://www.nexusmods.com/stardewvalley/mods/{mid}?tab=files','files':[]}
    if key:
        data=api(f'{mid}/files.json',key)
        for f in data.get('files',[]):
            fileid=int(f['file_id'])
            if fid and fid!=fileid: continue
            if f.get('category_id') in (6,7) or (not fid and f.get('category_id')==4): continue
            result['files'].append({'id':fileid,'name':f.get('name') or f.get('file_name'),
                'version':f.get('version',''),'group':f.get('category_name','')})
        result['files'].sort(key=lambda f:(f['group']!='MAIN',-f['id']))
    return result

def download(link,fileid,key,target):
    mid,fid,auth=parse(link)
    if type(fileid)!=int or fileid<1 or (fid and fid!=fileid): raise Problem('请重新选择 N 网文件。')
    links=api(f'{mid}/files/{fileid}/download_link.json',key,auth)
    if not links: raise Problem('N 网未返回可用下载地址。')
    url=links[0].get('URI') or links[0].get('uri') or ''
    try:
        for _ in range(4):
            u=urlsplit(url)
            if u.scheme!='https' or not re.fullmatch(r'(?:[a-zA-Z0-9-]+\.)*(?:nexus-cdn\.com|nexusmods\.com|nexusmods\.net)',u.netloc,re.I):
                raise Problem('下载镜像不在已知 N 网域名内，请使用手动下载。')
            with requests.get(url,stream=True,timeout=(8,55),headers=HEADERS,allow_redirects=False) as r:
                if r.is_redirect:
                    url=urljoin(url,r.headers['Location'])
                    continue
                if r.status_code!=200: raise Problem('下载失败或授权已过期，请到官网重新获取文件。')
                with target.open('xb') as output:
                    for data in r.iter_content(MIB):
                        if output.tell()+len(data)>MAX_UPLOAD: raise Problem('下载文件超过 1 GiB。')
                        output.write(data)
                return
    except requests.RequestException:
        raise Problem('N 网文件下载中断，请重试或手动导入。') from None
    raise Problem('下载重定向次数过多，请改用本地导入。')
