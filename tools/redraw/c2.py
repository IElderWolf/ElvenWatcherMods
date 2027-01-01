import numpy as np
F={k:np.load(k+'.npy').astype(int) for k in('CATCH1','CATCH2','CATCH3')}
PAL=np.unique(F['CATCH1'][-1][F['CATCH1'][-1][...,3]==255][:,:3],axis=0)
for k in F:
    for f in F[k][-3:]:
        PAL=np.unique(np.vstack([PAL]),axis=0)
key=lambda a:(a[...,0]<<16)|(a[...,1]<<8)|a[...,2]
PK=set(key(PAL).tolist());ispal=lambda f:np.isin(key(f),list(PK))&(f[...,3]==255)
# poses: silhouettes of CATCH1/2
def crop(m):
    y,x=np.nonzero(m);return y.min(),x.min(),m[y.min():y.max()+1,x.min():x.max()+1]
poses=[];where={}
for k in('CATCH1','CATCH2'):
    for i,f in enumerate(F[k]):
        y,x,m=crop(f[...,3]==255)
        for j,(pm) in enumerate(poses):
            if pm.shape==m.shape and (pm==m).all():break
        else:poses.append(m);j=len(poses)-1
        where[(k,i)]=(j,y,x)
print([ (p.shape,int(p.sum())) for p in poses]);print({a:b[0] for a,b in where.items()})
