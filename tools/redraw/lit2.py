from lit import *
import sys
LQ=pickle.load(open('qa/lit.pkl','rb'));_cw=os.getcwd();os.chdir('/root/w/art');sys.path.insert(0,'/root/w/art');sys.argv=['x']
from hair import paint,SPEC,colours,anatomy,keep,levels
os.chdir(_cw)
from scipy import ndimage as nd
RG_=lambda v:np.stack([v>>16&255,v>>8&255,v&255],-1)
CNT={int(k):0 for k in P_}
for n in('LINA','LINA2','LINA3'):
    u,c=np.unique(key(orig(n)),return_counts=True)
    for a,b in zip(u.tolist(),c.tolist()):
        if a in CNT:CNT[a]+=b
def good(s):return s and s[0]>=.6 and s[1]>=20
def lit(s):return good(s) and sum(s[2])>0
def box(m):y,x=np.nonzero(m);return y.min(),x.min(),y.max()+1,x.max()+1
def identify(f,beta,prior):
    """the frame without light: the palette colour of every pixel"""
    m=f[...,3]==255;L=key(f);B=np.array(beta);I=np.full(L.shape,-1);l2=np.minimum(255,PR+B)
    pr=None
    if prior is not None:
        pi,pm=prior;a=box(m);b=box(pm);yy=np.clip(((np.arange(a[0],a[2])-a[0]+.5)*(b[2]-b[0])/(a[2]-a[0])).astype(int)+b[0],0,pi.shape[0]-1);xx=np.clip(((np.arange(a[1],a[3])-a[1]+.5)*(b[3]-b[1])/(a[3]-a[1])).astype(int)+b[1],0,pi.shape[1]-1)
        pr=np.full(L.shape,-1);pr[a[0]:a[2],a[1]:a[3]]=pi[yy][:,xx]
    for v in np.unique(L[m]).tolist():
        d=np.abs(l2-np.array([v>>16,v>>8&255,v&255])).max(1);c=[int(P_[i]) for i in np.nonzero(d<=2)[0]];q=m&(L==v)
        if not c:continue
        c.sort(key=lambda k:-CNT[k])
        if len(c)>1:
            e=[int(P_[i]) for i in np.nonzero(d==d.min())[0]]
            if d.min()==0 and len(e)<len(c):c=sorted(e,key=lambda k:-CNT[k])
        if len(c)==1 or pr is None:I[q]=c[0];continue
        S=np.stack([nd.uniform_filter((pr==k).astype(float),3)+.5*nd.uniform_filter((pr==k).astype(float),7) for k in c]);S[0]+=1e-6;I[q]=np.array(c)[S.argmax(0)][q]
    return I
_memo={}
def frames_of(n):
    g=orig(n);c=cells(n,g);R=dict(LQ[n]);ids={}
    order=sorted([i for i in R if good(R[i])],key=lambda i:sum(R[i][2]))
    for i in order:
        y,x,h,w=c[i];f=g[y:y+h,x:x+w];near=[j for j in ids]
        pr=None
        if near:
            j=min(near,key=lambda j:abs(j-i));yy,xx,hh,ww=c[j];pr=(ids[j],g[yy:yy+hh,xx:xx+ww,3]==255)
        ids[i]=identify(f,R[i][2],pr)
    return g,c,R,ids
def clean(I):
    o=np.zeros(I.shape+(4,),np.uint8);o[...,:3]=RG_(np.maximum(I,0));o[...,3]=np.where(I>=0,255,0);return o
def newpal(d):
    M=cmap(d);T={}
    for k in BODY:
        for v,_ in M[k].most_common(3):
            if v!=k:T[k]=v;break
    return T
GOLD={0xdc9f1c:0xe0a02a,0xfbfb5b:0xf8ce57}
def job(n):
    g,c,R,ids=frames_of(n);fr=[i for i in ids if lit(R[i])]
    if not fr:return n,None,None
    cl={i:clean(ids[i]) for i in fr};kp={i:keep(cl[i]) for i in fr};an={i:anatomy(cl[i]) for i in fr};out={}
    for d in ALL:
        a=im(sheets(d)[0][n]).copy()
        for i in fr:
            y,x,h,w=c[i];f=g[y:y+h,x:x+w];q=f.copy();b=np.array(R[i][2]);I=ids[i]
            if d in SPEC:
                N=I.copy()
                for (yy,xx),v in paint(cl[i],SPEC[d],colours(SPEC[d])).items():v=np.round(v).astype(int);N[yy,xx]=v[0]<<16|v[1]<<8|v[2]
            else:
                T=NP[d];N=I.copy()
                for k,v in T.items():
                    if k not in GOLD:N[(I==k)&~kp[i]]=v
                for yy,xx in an[i]['trim']:
                    if int(I[yy,xx]) in GOLD:N[yy,xx]=GOLD[int(I[yy,xx])]
            m=(N!=I)&(I>=0);q[m,:3]=np.minimum(255,RG_(N)[m]+b);a[y:y+h,x:x+w]=q
        out[d]=a
    lv={i:(c[i],levels(cl[i]),R[i][2],g[c[i][0]:c[i][0]+c[i][2],c[i][1]:c[i][1]+c[i][3]]) for i in fr}
    return n,out,lv
NP={d:newpal(d) for d in NEW}
if __name__=='__main__':
    os.makedirs('qa/lit',exist_ok=True);LV={}
    with ProcessPoolExecutor(4) as X:
        for n,o,lv in X.map(job,NAMES):
            if o is None:continue
            LV[n]=lv;print(n,len(lv),flush=True)
            for d,a in o.items():
                os.makedirs('qa/lit/'+d,exist_ok=True);Image.fromarray(a).save('qa/lit/%s/%s.png'%(d,n),compress_level=9)
    pickle.dump(LV,open('qa/lv.pkl','wb'))
