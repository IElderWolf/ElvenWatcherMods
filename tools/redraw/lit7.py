from lit2 import *
import lit2,make2
from hair import LAV,BLADE
def edge(f):
    k=key(f);op=f[...,3]>0;return np.isin(k,LAV[:2])&op&nd.binary_dilation(np.isin(k,BLADE)&op,np.ones((3,3)))&~nd.binary_dilation(np.isin(k,[int(x,16) for x in('817188','463c59')]),np.ones((3,3)))
make2.keep=edge;lit2.keep=edge
import lit5;lit5.keep=edge
src=read('res_hair.masks');rows=[]
for n,fr in(('LINA',(48,49)),('LINA_UI',(70,71))):
    g=orig(n);c=cells(n,g)
    for d in ALL:
        a=im(sheets(d)[0][n]).copy();r=[]
        for i in fr:
            y,x,h,w=c[i];f=g[y:y+h,x:x+w];I=identify(f,(0,0,0),None);N=lit5.dress(clean(I),I,d);q=(N!=I)&(I>=0);b=a[y:y+h,x:x+w];r.append(b.copy());b[...]=f;b[q,:3]=RG_(N)[q];r.append(b.copy())
        assert (a[...,3]==g[...,3]).all()
        Image.fromarray(a).save(('new/%s/%s.png' if d in NEW and n=='LINA_UI' else 'qa/lit/%s/%s.png')%(d,n),compress_level=9)
        if n=='LINA_UI' and d in('Багровая','Императрица','Солнечный феникс','Вампир') or n=='LINA' and d=='Багровая':
            bb=Image.fromarray(f).getbbox();rows+=[np.asarray((lambda z,p:(z.paste(p,(0,0),p),z)[1])(Image.new('RGB',(300,300),(70,76,90)),Image.fromarray(v).crop(bb).resize(((bb[2]-bb[0])*4,(bb[3]-bb[1])*4),0))) for v in r[2:]]
Image.fromarray(np.concatenate(rows,1)).save('qa/l8.png')
