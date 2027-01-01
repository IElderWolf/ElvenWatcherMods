from c6 import *
import collections
base,res=pickle.load(open('catch.pkl','rb'))
K=lambda a:(a[...,0]<<16)|(a[...,1]<<8)|a[...,2]
FIT={}
for i,f in enumerate(F['CATCH2']):
    j,y,x=where[('CATCH2',i)];h,w=poses[j].shape;r=f[y:y+h,x:x+w];m=poses[j]
    if i<7:
        b0=base[0];hh,ww=b0.shape;yy=((np.arange(h)+.5)*hh/h).astype(int);xx=((np.arange(w)+.5)*ww/w).astype(int);b=b0[yy][:,xx]
    elif j==11:
        b2=base[2];b=b2
    else:b=base[j]
    M=collections.defaultdict(collections.Counter);l=K(r)
    for p,q in zip(l[m&(b>=0)].tolist(),b[m&(b>=0)].tolist()):M[p][q]+=1
    T={p:c.most_common(1)[0][0] for p,c in M.items()}
    ks=list(T);L=rgb(np.array(ks)).astype(float);B=rgb(np.array([T[q] for q in ks])).astype(float)
    # robust linear per channel on unclamped
    fit=[]
    for c in range(3):
        g=(L[:,c]<255)&(L[:,c]>0)
        if g.sum()<4:fit.append((0,255.));continue
        bx,ly=B[g,c],L[g,c];best=None
        for a in range(len(bx)):
            for d in range(a):
                if bx[a]==bx[d]:continue
                s=(ly[a]-ly[d])/(bx[a]-bx[d]);o=ly[a]-s*bx[a]
                if not 0<=s<=1.3:continue
                n=(np.abs(s*bx+o-ly)<=2).sum()
                if best is None or n>best[0]:best=(n,s,o)
        fit.append((best[1],best[2]));
    pred=np.clip(B*[q[0] for q in fit]+[q[1] for q in fit],0,255)
    bad=(np.abs(pred-L).max(1)>6)
    FIT[i]=(fit,T)
    print(i,j,'colours',len(ks),'bad',int(bad.sum()),[(round(a,2),round(b)) for a,b in fit])
pickle.dump(FIT,open('fit2.pkl','wb'))
