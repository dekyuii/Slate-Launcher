"""Generate the exact-version adapters from Mojang's client class names."""
from pathlib import Path
import re,sys,hashlib
base=Path(sys.argv[1]); dest=Path(sys.argv[2]); maps=Path(sys.argv[3]);v=sys.argv[4]
hashes={'1.21.6':'848855615bc81e3db1c85e69b6afb150807a1261','1.21.7':'8d83af626cae1865deaf55fbf96934be4886fd45','1.21.8':'bdeb624c3aefba11d9d40f34bc96176350b549b6'}
def mapping(ver):
 raw=(maps/(ver+'.txt')).read_bytes()
 if hashlib.sha1(raw).hexdigest()!=hashes[ver]:raise ValueError('Wrong mapping '+ver)
 return dict(re.findall(r'^([^\s]+) -> ([^:]+):$',raw.decode(),re.M))
old=mapping('1.21.6');new=mapping(v)
replace={s:new[k] for k,s in old.items() if k in new and new[k]!=s}
dest.mkdir(exist_ok=True,parents=True)
for f in base.glob('*.java'):
 s=f.read_text(encoding='utf-8')
 def remap(m):
  x=m[1]
  if x in replace and len(x)>=3:return '"'+replace[x]+'"'
  return m[0]
 s=re.sub(r'"([a-z]+(?:\$[a-z]+)?)"',remap,s)
 (dest/f.name).write_text(s,encoding='utf-8')
print(v,'short renames',[(x,y) for x,y in replace.items() if len(x)<3][:4])