from qa5 import *
from rd import wr
Q_='/mnt/user-data/outputs/ElvenWatcherMod/BepInEx/plugins/MenuHeroine/redrawn/'
png=lambda a:(lambda b:(Image.fromarray(a).save(b,'PNG',compress_level=9),b.getvalue())[1])(io.BytesIO())
def one(d):
    R={f[:-4]:open('new/'+d+'/'+f,'rb').read() for f in sorted(os.listdir('new/'+d)) if f.endswith('.png')}
    for f in sorted(os.listdir('qa/lit/'+d)):
        a=np.asarray(Image.open('qa/lit/'+d+'/'+f));g=orig(f[:-4]);assert a.shape==g.shape and (a[...,3]==g[...,3]).all();R[f[:-4]]=open('qa/lit/'+d+'/'+f,'rb').read()
    wr(Q_+d+'.outfit',R);s=[len(R),os.path.getsize(Q_+d+'.outfit')]
    if d in NEW:
        A={n:png(rd(d,n)) for n in NM};wr(Q_+d+'.attacks',A);s.append(os.path.getsize(Q_+d+'.attacks'))
    return d,s
if __name__=='__main__':
    with ProcessPoolExecutor(4) as X:
        for z in X.map(one,ALL):print(*z)
    M=pickle.load(open('qa/hmnew.pkl','rb'));wr(Q_+'hair.masks',{n:png(a) for n,a in M.items()});print(len(M),os.path.getsize(Q_+'hair.masks'))
