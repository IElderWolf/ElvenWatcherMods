from pathlib import Path
import io,struct,sys
import numpy as np
from PIL import Image,ImageDraw
from uv_masks import make_uv_mask
root=Path(r'D:\Steam\steamapps\common\Elven Watcher\BepInEx\plugins\HeroineOutfits')
out=Path('work/new_outfits');out.mkdir(exist_ok=True)
# Main fabric and contrasting trim, from shadow to highlight.
designs={
 'Нефритовая стража':('102c30 175249 20836d 56b997 b3e5ce','3d211b 75452b b36a39 e8a759 ffdf91'),
 'Лунный фарфор':('222a43 445479 7386ad b0c9e0 f1f4ff','133535 236e70 32a9a1 75d5c4 c2ffef'),
 'Медный рассвет':('382132 71384a b65a48 e98c58 ffd199','211e45 433973 695bb3 a298ed e2dcff'),
 'Полуночный прилив':('141c38 243567 305799 3e89ba 9bdff4','492030 913e55 d66b74 f4a899 ffddbe'),
 'Гранатовая корона':('30142b 64203c 9e3452 d95a6c ffb4a6','302b34 5e515b 9a8182 d8c3ba fff1d9'),
 'Солнечный феникс':('391527 842b32 d64a24 f59a32 ffe6a3','201e37 39315c 645796 b18ac6 f6d8ef'),
 'Бездонная сирена':('10243e 154a65 087f91 50c6bb b3f5dd','341b49 722d78 b94b95 ef87bb ffd3de'),
 'Звёздная бездна':('18142e 30245d 5141a0 8e79e2 d9d0ff','362017 734429 b67a36 eebd5c fff1be'),
 'Призрачный лотос':('382641 825478 c991ae f0c7d6 fff2ec','15373b 236c69 41a494 88d7b1 d5ffe2'),
 'Грозовой опал':('17253b 324963 526e88 89a7ba d2eff0','442342 934565 d66d82 f4ab91 ffe6b7'),
}
ramps={n:[np.array([list(bytes.fromhex(c)) for c in ramp.split()],dtype=float) for ramp in pair] for n,pair in designs.items()}
def pack(path):
 f=io.BytesIO(path.read_bytes())
 def n():return struct.unpack('<i',f.read(4))[0]
 assert f.read(4)==b'EWO1'
 d={}
 for _ in range(n()):
  k=f.read(n()).decode();d[k]=f.read(n())
 return d
def png(a):
 f=io.BytesIO();Image.fromarray(a).save(f,format='PNG',compress_level=4);return f.getvalue()
def recolor(rgb,name):
 c=rgb.astype(float);lum=c@np.array([.30,.59,.11])
 accent=(c[:,0]>c[:,1]*1.30)&(c[:,0]>c[:,2]*1.16)
 result=np.empty_like(c)
 stops=[0,55,110,175,255]
 for flag,ramp in [(False,ramps[name][0]),(True,ramps[name][1])]:
  ix=accent==flag
  for ch in range(3):result[ix,ch]=np.interp(lum[ix],stops,ramp[:,ch])
 return np.rint(result*.92+c*.08).clip(0,255).astype('uint8')
def original(k):
 if k=='#preview':return Path('work/current-original.png')
 for folder in [root/'originals',Path('work/portraits_original'),Path('work/more_originals'),Path('work/low_originals')]:
  p=folder/(k+'.png')
  if p.exists():return p
 raise KeyError('Missing original '+k)
base=pack(root/'outfits/Боевая.outfit')
masks=pack(Path('work/current-hair.masks'))
masks.update(pack(root.parent/'ExtraHeroineSprites/hair.masks'))
masks.update(pack(root.parent/'HeroineLowHealth/hair.masks'))
def prepare(k,data):
 if k=='#attacks':
  records=np.frombuffer(data,dtype=np.uint8).reshape(-1,8).copy()
  return lambda name: attack(records,name)
 a=np.asarray(Image.open(original(k)).convert('RGBA'))
 b=np.array(Image.open(io.BytesIO(data)).convert('RGBA'))
 assert a.shape==b.shape,(k,a.shape,b.shape)
 assert np.array_equal(a[...,3],b[...,3]),('alpha',k)
 mask=np.any(np.abs(a[...,:3].astype('int16')-b[...,:3].astype('int16'))>2,axis=2)&(b[...,3]>0)
 if k in masks:
  hm=np.asarray(Image.open(io.BytesIO(masks[k])).convert('RGBA'))
  assert hm.shape==b.shape,(k,hm.shape,b.shape)
  mask &= hm[...,0]==0
 if k=='H001':
  _,cloth=make_uv_mask(Path('work/spine_uv/H001.uv.tsv'),'H001',b.shape[:2])
  mask &= cloth
 selected=b[mask,:3]
 def render(name):
  dst=b.copy();dst[mask,:3]=recolor(selected,name)
  return png(dst)
 return render
def attack(records,name):
 a=records.copy();a[:,5:8]=recolor(a[:,5:8],name)
 return a.tobytes()
if '--preview' in sys.argv:
 render=prepare('#preview',base['#preview'])
 canvas=Image.new('RGB',(6*205,280),(35,38,43));draw=ImageDraw.Draw(canvas)
 for i,name in enumerate(['Боевая']+list(designs)):
  data=base['#preview'] if i==0 else render(name)
  im=Image.open(io.BytesIO(data)).convert('RGBA').crop((0,0,48,64)).resize((192,256),Image.Resampling.NEAREST)
  canvas.paste(im,(i*205+6,20),im);draw.text((i*205+5,3),str(i+1),fill='white')
 canvas.save('work/new-outfit-preview.png')
 raise SystemExit()
if __name__=='__main__':
 files={name:(out/(name+'.outfit')).open('wb') for name in designs}
 try:
  for f in files.values():f.write(b'EWO1'+struct.pack('<i',len(base)))
  for k,data in base.items():
   render=prepare(k,data)
   for name,f in files.items():
    b=render(name);key=k.encode('utf8')
    f.write(struct.pack('<i',len(key))+key+struct.pack('<i',len(b))+b)
   print(k,flush=True)
 finally:
  for f in files.values():f.close()