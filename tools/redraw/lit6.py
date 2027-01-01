from lit2 import *
import re,struct
from h1 import tint,OH,hp
HMS=read('res_hair.masks')
ALLH=[hp(m) for m in re.findall(r'new HairColour\("[^"]+", "([0-9a-f ]+)"',open('/tmp/ho/HeroineOutfits.HairColour.cs').read())]
g_=np.arange(0,256);memo={}
def best(s,fn,kk):
    kk=(s,)+kk
    if kk in memo:return memo[kk]
    O=OH[s-1];S=np.array([h[s-1] for h in ALLH]);want=fn(S);l=fn(O[None])[0]
    sh=np.clip(l+np.trunc((S-O)[None]*g_[:,None,None]/255).astype(int),0,255);e1=((sh-want)**2).sum((1,2));a=np.maximum(g_,1)[:,None,None];st=(S[None]*a+255*(255-a))//255;e2=((st-want)**2).sum((1,2));i1,i2=int(e1.argmin()),int(e2.argmin())
    memo[kk]=(s,i1,0,255) if e1[i1]<=e2[i2]*1.15 else (s,255,1,max(1,i2));return memo[kk]
def build():
    LV=pickle.load(open('qa/lv.pkl','rb'));CF=pickle.load(open('qa/lv_clean.pkl','rb'));CH=pickle.load(open('qa/lv_charge.pkl','rb'))
    for n,v in CF.items():LV.setdefault(n,{}).update(v)
    out={};rep={}
    for n,v in LV.items():
        M=im(HMS[n]).copy();rep[n]=[]
        for i,(cc,lv,beta,f) in sorted(v.items()):
            y,x,h,w=cc;q=M[y:y+h,x:x+w];was=int((q[...,0]>0).sum());q[...]=(0,0,0,255);b=np.array(beta)
            for s in range(1,6):q[lv==s]=best(s,lambda S:np.minimum(255,S+b),tuple(beta))
            rep[n].append((i,was,int((lv>0).sum())))
        out[n]=M
    n='Archer_Power1-1';M=im(HMS[n]).copy() if n not in out else out[n];rep[n]=[]
    for i,(cc,lv,S,f) in sorted(CH.items()):
        y,x,h,w=cc;q=M[y:y+h,x:x+w];was=int((q[...,0]>0).sum());q[...]=(0,0,0,255);k=np.round(S*20).astype(int)
        for s in range(1,6):
            for kk in np.unique(k[lv==s]).tolist():q[(lv==s)&(k==kk)]=best(s,lambda Z:np.minimum(255,(Z*kk/20.).astype(int)),('g',kk))
        rep[n].append((i,was,int((lv>0).sum())))
    out[n]=M;return out,rep
if __name__=='__main__':
    out,rep=build()
    for n,r in rep.items():
        weak=[(i,a,b) for i,a,b in r if a<.7*b];print(n,'frames',len(r),'hair was missing in',len(weak),weak[:4])
    pickle.dump(out,open('qa/hmnew.pkl','wb'));rows=[]
    for n,d,fs,h in(('Archer_KILL','Аметист',(0,2,4,9,14),10),('Archer_Power1-4','Сакура',(0,1,3,6,12),0),('Archer_BIG1-2','Багровая',(0,2,5,9,30),3),('LINA_SKILL5','Ледяная',(0,4,7,12,20),5),('LINA_BIG1-2','Солнечный феникс',(0,6,10,14,18),6),('Archer_Heal2','Звёздная бездна',(0,2,8,12,28),11),('LINA_BIG3-2','Императрица',(0,7,11,14,18),8),('Archer_Power1-1','Паладин',(2,10,20,35,58),14)):
        g=orig(n);c=cells(n,g);a0=im(sheets(d)[0][n]);a1=np.asarray(Image.open('qa/lit/%s/%s.png'%(d,n)));hx_=' '.join('%02x%02x%02x'%tuple(v) for v in ALLH[h]);r=[]
        for s in(tint(a0,im(HMS[n]),hx_),tint(a1,out[n],hx_)):
            for i in fs:
                y,x,hh,w=c[i];bb=Image.fromarray(g[y:y+hh,x:x+w]).getbbox();p=Image.fromarray(s[y:y+hh,x:x+w]).crop(bb);k=min(158/p.width,150/p.height);p=p.resize((int(p.width*k),int(p.height*k)),0);b=Image.new('RGB',(160,152),(70,76,90));b.paste(p,(0,0),p);r.append(np.asarray(b))
        rows.append(np.concatenate(r,1))
    Image.fromarray(np.concatenate(rows,0)).save('qa/l6.png')
