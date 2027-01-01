import sys,os,json,numpy as np
sys.path.insert(0,'/root/w/port');os.chdir('/root/w/port')
sys.argv=sys.argv[:1]
from cls import *
sys.path.insert(0,'/root/w/art');cwd=os.getcwd()
t=open('/root/w/art/make2.py').read()
C=lambda s:np.array([int(s[i:i+2],16) for i in(0,2,4)],float);hx=lambda v:'%02x%02x%02x'%tuple(int(round(float(t))) for t in np.clip(v,0,255))
mixc=lambda a,b,t:hx(C(a)*(1-t)+C(b)*t)
ns=dict(C=C,hx=hx,mixc=mixc);exec(t[t.index('R={k:v'):t.index("GREEN=")],ns);exec(t[t.index('SPEC={'):t.index('def colours')],ns);R,SPEC=ns['R'],ns['SPEC']
from hair import HAIRS
os.chdir('/root/w/port')
ORDER=['Боевая','Багровая','Чёрная','Золотая','Императрица','Кровавая роза','Вампир','Паладин','Пламя','Тень','Сапфир','Аметист','Ледяная','Сакура']
# brightness of the original at: outline, deep shadow, shadow, middle, light, shine
AN={1:(.0,.11,.20,.34,.55,.85),2:(.0,.10,.16,.30,.48,.80),3:(.0,.14,.27,.50,.62,.95),4:(.0,.10,.17,.25,.33,.60),5:(.0,.12,.30,.55,.84,1.0),6:(.0,.14,.30,.52,.78,1.0)}
def ramp(stops,an):
    """colour for every brightness, six stops from dark to bright"""
    q=np.linspace(0,1,512);c=np.array([C(s) if isinstance(s,str) else s for s in stops]);return np.stack([np.interp(q,an,c[:,i]) for i in range(3)],1)
LN='0c080d'
def cloth(r,light=.35):
    a=R[r];return [LN,a[3],a[2],a[1],mixc(a[1],a[0],light),mixc(a[0],'ffffff',.25)]
def ramps(sp):
    d,sk,co,li,g,tr,_=sp;sk=sk or d;D={1:ramp(cloth(d),AN[1]),2:ramp(cloth(sk),AN[2]),3:ramp(cloth(co),AN[3])}
    a=R[li];D[4]=ramp([LN,a[4],a[3],mixc(a[2],a[3],.35),a[2],a[1]] if li!='white' else [LN,a[4],a[3],mixc(a[2],a[3],.2),a[2],a[1]],AN[4])
    if g!='white':a=R[g];D[5]=ramp([LN,a[4],a[3],mixc(a[2],a[1],.35),a[1] if g!='black' else mixc(a[1],a[0],.15),mixc(a[0],'ffffff',.5 if g!='black' else .2)],AN[5])
    if tr=='silver':a=R['silver'];D[6]=ramp([LN,a[4],a[3],mixc(a[2],a[1],.5),a[1],'ffffff'],AN[6])
    if tr=='red':D[6]=ramp([LN,'3a0a18','7a1428','c03040','e2444a','ffc0b0'],AN[6])
    return D
def dress(o):
    D=ramps(SPEC[o]);q=np.clip(Y*511,0,511).astype(int);out=F*255
    for c,r in D.items():
        m=CLS==c;out[m]=r[q[m]]
    return out # straight colour
# hair: continuous place on the six shades shine, light, middle, shadow, deep, outline
HA=(0,.13,.27,.47,.72,.95)
def hairpos(y): return np.interp(y,HA,[5,4,3,2,1,0])
def hairs(name):
    a=HAIRS[name].split();return np.array([C(x) for x in a]+[C(a[4])*.2])
HP=hairpos(np.where(CLS==8,np.clip(Y*.85,0,1),Y));HG=np.where(CLS==7,1.,np.where(CLS==8,.6,0))
def dye(out,name):
    s=hairs(name);i=np.clip(HP.astype(int),0,4);t=(HP-i)[...,None];c=s[i]*(1-t)+s[i+1]*t;return out+(c-out)*HG[...,None]
