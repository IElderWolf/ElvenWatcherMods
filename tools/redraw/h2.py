from mk import *
from h1 import E_,hp,OH,tint
import re
ALLH=[hp(m) for m in re.findall(r'new HairColour\("[^"]+", "([0-9a-f ]+)"',open('/tmp/ho/HeroineOutfits.HairColour.cs').read())];print(len(ALLH))
# which places of each pose are hair, and which shade
frames=lambda a:[(i,oy,ox) for i,(oy,ox) in enumerate((oy,ox) for k in[0] for oy in range(0,a.shape[0],200) for ox in range(0,a.shape[1],200) if a[oy:oy+200,ox:ox+200,3].any())]
V={j:np.zeros(base[j].shape+(6,),int) for j in(0,1,2,3)}
for k in('CATCH1','CATCH3'):
    mk=im(E_[k])
    for i,oy,ox in frames(OC[k]):
        _,j,y,x,A,G=res[(k,i)];h,w=base[j].shape;r=mk[oy+y:oy+y+h,ox+x:ox+x+w,0]
        for s in range(1,6):V[j][...,s]+=(r==s)
OK=[int(z) for z in (OH[:,0]<<16)|(OH[:,1]<<8)|OH[:,2]]
H={}
for j in V:
    b=base[j];sh=np.zeros(b.shape,int)
    for s in range(1,6):sh[(V[j][...,s]>0)&(b==OK[s-1])]=s
    H[j]=sh;print(j,'hair',int((sh>0).sum()),'voted',int((V[j].sum(-1)>0).sum()),'of hair-coloured',int(np.isin(b,OK).sum()))
memo={}
g_=np.arange(0,256);
def best(s,add,lit):
    kk=(s,tuple(add))
    if kk in memo:return memo[kk]
    O=OH[s-1];S=np.array([h[s-1] for h in ALLH]);want=np.minimum(255,S+add)   # 15x3
    l=np.minimum(255,O+add)
    sh=np.clip(l+np.trunc((S-O)[None]*g_[:,None,None]/255).astype(int),0,255);e1=((sh-want)**2).sum((1,2))
    a=g_[:,None,None];st=(S[None]*a+255*(255-a))//255;e2=((st-want)**2).sum((1,2))
    i1,i2=int(e1.argmin()),int(e2.argmin())
    memo[kk]=(s,i1,0,255) if e1[i1]<=e2[i2] else (s,255,1,i2)
    memo[kk]+=(float(min(e1[i1],e2[i2])/45)**.5,);return memo[kk]
N={}
for k,src in OC.items():
    mk=np.zeros(src.shape,np.uint8);mk[...,3]=255
    for i,oy,ox in frames(src):
        if k=='CATCH2':
            fit,M=FIT[i];add=np.array([round(c[1]) for c in fit]);j,y,x=where[(k,i)];m=poses[j];h,w=m.shape
            hh=H[0] if i<7 else H[2] if j==11 else H[j]
            if hh.shape!=(h,w):hh=hh[((np.arange(h)+.5)*hh.shape[0]/h).astype(int)][:,((np.arange(w)+.5)*hh.shape[1]/w).astype(int)]
            AA=np.repeat(add[None],h,0);G=m
        else:
            _,j,y,x,AA,G=res[(k,i)];hh=H[j];h,w=hh.shape
        l=src[oy+y:oy+y+h,ox+x:ox+x+w,:3].astype(int)
        for yy,xx in zip(*np.nonzero(G)):
            s=0
            for r_ in (0,1) if k=='CATCH2' and (i<7 or j==11) else (0,):
                q=hh[max(0,yy-r_):yy+r_+1,max(0,xx-r_):xx+r_+1].ravel();q=[int(z) for z in q if z and np.abs(np.minimum(255,OH[z-1]+AA[yy])-l[yy,xx]).max()<=2]
                if q:s=max(set(q),key=q.count);break
            if s:mk[oy+y+yy,ox+x+xx]=best(s,AA[yy],None)[:4]
    N[k]=mk
er=[v[4] for v in memo.values()];print('rms error worst/mean',max(er),np.mean(er),len(memo))
pickle.dump(N,open('hm.pkl','wb'))
P=[]
for sh in ('f3f6ff b5b1ff 8374d7 4a478e 24204e','b9c2d8 4a4c60 2c2d3c 1b1a26 100e16'):
  for k in OC:
    a=tint(np.asarray(Image.open('new/Солнечный феникс/'+k+'.png')),N[k],sh);cs=frames(a);r=Image.new('RGB',(1840,240),(104,112,122))
    for n,(_,y,x) in enumerate(cs[::max(1,len(cs)//8)][:8]):
        c=Image.fromarray(a[y+66:y+130,x+70:x+135]).resize((234,231),0);r.paste(c,(n*230,0),c)
    P.append(r)
o=Image.new('RGB',(1840,1440))
for i,p in enumerate(P):o.paste(p,(0,i*240))
o.save('hc.png')
