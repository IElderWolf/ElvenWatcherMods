from qa9 import *
SIX=['Боевая','Грозовой опал','Лунный фарфор','Медный рассвет','Тень','Звёздная бездна']
def mend(g,a,y,x):
    """a stray point takes the colour its neighbours of the same original colour have"""
    b=a.copy()
    for u,v in zip(y,x):
        s=[(b[u+i,v+j,:3].astype(int),g[u+i,v+j,:3].astype(int)) for i,j in N8 if g[u+i,v+j,3]>200 and np.abs(g[u+i,v+j,:3].astype(int)-g[u,v,:3]).max()<=8]
        b[u,v,:3]=np.clip(np.median([p+(g[u,v,:3].astype(int)-q if (p==q).all() else 0) for p,q in s],0),0,255)
    return b
def job(t):
    d,n=t;g=orig(n);f='fix/%s/%s.png'%(d,n);R=sheets(d)[0]
    if n not in R or g is None:return t,None,0,0
    use=os.path.exists(f) and not n.startswith('CATCH');a=np.asarray(Image.open(f)) if use else im(R[n]);first=None;b=a
    for _ in range(3):
        y,x=odd(g,b)
        if first is None:first=len(y)
        if not len(y):break
        b=mend(g,b,y,x)
    assert (b[...,3]==im(R[n])[...,3]).all()
    ch=bool((b!=im(R[n])).any())
    if ch:os.makedirs('done/'+d,exist_ok=True);Image.fromarray(b).save('done/%s/%s.png'%(d,n),optimize=True)
    return t,ch,first,len(y)
if __name__=='__main__':
    DS=sys.argv[1].split(',');J=[(d,n) for d in DS for n in sheets(d)[0] if n[0]!='#' and not explicit(n)];s=collections.Counter()
    with ProcessPoolExecutor(2) as X:
        for (d,n),ch,a,b in X.map(job,J):s[d,'sheets']+=bool(ch);s[d,'before']+=a;s[d,'after']+=b
    print(dict(s))
