from paint2 import *
from PIL import ImageDraw
import newlooks;newlooks.add(RR,SPEC,SH,C,hx,mixc)
ib=WHO.index('Body_01');pb=RG['Body_01'][0];CLS[pb][(OWN[pb]==ib)&(CLS[pb]==2)]=8
# --- the crown, drawn in the place of the figure and carried over to the sheet of hair
S=2;X0,Y1=250,800;w,h=900,600
im=Image.new('RGBA',(w*S*2,h*S*2),(0,0,0,0));d=ImageDraw.Draw(im);q=lambda P:[((x-X0)*S*2,(Y1-y)*S*2) for x,y in P]
from scipy.interpolate import CubicSpline
K=np.array([(318,425),(352,462),(420,500),(520,528),(640,546),(760,556),(900,560)],float);cs=CubicSpline(K[:,0],K[:,1]);xs=np.linspace(312,905,500);P=np.stack([xs,cs(xs)],1)
T_=np.gradient(P,axis=0);T_/=np.linalg.norm(T_,axis=1)[:,None];Nn=np.stack([-T_[:,1],T_[:,0]],1)
def band(a,b,c):d.polygon(q(np.vstack([P+Nn*a,(P+Nn*b)[::-1]])),fill=c)
band(-13,13,(34,16,8,255));band(-10,10,(176,112,28,255));band(-3,9,(226,166,52,255));band(3,7.5,(252,220,120,255));band(-10,-7,(120,68,18,255))
# the light along the band
for a,b in((395,440),(545,600),(700,725)):
    m=(xs>a)&(xs<b);d.polygon(q(np.vstack([P[m]+Nn[m]*-2,(P[m]+Nn[m]*8)[::-1]])),fill=(255,243,196,255))
# a stone over the forehead and two small leaves
c=np.array([366,cs(366)]);t=np.array([.80,.60]);n_=np.array([-.60,.80])
D_=lambda s,o=np.zeros(2):[tuple(c+o+t*a*s+n_*b*s) for a,b in((-17,0),(0,27),(17,0),(0,-27))]
d.polygon(q(D_(1.35)),fill=(34,16,8,255));d.polygon(q(D_(1.15)),fill=(232,176,62,255));d.polygon(q([D_(1.15)[i] for i in(1,2,3)]),fill=(160,98,24,255))
d.polygon(q(D_(.72)),fill=(110,10,28,255));d.polygon(q([D_(.72)[i] for i in(0,1,2)]),fill=(214,40,60,255));d.polygon(q(D_(.25,-t*4+n_*6)),fill=(255,214,210,255))
im=im.resize((w*S,h*S),Image.LANCZOS);CR=np.asarray(im).astype(np.float32);CR=CR.copy();CR[...,:3]*=CR[...,3:]/255
OV=[np.zeros((N,N,4),np.float32) for _ in(0,1)]
for p in json.load(open(D+'pose.json')):
    if p['att'] not in('Hair_01','Hair_04','Hair_05'):continue
    uv=np.array(p['uv']).reshape(-1,2)*N;v=np.array(p['v']).reshape(-1,2);pg=p['page'];k=WHO.index(p['att'])
    for t_ in np.array(p['tr']).reshape(-1,3):
        a,b,c_=uv[t_];lo=np.floor(np.minimum(np.minimum(a,b),c_)).astype(int).clip(0);hi=np.minimum(np.ceil(np.maximum(np.maximum(a,b),c_)).astype(int)+1,N)
        X,Y_=np.meshgrid(np.arange(lo[0],hi[0])+.5,np.arange(lo[1],hi[1])+.5);e=(b[1]-c_[1])*(a[0]-c_[0])+(c_[0]-b[0])*(a[1]-c_[1])
        if abs(e)<1e-9:continue
        w0=((b[1]-c_[1])*(X-c_[0])+(c_[0]-b[0])*(Y_-c_[1]))/e;w1=((c_[1]-a[1])*(X-c_[0])+(a[0]-c_[0])*(Y_-c_[1]))/e;w2=1-w0-w1
        m=(w0>=-.01)&(w1>=-.01)&(w2>=-.01)
        W=w0[m][:,None]*v[t_[0]]+w1[m][:,None]*v[t_[1]]+w2[m][:,None]*v[t_[2]]
        # sheet pixels are about two units: four samples each
        col=np.zeros((len(W),4))
        for ox in(-.5,.5):
            for oy in(-.5,.5):col+=np.stack([map_coordinates(CR[...,i],[(Y1-W[:,1]+oy)*S-.5,(W[:,0]-X0+ox)*S-.5],order=1,cval=0) for i in range(4)],1)/4
        sl=OV[pg][lo[1]:hi[1],lo[0]:hi[0]];sl[m]=col
OV=[o*(a[...,None]) for o,a in zip(OV,AL)]
mixr=lambda a,b,t:[x if x==y else mixc(x,y,t) for x,y in zip(a,b)]
def tables(o):
    d,sk,co,li,g,tr,_=SPEC[o];T=dict(ramps(SPEC[o]))
    if 6 not in T and tr=='gold':pass
    T[8]=T[2]
    if o=='Императрица':
        T[8]=ramp(cloth('black'),AN[2])
        wine=lambda l:mixr(cloth('crimson',l),cloth('wine',l),.45)
        T[3]=ramp(wine(.35),AN[3]);T[2]=ramp(wine(.35),AN[2])
        T[9]=ramp(['5c3212','8a5a18','c08a24','e0a02c','f2c04a','fbdc7c'],(0,.2,.45,.65,.9,1.))
    return T
def dress2(o,hair):
    T=tables(o) if o else {}
    if hair:T[7]=hairramp(hair)
    out=[]
    for pg,(p,f,a,y,c,k) in enumerate(zip(O,F,AL,Y,CLS,COV)):
        x=f*255;q=np.clip(y*511,0,511).astype(int)
        for i,r in T.items():
            m=c==i;x[m]+=(r[q[m]]-x[m])*k[m][:,None]
        z=p.copy();m=c>0;z[...,:3][m]=(x*a[...,None])[m]
        if o=='Императрица':z[...,:3]=z[...,:3]*(1-OV[pg][...,3:]/255)+OV[pg][...,:3]
        out.append(z.clip(0,255))
    return out
if __name__=='__main__':
    L,sz=__import__('pickle').load(open('uv.pkl','rb'));A_=draw(L,sz,dress2('Императрица',SH['Алые']));Image.fromarray(A_).save('emp2.png')
    L2,s2=uvmap(1.2,(300,-50,1150,750));Image.fromarray(draw(L2,s2,dress2('Императрица',SH['Алые']))).save('head.png')
