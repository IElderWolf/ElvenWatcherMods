from qa2 import *
PALS=None
def palette():
    C_=collections.Counter()
    for n in('LINA','LINA2','LINA3','LINA4'):
        g=orig(n);m=g[...,3]==255;u,c=np.unique(key(g)[m],return_counts=True)
        for a,b in zip(u.tolist(),c.tolist()):C_[a]+=b
    return np.array([k for k,v in C_.most_common(60) if v>250])
P_=palette();PR=np.stack([P_>>16,P_>>8&255,P_&255],1).astype(int);BODY=set(int(k) for k in key(pickle.load(open('poses.pkl','rb'))[3]))
ISB=np.array([int(k) in BODY for k in P_])
def solve(f):
    """light added to a frame: (share explained, distinct colours, beta)"""
    m=f[...,3]==255
    if m.sum()<300:return None
    u,c=np.unique(key(f)[m],return_counts=True);o=np.argsort(-c)[:70];u,c=u[o],c[o];L=np.stack([u>>16,u>>8&255,u&255],1).astype(int);tot=m.sum()
    cand=set()
    for l in L[:26]:
        for b in PR[ISB]:
            d=l-b
            if d.min()>=-1 and (l<255).all():cand.add(tuple(np.maximum(d,0)))
            elif d.min()>=-1 and (l<255).sum()==2:
                j=int(np.argmax(l==255));e=np.maximum(d,0)
                for v in range(int(e[j]),256,6):
                    e2=e.copy();e2[j]=v;cand.add(tuple(e2))
    if not cand:return None
    B=np.array(list(cand));best=None
    for s in range(0,len(B),4000):
        b=B[s:s+4000];lit=np.minimum(255,PR[None]+b[:,None]);d=np.abs(lit[:,:,None]-L[None,None]).max(3)
        hit=d<=2;ex=hit.any(1);sc=(ex*c).sum(1)/tot;nd_=(hit.any(2)&ISB).sum(1)
        q=sc+nd_*.004-b.sum(1)*1e-5;i=int(q.argmax())
        if best is None or q[i]>best[0]:best=(q[i],float(sc[i]),int(nd_[i]),tuple(int(v) for v in b[i]))
    return best[1:]
def work(n):
    g=orig(n);o=[]
    for i,(y,x,h,w) in enumerate(cells(n,g)):
        if g[y:y+h,x:x+w,3].any():o.append((i,solve(g[y:y+h,x:x+w])))
    return n,o
NAMES=[n for n in sheets('Багровая')[0] if n.startswith(('LINA','Archer')) and not n.endswith('_UI') and n not in('LinaStand',)]
if __name__=='__main__':
    print(len(P_))
    with ProcessPoolExecutor(4) as X:Q=dict(X.map(work,NAMES))
    pickle.dump(Q,open('qa/lit.pkl','wb'))
    for n,o in Q.items():
        o=[(i,s) for i,s in o if s];print(n,len(o),'low:',[(i,round(s[0],2),s[1]) for i,s in o if s[0]<.8 or s[1]<14][:12],'| sample',[(i,round(s[0],2),s[1],s[2]) for i,s in o[:12:3]])
