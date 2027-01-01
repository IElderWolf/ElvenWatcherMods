from qa1 import *
import glob
CELL={'血量':None}
def cells(n,a):
    H,W=a.shape[:2];t=ORI+n+'.tsv'
    if n.startswith('勝利'):w,h=350,450
    elif '技能' in n or '集氣' in n:w=h=500
    elif '射手血量' in n:w=h=360
    elif '血量' in n:w,h=320,360
    elif os.path.exists(t):
        L=[l.split('\t') for l in open(t,encoding='utf-8').read().splitlines()[1:] if l.strip()];
        def num(s):
            m=''.join(ch for ch in s.split('_')[-1] if ch.isdigit());return int(m or 0)
        L.sort(key=lambda l:num(l[0]));return [(H-int(float(l[2]))-int(float(l[4])),int(float(l[1])),int(float(l[4])),int(float(l[3]))) for l in L]
    elif n.startswith('CATCH'):w=h=200
    elif n.startswith('受傷'):w=h=400
    elif n.startswith(('LINA','Archer')):w=h=128 if n not in('LINA_SKILL1',) else 128
    elif n.startswith('Elfgirl'):w=h=128
    else:return [(0,0,H,W)]
    return [(y,x,h,w) for y in range(0,H,h) for x in range(0,W,w)]
SKIP=('25%','4')
def explicit(n):return '25%' in n or n in('受傷4','勝利結算4','Elfgirl_win4','H001','LinaStand') or n.endswith(('技能4','集氣4'))
GREENS=[int(x,16) for x in '869a52 615e35 787d44 3c4027 394324 b7a348 80853d 4d6734 34452f 263227 366747 468540 2a4545 2a4537'.split()]
def flick(d):
    R,src=sheets(d);out=[]
    for n,b in R.items():
        if n[0]=='#' or explicit(n):continue
        g=orig(n)
        if g is None:continue
        a=im(b);ko,kn=key(g),key(a);op=g[...,3]==255;prev=None;worst=(0,0);left=0;tot=0;fr=[]
        for i,(y,x,h,w) in enumerate(cells(n,g)):
            m=op[y:y+h,x:x+w]
            if not m.any():prev=None;continue
            p=ko[y:y+h,x:x+w][m];q=kn[y:y+h,x:x+w][m]
            gm=np.isin(p,GREENS);left+=int((gm&(p==q)).sum());tot+=int(gm.sum())
            u,c=np.unique((p.astype(np.int64)<<24)|q,return_counts=True);D=collections.defaultdict(dict)
            for v,cc in zip(u.tolist(),c.tolist()):D[v>>24][v&0xffffff]=cc
            ch=int((p!=q).sum())
            if prev is not None and ch:
                s=0
                for k in D:
                    if k not in prev:continue
                    A,Z=D[k],prev[k];sa,sz=sum(A.values()),sum(Z.values())
                    s+=sum(abs(A.get(v,0)/sa-Z.get(v,0)/sz) for v in set(A)|set(Z))/2*min(sa,sz)
                r=s/ch;fr.append(r)
                if r>worst[0]:worst=(r,i,int(s))
            prev=D
        out.append((n,src[n],worst,float(np.median(fr)) if fr else 0,left,tot))
    return d,out
if __name__=='__main__':
    with ProcessPoolExecutor(4) as X:Q=dict(X.map(flick,ALL))
    pickle.dump(Q,open('qa/q2.pkl','wb'));T=collections.defaultdict(list)
    for d,o in Q.items():
        for n,s,w,md,l,t in o:T[n].append((w[0],w,md,d,l,t))
    for n,v in sorted(T.items(),key=lambda t:-max(x[0] for x in t[1])):
        b=max(v,key=lambda x:x[0]);L=max(v,key=lambda x:x[4]/max(1,x[5]));print('%-18s jump %.2f frame %s px %s median %.2f (%s) | left max %d/%d %s'%(n,b[0],b[1][1] if len(b[1])>1 else '',b[1][2] if len(b[1])>2 else '',b[2],b[3],L[4],L[5],L[3]))
