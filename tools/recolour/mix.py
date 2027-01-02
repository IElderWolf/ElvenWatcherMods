from io_ import *
H=lambda s:np.array([int(s[i:i+2],16) for i in(0,2,4)],float)
LUM=np.array([.299,.587,.114])
SRC=dict(white='fffaf0 e6dcd8 b9a9b4 7d6b80 453a52',crimson='f0584e d0303a a01c30 5c1226 26101c',silver='f4f8ff b9c4d8 8490ac 525c78 2c3248',lining='d0303a a61430 a01c30 6a0c26 26101c')
NEW=dict(steel='e6eef6 a3b4c6 6d7f94 3f4c5c 1f2630',leather='d6a06a a46a3c 744628 48291b 26150f',glove='c08a5a 845230 5a3520 382117 1e120d',sand='ecd6aa c19d68 8c6a42 5a4129 2f2218')
def curve(a,b):
    s=[H(x) for x in a.split()][::-1];t=[H(x) for x in b.split()][::-1];l=[x@LUM for x in s]
    l=[0]+l+[255];t=[H('0c080d')]+t+[t[-1]*.5+127.5];i=np.argsort(l,kind='stable');l=np.array(l)[i];t=np.stack(t)[i];t=t[np.argsort(t@LUM,kind='stable')]
    return l,t
RULE=dict(D=('Паладин',curve(SRC['white'],NEW['steel'])),K=('Паладин',curve(SRC['white'],NEW['steel'])),S=('Багровая',curve(SRC['crimson'],NEW['leather'])),G=('Вампир',curve(SRC['silver'],NEW['glove'])),L=('Боевая',curve(SRC['lining'],NEW['sand'])))
NEED=['Боевая','Багровая','Тень','Вампир','Императрица','Паладин']
def put(rgb,cv):
    v=rgb.astype(float)@LUM;return np.stack([np.interp(v,cv[0],cv[1][:,i]) for i in range(3)],-1)
def regions(I,tol=6):
    ne=lambda a,b:np.abs(I[a].astype(int)-I[b].astype(int)).max(-1)>tol
    B='Боевая';t,c,v,i=ne(B,'Тень'),ne(B,'Багровая'),ne(B,'Вампир'),ne(B,'Императрица')
    p=I['Паладин'].astype(int);red=(p[...,0]-p[...,1]>40)
    return dict(L=t&c,G=v&~t,D=c&~t&~i,S=c&~t&i&red,K=c&~t&i&~red)
def mix(I):
    """I: outfit -> rgb array of one sheet; gives the new rgb"""
    o=I['Боевая'].astype(float).copy()
    for k,m in regions(I).items():
        n,cv=RULE[k]
        if m.any():o[m]=put(I[n][m],cv)
    return np.clip(np.round(o),0,255).astype(np.uint8)
