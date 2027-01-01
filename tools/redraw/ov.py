from qa3 import *
from h1 import tint
HB='/root/mk/Elven Watcher/BepInEx/plugins/'
MK=dict(read('res_hair.masks'));MK.update(read('new/_masks/hair.masks'));MK.update(read(HB+'MenuHeroine/redrawn/hair.masks'));MK.update({k:v for k,v in read('/mnt/user-data/uploads/Elven Watcher/BepInEx/plugins/HeroineLowHealth/hair.masks').items()})
def one(d):
    R,_=sheets(d);o={}
    for n in MK:
        if n not in R or n[0]=='#':continue
        g=orig(n)
        if g is None:continue
        a=im(R[n]);m=im(MK[n])
        if m.shape!=a.shape:o[n]=('SIZE',m.shape);continue
        q=(m[...,0]>0)&(g[...,3]==255)&(np.abs(a[...,:3].astype(int)-g[...,:3]).max(2)>6)
        if q.sum():
            u,c=np.unique(key(g)[q],return_counts=True);o[n]=(int(q.sum()),[('%06x'%x,int(y)) for x,y in sorted(zip(u.tolist(),c.tolist()),key=lambda t:-t[1])[:4]])
    return d,o
if __name__=='__main__':
    with ProcessPoolExecutor(4) as X:Q=dict(X.map(one,ALL))
    pickle.dump(Q,open('qa/ov.pkl','wb'));N=sorted({n for o in Q.values() for n in o})
    for n in N:print(n,{d:Q[d][n] for d in ALL if n in Q[d]} if len({d for d in ALL if n in Q[d]})<=5 else ('%d outfits'%sum(n in Q[d] for d in ALL),max((Q[d][n] for d in ALL if n in Q[d]),key=lambda t:t[0] if t[0]!='SIZE' else 1e9)))
    rows=[]
    for d in('Вампир','Тень'):
        for n in('戰士血量100%','戰士血量50%'):
            g=orig(n);a=im(sheets(d)[0][n]);m=im(MK[n]);q=(m[...,0]>0)&(np.abs(a[...,:3].astype(int)-g[...,:3]).max(2)>6);v=a.copy();v[q]=(0,255,0,255);r=[]
            for s in(g,a,v,tint(a,m,'e4f4ff 5aa0f0 2f64bc 1f3f82 14244e')):
                c=Image.fromarray(s[20:190,20:260]).resize((480,340),0);b=Image.new('RGB',c.size,(70,76,90));b.paste(c,(0,0),c);r.append(np.asarray(b))
            rows.append(np.concatenate(r,1))
    Image.fromarray(np.concatenate(rows,0)).save('qa/ov.png')
