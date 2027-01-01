from cl import *
sys_=__import__('sys');sys_.path.insert(0,'/root/w/art')
t=open('/root/w/art/make2.py').read();C=lambda s:np.array([int(s[i:i+2],16) for i in(0,2,4)],float);hx=lambda v:'%02x%02x%02x'%tuple(int(round(float(t))) for t in np.clip(v,0,255));mixc=lambda a,b,t:hx(C(a)*(1-t)+C(b)*t)
ns=dict(C=C,hx=hx,mixc=mixc);exec(t[t.index('R={k:v'):t.index("GREEN=")],ns);exec(t[t.index('SPEC={'):t.index('def colours')],ns);RR,SPEC=ns['R'],ns['SPEC']
pt=open('/root/w/port/paint.py').read();exec(pt[pt.index('def ramp('):pt.index('def dress(')].replace('R[','RR['))
AN2={1:(0,.10,.16,.28,.48,.8),2:(0,.08,.13,.30,.44,.75),3:(0,.14,.28,.47,.62,.95),4:(0,.14,.24,.29,.35,.6),5:(0,.18,.42,.66,.9,1.),6:(0,.16,.27,.5,.74,.95)}
AN=AN2;AN[4]=AN2[4]
if 'AN' in globals():pass
HX=[np.array([C(x) for x in v.split()]+[C(v.split()[4])*.2]) for v in[]]
HA=(0,.13,.30,.52,.74,.95)
def hairramp(s):
    a=np.array([C(x) for x in s.split()]);a=np.vstack([a,a[4]*.2]);q=np.linspace(0,1,512);p=np.interp(q,HA,[5,4,3,2,1,0]);i=np.clip(p.astype(int),0,4);f=(p-i)[:,None];return a[i]*(1-f)+a[i+1]*f
def orn(o):
    if o=='Императрица':return ramps(SPEC[o])[6] if 6 in ramps(SPEC[o]) else None
def table(o,hair):
    T=dict(ramps(SPEC[o])) if o else {}
    if hair:T[7]=hairramp(hair)
    return T
GOLD=ramp([LN,'5c3212','a8701c','e0a02c','f8ce57','fff3c0'],AN2[6])
def dress(o,hair):
    T=table(o,hair);out=[]
    if o=='Императрица':T[9]=ramp(['5c3212','8a5a18','c08a24','e0a02c','f2c04a','fbdc7c'],(0,.2,.45,.65,.9,1.))
    for p,f,a,y,c,k in zip(O,F,AL,Y,CLS,COV):
        x=f*255;q=np.clip(y*511,0,511).astype(int)
        for i,r in T.items():
            m=c==i;x[m]+=(r[q[m]]-x[m])*k[m][:,None]
        z=p.copy();m=c>0;z[...,:3][m]=(x*a[...,None])[m];out.append(z.clip(0,255))
    return out
if __name__=='__main__':
    from PIL import ImageDraw
    L,sz=__import__('pickle').load(open('uv.pkl','rb'));print(SPEC)
    Image.fromarray(draw(L,sz,dress('Императрица',SH['Алые']))).save('emp.png')
