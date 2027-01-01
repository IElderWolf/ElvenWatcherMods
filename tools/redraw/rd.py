import sys;sys.path.insert(0,'/tmp/cov')
from c5 import *
import struct,shutil
def wr(f,R):open(f,'wb').write(b'EWO1'+struct.pack('<i',len(R))+b''.join(struct.pack('<i',len(n.encode()))+n.encode()+struct.pack('<i',len(d))+d for n,d in R.items()))
B='/mnt/user-data/outputs/ElvenWatcherMod/BepInEx/plugins/';Q=B+'MenuHeroine/redrawn/';os.makedirs(Q,exist_ok=True);os.makedirs(B+'HeroineOutfits/outfits',exist_ok=True);os.makedirs(B+'ExtraHeroineSprites',exist_ok=True)
for d in ALL:
    R={f[:-4]:open('new/'+d+'/'+f,'rb').read() for f in sorted(os.listdir('new/'+d)) if f.endswith('.png')};wr(Q+d+'.outfit',R);print(d,len(R),os.path.getsize(Q+d+'.outfit'))
for d in NEW:shutil.copy('new/'+d+'.outfit',B+'HeroineOutfits/outfits/')
shutil.copy('new/_masks/hair.masks',B+'ExtraHeroineSprites/hair.masks')
shutil.copy('/mnt/user-data/uploads/Elven Watcher/BepInEx/plugins/ExtraHeroineSprites/hair.masks',B+'ExtraHeroineSprites/hair.masks.before')
shutil.copy('/root/w/out/MenuHeroine.dll',B+'MenuHeroine/')
