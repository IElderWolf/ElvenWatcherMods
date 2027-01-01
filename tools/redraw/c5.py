from gp import *
import collections,sys,pickle
PK='/root/w/port/packs/'
OLD=sorted(x[:-7] for x in os.listdir(PK))
ALL=OLD+NEW
path=lambda d:(PK if d in OLD else OD)+d+'.outfit'
key=lambda a:(a[...,0].astype(int)<<16)|(a[...,1].astype(int)<<8)|a[...,2]
def cmap(d,sheets=('LINA','LINA2','LINA3','LINA_CHARGE','LINA_SKILL1')):
    R=read(path(d));M=collections.defaultdict(collections.Counter)
    for s in sheets:
        o=np.asarray(Image.open(ORI+s+'.png').convert('RGBA'));n=im(R[s]);m=(o[...,3]==255)
        u,c=np.unique(np.stack([key(o)[m],key(n)[m]],1),axis=0,return_counts=True)
        for (a,b),k in zip(u.tolist(),c.tolist()):M[a][b]+=k
    return M
if __name__=='__main__':
    _,_,_,PAL=pickle.load(open('poses.pkl','rb'))
    pk=[int(k) for k in key(PAL)]
    for d in ('Кровавая роза','Солнечный феникс'):
        M=cmap(d);print(d)
        for k in pk:print('%06x'%k,[('%06x'%a,n) for a,n in M[k].most_common(4)])
    F=np.load('CATCH1.npy')[-1]
    for d in ['Солнечный феникс']:
        b=np.asarray(Image.open(OD+d+'/CATCH1.png').convert('RGBA'));a=np.asarray(Image.open(ORI+'CATCH1.png').convert('RGBA'))
        m=a[...,3]==255;u=collections.defaultdict(collections.Counter)
        y=600;x=200
        for p,q in zip(key(a[600:800])[m[600:800]].tolist(),key(b[600:800])[m[600:800]].tolist()):u[p][q]+=1
        print('chatgpt catch last rows');
        for k in pk:print('%06x'%k,[('%06x'%a,n) for a,n in u[k].most_common(3)])
