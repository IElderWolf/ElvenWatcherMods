from qam import I,S,glob,os,np,N
K=np.ones((3,3));K[1,1]=0
for o,ms in(('originals','masks'),('gallery-originals','gallery-masks')):
    for p in sorted(glob.glob(S+o+'/*.png')):
        n=os.path.basename(p);g=I(p);op=g[...,3]>200;M=I(S+ms+'/'+n)
        if ms=='masks':
            f=S+'fabric-masks/'+n;F=I(f)[...,0] if os.path.exists(f) else np.zeros(op.shape,np.uint8)
            w=np.maximum(np.maximum(M[...,1],F),((M[...,2]&127)*2).clip(0,255)).astype(float);hair=(M[...,0]>=1)&(M[...,0]<=5)
        else:w=M[...,1].astype(float);hair=np.zeros(op.shape,bool)
        c=g[...,:3].astype(float);strong=w>150;cnt=N.convolve(strong.astype(float),K);avg=np.stack([N.convolve(c[...,i]*strong,K) for i in range(3)],-1)/np.maximum(cnt,1)[...,None]
        hole=op&~hair&(w<40)&(cnt>=6)&(np.abs(c-avg).max(-1)<22)
        weak=op&~hair&(w<40);cw=N.convolve(weak.astype(float),K);aw=np.stack([N.convolve(c[...,i]*weak,K) for i in range(3)],-1)/np.maximum(cw,1)[...,None]
        dot=op&~hair&strong&(cw>=7)&(np.abs(c-aw).max(-1)<22)
        t=int((w>40).sum())
        if t:print('%-20s clothes %6d  missed dots %4d  stray dots %4d  = %.2f%%'%(n,t,hole.sum(),dot.sum(),100*(hole.sum()+dot.sum())/t))
