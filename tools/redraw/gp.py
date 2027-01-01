import struct,io,glob,os
from PIL import Image
import numpy as np
OD='/mnt/user-data/uploads/Elven Watcher/BepInEx/plugins/HeroineOutfits/outfits/'
ORI='/mnt/user-data/uploads/Elven Watcher/BepInEx/plugins/HeroineOutfits/originals/'
def read(f):
    b=open(f,'rb').read();assert b[:4]==b'EWO1';n,=struct.unpack_from('<i',b,4);o=8;R={}
    for _ in range(n):
        l,=struct.unpack_from('<i',b,o);o+=4;k=b[o:o+l].decode();o+=l;l,=struct.unpack_from('<i',b,o);o+=4;R[k]=b[o:o+l];o+=l
    return R
NEW=['Звёздная бездна','Бездонная сирена','Гранатовая корона','Грозовой опал','Лунный фарфор','Медный рассвет','Нефритовая стража','Полуночный прилив','Призрачный лотос','Солнечный феникс']
im=lambda b:np.asarray(Image.open(io.BytesIO(b)).convert('RGBA'))
