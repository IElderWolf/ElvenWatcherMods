from menu import *
from build2 import NEWS,CV
o=bytearray(b);FR=dict(D=('Паладин',(1,8)),K=('Паладин',(2,)),S=('Багровая',(3,)),G=('Вампир',(5,)),L=('Боевая',(4,)))
for n,q in CV.items():
    for r,cv in q.items():
        s,parts=FR[r]
        for k in parts:
            a,_=T[n][1][k];o[a:a+768]=np.clip(np.round(put(T[s][1][k][1],cv)),0,255).astype(np.uint8).tobytes()
open('/root/w/mod/menu.dat','wb').write(o);print(sum(x!=y for x,y in zip(b,o)),len(b)==len(o))
