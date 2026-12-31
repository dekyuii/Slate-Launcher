import requests,zipfile,io,hashlib,pathlib,concurrent.futures
v="1.21.6"
r=requests.get('https://piston-meta.mojang.com/mc/game/version_manifest_v2.json').json()
info=requests.get(next(a['url'] for a in r['versions'] if a['id']==v)).json()
D=pathlib.Path("lib")
D.mkdir(exist_ok=True)
def get(a):
 p=D/a['path'].split('/')[-1]
 if not p.exists():
  b=requests.get(a['url'],timeout=45).content
  assert hashlib.sha1(b).hexdigest()==a['sha1'],p
  p.write_bytes(b)
with concurrent.futures.ThreadPoolExecutor(6) as pool:
 list(pool.map(get,[a["downloads"]["artifact"] for a in info['libraries'] if 'natives-' not in a['name'] or a['name'].endswith('natives-windows')]))
a=info['downloads']['client_mappings']
b=requests.get(a['url']).content
assert hashlib.sha1(b).hexdigest()==a['sha1']
pathlib.Path("client.txt").write_bytes(b)
