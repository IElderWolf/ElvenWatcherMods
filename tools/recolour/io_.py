import struct,io,os,numpy as np
from PIL import Image
D='/root/e2e/game/BepInEx/plugins/'
def rd(p):
    b=open(p,'rb').read();assert b[:4]==b'EWO1';n=struct.unpack_from('<i',b,4)[0];i=8;o={}
    for _ in range(n):
        l=struct.unpack_from('<i',b,i)[0];i+=4;k=b[i:i+l].decode();i+=l;m=struct.unpack_from('<i',b,i)[0];i+=4;o[k]=b[i:i+m];i+=m
    assert i==len(b);return o
def wr(p,o):os.makedirs(os.path.dirname(p) or '.',exist_ok=True);open(p,'wb').write(b'EWO1'+struct.pack('<i',len(o))+b''.join(struct.pack('<i',len(k.encode()))+k.encode()+struct.pack('<i',len(v))+v for k,v in o.items()))
dec=lambda b:np.array(Image.open(io.BytesIO(b)).convert('RGBA'))
OLD=['Боевая','Багровая','Чёрная','Золотая','Императрица','Кровавая роза','Вампир','Паладин','Пламя','Тень','Сапфир','Аметист','Ледяная','Сакура']
