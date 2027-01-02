"""Isolated launcher worker. Only display data crosses stdout."""
import sys, os, json, time, subprocess, base64, hashlib, re, tempfile, ctypes, uuid
from pathlib import Path
from urllib.parse import urlparse, parse_qs
import concurrent.futures
import requests
import minecraft_launcher_lib as mc

HERE=Path(__file__).parent
VERSIONS=json.loads((HERE/'releases.json').read_text())
API='https://api.modrinth.com/v2'
UA={'User-Agent':'SlateDesktop/1.0 (native Minecraft Java launcher)'}
class Problem(Exception): pass
def require(value, reason):
    if not value: raise Problem(reason)
def emit(**values):
    print(json.dumps(values,ensure_ascii=True),flush=True)
class SearchLimit(Problem):
    def __init__(self,response,provider):
        delay=response.headers.get('Retry-After') or response.headers.get('X-Ratelimit-Reset')
        try:seconds=int(delay)
        except (ValueError,TypeError):
            try:
                from email.utils import parsedate_to_datetime
                seconds=int(parsedate_to_datetime(delay).timestamp()-time.time())+1
            except (TypeError,ValueError,OverflowError,AttributeError):seconds=60
        self.seconds=max(1,min(86400,seconds))
        super().__init__(provider+' rate limit reached.')

def api(path,**params):
    r=requests.get(API+path,params=params,headers=UA,timeout=22)
    if r.status_code==429 and path=='/search':raise SearchLimit(r,'Modrinth')
    if r.status_code==429: raise Problem('Modrinth rate limit reached. Try again shortly.')
    r.raise_for_status()
    return r.json()
def valid_id(key):
    require(isinstance(key,str) and re.fullmatch('[A-Za-z0-9_-]{1,80}',key),'Invalid project ID.')
    return key
def transfer_status(q,text,done=0,total=0,commit=False):
    # Stop before writing final files if the launcher canceled or disconnected.
    if not q.get("interactiveTransfer"):
        emit(progress=text)
        return
    emit(progress=text,completed=done,totalBytes=total,checkpoint=True,commit=commit)
    require(sys.stdin.buffer.readline().strip()==b"yes","Action canceled.")

def cdn(url,limit,progress=None):
    u=urlparse(url)
    require(u.scheme=='https' and u.hostname in ('cdn.modrinth.com','cdn-raw.modrinth.com'),'Unexpected file host.')
    with requests.get(url,headers=UA,stream=True,allow_redirects=False,timeout=40) as r:
        require(r.status_code==200,'Download failed. Retry later.')
        data=bytearray()
        last=0
        for chunk in r.iter_content(65536):
            data.extend(chunk)
            require(len(data)<=limit,'Download exceeds the size limit.')
            if progress and time.monotonic()-last>=.10:
                progress(len(data))
                last=time.monotonic()
        return data
CONTENT=('mod','resourcepack','shader','datapack','modpack')
CF_SLUGS=('mc-mods','texture-packs','shaders','data-packs','modpacks')
def curse_search(q,kind):
    key=os.getenv('CURSEFORGE_API_KEY','').strip()
    require(key,'CurseForge API key unavailable. Use website search.')
    def get(path,**params):
        r=requests.get('https://api.curseforge.com/v1/'+path,params=params,headers={**UA,'x-api-key':key},
                       timeout=18,allow_redirects=False)
        if r.status_code==429:raise SearchLimit(r,'CurseForge')
        require(r.status_code not in (401,403),'CurseForge rejected the API key. Check CURSEFORGE_API_KEY.')
        require(r.status_code==200,'CurseForge search failed (HTTP '+str(r.status_code)+').')
        return r.json()
    slug=CF_SLUGS[CONTENT.index(kind)]
    class_ids=q.get('classIds') or {}
    fresh=slug not in class_ids
    if fresh:
        classes=get('categories',gameId=432,classesOnly='true')['data']
        class_ids={c['slug']:c['id'] for c in classes if c['slug'] in CF_SLUGS}
    cid=class_ids.get(slug)
    require(cid,'This section is unavailable from the CurseForge API.')
    params=dict(gameId=432,classId=cid,gameVersion=q['version'],searchFilter=q.get('query','')[:100],
                sortField={'downloads':6,'updated':3,'newest':11}.get(q.get('sort'),1),sortOrder='desc',
                index=q.get('offset',0),pageSize=12)
    if kind=='mod':params['modLoaderType']=4
    response=get('mods/search',**params)
    def item(h):
        icon=''
        url=(h.get('logo') or {}).get('thumbnailUrl','')
        if url and urlparse(url).hostname in ('media.forgecdn.net','mediafilez.forgecdn.net','mediaedge.forgecdn.net'):
            try:
                with requests.get(url,headers=UA,timeout=7,stream=True,allow_redirects=False) as r:
                    if r.status_code==200 and r.headers.get('Content-Type','').startswith('image/'):
                        blob=r.raw.read(1000001,decode_content=True)
                        if len(blob)<=1000000:icon=base64.b64encode(blob).decode()
            except Exception:pass
        cover=next((s.get('thumbnailUrl','') for s in h.get('screenshots',[]) if s.get('thumbnailUrl')),'')
        return dict(id='cf-'+str(h['id']),title=h['name'],icon=icon,cover=cover,description=h['summary'][:200],
                    downloads=int(h['downloadCount']),author=', '.join(a['name'] for a in h['authors']),
                    link='https://www.curseforge.com/minecraft/'+slug+'/'+valid_id(h['slug']))
    with concurrent.futures.ThreadPoolExecutor(4) as pool:
        return dict(classIds=class_ids if fresh else None,items=list(pool.map(item,response['data'])),total=min(9996,response['pagination']['totalCount']))

def content_versions(q,project):
    params={'game_versions':json.dumps([q['version']])}
    loader={'datapack':'datapack','mod':'fabric'}.get(q.get('kind','mod'))
    if loader:params['loaders']=json.dumps([loader])
    return [v for v in api('/project/'+project+'/version',**params) if v['project_id']==project and q['version'] in v['game_versions'] and (not loader or loader in v['loaders'])]

def pack_download(q,folder):
    import io,zipfile
    kind=q['kind']
    require(kind in CONTENT[1:],'Unsupported content type.')
    project=valid_id(q['id'])
    info=api('/project/'+project)
    require(info['id']==project and info['project_type'] in (('datapack','mod') if kind=='datapack' else (kind,)),'Project type changed.')
    suffix='.mrpack' if kind=='modpack' else '.zip'
    root=folder/{'resourcepack':'resourcepacks','shader':'shaderpacks','datapack':'downloads/datapacks','modpack':'downloads/modpacks'}[kind]
    versions=content_versions(q,project)
    for v in sorted(versions,key=lambda v:v['version_type']!='release'):
        f=next((f for f in v['files'] if f['primary'] and f['filename'].lower().endswith(suffix)),None)
        if f:break
    else:raise Problem('No compatible '+suffix+' release. Check Versions on Modrinth.')
    require(0<f['size']<=256*1024*1024,'Archive exceeds 256 MB. Download it from Modrinth.')
    digest=f['hashes']['sha512']
    if q['action']=='packplan':return dict(title=f['filename'],digest=digest)
    require(digest==q['digest'],'This release changed. Review it again.')
    data=cdn(f['url'],f['size'],lambda n:transfer_status(q,'Downloading…',n,f['size']))
    require(len(data)==f['size'] and hashlib.sha512(data).hexdigest()==digest,'Archive checksum mismatch.')
    require(zipfile.is_zipfile(io.BytesIO(data)),'Invalid archive.')
    with zipfile.ZipFile(io.BytesIO(data)) as z:
        names=z.namelist()
        require(any(x.startswith('shaders/') for x in names) if kind=='shader' else ('modrinth.index.json' if kind=='modpack' else 'pack.mcmeta') in names,'Unexpected pack layout. Check the project instructions.')
    transfer_status(q,'Saving archive…',commit=True)
    root.mkdir(parents=True,exist_ok=True)
    path=root/('slate-'+project+suffix)
    with tempfile.NamedTemporaryFile(dir=root,delete=False) as tmp:
        tmp.write(data)
    try:
        os.rename(tmp.name,path)
    except FileExistsError:raise Problem('This pack already exists. Check the folder first.')
    finally:Path(tmp.name).unlink(missing_ok=True)
    return dict(title=str(path))

def search(q):
    kind=q.get('kind','mod')
    require(kind in CONTENT,'Unknown section.')
    if q.get('curse'):return curse_search(q,kind)
    facets=[['project_type:'+kind],['versions:'+q['version']]]
    if kind=='mod':facets.extend([['categories:fabric'],['client_side:required','client_side:optional']])
    category,side,sort=q.get('category',''),q.get('side',''),q.get('sort','relevance')
    if category and re.fullmatch(r'[a-z0-9+-]{1,40}',category):facets.append(['categories:'+category])
    if kind=='mod' and side in ('unsupported','optional','required'):facets.append(['server_side:'+side])
    if sort not in ('relevance','downloads','follows','updated','newest'):sort='relevance'
    if sort=='relevance' and not q.get('query'):sort='downloads'
    hits=api('/search',query=q.get('query','')[:100],index=sort,
             offset=q.get('offset',0),limit=12,facets=json.dumps(facets,separators=(',',':')))
    def item(h):
        icon=''
        try:icon=base64.b64encode(cdn(h['icon_url'],1000000)).decode()
        except Exception: pass
        cover=h.get('featured_gallery') or next(iter(h.get('gallery') or []),'')
        return dict(id=valid_id(h['project_id']),cover=cover if isinstance(cover,str) else '',title=h['title'],author=h['author'],description=h['description'][:170],downloads=h['downloads'],icon=icon)
    with concurrent.futures.ThreadPoolExecutor(6) as pool:
        return dict(items=list(pool.map(item,hits['hits'])),total=hits['total_hits'])
def mod_detail(q):
    project=valid_id(q['id'])
    which=q['action']
    if which=='modmedia':
        url=q['digest']
        u=urlparse(url)
        require(u.scheme=='https' and u.netloc in ('cdn.modrinth.com','cdn-raw.modrinth.com','tr7zw.github.io','raw.githubusercontent.com'),'Open this image on Modrinth.')
        with requests.get(url,headers=UA,timeout=10,stream=True,allow_redirects=False) as r:
            require(r.status_code==200 and r.headers.get('Content-Type','').startswith('image/'),'Image unavailable.')
            blob=bytearray()
            for part in r.iter_content(65536):
                blob.extend(part)
                require(len(blob)<=6000000,'Image too large for preview.')
        return dict(media=base64.b64encode(blob).decode())
    if which=='modcompatible':
        matches=content_versions(q,project)
        return dict(compatible=[valid_id(v['id']) for v in matches if v['project_id']==project])
    if which=='modreleases':
        ids=q['digest'].split(',')
        require(1<=len(ids)<=12,'Invalid release page.')
        rows=api('/versions',ids=json.dumps([valid_id(x) for x in ids]))
        rows.sort(key=lambda v:v['date_published'],reverse=True)
        return dict(builds=[dict(id=v['id'],title=v['name'],number=v['version_number'],
            loaders=v['loaders'],games=v['game_versions'],date=v['date_published'][:10],
            channel=v['version_type'],notes=v.get('changelog') or '',downloads=v['downloads'])
            for v in rows if v['project_id']==project])
    p=api('/project/'+project)
    require(p['id']==project and p['project_type'] in CONTENT,'Project is unavailable.')
    icon=''
    if p.get('icon_url') and not q.get('digest'):
        try:icon=base64.b64encode(cdn(p['icon_url'],1000000)).decode()
        except Exception:pass
    from html.parser import HTMLParser
    class Description(HTMLParser):
        def __init__(self):
            super().__init__()
            self.text=[]
            self.links=[]
        def handle_starttag(self,tag,attrs):
            a=dict(attrs)
            if tag in ('div','br','p','tr','ul','ol','details'): self.text.append('\n')
            if tag in ('h1','h2','h3','h4','summary'): self.text.append('\n## ')
            if tag=='li': self.text.append('\n* ')
            if tag in ('td','th'): self.text.append('   ')
            if tag=='a':
                self.links.append(a.get('href') or '')
                self.text.append('[')
            if tag=='img':
                alt=a.get('alt') or 'Image'
                if self.links:
                    host=urlparse(self.links[-1]).hostname
                    self.text.append({'modrinth.com':'Modrinth','github.com':'GitHub','discord.gg':'Discord','www.curseforge.com':'CurseForge'}.get(host,alt))
                else:self.text.append('\n!['+alt+']('+(a.get('src') or '')+')\n')
        def handle_endtag(self,tag):
            if tag=='a' and self.links:self.text.append(']('+self.links.pop()+')   ')
            if tag in ('p','div','li','h1','h2','h3','h4','tr','summary'):self.text.append('\n')
        def handle_data(self,data):self.text.append(data)
    parser=Description()
    body=p.get('body') or ''
    try:
        parser.feed(body)
        parser.close()
        body=''.join(parser.text)
    except ValueError:pass
    gallery=sorted(p.get('gallery') or [],key=lambda g:not g.get('featured'))
    return dict(project=dict(id=project,title=p['title'],description=p['description'],body=body,icon=icon,
        downloads=p['downloads'],followers=p['followers'],client=p['client_side'],server=p['server_side'],
        games=sorted(p['game_versions'],key=lambda x:tuple(int(n) for n in x.split('.')) if re.fullmatch(r'\d+(?:\.\d+)+',x) else (),reverse=True),loaders=p['loaders'],versions=p['versions'][::-1],
        license=(p.get('license') or {}).get('id',''),updated=p['updated'][:10],
        gallery=[dict(url=g['url'],title=g.get('title') or '',description=g.get('description') or '') for g in gallery]))


def resolve(project,version,projects=None):
    chosen={}
    def visit(pid,vid=None):
        if vid:
            release=api('/version/'+valid_id(vid))
            pid=valid_id(release['project_id'])
        else:
            valid_id(pid)
            if pid in chosen:return
            candidates=api('/project/'+pid+'/version',loaders='["fabric"]',game_versions=json.dumps([version]))
            require(candidates,'No compatible Fabric file for this version.')
            release=next((v for v in candidates if v['version_type']=='release'),candidates[0])
        if pid in chosen:
            require(chosen[pid]['vid']==release['id'],'Two dependencies require conflicting versions.')
            return
        require(len(chosen)<36 and release['project_id']==pid and version in release['game_versions'] and 'fabric' in release['loaders'],'Unsupported dependency. Check Fabric and game versions.')
        file=next((x for x in release['files'] if x['primary']),release['files'][0])
        require(file['filename'].lower().endswith('.jar'),'Unexpected mod file type.')
        chosen[pid]=dict(id=pid,title=file['filename'],number=release.get('version_number',''),vid=valid_id(release['id']),size=file.get('size',0),url=file['url'],sha=file['hashes']['sha512'])
        for dep in release['dependencies']:
            if dep['dependency_type']=='required':visit(dep.get('project_id'),dep.get('version_id'))
    if projects is not None:
        require(isinstance(projects,list) and 1<=len(projects)<=12 and projects[0]==project,'Invalid selection.')
    for selected in projects or [project]:
        visit(selected)
    return list(chosen.values())
def plan(q,folder):
    items=resolve(q['id'],q['version'],q.get('projects'))
    digest=hashlib.sha256(json.dumps(items,sort_keys=True).encode()).hexdigest()
    if q['action']=='install':
        require(q['digest']==digest,'Files changed on Modrinth. Review the install again.')
        mods=folder/'mods'
        mods.mkdir(exist_ok=True,parents=True)
        with tempfile.TemporaryDirectory(dir=folder) as tmp:
            total=sum(x['size'] for x in items) if all(isinstance(x['size'],int) and 0<x['size']<=256*1024*1024 for x in items) else 0
            done=0
            for i,x in enumerate(items,1):
                label=f"Installing…  {i} of {len(items)}"
                transfer_status(q,label,done,total)
                blob=cdn(x['url'],256*1024*1024,lambda n:transfer_status(q,label,done+n,total))
                if total:require(len(blob)==x['size'],'File size changed. Review the install again.')
                done+=len(blob)
                require(hashlib.sha512(blob).hexdigest()==x['sha'],'Mod file did not match its Modrinth checksum.')
                (Path(tmp)/x['id']).write_bytes(blob)
            transfer_status(q,'Installing…',commit=True)
            for x in reversed(items):
                dest=mods/('slate-'+x['id']+'.jar')
                if dest.with_suffix('.jar.disabled').exists():dest=dest.with_suffix('.jar.disabled')
                os.replace(Path(tmp)/x['id'],dest)
                (mods/('slate-'+x['id']+'.txt')).write_text(x['title'],encoding='utf-8')
    return dict(digest=digest,items=[dict(title=x['title'],id=x['id'],number=x['number']) for x in items])

# The Windows user profile protects the refresh tokens at rest.
def vault(data,encrypt):
    class Blob(ctypes.Structure):
        _fields_=[('size',ctypes.c_uint32),('data',ctypes.c_void_p)]
    buf=ctypes.create_string_buffer(data)
    source=Blob(len(data),ctypes.addressof(buf))
    target=Blob()
    lib=ctypes.windll.crypt32
    fn=lib.CryptProtectData if encrypt else lib.CryptUnprotectData
    require(fn(ctypes.byref(source),None,None,None,None,1,ctypes.byref(target)),'Windows could not access the saved sign-in.')
    try:return ctypes.string_at(target.data,target.size)
    finally:ctypes.windll.kernel32.LocalFree(ctypes.c_void_p(target.data))

CLIENT_ID = os.getenv('SLATE_DIAGNOSTIC_CLIENT_ID', '').lower()
REDIRECT = 'http://localhost:36471/'
AUTHORITY = 'https://login.microsoftonline.com/consumers/oauth2/v2.0/'
SCOPE = 'XboxLive.signin offline_access'
SERVICES = 'https://api.minecraftservices.com/'
STAGES = ['Configuration', 'Browser callback', 'Microsoft token', 'Windows protection', 'Refresh token', 'Xbox Live', 'XSTS',
          'Minecraft Services', 'Java entitlements', 'Java profile', 'Ownership', 'Windows storage']


def safe_error(data, status):
    # Only export known phrases and typed codes. Service text may echo credentials.
    raw = ' '.join(str(data.get(k, '')) for k in
                   ('error', 'error_description', 'errorMessage', 'developerMessage', 'message', 'Message'))
    codes = re.findall(r'\bAADSTS\d{3,10}\b', raw.upper())
    numbers = data.get('error_codes')
    if isinstance(numbers, list):
        codes.extend('AADSTS'+str(n) for n in numbers if re.fullmatch(r'\d{3,10}', str(n)))
    error = data.get('error')
    if error in ('invalid_grant','invalid_client','invalid_request','invalid_scope','unauthorized_client',
                 'access_denied','interaction_required','login_required','consent_required',
                 'temporarily_unavailable','server_error','FORBIDDEN','NOT_FOUND','UNAUTHORIZED'):
        codes.append(error)
    xerr = str(data.get('XErr',''))
    if re.fullmatch(r'\d{1,10}', xerr):
        codes.append('XErr '+xerr)
    reasons = {
        'invalid app registration':'Invalid app registration',
        'invalid application registration':'Invalid application registration',
        'redirect uri':'Check the registered redirect URI',
        'redirect_uri':'Check the registered redirect URI',
        'code_verifier':'PKCE verifier rejected',
        'code verifier':'PKCE verifier rejected',
        'expired':'Authorization expired',
        'invalid_grant':'Authorization grant rejected',
        'invalid_client':'Client rejected',
        'invalid_scope':'Scope rejected',
        'access_denied':'Sign-in declined',
        'not found':'Resource not found',
        'invalid token':'Token rejected',
        'insufficient privileges':'Insufficient privileges',
        'unauthorized':'Unauthorized',
        'forbidden':'Forbidden'
    }
    reason = next((v for k,v in reasons.items() if k in raw.lower()), '')
    if not reason:
        reason = {'2148916233':'Xbox profile required','2148916235':'Xbox unavailable for this region',
                  '2148916238':'Xbox family permissions required'}.get(xerr, {400:'Bad request',401:'Unauthorized',403:'Access denied',404:'Resource missing',429:'Rate limited'}.get(status,'Service rejected request'))
    return ' · '.join(dict.fromkeys([reason]+codes[:6]))


def identifiers(data, headers):
    values = []
    for key in ('request-id','x-ms-request-id','x-request-id','x-correlation-id','x-ms-correlation-id',
                'client-request-id','x-minecraft-request-id','x-xbl-correlation-id','ms-cv',
                'correlation_id','trace_id','requestId','correlationId'):
        value = headers.get(key) or data.get(key)
        if not isinstance(value,str):
            continue
        if re.fullmatch(r'[0-9a-fA-F]{32}|[0-9a-fA-F]{8}(?:-[0-9a-fA-F]{4}){3}-[0-9a-fA-F]{12}',value) or (
                key=='ms-cv' and re.fullmatch(r'[A-Za-z0-9+/]{16,22}(?:\.\d+)+',value)):
            values.append(key+' '+value)
    return values


class AuthTrace:
    def __init__(self, root, diagnostic):
        self.path = root/'auth-diagnostic.txt' if diagnostic else None
        self.rows = {}
        self.started = time.strftime('%Y-%m-%d %H:%M:%S UTC',time.gmtime())

    def report(self, stage, state, detail):
        if not self.path:
            return
        self.rows[stage] = state+'  '+detail
        lines = [self.started]+[name+'  ·  '+self.rows.get(name,'Pending') for name in STAGES]
        try:
            with tempfile.NamedTemporaryFile('w',encoding='utf-8',dir=self.path.parent,delete=False) as f:
                f.write('\n'.join(lines)+'\n')
            os.replace(f.name,self.path)
        except OSError:
            raise Problem('Could not write the sign-in diagnostic report.') from None
        emit(diagnostic='\n'.join(lines))

    def stage(self, name, task):
        self.info = []
        self.note = ''
        self.report(name,'Running','')
        start = time.monotonic()
        error = None
        try:
            result = task()
        except Problem as exc:
            error = str(exc)
        except requests.exceptions.SSLError:
            error = 'TLS certificate or handshake failure'
        except requests.Timeout:
            error = 'Request timed out'
        except requests.RequestException:
            error = 'Network connection failed'
        except OSError as exc:
            error = 'Windows I/O failure '+str(exc.errno)
        except Exception as exc:
            error = 'Unexpected response or local failure ('+type(exc).__name__+')'
        elapsed = round((time.monotonic()-start)*1000)
        detail = ' · '.join(self.info+[str(elapsed)+' ms',error or self.note]).rstrip(' ·')
        if error:
            for key in STAGES:
                self.rows.setdefault(key,'Skipped')
            self.report(name,'Failed',detail)
            raise Problem(name+' · '+detail)
        self.report(name,'Passed',detail)
        return result

    def api(self,url,**kwargs):
        headers = {**UA,'Accept':'application/json',**kwargs.pop('headers',{})}
        method = 'POST' if 'data' in kwargs or 'json' in kwargs else 'GET'
        r = requests.request(method,url,headers=headers,timeout=(10,25),allow_redirects=False,**kwargs)
        self.info.append('HTTP '+str(r.status_code))
        try:
            data = r.json()
        except ValueError:
            data = {}
        if not isinstance(data,dict):
            data = {}
        self.info.extend(v for v in identifiers(data,r.headers) if v not in self.info)
        if r.status_code==404 and url.endswith('/minecraft/profile'):
            raise Problem('No Java profile found for this account · '+safe_error(data,404))
        if r.status_code!=200 or data.get('error') or data.get('XErr'):
            raise Problem(safe_error(data,r.status_code))
        if not data and url.endswith('/minecraft/profile'):
            raise Problem('No Java profile returned')
        require(data,'Missing JSON response')
        return data


def browser_grant(client,trace):
    from http.server import HTTPServer,BaseHTTPRequestHandler
    import webbrowser
    url,state,verifier = mc.microsoft_account.get_secure_login_data(client,REDIRECT)
    params = parse_qs(urlparse(url).query)
    challenge = base64.urlsafe_b64encode(hashlib.sha256(verifier.encode('ascii')).digest()).decode().rstrip('=')
    expected = dict(client_id=client,redirect_uri=REDIRECT,response_type='code',response_mode='query',
                    scope=SCOPE,state=state,code_challenge=challenge,code_challenge_method='S256')
    require(url.split('?')[0]==AUTHORITY+'authorize' and state and 43<=len(verifier)<=128 and
            all(params.get(k)==[v] for k,v in expected.items()),'Unexpected OAuth request configuration')

    class Callback(BaseHTTPRequestHandler):
        timeout = 3
        def log_message(self,*args): pass
        def do_GET(self):
            if self.headers.get('Host','').lower()!='localhost:36471' or not self.path.startswith('/?'):
                self.send_error(404)
                return
            query = parse_qs(self.path[2:],keep_blank_values=True,max_num_fields=40)
            if query.get('state')!=[state]:
                self.server.mismatch = True
                self.send_error(400)
                return
            if 'error' in query:
                details = {k:v[0] for k,v in query.items()}
                trace.info.extend(identifiers(details,{}))
                self.server.failure = safe_error(details,400)
            elif len(query.get('code',[]))==1 and query['code'][0]:
                self.server.code = query['code'][0]
            else:
                self.server.failure = 'Missing or duplicate authorization code'
            self.send_response(200)
            self.send_header('Content-Type','text/html; charset=utf-8')
            self.send_header('Cache-Control','no-store')
            self.send_header('Referrer-Policy','no-referrer')
            self.end_headers()
            self.wfile.write(b"<script>history.replaceState(null,'','/')</script>Return to Slate for your sign-in result. You can close this tab.")

    class LocalServer(HTTPServer):
        allow_reuse_address = False
        def handle_error(self,*args): pass

    try:
        listener = LocalServer(('127.0.0.1',36471),Callback)
    except OSError:
        raise Problem('Cannot bind localhost port 36471. Close any other pending sign-in.') from None
    with listener:
        listener.timeout = 1
        require(webbrowser.open(url+'&prompt=select_account'),'Windows could not open the browser')
        emit(progress='Complete sign-in on Microsoft’s page within five minutes.')
        deadline = time.monotonic()+300
        while time.monotonic()<deadline:
            listener.handle_request()
            if hasattr(listener,'failure'):
                raise Problem(listener.failure)
            if hasattr(listener,'code'):
                trace.note = 'State verified · S256'
                return listener.code,verifier
        raise Problem('Callback state mismatch' if hasattr(listener,'mismatch') else 'No callback received within five minutes')


def login(q,root):
    diagnostic = q['action']=='diagnose'
    interactive = diagnostic or q['action']=='login'
    trace = AuthTrace(root,diagnostic)
    client = str(q.get('client','')).lower()
    def configuration():
        require(re.fullmatch('[0-9a-f-]{36}',client) and uuid.UUID(client).int,'Invalid client ID')
        if diagnostic and CLIENT_ID:
            require(client==CLIENT_ID,'Saved ID differs from the submitted Slate ID')
        trace.note = client+' · consumers · '+SCOPE+' · '+REDIRECT
    trace.stage('Configuration',configuration)

    def exchange(grant,**fields):
        cid = str(uuid.uuid4())
        trace.info.append('client-request-id '+cid)
        data = trace.api(AUTHORITY+'token',data=dict(client_id=client,grant_type=grant,scope=SCOPE,**fields),
                         headers={'client-request-id':cid,'return-client-request-id':'true'})
        require(isinstance(data.get('access_token'),str) and data['access_token'],'Access token missing')
        if not data.get('refresh_token') and grant=='refresh_token':
            data['refresh_token'] = fields['refresh_token']
        require(isinstance(data.get('refresh_token'),str) and data['refresh_token'],'Refresh token missing')
        return data

    def refresh(uid):
        path = root/(uid+'.bin')
        require(path.is_file(),'Saved sign-in missing. Sign in again.')
        token = vault(path.read_bytes(),False).decode()
        return exchange('refresh_token',refresh_token=token)

    if interactive:
        code,verifier = trace.stage('Browser callback',lambda:browser_grant(client,trace))
        oauth = trace.stage('Microsoft token',lambda:exchange('authorization_code',code=code,code_verifier=verifier,redirect_uri=REDIRECT))
    else:
        uid = q['account']
        require(re.fullmatch('[0-9a-f]{32}',uid),'Invalid saved profile ID')
        oauth = trace.stage('Refresh token',lambda:refresh(uid))

    if interactive:
        # Exercise the same refresh grant used on subsequent launches before committing a profile.
        def roundtrip():
            with tempfile.TemporaryFile(dir=root) as probe:
                probe.write(vault(oauth['refresh_token'].encode(), True))
                probe.seek(0)
                recovered = vault(probe.read(), False).decode()
                require(recovered == oauth['refresh_token'], 'Windows protection verification failed')
                return recovered
        recovered = trace.stage('Windows protection',roundtrip)
        oauth = trace.stage('Refresh token',lambda:exchange('refresh_token',refresh_token=recovered))

    def xbox(url,properties,relying):
        data = trace.api(url,json=dict(Properties=properties,RelyingParty=relying,TokenType='JWT'))
        require(isinstance(data.get('Token'),str) and data['Token'],'Xbox token missing')
        claims = data['DisplayClaims']['xui'][0]
        require(isinstance(claims.get('uhs'),str) and claims['uhs'],'Xbox user hash missing')
        return data['Token'], claims

    xbl,user = trace.stage('Xbox Live',lambda:xbox('https://user.auth.xboxlive.com/user/authenticate',
        dict(AuthMethod='RPS',SiteName='user.auth.xboxlive.com',RpsTicket='d='+oauth['access_token']),'http://auth.xboxlive.com'))
    def authorize():
        token,claims = xbox('https://xsts.auth.xboxlive.com/xsts/authorize',
                            dict(SandboxId='RETAIL',UserTokens=[xbl]),'rp://api.minecraftservices.com/')
        require(claims['uhs']==user['uhs'],'Xbox identity mismatch')
        return token,claims
    xsts,claims = trace.stage('XSTS',authorize)
    def session():
        request_id = str(uuid.uuid4())
        trace.info.append('client-request-id '+request_id)
        data = trace.api(SERVICES+'authentication/login_with_xbox',headers={'client-request-id':request_id},json={'identityToken':'XBL3.0 x='+claims['uhs']+';'+xsts})
        require(isinstance(data.get('access_token'),str) and data['access_token'],'Minecraft session token missing')
        return data['access_token']
    access = trace.stage('Minecraft Services',session)
    headers = {'Authorization':'Bearer '+access}
    def ownership():
        items = trace.api(SERVICES+'entitlements/mcstore',headers=headers).get('items')
        require(isinstance(items,list),'Missing entitlement list')
        owned = any(item.get('name') in ('game_minecraft','product_minecraft') for item in items)
        trace.note = 'Java entitlement present' if owned else 'No direct license returned · checking Java profile access'
        return owned
    owned = trace.stage('Java entitlements',ownership)
    def profile():
        data = trace.api(SERVICES+'minecraft/profile',headers=headers)
        require(re.fullmatch('[0-9a-f]{32}',data.get('id','')) and re.fullmatch('[a-zA-Z0-9_]{1,16}',data.get('name','')),'Invalid Java profile')
        if not interactive:
            require(data['id']==uid,'Saved account does not match the Java profile')
        return data
    account = trace.stage('Java profile',profile)
    trace.stage('Ownership',lambda:require(owned,'No game_minecraft or product_minecraft entitlement returned. Check Java access on this account.'))
    uid = account['id']
    def save(token):
        protected = vault(token.encode(),True)
        require(vault(protected,False)==token.encode(),'Windows storage verification failed')
        path = root/(uid+'.bin')
        tmp = root/(uid+'.'+uuid.uuid4().hex+'.tmp')
        try:
            tmp.write_bytes(protected)
            tmp.replace(path)
        finally:
            tmp.unlink(missing_ok=True)
    trace.stage('Windows storage',lambda:save(oauth['refresh_token']))
    return dict(id=uid,name=account['name'],xuid=claims.get('xid',''),access_token=access)

def game_command(version,game,opts,client,xuid):
    args=mc.command.get_minecraft_command(version,game,opts)
    if not xuid and '${auth_xuid}' in args:
        i=args.index('${auth_xuid}')
        if i and args[i-1]=='--xuid':del args[i-1:i+1]
    return [a.replace('${auth_xuid}',str(xuid)).replace('${clientid}',client) for a in args]

def launch(q,root,instance):
    require(q.get('account'),'Sign in to a Microsoft account with Minecraft Java access.')
    version=q['version']
    game=root/'game'
    emit(progress='Checking Minecraft access…')
    account=login(q,root)
    emit(progress='Preparing Minecraft '+version+' and Java…')
    last=0
    def status(s):
        nonlocal last
        if time.monotonic()-last>.6:
            emit(progress=s.split('/')[-1][:90])
            last=time.monotonic()
    callbacks={'setStatus':status}
    mc.install.install_minecraft_version(version,game,callback=callbacks)
    meta=json.loads((game/'versions'/version/(version+'.json')).read_text(encoding='utf-8'))
    runtime=meta.get('javaVersion',{}).get('component','jre-legacy')
    java=mc.runtime.get_executable_path(runtime,game)
    if not java:
        mc.runtime.install_jvm_runtime(runtime,game,callback=callbacks)
        java=mc.runtime.get_executable_path(runtime,game)
    require(java,'Could not prepare the required Java runtime.')
    if q['fabric']:
        emit(progress='Preparing Fabric…')
        version=mc.mod_loader.get_mod_loader('fabric').install(version,game,callback=callbacks,java=java)
    opts=dict(username=account['name'],uuid=account['id'],token=account['access_token'],launcherName='Slate',launcherVersion='1.0',
        executablePath=java,gameDirectory=str(instance),enableLoggingConfig=True,
        jvmArguments=['-Xmx'+str(max(1024,min(32768,int(q['ram']))))+'M','-Dlog4j2.formatMsgNoLookups=true'])
    cmd=game_command(version,game,opts,q["client"],account["xuid"])
    if q['action']=='launch' and q.get('fabric') and q.get('clientHud') and q['version']=='1.21.6':
        client_jar=HERE/'slate-client-1.21.6.jar'
        require(client_jar.is_file(),'Slate Client is missing. Repair the launcher or disable Slate Client in Game settings.')
        cmd.insert(1,'-Dfabric.addMods='+str(client_jar))
    if q['action']=='native':
        cmd.insert(1,'-Dslate.session='+q['id'])
        cmd+=['--disableMultiplayer','--width','960','--height','540']
    elif q['fullscreen']:cmd+=['--fullscreen']
    else:cmd+=['--width',str(int(q['width'])),'--height',str(int(q['height']))]
    instance.mkdir(exist_ok=True,parents=True)
    child=subprocess.Popen(cmd,cwd=instance,creationflags=subprocess.CREATE_NO_WINDOW,stdin=subprocess.DEVNULL,stdout=subprocess.DEVNULL,stderr=subprocess.DEVNULL)
    return dict(pid=child.pid)
def textures(q,root):
    """Read installed vanilla assets or fetch the verified release. Never run the archive."""
    from zipfile import ZipFile, BadZipFile
    import io
    version=q['version']
    cache=root/'textures'
    cache.mkdir(exist_ok=True)
    target=cache/(version+'.zip')
    prefix='assets/minecraft/textures/'
    def fetch(url,limit,sha=None):
        u=urlparse(url)
        require(u.scheme=='https' and u.hostname in ('piston-meta.mojang.com','piston-data.mojang.com',
                'launcher.mojang.com','launchermeta.mojang.com'),'Unexpected Minecraft download host.')
        with requests.get(url,headers=UA,stream=True,allow_redirects=False,timeout=45) as r:
            require(r.status_code==200,'Unable to load the Minecraft release. Retry later.')
            buf=bytearray()
            for chunk in r.iter_content(131072):
                buf.extend(chunk)
                require(len(buf)<=limit,'Release download exceeds its size limit.')
            if sha:require(hashlib.sha1(buf).hexdigest()==sha,'Minecraft release verification failed. Try again.')
            return buf
    def index(source):
        total=0
        size=0
        with ZipFile(source) as src, tempfile.TemporaryDirectory(dir=cache) as tmp:
            part=Path(tmp)/'library.zip'
            with ZipFile(part,'w') as dst:
                for entry in src.infolist():
                    path=entry.filename
                    if not path.startswith(prefix):continue
                    name=path[len(prefix):]
                    if not re.fullmatch(r'[a-zA-Z0-9._/-]+\.png(?:\.mcmeta)?',name) or '..' in name or name.startswith('/'):continue
                    size+=entry.file_size
                    require(size<=256*1024*1024 and entry.file_size<=16*1024*1024,'Texture library too large.')
                    dst.writestr(name,src.read(entry))
                    if name.endswith('.png'):total+=1
            require(total>0,'No textures in this version archive.')
            os.replace(part,target)
        return dict(total=total)
    if not q.get('id')=='refresh':
        for base in (root/'game',Path(os.environ.get('APPDATA',str(root)))/'.minecraft'):
            jar=base/'versions'/version/(version+'.jar')
            if jar.is_file():
                try:return index(jar)
                except (BadZipFile,Problem,OSError):pass
    manifest=json.loads(fetch('https://piston-meta.mojang.com/mc/game/version_manifest_v2.json',8000000))
    release=next((r for r in manifest['versions'] if r['id']==version and r['type']=='release'),None)
    require(release,'Version unavailable in the official catalog.')
    client=json.loads(fetch(release['url'],8000000,release['sha1']))['downloads']['client']
    data=fetch(client['url'],min(client['size'],160*1024*1024),client['sha1'])
    return index(io.BytesIO(data))

def run(q):
    require(q['version'] in VERSIONS,'Unsupported release.')
    root=Path(q['root'])
    root.mkdir(exist_ok=True,parents=True)
    folder=root/'instances'/q['version']
    a=q['action']
    if a!='search' or not q.get('curse'):os.environ.pop('CURSEFORGE_API_KEY',None)
    if a in ('modproject','modmedia','modreleases','modcompatible'):return mod_detail(q)
    if a=='search':return search(q)
    if a in ('packplan','packdownload'):return pack_download(q,folder)
    if a=='textures':return textures(q,root)
    if a in ('plan','install'):return plan(q,folder)
    if a in ('login','diagnose'):
        account=login(q,root)
        return dict(id=account['id'],title=account['name'])
    if a=='native':
        import shutil
        require(q['version'] in ('1.21','1.21.1','1.21.2','1.21.3','1.21.4','1.21.5','1.21.6','1.21.7','1.21.8','1.21.9','1.21.10') and re.fullmatch('[0-9a-f]{32}',q['id']),'Unsupported live preview.')
        preview=root/'studio-live'/q['version']
        require((preview/'resourcepacks'/'Slate'/'pack.mcmeta').is_file(),'Pack staging failed.')
        mods=preview/'mods'
        mods.mkdir(parents=True,exist_ok=True)
        shutil.copyfile(HERE/'slate-preview.jar',mods/'slate-preview.jar')
        options=preview/'options.txt'
        settings=options.read_text('utf-8').splitlines() if options.exists() else []
        forced={'resourcePacks':'["vanilla","file/Slate"]','pauseOnLostFocus':'false','fullscreen':'false','maxFps':'60'}
        settings=[line for line in settings if line.partition(':')[0] not in forced]
        options.write_text('\n'.join(settings+[k+':'+v for k,v in forced.items()])+'\n',encoding='utf-8')
        return launch(dict(q,fabric=True),root,preview)

    if a=='preview':
        return launch(dict(q,fabric=False),root,root/'preview'/q['version'])
    if a=='launch':return launch(q,root,folder)
    raise Problem('Unknown action.')
if __name__=='__main__':
    try:emit(**run(json.loads(sys.stdin.buffer.readline().decode('utf-8-sig'))))
    except SearchLimit as e:emit(error=str(e),retrySeconds=e.seconds)
    except Problem as e:emit(error=str(e))
    except mc.exceptions.AzureAppNotPermitted:emit(error='Microsoft app not approved for Minecraft access.')
    except mc.exceptions.AccountNotOwnMinecraft:emit(error='This account needs Minecraft Java Edition access.')
    except mc.exceptions.InvalidRefreshToken:emit(error='Sign in again to renew Minecraft access.')
    except requests.RequestException:emit(error='Service unavailable. Check your connection and retry.')
    except Exception as e:emit(error='Could not complete this step ('+type(e).__name__+'). Check the settings and try again.')

