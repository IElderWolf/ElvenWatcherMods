# the ten outfits and five hair colours added later, in the colours of their own sprites and portraits
import pickle
from c5 import NEW,cmap,read,path
import numpy as np
NEWHAIR={'Северное сияние':'d8fff2 70e9cf 32a8c5 6559aa 30245c','Опаловый закат':'fff0bc ffa585 e66d9c 9154a1 47275e','Аметистовый лёд':'f3f6ff b5b1ff 8374d7 4a478e 24204e','Павлиньи':'e7ffd1 65dca6 188eac 3557a2 252451','Чёрная вишня':'ffd6df c95b83 8d2459 511942 260f2b'}
def add(RR,SPEC,SH,C,hx,mixc):
    ST=pickle.load(open('/tmp/cov/stand.pkl','rb'));s=lambda d,k:'%06x'%ST[d][int(k,16)].most_common(1)[0][0]
    for d in NEW:
        M=cmap(d);g=['%06x'%M[int(k,16)].most_common(1)[0][0] for k in 'b7a348 80853d 4d6734 34452f 263227'.split()]
        RR['m_'+d]=[mixc(g[0],s(d,'ffffff'),.5),mixc(g[1],s(d,'869a52'),.5),g[2],g[3],g[4]]
        a=s(d,'584b41');b=s(d,'393123');h=hx(C(a)*1.55+12)
        RR['g_'+d]=[s(d,'ffffff'),s(d,'f6f6f6') if 0 else mixc(s(d,'ffffff'),s(d,'869a52'),.45),s(d,'869a52'),s(d,'5c4044'),hx(C(s(d,'5c4044'))*.6)]
        RR['l_'+d]=[h,hx(C(a)*1.12),a,b,hx(C(b)*.5)]
        SPEC[d]=('m_'+d,None,'m_'+d,'l_'+d,'g_'+d,'gold',None)
    SH.update(NEWHAIR)
