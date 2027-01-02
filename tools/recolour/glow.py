from build2 import *
RR=dict(black='6f7796 45465a 2a2b37 1a1a22 0e0b10',crimson='f0584e d0303a a01c30 5c1226 26101c',gold='fff0a0 e8b23a b87820 70401a 3c2012',white='fffaf0 e6dcd8 b9a9b4 7d6b80 453a52',wine='c8546e 8e2444 62142f 3d0d22 1f0815',silver='f4f8ff b9c4d8 8490ac 525c78 2c3248')
WHO=dict(D='black crimson black black black white',S='black crimson black black crimson crimson',K='black crimson black black crimson white',G='black black black silver gold white',L='crimson black black crimson wine crimson') # order of NEED
def st(s):return np.array([H(x) for x in s.split()])
def glow(A,n):
    """every pixel = w * cloth + light; w and the shade follow from the six known outfits"""
    I={m:A[m][...,:3].astype(float) for m in NEED};R=regions({m:A[m][...,:3] for m in NEED});o=A[n][...,:3].astype(float).copy()
    for r,c in NEWS[n].items():
        m=R[r]
        if not m.any():continue
        px=np.stack([I[q][m] for q in NEED]);pal=np.stack([st(RR[x]) for x in WHO[r].split()]);new=st(c);best=None # px: 6,N,3  pal: 6,5,3
        for i in range(5):
            C=pal[:,i];Cm=C-C.mean(0);pm=px-px.mean(0);w=np.clip((pm*Cm[:,None]).sum((0,2))/(Cm**2).sum(),0,1);h=px.mean(0)-w[:,None]*C.mean(0);e=((px-w[:,None]*C[:,None]-h)**2).sum((0,2))+(np.minimum(h,0)**2).sum(1)*6
            v=w[:,None]*new[i]+np.maximum(h,0)
            if best is None:best=[e,v]
            else:
                k=e<best[0];best[0]=np.where(k,e,best[0]);best[1]=np.where(k[:,None],v,best[1])
        o[m]=best[1]
    return np.clip(np.round(o),0,255).astype(np.uint8)
if __name__=='__main__':
    for k in('CATCH1','CATCH2','CATCH3'):
        for rel in(RELS[1],'HeroineOutfits/outfits/%s/'+k+'.png'):
            A={n:dec(PK[rel][n][k] if rel in PK else open(D+rel%n,'rb').read()) for n in ALL}
            for n in NEWS:
                a=A[n].copy();a[...,:3]=glow(A,n);f='out/'+rel%n
                if rel in PK:o=rd(f);o[k]=png(a);wr(f,o)
                else:open(f,'wb').write(png(a))
    L=list(NEWS)+['Чёрная','Вампир'];W=Image.new('RGBA',(8*200,800),(84,92,104,255))
    for i,n in enumerate(L):
        for j,(k,c) in enumerate((('CATCH1',0),('CATCH2',0),('CATCH2',2),('CATCH3',1))):
            f=('out/' if n in NEWS else D)+RELS[1]%n;im=Image.fromarray(dec(rd(f)[k]));w=im.height if im.width%im.height==0 and im.height<=256 else 128
            if j==0 and i==0:print(im.size)
            W.alpha_composite(im.crop((c*128,0,c*128+128,128)).resize((200,200),0),(i*200,j*200))
    W.convert('RGB').save('glow.png')
