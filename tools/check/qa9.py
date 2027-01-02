from qa2 import *
N8=[(-1,-1),(-1,0),(-1,1),(0,-1),(0,1),(1,-1),(1,0),(1,1)]
def odd(g,a):
    """pixels whose new colour stands out from all neighbours that had the same original colour, while those agree"""
    H,W=g.shape[:2];op=g[...,3]>200;op[0]=op[-1]=False;op[:,0]=op[:,-1]=False
    y,x=np.nonzero(op);G=g[...,:3].astype(np.int16);A=a[...,:3].astype(np.int16);p=G[y,x];q=A[y,x]
    near=np.zeros(len(y),np.int8);lo=np.full((len(y),3),999,np.int16);hi=np.full((len(y),3),-999,np.int16);clos=np.full(len(y),999,np.int16)
    for dy,dx in N8:
        yy,xx=y+dy,x+dx;s=(np.abs(G[yy,xx]-p).max(1)<=8)&(g[yy,xx,3]>200);n=A[yy,xx]
        near+=s;lo[s]=np.minimum(lo[s],n[s]);hi[s]=np.maximum(hi[s],n[s]);d=np.abs(n-q).max(1);clos[s]=np.minimum(clos[s],d[s])
    b=(near>=3)&(clos>44)&((hi-lo).max(1)<30);return y[b],x[b]
def run(d):
    R,src=sheets(d);o={}
    for n,b in R.items():
        if n[0]=='#':continue
        g=orig(n)
        try:a=im(b)
        except Exception as e:o[n]=(src[n],'BROKEN',0,0,None);continue
        if g is None:o[n]=(src[n],'noorig',0,0,None);continue
        if a.shape!=g.shape:o[n]=(src[n],'SIZE',0,0,None);continue
        y,x=odd(g,a);o[n]=(src[n],int((np.abs(a[...,3].astype(int)-g[...,3])>2).sum()),len(y),int((g[...,3]>200).sum()),(y,x))
    print(d,flush=True);return d,o
if __name__=='__main__':
    with ProcessPoolExecutor(2) as X:Q=dict(X.map(run,ALL))
    pickle.dump(Q,open('qa/q9.pkl','wb'))
