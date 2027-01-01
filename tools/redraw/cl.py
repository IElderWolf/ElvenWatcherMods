from reg import *
import colorsys,scipy.ndimage as nd
O=orig();N=2048
def own():
    R=[np.full((N,N),-1,int) for _ in(0,1)];P=json.load(open(D+'pose.json'))
    for p in P:
        uv=np.array(p['uv']).reshape(-1,2)*N;M=R[p['page']];k=WHO.index(p['att'])
        for t in np.array(p['tr']).reshape(-1,3):
            a,b,c=uv[t];lo=np.floor(np.minimum(np.minimum(a,b),c)).astype(int).clip(0);hi=np.minimum(np.ceil(np.maximum(np.maximum(a,b),c)).astype(int)+1,N)
            X,Y=np.meshgrid(np.arange(lo[0],hi[0])+.5,np.arange(lo[1],hi[1])+.5);d=(b[1]-c[1])*(a[0]-c[0])+(c[0]-b[0])*(a[1]-c[1])
            if abs(d)<1e-9:continue
            w0=((b[1]-c[1])*(X-c[0])+(c[0]-b[0])*(Y-c[1]))/d;w1=((c[1]-a[1])*(X-c[0])+(a[0]-c[0])*(Y-c[1]))/d
            m=(w0>=-.02)&(w1>=-.02)&(w0+w1<=1.02);M[lo[1]:hi[1],lo[0]:hi[0]][m]=k
    return R
OWN=own()
AL=[o[...,3]/255 for o in O];F=[np.clip(o[...,:3]/np.maximum(a,1/255)[...,None]/255,0,1) for o,a in zip(O,AL)]
Y=[f@np.array([.299,.587,.114]) for f in F]
CLS=[np.zeros((N,N),np.uint8) for _ in(0,1)];COV=[np.zeros((N,N)) for _ in(0,1)]
# 1 top 2 waist/skirt 3 cape 4 lining 5 gloves,boots 6 trim 7 hair 9 white ornament
MAIN={'L_Breast':1,'R_Breast':1,'Body_01':2,'Skirt_01':2,'Skirt_02':2,'Cloth_01':3,'Cloth_02':3,'Cloth_03':3,'Cloth_04':3,'Cloth_05':4}
for i,n in enumerate(WHO):
    for pg in(0,1):
        m=(OWN[pg]==i)&(AL[pg]>0)
        if not m.any():continue
        f=F[pg];r,g,b=f[...,0],f[...,1],f[...,2];mx,mn=f.max(2),f.min(2);S=(mx-mn)/np.maximum(mx,1e-3);V=mx
        lab=np.zeros((N,N),np.uint8)
        if n.startswith(('Ear','Eye','Face','Bow','L_Arm2')):continue
        if n.startswith('Hair'):CLS[pg][m]=7;COV[pg][m]=np.clip(S/.3,.35,1)[m];continue
        if n.startswith(('L_Finger','R_Finger','R_Hand')):CLS[pg][m]=5;COV[pg][m]=1;continue
        if n in('Cloth_05','R_Breast'):CLS[pg][m]=MAIN[n];COV[pg][m]=1;continue
        H=np.where(mx==mn,0,np.where(mx==r,((g-b)/np.maximum(mx-mn,1e-3))%6,np.where(mx==g,(b-r)/np.maximum(mx-mn,1e-3)+2,(r-g)/np.maximum(mx-mn,1e-3)+4)))*60
        solid=m&(AL[pg]>.95)&(V>.13);warm=(H>10)&(H<52)
        gold=solid&((warm&(S>.6)&(V>.45))|((H>32)&(H<50)&(V>.8)&(S>.38)))
        if n in('L_Arm1','R_Arm','L_Leg_01','R_Leg_01'):
            lab[gold]=6;lab[solid&(S<.2)&(V>.45)]=5;lab[solid&(H>270)&(H<350)&(S<.32)&(V>.35)]=5
            if 'Leg' in n:lab[solid&((H<26)|(H>352))&(S>.24)&(V<.72)&~gold]=20
        elif n=='Skirt_02':
            lab[solid&(V<.24)]=2;lab[solid&(V>.32)]=6
        elif n in('Cloth_01','Cloth_02','Cloth_03','Cloth_04'):
            lab[gold]=6;lab[solid&warm&(S>.5)&(V>.4)]=6;lab[solid&(H>=56)&(S>.2)]=3
            if n!='Cloth_03':lab[solid&(H>=46)&(H<56)&(V>.8)]=0
        else:
            lab[solid&(H>=52)&(H<100)&(S>.2)&(S<.6)]=MAIN[n];lab[solid&warm&(H>24)&(S>.3)&(S<.56)&(V<.44)]=MAIN[n]
            lab[gold]=6
            if n!='Skirt_01':
                lab[solid&((H<24)|(H>340))&(S>.15)&(S<.6)&(V>.45)]=20;lab[solid&((H<20)|(H>340))&(S>.2)&(V<=.45)&(V>.2)]=20;lab[solid&(H<40)&(S<.3)&(V>.9)&(S>.04)]=20
            if n in('L_Breast','Skirt_01'):lab[solid&(S<.05)&(V>.8)]=9;lab[solid&(H>270)&(H<352)&(S<.3)&(V>.4)]=9
            if n=='Skirt_01':lab[solid&(V<.24)&warm&(S>.5)]=2;lab[solid&(H>=10)&(H<24)&(S>.65)&(V>.3)]=6
        for c in(1,2,3,6,9,20,5):
            q=lab==c;l,k=nd.label(q)
            if k==0:continue
            z=np.bincount(l.ravel());bad=(z<(12 if c==9 else 60))[l]&q;lab[bad]=0
        from skimage.segmentation import watershed
        x0,x1=np.nonzero(m.any(0))[0][[0,-1]];y0,y1=np.nonzero(m.any(1))[0][[0,-1]];B=(slice(y0,y1+1),slice(x0,x1+1))
        G=sum(np.hypot(nd.sobel(f[B][...,k],0),nd.sobel(f[B][...,k],1)) for k in range(3));dark=np.clip(.3-V[B],0,.3)*6
        w=watershed(G+dark,lab[B].astype(int),mask=m[B]);full=np.zeros((N,N),np.uint8);full[B]=w
        for c in(5,6,9):
            l,k=nd.label(full==c);big=np.bincount(l.ravel());big[0]=0
            for q in range(1,k+1):
                if c==5 and 'Leg' in n:
                    if big[q]<big.max():full[l==q]=20
                    continue
                if big[q]>9000:continue
                sl=nd.find_objects((l==q).astype(int))[0];sl=tuple(slice(max(0,a.start-3),a.stop+3) for a in sl);z=l[sl]==q
                ring=full[sl][nd.binary_dilation(z,iterations=2)&~z];ring=ring[ring>0]
                if not len(ring):continue
                t=np.bincount(ring);w_=t.argmax()
                if c==6 and w_ in(1,2) and t[w_]>.8*t.sum():full[sl][z]=w_
                if c==9 and w_ in(6,20) and t[w_]>.5*t.sum():full[sl][z]=w_
        full[full==20]=0;CLS[pg][m]=full[m];COV[pg][m]=(full[m]>0)
if __name__=='__main__':
    pal=np.array([(0,0,0),(255,60,60),(255,160,60),(80,200,80),(120,120,255),(240,240,240),(255,220,0),(200,80,220),(0,0,0),(0,255,255)],np.float32)
    L,sz=__import__('pickle').load(open('uv.pkl','rb'))
    V=[np.concatenate([pal[c]*a[...,None]*(.35+.65*y[...,None])+f*255*a[...,None]*.0+(c==0)[...,None]*o[...,:3]*.6,o[...,3:]],2) for c,a,y,f,o in zip(CLS,AL,Y,F,O)]
    Image.fromarray(draw(L,sz,V)).save('cls.png')
    for c in(1,2,3,4,5,6):
        q=np.concatenate([y[(k==c)&(a>.95)] for y,k,a in zip(Y,CLS,AL)]);print(c,np.percentile(q,[1,5,20,50,80,95,99]).round(2))
