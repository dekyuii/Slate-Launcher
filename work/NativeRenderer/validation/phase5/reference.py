import sys,json,subprocess
from pathlib import Path
sys.path.insert(0,sys.argv[1])
import slate
slate.emit=lambda **kw:None
root=Path.home()/'AppData/Local/SlateNative/Minecraft'
dst=Path(__file__).resolve().parent/'reference'
try:
 q=json.loads((root/'launcher.json').read_text(encoding='utf-8-sig'))
 assert q.get('account')
 q["action"]="launch"
 a=slate.login(q,root)
 print('Minecraft Java profile verified',flush=True)
 opts=dict(username=a['name'],uuid=a['id'],token=a['access_token'],launcherName='Slate',launcherVersion='1.0',executablePath=sys.argv[2],gameDirectory=str(dst),enableLoggingConfig=True,jvmArguments=['-Xmx3072M','-Dslate.reference=true'])
 cmd=slate.game_command('fabric-loader-0.20.1-1.21.6',root/'game',opts,q['client'],a['xuid'])
 (dst/'options.txt').write_text('version:4435\nskipMultiplayerWarning:true\nonboardAccessibility:false\npauseOnLostFocus:false\nrenderDistance:5\nsimulationDistance:5\nglintSpeed:0.0\nglintStrength:1.0\nfov:-0.75\nfovEffectScale:0.0\ntutorialStep:none\nchatOpacity:0.0\ngamma:0.0\nbobView:false\nmaxFps:60\n')
 if (dst/'saves/New World/level.dat').exists():cmd+=['--quickPlaySingleplayer','New World']
 p=subprocess.Popen(cmd+['--disableMultiplayer','--width','960','--height','540'],cwd=dst,stdout=subprocess.DEVNULL,stderr=subprocess.DEVNULL)
 print('Launched isolated game',p.pid)
except slate.Problem as e:
 import re
 print('Stage',str(e).split(' · ')[0][:25] if ' · ' in str(e) else 'unknown',re.findall(r'HTTP [0-9]{3}',str(e)));sys.exit(1)
except Exception as e: print('Failed',type(e).__name__);sys.exit(1)