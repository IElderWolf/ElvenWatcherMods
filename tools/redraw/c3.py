from c2 import *
# CATCH3: where does each pose sit (palette pixels inside)
base={}
def vote():
    V={}
    for (k,i),(j,y,x) in where.items():
        h,w=poses[j].shape;f=F[k][i][y:y+h,x:x+w];ok=ispal(f)&poses[j];V.setdefault(j,[]).append(np.where(ok,key(f),-1))
    for j,L in V.items():
        L=np.array(L);b=np.full(L.shape[1:],-1)
        for v in np.unique(L[L>=0]):pass
        for y in range(b.shape[0]):
            for x in range(b.shape[1]):
                q=L[:,y,x];q=q[q>=0]
                if len(q):u,c=np.unique(q,return_counts=True);b[y,x]=u[c.argmax()]
        base[j]=b
vote()
for i,f in enumerate(F['CATCH3']):
    best=(0,)
    pk=np.where(ispal(f),key(f),-2)
    for j,b in base.items():
        h,w=b.shape
        if (b>=0).sum()<300:continue
        for y in range(64,76):
            for x in range(80,92):
                s=(pk[y:y+h,x:x+w]==b).sum()
                if s>best[0]:best=(s,j,y,x)
    where[('CATCH3',i)]=best[1:] if best[0]>250 else None
    print(i,best,end='; ')
print()
vote2=vote;wh={a:b for a,b in where.items() if b};where.clear();where.update(wh);vote()
for j,b in base.items():print(j,poses[j].sum(),'known',(b>=0).sum(),'unknown',(poses[j]&(b<0)).sum(),sum(1 for v in where.values() if v[0]==j))
import pickle;pickle.dump((poses,where,base,PAL),open('poses.pkl','wb'))
