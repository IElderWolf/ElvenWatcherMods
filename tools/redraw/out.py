from vic import *
from concurrent.futures import ProcessPoolExecutor
import sys
G=pickle.load(open('vic.pkl','rb'))
def one(t):
    d,n=t;a,k,S=G[n];p=paintv(a,k,S,d);assert (p[...,3]==a[...,3]).all();os.makedirs('new/'+d,exist_ok=True);f='new/%s/勝利結算%d.png'%(d,n);Image.fromarray(p).save(f,compress_level=9);return os.path.getsize(f)
with ProcessPoolExecutor(4) as X:z=list(X.map(one,[(d,n) for d in ALL for n in(1,2,3)]))
print(len(z),sum(z)/1e6,max(z))
from h1 import E_,tint
o=Image.new('RGB',(1750,450),(104,112,122))
for i,(d,sh) in enumerate([('Сакура','b9c2d8 4a4c60 2c2d3c 1b1a26 100e16'),('Солнечный феникс','d8fff2 70e9cf 32a8c5 6559aa 30245c'),('Тень','ffd8d0 e23a3c a81c30 6c1028 3c0a1c'),('Вампир','fff4f8 ff9cc0 d4608c 903a64 54223e'),('Лунный фарфор','e7ffd1 65dca6 188eac 3557a2 252451')]):
    n=1+i%2;y,x=frs(G[n][0])[i*9];p=np.array(Image.open('new/%s/勝利結算%d.png'%(d,n)))[y:y+450,x:x+350];c=Image.fromarray(tint(p,im(E_['勝利結算%d'%n])[y:y+450,x:x+350],sh));o.paste(c,(i*350,0),c)
o.save('vh.png')
