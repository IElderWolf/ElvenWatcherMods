import json,struct,numpy as np
from PIL import Image
from scipy.ndimage import map_coordinates
D='/tmp/cov/';A='/mnt/user-data/uploads/Elven Watcher/BepInEx/plugins/SceneOutfits/assets/'
ld=lambda p:np.asarray(Image.open(p).convert('RGBA')).astype(np.float32)
def orig():
    return [ld(A+'originals/%s.png'%n) for n in('Cover','Cover_2')]
def raw(): # as stored: premultiplied?
    return orig()
def luts():
    b=open(A+'clothlut.bin','rb').read();n,=struct.unpack_from('<i',b,0);o=4;R={}
    for _ in range(n):
        l,=struct.unpack_from('<i',b,o);o+=4;s=b[o:o+l].decode();o+=l;R[s]=np.frombuffer(b,'<i2',12288,o).reshape(4096,3);o+=24576
    return R
SH={}
import re
for m in re.finditer(r'new HairColour\("([^"]+)",\s*"([0-9a-f ]+)"',open('/root/w/mod/HeroineOutfits.cs').read()):SH[m[1]]=m[2]
px=lambda s:np.array([[int(c[i:i+2],16) for i in(0,2,4)] for c in s.split()],np.float32)
OR=px('fefff3 f2dc65 d58b5d a14c53 69313a')
def apply(pg,mk,lut,hair):
    out=[]
    for p,m in zip(pg,mk):
        o=p.copy();a=p[...,3:]/255;r=m[...,0].astype(int);q=p[...,:3].astype(int)>>4;i=q[...,0]<<8|q[...,1]<<4|q[...,2]
        h=(r>=1)&(r<=5)&(hair is not None)&(p[...,3]>0)
        if hair is not None:o[...,:3][h]+=((px(hair)-OR)[np.clip(r,1,5)-1]*a)[h]
        g=~h&(m[...,1]>0);o[...,:3][g]+=(lut[i]*a)[g]
        out.append(o.clip(0,255))
    return out
UV=None
def uvmap(s,box):
    x0,y0,x1,y1=box;W=int((x1-x0)*s);H=int((y1-y0)*s);L=[]
    for p in json.load(open(D+'pose.json')):
        v=np.array(p['v']).reshape(-1,2);uv=np.array(p['uv']).reshape(-1,2);P=np.stack([(v[:,0]-x0)*s,(y1-v[:,1])*s],1)
        if P[:,0].max()<0 or P[:,0].min()>W:continue
        U=np.full((H,W,2),np.nan,np.float32)
        for t in np.array(p['tr']).reshape(-1,3):
            a,b,c=P[t];lo=np.floor(np.minimum(np.minimum(a,b),c)).astype(int).clip(0);hi=np.ceil(np.maximum(np.maximum(a,b),c)).astype(int)+1;hi=np.minimum(hi,[W,H])
            if (hi<=lo).any():continue
            X,Y=np.meshgrid(np.arange(lo[0],hi[0])+.5,np.arange(lo[1],hi[1])+.5);d=(b[1]-c[1])*(a[0]-c[0])+(c[0]-b[0])*(a[1]-c[1])
            if abs(d)<1e-9:continue
            w0=((b[1]-c[1])*(X-c[0])+(c[0]-b[0])*(Y-c[1]))/d;w1=((c[1]-a[1])*(X-c[0])+(a[0]-c[0])*(Y-c[1]))/d;w2=1-w0-w1
            m=(w0>=-1e-4)&(w1>=-1e-4)&(w2>=-1e-4);z=w0[...,None]*uv[t[0]]+w1[...,None]*uv[t[1]]+w2[...,None]*uv[t[2]]
            S=U[lo[1]:hi[1],lo[0]:hi[0]];S[m]=z[m]
        L.append((p['att'],p['page'],U))
    return L,(H,W)
def draw(L,sz,pages,bg=(38,44,66)):
    o=np.ones(sz+(3,),np.float32)*np.array(bg,np.float32)
    for n,pg,U in L:
        m=~np.isnan(U[...,0]);T=pages[pg];h,w=T.shape[:2];c=[U[...,1][m]*h-.5,U[...,0][m]*w-.5]
        s=np.stack([map_coordinates(T[...,k],c,order=1,mode='nearest') for k in range(4)],1)
        o[m]=s[:,:3]+o[m]*(1-s[:,3:]/255)
    return o.clip(0,255).astype(np.uint8)
