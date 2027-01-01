from qa2 import *
B3=('Багровая','Императрица','Солнечный феникс');S={d:sheets(d)[0] for d in B3};tot=0;BADF={}
for n in S['Багровая']:
    if n[0]=='#' or explicit(n) or not n.startswith(('LINA','Archer','Elfgirl','CATCH')):continue
    g=orig(n);A=[im(S[d][n]) for d in B3];c=cells(n,g);v=[]
    for i,(y,x,h,w) in enumerate(c):
        m=g[y:y+h,x:x+w,3]==255;
        if m.sum()<150:continue
        ch=np.zeros((h,w),bool)
        for a in A:ch|=(a[y:y+h,x:x+w,:3]!=g[y:y+h,x:x+w,:3]).any(2)
        v.append((i,int(m.sum()),float((ch&m).sum()/m.sum())))
    if not v:continue
    md=np.median([x[2] for x in v]);hi=np.percentile([x[2] for x in v],80);b=[(i,s,round(r,2)) for i,s,r in v if r<.6*hi]
    if b:print(n,'frames',len(v),'typical %.2f'%hi,'weak',len(b),b[:14]);BADF[n]=b;tot+=len(b)
print(tot);pickle.dump(BADF,open('qa/badf.pkl','wb'))
