import os,sys,numpy as np
ARG=sys.argv[1:]
sys.argv=sys.argv[:1];cwd=os.getcwd();os.chdir('/root/w/art');sys.path.insert(0,'/root/w/art')
from make2 import SPEC,R,mixc,C,colours
from hair import HAIRS
os.chdir('/root/w/bat')
from PIL import Image,ImageDraw
from scipy import ndimage as nd
H=lambda s:int(s,16)
SHEETS=[(f'{c}血量{h}%',c) for c in('射手','戰士','法師') for h in('100','75','50')]
W={'射手':360,'戰士':320,'法師':320}
POLY={
'射手':dict(B=[[(90,145),(98,130),(132,124),(140,130),(160,119),(178,136),(188,155),(186,165),(177,175),(162,181),(148,176),(137,170),(130,176),(118,179),(100,173),(90,162)]],K=[[(115,181),(190,181),(203,190),(196,207),(182,224),(172,236),(140,242),(97,238),(104,206),(122,195)]],
 WP=[[(10,216),(62,203),(95,210),(140,212),(170,205),(193,196),(196,206),(172,215),(150,224),(115,226),(80,219),(40,222),(12,230)],[(221,190),(250,185),(278,175),(288,150),(350,140),(352,148),(300,156),(290,178),(270,192),(223,204)]]),
'戰士':dict(B=[[(65,145),(72,130),(100,117),(118,119),(112,134),(125,126),(142,129),(140,140),(122,165),(113,181),(104,183),(100,173),(78,173),(65,160)]],K=[[(163,172),(178,169),(218,181),(205,206),(178,217),(158,236),(110,236),(98,212),(100,190),(118,190),(140,200),(158,182)]],
 WP=[[(266,72),(274,80),(116,242),(114,264),(104,264),(106,203),(115,203),(116,226),(150,190)],[(71,255),(84,250),(98,242),(86,274),(73,274)]]),
'法師':dict(B=[[(82,160),(95,144),(115,131),(137,129),(139,144),(160,132),(168,137),(152,168),(150,188),(160,195),(122,195),(112,190),(92,182)]],K=[[(120,194),(178,184),(224,215),(198,246),(160,267),(94,253),(118,212)]],
 WP=[],ORB=(49,84,27))}
GREEN={H(x) for x in('869a52','615e35','787d44','3c4027','394324','d1d783','d0d783','c3c86d','c2c86d','9d9655','61663e')}
WHITE={H(x) for x in('e2dfdf','a48891','c6b7bb','7d6264','f3f2f2','dccfd2')}
def load(n):
    a=np.array(Image.open(f'o/{n}.png').convert('RGBA'));k=(a[...,0].astype(int)<<16)|(a[...,1].astype(int)<<8)|a[...,2];k[a[...,3]==0]=-1;return a,k
def frames(a,w): return [(r*360,c*w) for r in range(2) for c in range(5)]
def pm(w,P):
    m=Image.new('L',(w,360),0);d=ImageDraw.Draw(m)
    for p in P:d.polygon(p,fill=1)
    return np.asarray(m).astype(bool)
def vote(mask,lab,lbl4):
    """every connected piece goes as a whole to the group that most of it belongs to"""
    out=np.zeros(mask.shape,int)
    for j,sl in enumerate(nd.find_objects(lbl4),1):
        q=lbl4[sl]==j;out[sl][q]=np.bincount(lab[sl][q]).argmax()
    return out
# the archer's bodice moves a lot: its outline in every frame
ARCH=[None,
[(90,150),(95,137),(105,129),(128,124),(135,137),(152,124),(165,131),(174,142),(178,160),(170,178),(150,179),(137,168),(125,178),(105,178),(92,165)],
[(86,150),(90,138),(103,131),(122,127),(130,140),(150,124),(157,130),(165,145),(165,165),(157,181),(145,178),(130,172),(118,181),(100,176),(88,163)],
[(77,150),(84,137),(98,130),(118,127),(125,140),(150,124),(155,140),(158,160),(154,176),(145,183),(130,182),(120,176),(110,180),(90,170),(79,160)],
[(75,148),(80,135),(92,126),(122,122),(125,138),(150,125),(150,135),(141,150),(138,168),(141,183),(128,181),(115,175),(98,175),(82,165)],
[(74,148),(78,134),(90,126),(120,121),(122,138),(150,126),(140,135),(128,155),(127,172),(137,182),(120,181),(108,172),(90,168),(78,158)],
[(77,148),(82,133),(92,125),(122,123),(122,135),(153,128),(140,136),(120,150),(113,165),(122,183),(105,177),(100,168),(85,165)],
[(80,155),(84,142),(96,134),(120,130),(122,145),(153,134),(135,145),(122,165),(121,180),(130,191),(115,185),(107,180),(90,175)],
[(83,155),(90,143),(102,135),(125,130),(128,145),(156,130),(142,148),(130,168),(128,182),(138,193),(118,188),(108,182),(92,172)],
[(91,160),(95,148),(107,137),(128,130),(134,145),(155,125),(158,140),(164,158),(163,172),(156,183),(145,183),(135,177),(125,181),(105,181),(93,172)]]
def segment(n,cl):
    """0 nothing, 1 bodice, 2 skirt, 3 cape, 5 gloves and stockings, 6 weapon"""
    a,k=load(n);w=W[cl];S=np.zeros(k.shape,np.uint8);P=POLY[cl];prev=None
    yy,xx=np.mgrid[0:360,0:w];B,K,WP=pm(w,P['B']),pm(w,P['K']),pm(w,P['WP'])
    for (y,x) in frames(a,w):
        f=k[y:y+360,x:x+w]
        if not (f>=0).any():continue
        g=np.isin(f,list(GREEN));wh=np.isin(f,list(WHITE))
        if 'ORB' in P:
            cx,cy,r=P['ORB'];g&=~((((xx-cx)**2+(yy-cy)**2)<r*r)|((xx<80)&(yy<135)))
        if prev is None:
            lg=np.where(B,1,np.where(K,2,3))
            if '50' in n:  # the cape is gone by now, only its collar is left
                ix=nd.distance_transform_edt(~(B|K),return_distances=False,return_indices=True);lg=np.where((lg==3)&(yy>(135 if cl!='射手' else 125)),lg[ix[0],ix[1]],lg)
            lw=np.where(WP,6,5)
        else:
            ok=(prev>0)&(prev<4);ix=nd.distance_transform_edt(~ok,return_distances=False,return_indices=True);lg=prev[ix[0],ix[1]]
            if cl=='射手':
                ok=(prev==2)|(prev==3);ix=nd.distance_transform_edt(~ok,return_distances=False,return_indices=True);lg=np.where(pm(w,[ARCH[y//360*5+x//w]]),1,prev[ix[0],ix[1]])
            ok=prev>4;ix=nd.distance_transform_edt(~ok,return_distances=False,return_indices=True);lw=prev[ix[0],ix[1]]
        cut=None
        if cl=='射手' and '50' in n:lg=np.where(yy<150,1,lg)
        elif cl=='射手' and (y,x)==(360,360):
            cut=g&(yy==122)&(xx<126)&(xx>95);g=g&~cut;lg=np.where((yy<122)&(xx<126),3,lg) # here the shoulder runs into the chest without a line
        s=vote(g,lg,nd.label(g)[0])+vote(wh,lw,nd.label(wh)[0])
        if cl=='戰士':
            # the sword is one rigid thing: find the pommel, the rest is at fixed offsets from it
            L,_=nd.label(wh);O=nd.find_objects(L);N=np.bincount(L.ravel());pj=[j for j,q in enumerate(O,1) if 90<=N[j]<=100 and q[0].stop-q[0].start==16 and q[1].stop-q[1].start==11]
            bj=[j for j,q in enumerate(O,1) if q[1].stop-q[1].start>120 and N[j]>1500]
            assert len(pj)==1 and len(bj)==1,(n,x,y,pj,bj)
            py,px=O[pj[0]-1][0].start,O[pj[0]-1][1].start;s[s==6]=5;s[(L==bj[0])|(L==pj[0])]=6
            s[wh&(xx>=px+34)&(xx<px+40)&(yy>=py-51)&(yy<py+7)]=6
            s[wh&(xx>=px)&(xx<px+20)&(yy>=py-6)&(yy<py+16)]=6
        if cut is not None:s[cut]=3
        # shading of the skin and tights that only shares a colour with the gloves
        lb,c=nd.label(wh);t=np.isin(f,[H('7d6264')])
        for j in range(1,c+1):
            q=lb==j
            if (q&~t).sum()==0 and not (nd.binary_dilation(q,np.ones((3,3)),iterations=2)&wh&~t).any():s[q]=0
        eye=nd.binary_dilation(np.isin(f,[H(c) for c in('1d3730','10674f','48d487','0d9152','201b2e')]),np.ones((3,3)),iterations=4)
        lb,c=nd.label(s==5)
        for j in range(1,c+1):
            q=lb==j
            if q.sum()<30 and eye[q].any():s[q]=0
        # the white cord with the tassel on the chest is no glove
        x0,x1,y0,y1={'射手':(95,178,95,163),'戰士':(76,178,95,154),'法師':(84,190,95,166)}[cl]
        lb,c=nd.label(wh,np.ones((3,3)));
        for j,q in enumerate(nd.find_objects(lb),1):
            if (lb[q]==j).sum()<420 and q[1].start>=x0 and q[1].stop<=x1 and q[0].start>=y0 and q[0].stop<=y1:s[q][lb[q]==j]=np.where(s[q][lb[q]==j]==5,0,s[q][lb[q]==j])
        S[y:y+360,x:x+w]=s;prev=s
    return a,k,S
def ramps(sp):
    d,sk,co,li,g,tr,pn=sp;sk=sk or d;m=colours(sp);D={}
    def dress(r): a=R[r];return {'d1d783':a[0],'d0d783':a[0],'c3c86d':mixc(a[0],a[1],.3),'c2c86d':mixc(a[0],a[1],.3),'9d9655':mixc(a[0],a[1],.6),'869a52':a[1],'787d44':mixc(a[1],a[2],.5),'61663e':a[2],'615e35':a[2],'3c4027':a[3],'394324':a[3]}
    D[1]=dress(d);D[2]=dress(sk);c=dress(co);c['3c4027']=m['38403a'];c['394324']=m['38403a'];D[3]=c
    if g=='white':D[5]={}
    else:
        a=R[g];D[5]={'e2dfdf':mixc(a[0],a[1],.4 if g!='black' else .75),'f3f2f2':a[0],'c6b7bb':mixc(a[0],a[1],.85),'dccfd2':mixc(a[0],a[1],.6),'a48891':mixc(a[1],a[2],.55 if g!='black' else .9),'7d6264':a[3]}
    D['trim']={'gold':{},'keep':{},'silver':{'e2b35b':'d5deef','c8a65d':'b4c0d8','dcaf5e':'c6d0e4','dcae5e':'c6d0e4','a46d3b':'7f8ba8'},'red':{'e2b35b':'e2444a','c8a65d':'c03040','dcaf5e':'d03a44','dcae5e':'d03a44','a46d3b':'8e1a2e'}}[tr]
    return D
def paint(a,k,S,sp):
    D=ramps(sp);o=a.copy()
    for s in(1,2,3,5):
        for f,t in D[s].items():o[(S==s)&(k==H(f)),:3]=C(t)
    ln=(S==3)&np.isin(k,[H('3c4027'),H('394324')]);thin=ln&~nd.binary_dilation(nd.binary_opening(ln,np.ones((3,3))),np.ones((3,3)),iterations=2)
    o[thin,:3]=C(R[sp[2]][4] if sp[2]=='black' else R[sp[2]][3])
    for f,t in D['trim'].items():o[k==H(f),:3]=C(t)
    return o
def hairmask(a,k,n=''):
    M=np.zeros(k.shape+(3,),np.uint8);core=np.isin(k,[H('f3d77c'),H('d1a36b'),H('b77c53')])
    for c,l,t in(('f3d77c',2,1),('d1a36b',2,128),('b77c53',3,1),('faefc7',1,1),('f3e091',1,200)):M[k==H(c)]=(l,255,t)
    near=nd.binary_dilation(core,np.ones((3,3)))
    lb,c=nd.label((k==H('e2ebff')));
    for j,sl in enumerate(nd.find_objects(lb),1):
        sl2=tuple(slice(max(0,s.start-2),s.stop+2) for s in sl);q=lb[sl2]==j;ring=nd.binary_dilation(q,np.ones((3,3)))&~q
        if core[sl2][ring].mean()>.5:M[sl2][q]=(1,255,1)
    # a few hair pixels use the colours of the gold edging
    lb,c=nd.label(np.isin(k,[H(x) for x in('e2b35b','c8a65d','dcaf5e','dcae5e','a46d3b')]),np.ones((3,3)))
    for j,sl in enumerate(nd.find_objects(lb),1):
        sl2=tuple(slice(max(0,s.start-1),s.stop+1) for s in sl);q=lb[sl2]==j;ring=nd.binary_dilation(q,np.ones((3,3)))&~q
        if core[sl2][ring].mean()>.55:M[sl2][q]=(2,255,128)
    tights=[H(x) for x in('84635b','603c3b')]
    for col,l,t in(('71493a',4,1),('744458',4,1),('5a3731',4,60),('40292a',5,1),('75524d',4,1)):
        lb,c=nd.label(k==H(col),np.ones((3,3)))
        for j,sl in enumerate(nd.find_objects(lb),1):
            sl2=tuple(slice(max(0,s.start-1),s.stop+1) for s in sl);q=lb[sl2]==j;ring=nd.binary_dilation(q,np.ones((3,3)))&~q;rk=k[sl2][ring]
            h=core[sl2][ring].sum();tt=np.isin(rk,tights).sum()
            if h>=max(1,.18*len(rk)) and h>tt*1.5:M[sl2][q]=(l,255,t)
    if n.startswith('法師'):  # the dark sleeve of the raised arm
        for (y,x) in frames(a,320):
            M[y+112:y+170,x+232:x+320]=0;q=M[y+112:y+175,x+200:x+320];q[k[y+112:y+175,x+200:x+320]==H('5a3731')]=0
    return M
def dye(a,M,ramp):
    o=a.astype(float);r=[C(x) for x in ramp]+[C(ramp[-1])]
    for l in range(1,6):
        q=M[...,0]==l;t=((M[q,2].astype(float)-1)/254.)[:,None];o[q,:3]=r[l-1]*(1-t)+r[l]*t
    return np.round(o).astype(np.uint8)
if __name__=='__main__' and len(ARG)==0:
    cv=np.array([[0,0,0],[60,90,255],[255,60,60],[60,220,80],[0,0,0],[255,220,60],[255,0,255]],np.uint8);rows=[]
    for i in range(0,9,3):
        r=[]
        for n,cl in SHEETS[i:i+3]:
            a,k,S=segment(n,cl);w=W[cl];M=hairmask(a,k,n);V=np.full(k.shape+(3,),70,np.uint8);V[k>=0]=110;V[S>0]=cv[S[S>0]];hm=M[...,0]>0;V[hm]=np.stack([np.zeros(hm.sum()),255-M[hm,0]*40,np.full(hm.sum(),255)],1)
            for (y,x) in(frames(a,w)[0],frames(a,w)[9]):r.append(np.pad(V[y:y+360,x:x+w],((0,0),(0,360-w),(0,0))))
        rows.append(np.concatenate(r,1))
    Image.fromarray(np.concatenate(rows,0)).save('seg.png')

    ORDER=['Боевая','Багровая','Чёрная','Золотая','Императрица','Кровавая роза','Вампир','Паладин','Пламя','Тень','Сапфир','Аметист','Ледяная','Сакура']
    out=Image.new('RGBA',(360*7,360*2*3),(84,92,104,255));d=ImageDraw.Draw(out)
    for c3,(n,cl) in enumerate((SHEETS[0],SHEETS[3],SHEETS[6])):
        a,k,S=segment(n,cl);w=W[cl]
        for j,o in enumerate(ORDER):out.alpha_composite(Image.fromarray(paint(a,k,S,SPEC[o])[:360,:w]),((j%7)*360,(j//7+2*c3)*360))
    out.convert('RGB').save('outfits.png')
    # with hair, damaged states
    HN=list(HAIRS);out=Image.new('RGBA',(360*5,360*2),(84,92,104,255))
    for j in range(10):
        n,cl=SHEETS[(1,5,7,2,4)[j%5] if j<5 else (0,3,8,1,6)[j%5]];a,k,S=segment(n,cl);p=dye(paint(a,k,S,SPEC[ORDER[(j*3+4)%14]]),hairmask(a,k,n),HAIRS[HN[j]].split());out.alpha_composite(Image.fromarray(p[:360,:W[cl]]),((j%5)*360,(j//5)*360))
    out.convert('RGB').save('hairs.png')

if ARG==['build']:
    import io,struct,glob
    from concurrent.futures import ProcessPoolExecutor
    png=lambda a:(lambda b:(Image.fromarray(a).save(b,'PNG',optimize=True),b.getvalue())[1])(io.BytesIO())
    def read(f):
        b=open(f,'rb').read();assert b[:4]==b'EWO1',b[:8];n,=struct.unpack_from('<i',b,4);p=8;E=[]
        for _ in range(n):
            l,=struct.unpack_from('<i',b,p);p+=4;nm=b[p:p+l];p+=l;l,=struct.unpack_from('<i',b,p);p+=4;E.append((nm,b[p:p+l]));p+=l
        assert p==len(b);return E
    def write(f,E): open(f,'wb').write(b'EWO1'+struct.pack('<i',len(E))+b''.join(struct.pack('<i',len(n))+n+struct.pack('<i',len(d))+d for n,d in E))
    names={n.encode() for n,_ in SHEETS};G=[segment(n,c) for n,c in SHEETS]
    E=[e for e in read('/root/w/hair.masks') if e[0] not in names];print('masks before',len(E))
    for (n,c),(a,k,S) in zip(SHEETS,G):E.append((n.encode(),png(hairmask(a,k,n))))
    write('/root/w/hair.masks',E)
    os.makedirs('packs',exist_ok=True)
    def one(o):
        E=[e for e in read(f'/root/w/packs/{o}.outfit') if e[0] not in names]
        for (n,c),(a,k,S) in zip(SHEETS,G):
            q=paint(a,k,S,SPEC[o]);assert (q[...,3]==a[...,3]).all();E.append((n.encode(),png(q)))
        write(f'packs/{o}.outfit',E);return o,len(E),os.path.getsize(f'packs/{o}.outfit')
    with ProcessPoolExecutor(4) as X:
        for z in X.map(one,list(SPEC)):print(z)
