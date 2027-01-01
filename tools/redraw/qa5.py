from qa1 import *
import gzip
NM=[c+k+str(i) for c in('弓箭','戰士','法師') for k in('放傷害技能','集氣') for i in(1,2,3)]
def rd(d,n):return np.frombuffer(gzip.open('/tmp/cov/qa/at/%s_%s.gz'%(d,n)).read(),np.uint8).reshape(2500,3000,4)[::-1]
def cmpr(d):
    R,_=sheets(d);o=[]
    for n in NM:
        a=im(R[n]);b=rd(d,n);op=b[...,3]>0;df=np.abs(a[...,:3].astype(int)-b[...,:3]).max(2)*op;o.append((n,int((a[...,3]!=b[...,3]).sum()),round(float((df[op]>0).mean()),4),round(float((df[op]>24).mean()),4)))
    return d,o
if __name__=='__main__':
    with ProcessPoolExecutor(4) as X:
        for d,o in X.map(cmpr,ALL):print(d,'alpha',max(x[1] for x in o),'differs',max(x[2] for x in o),'strongly',max(o,key=lambda x:x[3]))
