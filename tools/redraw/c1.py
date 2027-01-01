from gp import *
import collections
for k in('CATCH1','CATCH2','CATCH3'):
    a=np.asarray(Image.open(ORI+k+'.png').convert('RGBA'));H,W=a.shape[:2];fr=[a[y:y+200,x:x+200] for y in range(0,H,200) for x in range(0,W,200)]
    fr=[f for f in fr if f[...,3].any()]
    print(k,len(fr),[len(np.unique(f[f[...,3]==255][:,:3],axis=0)) for f in fr])
    out=[]
    for f in fr:
        y,x=np.nonzero(f[...,3]==255);out.append((int((f[...,3]==255).sum()),int(x.min()),int(x.max()),int(y.min()),int(y.max())))
    print(out)
    np.save(k+'.npy',np.array(fr))
