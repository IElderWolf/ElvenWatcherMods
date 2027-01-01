from pathlib import Path
import io,struct
import numpy as np
from PIL import Image
import generate_outfits as g
from uv_masks import make_uv_mask
out=Path('work/clothlut-v18.bin')
src=np.array(Image.open('work/portraits_original/H001.png').convert('RGBA'))
_,region=make_uv_mask(Path('work/spine_uv/H001.uv.tsv'),'H001',src.shape[:2])
r,gr,b=[src[...,i].astype(np.int16) for i in range(3)]
mx=np.maximum(np.maximum(r,gr),b)
green=(gr>r*1.025)&(gr>b*1.10)&(gr>30)
dark=(mx<135)&(mx>12)&(r>=gr)&(gr>=b)&(r-b<=45)&(r-gr<=25)
sel=region&(green|dark)&(src[...,3]>200)
rgb=src[sel,:3].astype(np.int16)
keys=((rgb[:,0]>>4)<<8)|((rgb[:,1]>>4)<<4)|(rgb[:,2]>>4)
counts=np.bincount(keys,minlength=4096);bins=np.flatnonzero(counts)
def centers(k):return np.stack([((k>>8)&15)*16+7,((k>>4)&15)*16+7,(k&15)*16+7],axis=1)
cent=centers(bins);allbins=np.arange(4096);coords=centers(allbins)
near=np.empty((4096,4),int);weights=np.empty((4096,4),float)
for start in range(0,4096,128):
 c=coords[start:start+128];dist=((c[:,None,:]-cent[None,:,:])**2).sum(axis=2)
 ix=np.argpartition(dist,3,axis=1)[:,:4];ds=np.take_along_axis(dist,ix,axis=1)
 w=1/(ds+16).astype(float);w/=w.sum(axis=1,keepdims=True);w[ds.min(axis=1)>48**2]=0
 near[start:start+len(c)]=ix;weights[start:start+len(c)]=w
 exact=np.searchsorted(bins,allbins[start:start+len(c)]);valid=exact<len(bins)
 valid[valid]=bins[exact[valid]]==allbins[start:start+len(c)][valid]
 near[start:start+len(c)][valid,0]=exact[valid];weights[start:start+len(c)][valid]=[1,0,0,0]
old=Path(r'D:\Steam\steamapps\common\Elven Watcher\BepInEx\plugins\SceneOutfits\assets\clothlut.bin').read_bytes()
n=struct.unpack('<i',old[:4])[0]
with out.open('wb') as f:
 f.write(struct.pack('<i',n+len(g.designs)));f.write(old[4:])
 for name in g.designs:
  p=g.pack(g.out/(name+'.outfit'))
  target=np.array(Image.open(io.BytesIO(p['H001'])).convert('RGBA'))
  delta=target[sel,:3].astype(np.int16)-rgb
  means=np.stack([np.bincount(keys,weights=delta[:,j],minlength=4096)[bins]/counts[bins] for j in range(3)],axis=1)
  lut=np.rint((means[near]*weights[...,None]).sum(axis=1)).clip(-255,255).astype('<i2')
  s=name.encode();f.write(struct.pack('<i',len(s))+s+lut.tobytes())
  print(name,flush=True)
print('Total palettes',n+len(g.designs))