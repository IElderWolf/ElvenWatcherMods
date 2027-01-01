from pathlib import Path
import io,struct,re,shutil
import numpy as np
from PIL import Image,ImageDraw
root=Path(r'D:\Steam\steamapps\common\Elven Watcher\BepInEx\plugins\HeroineOutfits')
out=Path('work/scene_v12');(out/'masks').mkdir(parents=True,exist_ok=True);(out/'originals').mkdir(exist_ok=True)
def pack(path):
 f=io.BytesIO(path.read_bytes())
 def n():return struct.unpack('<i',f.read(4))[0]
 assert f.read(4)==b'EWO1'
 d={}
 for _ in range(n()):
  k=f.read(n()).decode();d[k]=f.read(n())
 return d
def uv_regions(file,page,shape):
 h,w=shape
 masks=[Image.new('L',(w,h)) for _ in range(4)]
 draws=[ImageDraw.Draw(m) for m in masks];seen=set()
 for line in file.read_text(encoding='utf-8-sig').splitlines():
  p,name,path,uv,tri=line.split('\t')
  if p!=page+'.png':continue
  n=path or name
  if re.search(r'eyebrow|monster|baby|item',n,re.I):continue
  if re.search(r'hair',n,re.I):kind=0
  elif re.match(r'^(cloth|skirt|armor|armour|cape|cloak|boot|glove|sleeve|dress|collar)',n,re.I):kind=1
  elif page=='CG_01' and n=='Head':kind=2
  elif re.match(r'^body(?:_| |$)',n,re.I):kind=3
  else:continue
  key=(kind,uv,tri)
  if key in seen:continue
  seen.add(key)
  nums=list(map(float,uv.split(',')));pts=[(nums[i]*w,nums[i+1]*h) for i in range(0,len(nums),2)]
  ids=list(map(int,tri.split(',')))
  for i in range(0,len(ids)-2,3):
   try:draws[kind].polygon([pts[ids[i]],pts[ids[i+1]],pts[ids[i+2]]],fill=255)
   except IndexError:pass
 return [np.asarray(m)>0 for m in masks]
def channels(a):return [a[...,i].astype(np.int16) for i in range(3)]
def clothsel(a):
 r,g,b=channels(a);mx=np.maximum(np.maximum(r,g),b)
 green=(g>r*1.025)&(g>b*1.10)&(g>30)
 dark=(mx<135)&(mx>12)&(r>=g)&(g>=b)&(r-b<=45)&(r-g<=25)
 return green,dark
src=np.array(Image.open('work/portraits_original/H001.png').convert('RGBA'))
H,W=src.shape[:2]
_,region,_,_=uv_regions(Path('work/spine_uv/H001.uv.tsv'),'H001',(H,W))
green,dark=clothsel(src)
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
with (out/'clothlut.bin').open('wb') as f:
 files=sorted((root/'outfits').glob('*.outfit'));f.write(struct.pack('<i',len(files)))
 for file in files:
  target=np.array(Image.open(io.BytesIO(pack(file)['H001'])).convert('RGBA'))
  delta=target[sel,:3].astype(np.int16)-rgb
  means=np.stack([np.bincount(keys,weights=delta[:,j],minlength=4096)[bins]/counts[bins] for j in range(3)],axis=1)
  lut=np.rint((means[near]*weights[...,None]).sum(axis=1)).clip(-255,255).astype('<i2')
  name=file.stem.encode('utf8');f.write(struct.pack('<i',len(name)));f.write(name);f.write(lut.tobytes())
print('LUT',len(rgb),len(bins),flush=True)
for file in sorted(Path('work/spine_uv').glob('*.uv.tsv')):
 name=file.name[:-7]
 if name=='H001':continue
 # Discover atlas pages from UV output, including secondary pages.
 pages=sorted({line.split('\t',1)[0][:-4] for line in file.read_text(encoding='utf-8-sig').splitlines()})
 for page in pages:
  path=Path('work/scene_originals')/(page+'.png')
  if not path.exists():continue
  im=Image.open(path).convert('RGBA');a=np.asarray(im);h,w=a.shape[:2]
  hair,cloth,head,body=uv_regions(file,page,(h,w))
  r,g,b=channels(a);visible=a[...,3]>24
  gold=(r>=g)&(g-b>20)&(r-g<80)&(g>35)
  hair=(hair|(head&gold))&visible
  green,dark=clothsel(a)
  cloth=((cloth&(green|dark))|(body&green))&visible&~hair
  if not(hair.any() or cloth.any()):continue
  lum=.30*r+.59*g+.11*b
  shade=np.select([lum>220,lum>170,lum>115,lum>65],[1,2,3,4],default=5).astype('uint8')
  m=np.zeros((h,w,4),dtype='uint8');m[...,0]=np.where(hair,shade,0);m[...,1]=cloth*255;m[...,3]=255
  Image.fromarray(m).save(out/'masks'/(page+'.png'),compress_level=6)
  shutil.copyfile(path,out/'originals'/(page+'.png'))
  print(page,'hair',int(hair.sum()),'cloth',int(cloth.sum()),flush=True)
  if page=='Cover':
   ov=np.zeros_like(a);ov[...,0]=hair*255;ov[...,1]=cloth*255;ov[...,3]=(hair|cloth)*160
   pic=Image.alpha_composite(im,Image.fromarray(ov));pic.thumbnail((900,900));pic.save('work/cover-uv-mask-final.png')