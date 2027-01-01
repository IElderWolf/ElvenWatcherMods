from c5 import *
import sys
E_=read('/mnt/user-data/uploads/Elven Watcher/BepInEx/plugins/ExtraHeroineSprites/hair.masks')
SH={'ice':'f3f6ff b5b1ff 8374d7 4a478e 24204e','red':'ffd8d0 e23a3c a81c30 6c1028 3c0a1c'}
hp=lambda s:np.array([[int(c[i:i+2],16) for i in(0,2,4)] for c in s.split()],int)
OH=hp('fefff3 f2dc65 d58b5d a14c53 69313a')
def tint(p,mk,sh):
    S=hp(sh);p=p.copy();r=mk[...,0].astype(int);c2=S[4]//5;ex=np.vstack([S,c2])
    o=p[...,:3].astype(int)
    m=(r>=1)&(r<=5);R=r[m]
    b=mk[...,2][m].astype(int)[:,None];g=mk[...,1][m].astype(int)[:,None];a=mk[...,3][m].astype(int)[:,None];v=o[m]
    part=b-1;n=(ex[R-1]*(254-part)+ex[R]*part)//254;n=(n*a+255*(255-a))//255;A=(v*(255-g)+n*g)//255
    B=np.clip(v+np.trunc((S[R-1]-OH[R-1])*g/255).astype(int),0,255)
    o[m]=np.where(b>0,A,B);p[...,:3]=o;return p
if __name__=='__main__':
    P=[]
    for k in('CATCH1','CATCH2','CATCH3'):
        a=np.asarray(Image.open('new/Солнечный феникс/'+k+'.png'));mk=im(E_[k]);print(k,mk.shape,[np.unique(mk[...,i])[:8] for i in range(4)])
        a=tint(a,mk,SH['ice']);cs=[(x,y) for y in range(0,a.shape[0],200) for x in range(0,a.shape[1],200) if a[y:y+200,x:x+200,3].any()]
        r=Image.new('RGB',(1840,240),(104,112,122))
        for n,(x,y) in enumerate(cs[::max(1,len(cs)//8)][:8]):
            c=Image.fromarray(a[y+66:y+130,x+70:x+135]).resize((234,231),0);r.paste(c,(n*230,0),c)
        P.append(r)
    o=Image.new('RGB',(1840,720))
    for i,p in enumerate(P):o.paste(p,(0,i*240))
    o.save('hc.png')
