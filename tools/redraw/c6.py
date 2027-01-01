import numpy as np,pickle
poses,where,base,PAL=pickle.load(open('poses.pkl','rb'))
F={k:np.load(k+'.npy').astype(int) for k in('CATCH1','CATCH2','CATCH3')}
rgb=lambda k:np.stack([(k>>16)&255,(k>>8)&255,k&255],-1)
def basefull(k,i):
    w=where.get((k,i));f=F[k][i];B=np.full(f.shape[:2],-1)
    if w:
        j,y,x=w;b=base[j];B[y:y+b.shape[0],x:x+b.shape[1]]=b
    return B
if __name__=='__main__':
  for k,i in(('CATCH1',0),('CATCH1',3),('CATCH1',5),('CATCH1',8),('CATCH3',3),('CATCH3',6)):
    B=basefull(k,i);f=F[k][i];m=B>=0;b=rgb(B)[m].astype(float);l=f[...,:3][m].astype(float);ys=np.nonzero(m)[0]
    print(k,i)
    # fit per row: lit = A*b + c per channel
    for y in range(ys.min(),ys.max()+1,4):
        q=ys==y
        if q.sum()<6:continue
        r=[]
        for c in range(3):
            A=np.stack([b[q,c],np.ones(q.sum())],1);s,res,_,_=np.linalg.lstsq(A,l[q,c],rcond=None);e=np.abs(A@s-l[q,c]).max();r.append('%.2f %4d e%d'%(s[0],s[1],e))
        print(y,q.sum(),r)
