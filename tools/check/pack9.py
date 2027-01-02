from clean import *
from PIL import Image
import shutil
sys.path.insert(0,'/root/nb')
from io_ import rd as rdp,wr as wrp
N6=['Бездонная сирена','Гранатовая корона','Нефритовая стража','Полуночный прилив','Призрачный лотос','Солнечный феникс']
if __name__=='__main__':
    for d in N6:
        for n in('受傷1','受傷2','受傷3'):print(d,n,job((d,n))[1:])
    W=set();cnt=collections.Counter()
    for d in SIX+N6:
        R,src=sheets(d);P={}
        for f in sorted(os.listdir('done/'+d)):
            n=f[:-4]
            if d in N6 and not n.startswith('受傷'):continue
            assert not explicit(n);b=open('done/%s/%s'%(d,f),'rb').read();s=src[n];cnt[s]+=1
            if s=='loose':p=HO+d+'/'+f;open(p,'wb').write(b);W.add(p);continue
            q=HO+d+'.outfit' if s=='pack' else RD+d+'.outfit'
            if s=='redrawn' and os.path.exists(RD+d+'.attacks') and n in rdp(RD+d+'.attacks'):q=RD+d+'.attacks'
            P.setdefault(q,rdp(q))[n]=b
        for q,o in P.items():wrp(q,o);W.add(q)
        R2,s2=sheets(d);assert set(R2)==set(R) and s2==src
        for n in R:
            f='done/%s/%s.png'%(d,n);want=open(f,'rb').read() if os.path.exists(f) and (d in SIX or n.startswith('受傷')) else R[n];assert R2[n]==want,(d,n)
    print(cnt,len(W));O='/mnt/user-data/outputs/ElvenWatcherMod/BepInEx/plugins/'
    L=[]
    for p in sorted(W):
        r=p[len(B):];os.makedirs(os.path.dirname(O+r),exist_ok=True);shutil.copy(p,O+r);L.append(r)
    import json;json.dump([dict(stagedPath=O+r,devicePath='D:\\Steam\\steamapps\\common\\Elven Watcher\\BepInEx\\plugins\\'+r.replace('/','\\')) for r in L if '/outfits/' in r and r.endswith('.png')],open('/tmp/c1.json','w'));json.dump([dict(stagedPath=O+r,devicePath='D:\\Steam\\steamapps\\common\\Elven Watcher\\BepInEx\\plugins\\'+r.replace('/','\\')) for r in L if not r.endswith('.png')],open('/tmp/c2.json','w'))
    print(*[os.path.getsize(B+r)//2**20 for r in L if not r.endswith('.png')])
