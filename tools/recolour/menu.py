import sys;sys.path.insert(0,'/root/nb')
from mix import *
M='/home/claude/elvenwatchermods/mods-source/MenuHeroine/menu.dat';b=open(M,'rb').read();p=4
def i32():
    global p;v=struct.unpack_from('<i',b,p)[0];p+=4;return v
def text():
    global p;n=i32();s=b[p:p+n].decode();p+=n;return s
for _ in range(i32()):
    nm=text();i32();i32()
    for q in range(2):i32();n=i32();p+=n
    for q in range(4):i32()
    i32();n=i32();p+=n
start=p;T={}
for _ in range(i32()):
    nm=text();c=b[p];p+=1;k=b[p];p+=1;t={}
    for _ in range(k):part=b[p];t[part]=(p+1,np.frombuffer(b[p+1:p+769],np.uint8).reshape(256,3));p+=769
    T[nm]=(c,t)
if __name__=='__main__':
    print(len(T),list(T))
    for n in('Боевая','Вампир','Паладин','Императрица','Грозовой опал','Тень'):print(n,T[n][0],{k:''.join('%02x'%v for v in t[1][150])+'/'+''.join('%02x'%v for v in t[1][60]) for k,t in T[n][1].items()})
