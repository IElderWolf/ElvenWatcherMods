from lit2 import *
def dress(g1,I,d):
    """colours of the outfit for a clean frame, as packed rgb"""
    N=I.copy()
    if d in SPEC:
        for (yy,xx),v in paint(g1,SPEC[d],colours(SPEC[d])).items():v=np.round(v).astype(int);N[yy,xx]=v[0]<<16|v[1]<<8|v[2]
    else:
        kp=keep(g1)
        for k,v in NP[d].items():
            if k not in GOLD:N[(I==k)&~kp]=v
        for yy,xx in anatomy(g1)['trim']:
            if int(I[yy,xx]) in GOLD:N[yy,xx]=GOLD[int(I[yy,xx])]
    return N
er_full=lambda p,F:np.abs(p-F).max(2)
def charge():
    n='Archer_Power1-1';g=orig(n);c=cells(n,g);y,x,h,w=c[1];f1=g[y:y+h,x:x+w];I1=identify(f1,(0,0,0),None);m1=f1[...,3]==255;G1=clean(I1);J={d:dress(G1,I1,d) for d in ALL};out={d:im(sheets(d)[0][n]).copy() for d in ALL};LV={};E=[]
    L1=levels(G1);PV=I1
    for i in range(2,len(c)):
        y,x,h,w=c[i];f=g[y:y+h,x:x+w];m=f[...,3]==255
        if m.sum()<300:continue
        b=max(((np.roll(m1,(a,e),(0,1))&m).sum()-abs(a)-abs(e),a,e) for a in range(-6,7) for e in range(-6,7));r=lambda z:np.roll(z,b[1:],(0,1))
        B=RG_(np.maximum(r(I1),0)).astype(float);ok=m&r(I1>=0)&r(m1);F=f[...,:3].astype(float);un=(F<254)
        s=np.where(un.any(2),(F*un).sum(2)/np.maximum(1,(B*un).sum(2)),0);good_=ok&un.any(2)&((B*un).sum(2)>30)
        W=nd.gaussian_filter(good_.astype(float),2.5);S=np.where(good_,s,nd.gaussian_filter(np.where(good_,s,0),2.5)/np.maximum(W,1e-6));pred=np.minimum(255,B*S[...,None]);er=np.abs(pred-F).max(2)[ok];E.append((i,b[0],round(float((er<8).mean()),3)))
        # the pose moves later on: find the palette colour of every pixel under this light, near to where it was
        pI=r(I1);S=np.maximum(nd.gaussian_filter(np.where(good_&(er_full(pred,F)<14),s,0),2.5)/np.maximum(nd.gaussian_filter((good_&(er_full(pred,F)<14)).astype(float),2.5),1e-4),1.0)
        o=P_[ISB];oc=PR[ISB].astype(float);D=np.abs(np.minimum(255,oc[None,None]*S[...,None,None])-F[:,:,None]).max(3)
        Nn=np.stack([nd.uniform_filter((pI==k).astype(float),3)*18+nd.uniform_filter((pI==k).astype(float),7)*14 for k in o],2)+np.stack([nd.uniform_filter((PV==k).astype(float),3)*14-10*((nd.uniform_filter((PV==k).astype(float),7)+nd.uniform_filter((pI==k).astype(float),7))<1e-6) for k in o],2);In=np.where(m,o[(np.minimum(D,60)-Nn).argmin(2)],-1);ok=m
        PV=In;gg=clean(In);r=lambda z:z
        I1_,In_=I1,In;Lf=levels(gg)
        for d in ALL:
            N=dress(gg,In_,d);q=(N!=In_)&ok;a=out[d][y:y+h,x:x+w];a[...]=f;v=np.minimum(255,RG_(N).astype(float)*S[...,None]);a[q,:3]=np.round(v[q])
        LV[i]=(c[i],Lf*ok,S,f)
    print(E[::6]);return n,out,LV
PALD={d:({int(k,16):int(v,16) for k,v in colours(SPEC[d]).items()} if d in SPEC else {k:v for k,v in NP[d].items() if k not in GOLD}) for d in ALL}
def dash():
    n='Archer_DASH';g=orig(n);c=cells(n,g);out={d:g.copy() for d in ALL}
    for i in range(len(c)):
        y,x,h,w=c[i];f=g[y:y+h,x:x+w];A=f[...,3]
        if A.max()==0:continue
        L=f[...,:3].astype(int);o=PR[ISB];D=np.abs(L[:,:,None]-o[None,None]).sum(3);j=D.argmin(2);dm=D.min(2);I=P_[ISB][j];I=np.where((A>60),I,-1)
        if i==len(c)-1:I=np.where(A==255,I,-1)
        gg=clean(I);last=i==len(c)-1
        if not last:
            o_=P_[ISB];wt=np.exp(-D/22.);wt/=wt.sum(2,keepdims=True)+1e-9;vis=(A>0).astype(float)
        for d in ALL:
            a=out[d][y:y+h,x:x+w]
            if last:
                N=dress(gg,I,d);q=(N!=I)&(I>=0);v=L+RG_(N)-RG_(np.maximum(I,0));a[q,:3]=np.clip(np.round(v[q]),0,255);continue
            T=PALD[d];dl=np.array([[((T.get(int(k),int(k))>>s&255)-(int(k)>>s&255)) for s in(16,8,0)] for k in o_],float)
            v=wt@dl;v=np.stack([nd.gaussian_filter1d(v[...,j]*vis,1.3,axis=1)/np.maximum(nd.gaussian_filter1d(vis,1.3,axis=1),1e-3) for j in range(3)],2)
            q=A>0;a[q,:3]=np.clip(np.round(L+v),0,255)[q]
    return n,out
def cleanfix(n):
    g=orig(n);c=cells(n,g);o=[];fr=[]
    for i,s in LQ[n]:
        if not good(s) or lit(s) and sum(s[2])>3:continue
        y,x,h,w=c[i];f=g[y:y+h,x:x+w];I=identify(f,(0,0,0),None);gg=clean(I);N=dress(gg,I,'Багровая');a=im(sheets('Багровая')[0][n])[y:y+h,x:x+w]
        want=int((N!=I).sum());have=int(((a!=f).any(2)).sum())
        if want>60 and have<.5*want:fr.append((i,want,have))
    if not fr:return n,None,None,fr
    LV={};out={}
    for d in ALL:
        p='qa/lit/%s/%s.png'%(d,n);a=np.asarray(Image.open(p)).copy() if os.path.exists(p) else im(sheets(d)[0][n]).copy()
        for i,_,_ in fr:
            y,x,h,w=c[i];f=g[y:y+h,x:x+w];I=identify(f,(0,0,0),None);N=dress(clean(I),I,d);q=(N!=I)&(I>=0);b=a[y:y+h,x:x+w];b[...]=f;b[q,:3]=RG_(N)[q];LV[i]=(c[i],levels(clean(I)),(0,0,0),f)
        out[d]=a
    return n,out,LV,fr
if __name__=='__main__':
    with ProcessPoolExecutor(4) as X:
        CF={}
        for n,o,lv,fr in X.map(cleanfix,[n for n in NAMES if n not in('Archer_DASH',)]):
            if fr:
                print('clean',n,fr);CF[n]=lv
                for d,a in o.items():Image.fromarray(a).save('qa/lit/%s/%s.png'%(d,n),compress_level=9)
    pickle.dump(CF,open('qa/lv_clean.pkl','wb'))
    n,o,LV=charge();pickle.dump(LV,open('qa/lv_charge.pkl','wb'))
    n2,o2=dash()
    for nn,oo in((n,o),(n2,o2)):
        for d,a in oo.items():Image.fromarray(a).save('qa/lit/%s/%s.png'%(d,nn),compress_level=9)
    rows=[]
    for n,d,fs in(('Archer_Power1-1','Солнечный феникс',(1,3,8,16,30,58)),('Archer_Power1-1','Аметист',(1,3,8,16,30,58)),('Archer_DASH','Солнечный феникс',(0,8,16,20,24,28)),('Archer_DASH','Аметист',(0,8,16,20,24,28))):
        g=orig(n);c=cells(n,g);r=[]
        for s in(g,np.asarray(Image.open('qa/lit/%s/%s.png'%(d,n)))):
            for i in fs:
                y,x,h,w=c[i];bb=Image.fromarray(g[y:y+h,x:x+w]).getbbox();p=Image.fromarray(s[y:y+h,x:x+w]).crop(bb);k=min(158/p.width,170/p.height);p=p.resize((int(p.width*k),int(p.height*k)),0);b=Image.new('RGB',(160,172),(70,76,90));b.paste(p,(0,0),p);r.append(np.asarray(b))
        rows.append(np.concatenate(r,1))
    Image.fromarray(np.concatenate(rows,0)).save('qa/l5.png')
