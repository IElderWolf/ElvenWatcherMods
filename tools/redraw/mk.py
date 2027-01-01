# taming animation for every outfit: exact light over the repainted heroine
from c5 import *
import sys
base,res=pickle.load(open('catch.pkl','rb'));FIT=pickle.load(open('fit2.pkl','rb'));poses,where,_,PAL=pickle.load(open('poses.pkl','rb'))
rgb=lambda k:np.stack([(k>>16)&255,(k>>8)&255,k&255],-1)
GOLD={0xdc9f1c:0xe0a02a,0xfbfb5b:0xf8ce57}
def pal(d):
    M=cmap(d);T={int(k):M[int(k)].most_common(1)[0][0] for k in key(PAL) if M[int(k)]}
    if d in NEW:T.update(GOLD)
    return T
OC={k:np.asarray(Image.open(ORI+k+'.png').convert('RGBA')) for k in('CATCH1','CATCH2','CATCH3')}
def make(d,T=None):
    T=T or pal(d);R={}
    for k,src in OC.items():
        out=src.copy();H,W=src.shape[:2];i=-1
        for oy in range(0,H,200):
            for ox in range(0,W,200):
                f=src[oy:oy+200,ox:ox+200]
                if not f[...,3].any():continue
                i+=1;g=out[oy:oy+200,ox:ox+200]
                if k=='CATCH2':
                    fit,M=FIT[i];add=np.array([round(c[1]) for c in fit]);j,y,x=where[(k,i)];m=poses[j];h,w=m.shape
                    l=key(f)[y:y+h,x:x+w];o=g[y:y+h,x:x+w]
                    bb=base[0] if i<7 else base[2] if j==11 else base[j]
                    if i<7:bb=bb[((np.arange(h)+.5)*bb.shape[0]/h).astype(int)][:,((np.arange(w)+.5)*bb.shape[1]/w).astype(int)]
                    for yy,xx in zip(*np.nonzero(m)):
                        v=int(l[yy,xx]);b=None
                        for r_ in(0,1,2) if (i<7 or j==11) else (0,):
                            q=bb[max(0,yy-r_):yy+r_+1,max(0,xx-r_):xx+r_+1].ravel();q=q[q>=0]
                            q=[int(z) for z in q if (np.minimum(255,rgb(np.array(z))+add)==o[yy,xx,:3]).all() or np.abs(np.minimum(255,rgb(np.array(z))+add)-src[oy+y+yy,ox+x+xx,:3].astype(int)).max()<=2]
                            if q:b=max(set(q),key=q.count);break
                        if b is None:b=M.get(v)
                        if b is None:continue
                        n=T.get(b,b)
                        if n!=b:o[yy,xx,:3]=np.minimum(255,rgb(np.array(n))+add)
                else:
                    _,j,y,x,A,G=res[(k,i)];b=base[j];h,w=b.shape;o=g[y:y+h,x:x+w]
                    n=np.array([T.get(int(q),int(q)) for q in b.ravel()]).reshape(b.shape)
                    m=G&(n!=b)
                    new=np.minimum(255,rgb(n)+A[:,None,:]);o[m,:3]=new[m]
        R[k]=out
    return R
if __name__=='__main__':
    O='/tmp/cov/new/'
    ident=make('x',{1:1});print('unchanged without a palette',all((ident[k]==OC[k]).all() for k in OC))
    for d in ALL:
        os.makedirs(O+d,exist_ok=True)
        for k,a in make(d).items():
            assert (a[...,3]==OC[k][...,3]).all();Image.fromarray(a).save(O+d+'/'+k+'.png',optimize=True)
    # picture
    P=[]
    for d in('Солнечный феникс','Паладин'):
        for k in OC:
            a=np.asarray(Image.open(O+d+'/'+k+'.png'));cs=[(x,y) for y in range(0,a.shape[0],200) for x in range(0,a.shape[1],200) if a[y:y+200,x:x+200,3].any()]
            r=Image.new('RGB',(1840,240),(104,112,122))
            for n,(x,y) in enumerate(cs[::max(1,len(cs)//8)][:8]):
                c=Image.fromarray(a[y+66:y+130,x+70:x+135]).resize((234,231),0);r.paste(c,(n*230,0),c)
            P.append(r)
    o=Image.new('RGB',(1840,1440))
    for i,p in enumerate(P):o.paste(p,(0,i*240))
    o.save('cb.png')
