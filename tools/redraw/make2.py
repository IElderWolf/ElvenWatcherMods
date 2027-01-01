import sys;_a=sys.argv[1:];sys.argv=sys.argv[:1]
from make import *
C=lambda s:np.array(H(s),float);hx=lambda v:'%02x%02x%02x'%tuple(int(round(float(t))) for t in np.clip(v,0,255))
mixc=lambda a,b,t:hx(C(a)*(1-t)+C(b)*t)
R={k:v.split() for k,v in dict(
 black='6f7796 45465a 2a2b37 1a1a22 0e0b10',crimson='f0584e d0303a a01c30 5c1226 26101c',gold='fff0a0 e8b23a b87820 70401a 3c2012',
 white='fffaf0 e6dcd8 b9a9b4 7d6b80 453a52',wine='c8546e 8e2444 62142f 3d0d22 1f0815',sapphire='8fc0ff 3f74d8 2849a0 182b66 0d1638',
 violet='c79bff 8a52d8 5d2fa0 371a66 1b0d38',ember='ffc46a f07a28 b84416 6c2210 32100c',rose='ffc4d4 f07fa0 b84c74 70294a 381428',
 silver='f4f8ff b9c4d8 8490ac 525c78 2c3248',ice='f4fcff bfe2f4 86b4d4 4f7499 2b4264').items()}
GREEN='b7a348 80853d 4d6734 34452f 263227'.split()
TR={'gold':{'fbfb5b':'f8ce57','dc9f1c':'e0a02a'},'silver':{'fbfb5b':'f0f5ff','dc9f1c':'aab6ce','ac692d':'6a7490'},'red':{'fbfb5b':'ff6a5e','dc9f1c':'c8243a','ac692d':'7a1428'},'keep':{}}
PN={'crimson':('d8243e','a60e39','6e3d28','c3862e'),'gold':('ffe07a','dca02a','8a5416','f8ce57'),'silver':('f4f8ff','a9b6cf','5a6480','d6deee'),'redsilver':('d8243e','a60e39','5a6480','aab6ce'),'violet':('d9b0ff','8a52d8','5a6480','aab6ce'),'black':('45465a','2a2b37','8a5416','f8ce57')}
def gl(r):
    a=R[r];hi=mixc(a[0],a[1],.45) if r=='black' else a[0]
    return {'faf3ff':a[0],'e8edff':hi,'d0cde9':mixc(a[0],a[1],.75 if r=='black' else .55),'93a8bc':mixc(a[0],a[1],.75),'adabc2':a[1],'817188':a[2],'74728f':a[2],'615577':a[3],'463c59':a[4]}
#            dress     skirt     cape out  lining    gloves    trim     panel
SPEC={
 'Боевая': ('black',None,'black','crimson','black','gold',None),
 'Багровая': ('crimson',None,'crimson','black','black','keep',None),
 'Чёрная': ('black',None,'black','crimson','black','keep',None),
 'Золотая': ('gold',None,'wine','black','crimson','keep',None),
 'Императрица': ('black','crimson','crimson','wine','gold','gold',None),
 'Кровавая роза': ('wine',None,'wine','black','crimson','gold',None),
 'Вампир': ('black',None,'black','crimson','silver','silver',None),
 'Паладин': ('white',None,'crimson','crimson','white','gold',None),
 'Пламя': ('ember','black','black','ember','black','gold',None),
 'Тень': ('black',None,'black','black','black','red',None),
 'Сапфир': ('sapphire',None,'sapphire','black','white','gold',None),
 'Аметист': ('black','violet','violet','violet','black','silver',None),
 'Ледяная': ('ice','sapphire','ice','sapphire','silver','silver',None),
 'Сакура': ('rose','white','rose','white','white','gold',None)}
def colours(sp):
    d,sk,co,li,g,tr,pn=sp;m=dict(zip(GREEN,R[d]));m.update({'468540':R[co][1],'366747':R[co][2],'2a4545':R[co][3],'2a4537':R[co][3],'38403a':R[li][2],'292b28':R[li][3]})
    if li=='black':m.update({'38403a':'2e2c38','292b28':'1a1820'})
    if li=='crimson':m.update({'38403a':'a61430','292b28':'6a0c26'})
    if li=='white':m.update({'38403a':'b9a9b4','292b28':'8a7890'})
    m.update(gl(g));return m
TRK=[int(x,16) for x in('fbfb5b','dc9f1c','ac692d')]
CLOTH=[int(x,16) for x in GREEN+['366747','468540','292b28','38403a','2a4545','2a4537']]
_cache={}
def anatomy(f):
    """Parts of the dress in a clean frame: skirt pixels, the front panel and the trims, all in frame coordinates."""
    kb=f.tobytes()
    if kb in _cache:return _cache[kb]
    k=key(f);op=f[...,3]>=250;A={'skirt':set(),'panel':{},'trim':[]};_cache[kb]=A
    cl=np.isin(k,CLOTH)&op;near=nd.binary_dilation(cl,np.ones((3,3)),iterations=2)
    # whole pieces of trim, never single pixels: a piece is taken or left the same way in every frame
    g2=np.isin(k,TRK[:2])&op;lb,c=nd.label(g2,np.ones((3,3)));body=nd.binary_dilation(cl|(np.isin(k,LAV)&op),np.ones((3,3)),iterations=3);T=np.zeros(k.shape,bool)
    for j,sl in enumerate(nd.find_objects(lb),1):
        q=lb[sl]==j
        if q.sum()<70 and (body[sl]&q).any():T[sl]|=q
    hilt=nd.binary_dilation(np.isin(k,[int(x,16) for x in('ad5613','fa904d','b6ad90')])&op,np.ones((5,5)))
    T|=(k==TRK[2])&op&nd.binary_dilation(T,np.ones((3,3)))&~hilt
    A['trim']=list(zip(*np.nonzero(T)))
    dr=np.isin(k,G5)&op;lb,c=nd.label(nd.binary_closing(dr,np.ones((3,3)))|dr,np.ones((3,3)))
    if not c:return A
    sz=nd.sum(dr,lb,range(1,c+1));j=int(np.argmax(sz))+1
    if sz[j-1]<45:return A
    ys,xs=np.nonzero((lb==j)&dr);hy,hx_=np.nonzero(np.isin(k,HAIR)&op)
    if len(hy)<40:return A
    d=np.hypot(ys-hy.mean(),xs-hx_.mean());o=np.argsort(d);n=max(8,len(o)//3);T,B=o[:n],o[-n:]
    v=np.array([ys[B].mean()-ys[T].mean(),xs[B].mean()-xs[T].mean()]);L=np.hypot(*v)
    if L<2:return A
    v/=L;vert=v[0]>0 and abs(v[1])<.78
    if vert:v=np.array([1.,0.])
    w=np.array([-v[1],v[0]]);t=ys*v[0]+xs*v[1];u=ys*w[0]+xs*w[1];t0=t.min();H_=t.max()-t0
    if H_<6:return A
    q=(t-t0)/H_
    for y,x,qq in zip(ys,xs,q):
        if qq>=.66:A['skirt'].add((y,x))
    if H_<8:return A
    br=np.isin(k[ys,xs],G5[:2])&(q<.55)
    if br.sum()<5:return A
    c0=np.median(u[br]);ts=t[br].max()  # the panel starts right under the bust
    P={};rows=sorted(set(np.round(t[t>ts-1]).astype(int)))
    for a,r in enumerate(rows):
        s=np.round(t).astype(int)==r;us=u[s]
        if us.max()-us.min()<4:continue
        cc=int(round(np.clip(c0,us.min()+2,us.max()-2)))
        for y,x,uu in zip(ys[s],xs[s],us):
            e=int(round(uu))-cc
            if e==0:P[y,x]=0
            elif abs(e)==1 and a>0:P[y,x]=1
            elif abs(e)==2 and a>0:P[y,x]=2 if e<0 else 3
    core=[p for p,c in P.items() if c==0]
    if len(core)>=4:
        yy=[p[0] for p in core];xx=[p[1] for p in core]
        if max(xx)-min(xx)<max(yy)-min(yy):A['panel']=P
    return A
def paint(f,sp,m):
    """New colours for a clean frame: {(y,x): rgb}."""
    k=key(f);op=f[...,3]>=(1 if not np.isin(k,PA).mean()<.6 else 250);K=keep(f);O={}
    for s,tt in m.items():
        for p in zip(*np.nonzero((k==int(s,16))&op&~K)):O[p]=C(tt)
    A=anatomy(f);d,sk,co,li,g,tr,pn=sp
    if sk:
        sm=dict(zip(G5,R[sk]))
        for p in A['skirt']:O[p]=C(sm[int(k[p])])
    if pn:
        for p,i in A['panel'].items():O[p]=C(PN[pn][i])
    tm={int(a,16):b for a,b in TR[tr].items()}
    for p in A['trim']:
        if int(k[p]) in tm:O[p]=C(tm[int(k[p])])
    return O
rgb=lambda v:np.array([v>>16,v>>8&255,v&255],float)
def sheet(n,sp,P):
    m=colours(sp);a=load(n);o=a.copy()
    if n not in allf:raise SystemExit(n)
    cells=list(enumerate(allf[n]));w0,h0=allf[n][0][0][2:];have=np.zeros(a.shape[:2],bool)
    for _,((x,y,w,h),_f) in cells:have[y:y+h,x:x+w]=True
    for y in range(0,a.shape[0]-h0+1,h0):  # poses that no loaded sprite lists, such as the crossed arms
        for x in range(0,a.shape[1]-w0+1,w0):
            if not have[y:y+h0,x:x+w0].any() and a[y:y+h0,x:x+w0,3].any():cells.append((-1,((x,y,w0,h0),a[y:y+h0,x:x+w0])))
    for i,(r,f) in cells:
        x,y,w,h=r;b=P.get((n,i),0);Oa=f.astype(float)
        if b==0 or (b is None and exactness(f)>=.2):
            g=f
            for p,c in paint(f,sp,m).items():Oa[p][:3]=c
        elif b:
            _,rn,ri,dy,dx,qq,_=b;g=allf[rn][ri][1];gk=key(g);A=qq[:3]
            for (yy,xx),c in paint(g,sp,m).items():
                Y,X=yy+dy,xx+dx
                if 0<=Y<h and 0<=X<w:Oa[Y,X,:3]=f[Y,X,:3]+(c-rgb(int(gk[yy,xx])))@A
        elif not n.startswith('Archer_Heal2'):
            F=f.astype(float);r_,g_,b_=F[...,0],F[...,1],F[...,2];mx=F[...,:3].max(2);mn=F[...,:3].min(2)
            gr=(g_>r_*1.06)&(g_>b_*1.3)&((mx-mn)/np.maximum(mx,1)>.25)&(mx<200)&(F[...,3]>=250)
            Oa[gr,:3]=C(R[sp[0]][2])[None]*(g_[gr]/103)[:,None]
        O8=np.clip(np.round(Oa),0,255).astype(np.uint8);O8[...,3]=f[...,3];o[y:y+h,x:x+w]=O8
    return Image.fromarray(o)
if __name__=='__main__':
    P=pickle.load(open('plan.pkl','rb'));names=[a for a in _a if a in SPEC] or list(SPEC);only=[a for a in _a if a in allf]
    for s in names:
        os.makedirs('o2/'+s,exist_ok=True)
        for n in (only or allf):sheet(n,SPEC[s],P).save(f'o2/{s}/{n}.png',optimize=not only)
