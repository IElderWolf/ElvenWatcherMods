import collections
from c6 import *
K=lambda a:(a[...,0]<<16)|(a[...,1]<<8)|a[...,2]
# complete pose 1 (and 11) through the one-to-one tints of CATCH2
for it in range(2):
    for i in range(7,29):
        w=where[('CATCH2',i)];j,y,x=w;h,wd=poses[j].shape;f=K(F['CATCH2'][i])[y:y+h,x:x+wd]
        b=base[j];M=collections.defaultdict(collections.Counter)
        G=globals().setdefault('TM',{})
        for l,c in zip(f[b>=0].tolist(),b[b>=0].tolist()):M[l][c]+=1
        for yy,xx in zip(*np.nonzero(poses[j]&(b<0))):
            l=int(f[yy,xx])
            if l in M:b[yy,xx]=M[l].most_common(1)[0][0]
for j in(1,11):print(j,'unknown',int((poses[j]&(base[j]<0)).sum()))
def score(f,b,y,x):
    h,w=b.shape;r=f[y:y+h,x:x+w];ok=(b>=0);B=rgb(b);d=r[...,:3]-B;n=0;A=np.zeros((h,3),int);G=np.zeros(b.shape,bool)
    for yy in range(h):
        q=ok[yy]&(r[yy,:,3]==255)
        if not q.any():continue
        dd=d[yy][q];l=r[yy][q][:,:3];best=None
        u,c=np.unique(dd[(dd>=0).all(1)],axis=0,return_counts=True)
        # candidate add per channel: most common difference among unclamped
        a=[]
        for ch in range(3):
            z=dd[(l[:,ch]<255)&(dd[:,ch]>=0),ch]
            if len(z):u,c=np.unique(z,return_counts=True);a.append(int(u[c.argmax()]))
            else:a.append(int(max(0,dd[:,ch].max())))
        pred=np.minimum(255,B[yy]+a);g=(np.abs(pred-r[yy][...,:3]).max(1)<=3)&q_full(ok[yy],r[yy]);A[yy]=a;G[yy]=g;n+=g.sum()
    return n,A,G
def q_full(o,r):return o&(r[:,3]==255)
res={}
for k in('CATCH1','CATCH3'):
    for i,f in enumerate(F[k]):
        best=None
        for j in(0,1,2,3):
            b=base[j]
            for y in(68,69,70):
                for x in range(84,90):
                    n,A,G=score(f,b,y,x)
                    if best is None or n>best[0]:best=(n,j,y,x,A,G)
        res[(k,i)]=best;print(k,i,best[:4],int((f[...,3]==255).sum()),end=' | ')
pickle.dump((base,res),open('catch.pkl','wb'))
