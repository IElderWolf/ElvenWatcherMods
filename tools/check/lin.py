from qa2 import *
SIX=['Боевая','Грозовой опал','Лунный фарфор','Медный рассвет','Тень','Звёздная бездна'];REF=[d for d in ALL if d not in SIX]
SH=None
def load(n,ds):
    return {d:im(CH[d][n]) for d in ds if n in CH[d]}
CH={}
def init():
    for d in ALL:CH[d]=sheets(d)[0]
def fit(X,Y,lam=40.):
    X=X.astype(float);Y=Y.astype(float)
    m=X.mean(1,keepdims=True)*0
    # rows of weights keep white white: work with 255-x, which makes light additive
    A=255-X;B=255-Y;return np.linalg.solve(A.T@A/len(A)+lam*np.eye(A.shape[1]),A.T@B/len(A)+0)
def app(M,X):return 255-(255-X.astype(float))@M
def stack(I,ds,m):return np.concatenate([I[d][...,:3][m] for d in ds],1)
def sample(X,Y,k=60000):
    u,i=np.unique(np.concatenate([X,Y],1),axis=0,return_index=True)
    if len(i)>k:i=np.random.default_rng(0).choice(i,k,False)
    return X[i],Y[i]
def train(names,d):
    Xs=[];Ys=[]
    for n,mask in names:
        I=load(n,REF+[d]);m=(orig(n)[...,3]>200)&mask(n);x,y=sample(stack(I,REF,m),I[d][...,:3][m]);Xs.append(x);Ys.append(y)
    return fit(np.concatenate(Xs),np.concatenate(Ys))
def flash(n):
    """how far each frame is mixed with white, judged by its darkest colours"""
    g=orig(n);c=cells(n,g);v=[]
    for y,x,h,w in c:
        q=g[y:y+h,x:x+w];l=q[...,:3][q[...,3]>200]@np.array([.299,.587,.114]);v.append(np.percentile(l,2) if len(l)>400 else np.nan)
    return c,np.array(v)
if __name__=='__main__':
    init();names=[n for n in CH['Чёрная'] if n[0]!='#' and not explicit(n) and orig(n) is not None];print(len(names))
    for n in names:
        if n.startswith(('受傷','弓','戰','法','射','勝')):
            c,v=flash(n);b=np.nanmin(v);print(n,len(c),'base %.0f'%b,'mixed frames',[(i,int(x)) for i,x in enumerate(v) if x>b+8][:14])
    tr={d:train([(k,lambda n:True) for k in('LINA','LINA2','LINA3')],d) for d in SIX}
    pickle.dump(tr,open('qa/lin.pkl','wb'))
    for n in names:
        if n.startswith(('受傷','弓','戰','法','射','勝','LINA_UI','LINA2_UI')):continue
        g=orig(n);op=g[...,3]>200;r=[]
        for d in SIX:
            I=load(n,REF+[d]);p=np.zeros(g.shape[:2]);p[op]=np.abs(app(tr[d],stack(I,REF,op))-I[d][...,:3][op]).mean(1)
            f=[float(p[y:y+h,x:x+w][op[y:y+h,x:x+w]].mean()) for y,x,h,w in cells(n,g) if op[y:y+h,x:x+w].sum()>100]
            r.append('%.0f/%.0f'%(np.median(f),max(f)))
        print(n,r)
