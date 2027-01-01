from vic import *
import io,struct,shutil
from h1 import E_,tint
G=pickle.load(open('vic.pkl','rb'));HM=pickle.load(open('hm.pkl','rb'))
png=lambda a:(lambda b:(Image.fromarray(a).save(b,'PNG',compress_level=9),b.getvalue())[1])(io.BytesIO())
def wr(f,R):open(f,'wb').write(b'EWO1'+struct.pack('<i',len(R))+b''.join(struct.pack('<i',len(n.encode()))+n.encode()+struct.pack('<i',len(d))+d for n,d in R.items()))
V={}
for n in(1,2,3):
    a,k,S=G[n];k=np.where(a[...,3]==255,k,-1);M=hairmask(a,k);M[S>0]=0;V[n]=np.dstack([M,np.full(k.shape,255,np.uint8)]);E_['勝利結算%d'%n]=png(V[n])
for k,m in HM.items():
    m=m.copy();m[...,3]=np.maximum(m[...,3],1);E_[k]=png(m)
os.makedirs('new/_masks',exist_ok=True);wr('new/_masks/hair.masks',E_);print('masks',os.path.getsize('new/_masks/hair.masks'),len(E_))
o=Image.new('RGB',(1750,450),(104,112,122))
for i,(d,sh) in enumerate([('Сакура','b9c2d8 4a4c60 2c2d3c 1b1a26 100e16'),('Солнечный феникс','d8fff2 70e9cf 32a8c5 6559aa 30245c'),('Тень','ffd8d0 e23a3c a81c30 6c1028 3c0a1c'),('Вампир','fff4f8 ff9cc0 d4608c 903a64 54223e'),('Лунный фарфор','e7ffd1 65dca6 188eac 3557a2 252451')]):
    n=1+i%2;y,x=frs(G[n][0])[i*9];p=np.array(Image.open('new/%s/勝利結算%d.png'%(d,n)))[y:y+450,x:x+350];c=Image.fromarray(tint(p,V[n][y:y+450,x:x+350],sh));o.paste(c,(i*350,0),c)
o.save('vh.png')
# gold trims
from c5 import cmap
GT={0xdc9f1c:0xe0a02a,0xfbfb5b:0xf8ce57};OC={};tot=0
def orig(n):
    if n not in OC:
        p=('res_original.png' if n=='#preview' else ORI+n+'.png');OC[n]=key(np.asarray(Image.open(p).convert('RGBA'))) if os.path.exists(p) else None
    return OC[n]
def fix(n,a,T):
    o=orig(n)
    if o is None or o.shape!=a.shape[:2]:return None
    q=key(a);b=a.copy();c=0
    for g,t in GT.items():
        m=(o==g)&(q==T[g])
        b[m,:3]=(t>>16,t>>8&255,t&255);c+=int(m.sum())
    return (b,c) if c else None
for d in NEW:
    M=cmap(d);T={g:M[g].most_common(2)[0][0] for g in GT}
    for g in GT:
        for v,_ in M[g].most_common(3):
            if v!=g:T[g]=v;break
    R=read(OD+d+'.outfit');c=0;ns=0
    for n in list(R):
        if n=='#attacks':continue
        r=fix(n,im(R[n]),T)
        if r:R[n]=png(r[0]);c+=r[1];ns+=1
    wr('new/%s.outfit'%d,R);assert list(read('new/%s.outfit'%d))==list(R)
    for u in('LINA','LINA2'):Image.open(io.BytesIO(R[u])).save('new/%s/%s_UI.png'%(d,u),compress_level=9)
    l=0
    for u in('Elfgirl_END','Elfgirl_int2'):
        r=fix(u,np.array(Image.open(OD+d+'/'+u+'.png').convert('RGBA')),T)
        if r:Image.fromarray(r[0]).save('new/%s/%s.png'%(d,u),compress_level=9);l+=r[1]
    print(d,['%06x'%v for v in T.values()],'sheets',ns,'pixels',c,'loose',l,os.path.getsize('new/%s.outfit'%d),'preview',R['#preview']!=read(OD+d+'.outfit')['#preview'],flush=True)
