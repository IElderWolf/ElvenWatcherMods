import sys;sys.path.insert(0,'/tmp/cov')
from c5 import *
from concurrent.futures import ProcessPoolExecutor
B='/home/claude/elvenwatchermods/mods-source/';HO=B+'HeroineOutfits/outfits/';RD=B+'MenuHeroine/redrawn/'
def sheets(d):
    R=dict(read(HO+d+'.outfit'));src={k:'pack' for k in R}
    if os.path.isdir(HO+d):
        for f in os.listdir(HO+d):
            if f.endswith('.png'):R[f[:-4]]=open(HO+d+'/'+f,'rb').read();src[f[:-4]]='loose'
    for k,v in read(RD+d+'.outfit').items():R[k]=v;src[k]='redrawn'
    if os.path.exists(RD+d+'.attacks'):
        for k,v in read(RD+d+'.attacks').items():R[k]=v;src[k]='redrawn'
    return R,src
def orig(n):
    for p in(ORI+n+'.png',):
        if os.path.exists(p):return np.asarray(Image.open(p).convert('RGBA'))
def one(d):
    R,src=sheets(d);o={}
    for n,b in R.items():
        if n in('#attacks','#preview'):o[n]=(src[n],len(b));continue
        try:
            a=Image.open(io.BytesIO(b));a.load();a=np.asarray(a.convert('RGBA'))
        except Exception as e:o[n]=(src[n],'BROKEN '+str(e));continue
        g=orig(n)
        if g is None:o[n]=(src[n],a.shape[:2],'no original');continue
        if g.shape!=a.shape:o[n]=(src[n],'SIZE',a.shape,g.shape);continue
        op=g[...,3]>0;o[n]=(src[n],a.shape[:2],int((a[...,3]!=g[...,3]).sum()),round(float((a[op][:,:3]!=g[op][:,:3]).any(1).mean()),4))
    return d,o
if __name__=='__main__':
    with ProcessPoolExecutor(4) as X:Q=dict(X.map(one,ALL))
    pickle.dump(Q,open('qa/q1.pkl','wb'));names=sorted(set().union(*[set(v) for v in Q.values()]));print(len(Q),'outfits',len(names),'sheets')
    for n in names:
        v=[Q[d].get(n) for d in ALL];miss=[d for d in ALL if n not in Q[d]];bad=[(d,x) for d,x in zip(ALL,v) if x and(len(x)<4 and not n[0]=='#' or len(x)==4 and(x[1]=='SIZE' or x[2]))]
        ch=[x[3] for x in v if x and len(x)==4 and x[1]!='SIZE']
        print(n,collections.Counter(x[0] for x in v if x),'changed %.3f..%.3f'%(min(ch),max(ch)) if ch else '','MISS %s'%miss if miss else '','BAD %s'%bad[:2]+str(len(bad)) if bad else '')
