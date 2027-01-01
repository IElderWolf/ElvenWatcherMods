from final import *
import io,zlib,struct
w=io.BytesIO();W=w.write
S_=lambda s:W(struct.pack('<i',len(s.encode()))+s.encode())
def Z(b):
    c=zlib.compressobj(9,zlib.DEFLATED,-15);r=c.compress(b)+c.flush();W(struct.pack('<ii',len(b),len(r))+r)
ramp8=lambda r:np.round(r[np.round(np.linspace(0,511,256)).astype(int)]).clip(0,255).astype(np.uint8).tobytes()
W(b'EWC1');W(struct.pack('<i',2))
for pg,n in enumerate(('Cover','Cover_2')):
    S_(n);W(struct.pack('<ii',N,N));Z(CLS[pg].tobytes());Z(np.round(COV[pg]*255).astype(np.uint8).tobytes())
    a=OV[pg][...,3]>.5;
    if a.any():
        y=np.nonzero(a.any(1))[0];x=np.nonzero(a.any(0))[0];b=(x[0],y[0],x[-1]-x[0]+1,y[-1]-y[0]+1)
    else:b=(0,0,0,0)
    W(struct.pack('<4i',*map(int,b)));Z(np.round(OV[pg][b[1]:b[1]+b[3],b[0]:b[0]+b[2]]).clip(0,255).astype(np.uint8).tobytes())
def tab(name,T,crown):
    S_(name);W(bytes([crown,len(T)]))
    for k,r in T.items():W(bytes([k])+ramp8(r))
W(struct.pack('<i',len(SPEC)))
for o in SPEC:tab(o,tables(o),int(o=='Императрица'))
W(struct.pack('<i',len(SH)))
for h in SH:tab(h,{7:hairramp(SH[h])},0)
open('/root/w/mod/menu.dat','wb').write(w.getvalue());print(len(w.getvalue()))
for pg,z in enumerate(dress2('Императрица',SH['Алые'])):np.round(z).astype(np.uint8).tofile('/tmp/cov/want%d.raw'%pg);O[pg].astype(np.uint8).tofile('/tmp/cov/in%d.raw'%pg)
