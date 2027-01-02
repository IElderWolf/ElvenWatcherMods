from lin import *
REF=[d for d in OLD if d not in SIX];print(len(REF))
def key3(a):return key(a[...,:3])
def prep():
    global PALS,TR,DS
    init();PALS=np.unique(np.concatenate([key3(orig(n))[orig(n)[...,3]>200] for n in('LINA','LINA2','LINA3')]))
def trall(names,d,mask):
    Xs=[];Ys=[]
    for n in names:
        I=load(n,REF+[d]);m=(orig(n)[...,3]>200)&mask(n);x,y=sample(stack(I,REF,m),I[d][...,:3][m]);Xs.append(x);Ys.append(y)
    return fit(np.concatenate(Xs),np.concatenate(Ys),20.)
def portrait(n):return n.startswith(('受傷','弓','戰','法'))
def one(a):
    d,n=a;g=orig(n);op=g[...,3]>0
    if any(n not in CH[r] for r in REF+[d]):return a,None,'absent'
    I=load(n,REF+[d]);cur=I[d][...,:3]
    if portrait(n):
        c,v=flash(n);b=np.nanmin(v);mk=np.zeros(op.shape,bool);ok=np.zeros(op.shape,bool)
        for (y,x,h,w),q in zip(c,v):
            if q>b+4:mk[y:y+h,x:x+w]=True
            elif q==q:ok[y:y+h,x:x+w]=True
        if not mk.any():return a,None,'crisp'
        M=trall([n],d,lambda _:ok);m=mk&op
    else:
        M=TR[d];m=op&~np.isin(key3(g),PALS)
        m[:]=m
    if not m.any():return a,None,'nothing'
    X=stack(I,REF,m);unch=(np.abs(X.reshape(len(X),-1,3).astype(int)-g[...,:3][m].astype(int)[:,None]).max((1,2))<=2)
    p=app(M,X);p[unch]=g[...,:3][m][unch] # what no outfit changes stays as drawn
    p=np.clip(np.round(p),0,255).astype(np.uint8);df=np.abs(p.astype(int)-cur[m]).max(1)
    out=I[d].copy();out[...,:3][m]=p
    return a,out,(int(m.sum()),round(float((df>24).mean()),3),round(float((~unch).mean()),2))
if __name__=='__main__':
    prep();DS=sys.argv[1].split(',')
    TR={d:trall(['LINA','LINA2','LINA3'],d,lambda n:np.ones(orig(n).shape[:2],bool)) for d in DS}
    names=[n for n in CH['Чёрная'] if n[0]!='#' and not explicit(n) and orig(n) is not None and not n.startswith(('射','勝')) and '血量' not in n and n not in('LINA','LINA2','LINA3','LINA4','LINA_UI','LINA2_UI')]
    st={}
    with ProcessPoolExecutor(2) as X:
        for (d,n),o,s in X.map(one,[(d,n) for n in names for d in DS]):
            st.setdefault(n,[]).append(s[1] if isinstance(s,tuple) else s)
            if o is not None:os.makedirs('fix/'+d,exist_ok=True);Image.fromarray(o).save('fix/%s/%s.png'%(d,n),compress_level=1)
    for n,s in st.items():print(n,s)
